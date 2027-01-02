using System.Diagnostics;
using System.Globalization;
using enki.Models;
using enki.Services;
using enki.ViewModels;

/// <summary>Mide los servicios sin interfaz. Cada fila da mediana, p95, lo que se asignó y lo que se leyó de
/// archivos por operación. Esto último delata una caché que no retiene: en caliente debería ser casi cero.</summary>
internal static class ServiceBenchmarks
{
    private const int Iterations = 10;

    /// <summary>Tope por operación: las que recorren un vault grande tardan segundos y se quedan en menos muestras,
    /// nunca en menos de tres. La columna «n» dice cuántas fueron.</summary>
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);

    public static void Run(string directory, string? group)
    {
        var settings = new SettingsService(Path.Combine(directory, "config", "Enki"));
        VaultService Vault() => new(settings);
        var vault = Vault();
        if (!vault.VaultPath.StartsWith(directory, StringComparison.Ordinal))
            throw new InvalidOperationException("La configuración no apunta al vault sintético de esa carpeta.");
        var flat = Path.Combine(vault.VaultPath, VaultGenerator.FlatFolder);
        Header();

        if (group is null or "read")
        {
            Measure("Solo metadatos del vault, en frío", () => Vault().GetAllNotesAcrossVault().Count);
            vault.GetAllNotesAcrossVault();
            Measure("Solo metadatos del vault, en caliente", () => vault.GetAllNotesAcrossVault().Count);
            Measure("Recorrer el contenido de todo el vault", () => vault.GetAllNotesAcrossVaultWithContent().Count());
            vault.GetNotes(flat);
            Measure("Carpeta plana, en caliente", () => vault.GetNotes(flat).Count);
            Measure("Árbol de carpetas", () => vault.GetFolderTree().Count);
            Measure("Todos los adjuntos", () => vault.GetFilesRecursive(vault.VaultPath).Count);
            Retained("Lo que retiene VaultService tras listar y recorrer todo", () =>
            {
                var kept = Vault();
                kept.GetAllNotesAcrossVault();
                _ = kept.GetAllNotesAcrossVaultWithContent().Count();
                return kept;
            });
        }

        if (group is null or "search")
        {
            var search = new NoteSearchService(vault);
            search.Search("calentamiento");
            Measure("Buscar una palabra frecuente", () => search.Search("diseño").Count);
            Measure("Buscar una palabra rara", () => search.Search(VaultGenerator.RareWord).Count);
            Measure("Buscar dos letras", () => search.Search("añ").Count);
            var switcher = new QuickSwitcherViewModel(vault, search, _ => { });
            int Settled() { switcher.PendingSearch.Wait(); return switcher.Results.Count; }
            Measure("Selector rápido: abrir", () => { switcher.IsOpen = false; switcher.IsOpen = true; return Settled(); });
            var letter = 0;
            Measure("Selector rápido: una pulsación", () => { switcher.SearchText = letter++ % 2 == 0 ? "diseño" : "monta"; return Settled(); });
        }

        if (group is null or "editor") Editor(vault);

        if (group is null or "rename") Rename(vault);

        if (group is null or "kanban")
        {
            var kanban = new KanbanService(vault);
            Measure("Guardar el kanban", () => { kanban.Save(); return kanban.AllColumns.Sum(c => c.Cards.Count); });
        }
    }

    private static void Editor(VaultService vault)
    {
        var notes = vault.GetAllNotesAcrossVaultWithContent().ToList();
        var small = notes.Where(n => n.Content.Length is > 8_000 and < 12_000).MinBy(n => n.Note.FullPath, StringComparer.Ordinal).Note;
        var large = notes.Where(n => n.Content.Length is > 100_000 and < 200_000).Select(n => n.Note)
            .OrderBy(n => n.FullPath, StringComparer.Ordinal).FirstOrDefault();
        var metadata = notes.Select(n => n.Note).ToList();
        var targets = notes.SelectMany(n => WikiLinkParser.ExtractTargets(n.Content)).Take(200).ToList();
        EditorViewModel Open(NoteFile note) => new(vault, note.Clone(), () => { }, () => { });

        Measure("Resolver 200 enlaces", () => targets.Count(t => WikiLinkParser.ResolveTarget(metadata, t) is not null));
        Measure("Abrir una nota y calcular sus enlaces", () =>
        {
            var editor = Open(small);
            editor.PendingLinks.Wait();
            var found = editor.Backlinks.Items.Count;
            editor.Close();
            return found;
        });
        foreach (var (name, note) in new[] { ("10 KB", small), ("128 KB", large) })
        {
            if (note is null) continue;
            Measure($"Abrir una nota de {name}", () => { var editor = Open(note); editor.Close(); return 1; });
            // Las ediciones se deshacen al final: el vault queda como estaba.
            var original = vault.ReadContent(note);
            var tab = Open(note);
            var edit = 0;
            Measure($"Autoguardar una nota de {name}", () =>
            {
                tab.Document.Text = original + ++edit;
                tab.OnTextChanged(tab.Document.Text);
                tab.FlushPendingSave();
                return tab.IsDirty ? throw new IOException("No se guardó") : 1;
            });
            tab.Save(original);
            tab.Close();
        }
    }

    /// <summary>Renombra y deshace: el vault queda como estaba.</summary>
    private static void Rename(VaultService vault)
    {
        var note = vault.GetAllNotesAcrossVault()
            .Where(n => Path.GetFileName(Path.GetDirectoryName(n.FullPath)) != VaultGenerator.FlatFolder)
            .OrderBy(n => n.FullPath, StringComparer.Ordinal).First();
        var original = note.FileNameWithoutExtension;
        var changes = 0;
        vault.ContentChanged += () => changes++;
        Measure("Renombrar una nota (ida y vuelta)", () =>
        {
            vault.RenameNote(note, original + " provisional");
            vault.RenameNote(note, original);
            return 1;
        });
        Console.WriteLine($"Avisos de cambio emitidos al renombrar: {changes}");
    }

    public static void Import(string directory, int count)
    {
        if (Directory.Exists(directory)) throw new IOException($"'{directory}' ya existe.");
        var settings = new SettingsService(Path.Combine(directory, "config", "Enki"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(directory, "vault"), seedWelcomeNote: false);
        var kanban = new KanbanService(vault);
        var import = new ExternalImportService(vault, kanban, new ReminderService(vault));
        var saves = 0;
        var changes = 0;
        kanban.BoardChanged += () => saves++;
        vault.ContentChanged += () => changes++;
        var notes = Enumerable.Range(0, count)
            .Select(i => new ExternalImportService.Note($"Carpeta {i % 50}/Nota {i}.md", $"# Nota {i}\n\n" + new string('ñ', 1500))).ToList();
        var tasks = Enumerable.Range(0, count / 5)
            .Select(i => new ExternalImportService.Task($"Tarea {i}", "Descripción", null, false, KanbanPriority.Medium)).ToList();

        var watch = Stopwatch.StartNew();
        import.Apply(new ExternalImportService.Plan("Prueba", notes, [], [], []));
        var notesTime = watch.Elapsed;
        watch.Restart();
        import.Apply(new ExternalImportService.Plan("Prueba", [], tasks, [], []));
        Console.WriteLine(FormattableString.Invariant(
            $"{count} notas: {notesTime.TotalMilliseconds:0} ms, {changes} avisos de cambio; {tasks.Count} tareas: {watch.Elapsed.TotalMilliseconds:0} ms, {saves} guardados del kanban"));
    }

    /// <summary>A partir de qué tamaño una sola nota alarga o hace fallar la lectura de su carpeta.</summary>
    public static void Limits(string directory)
    {
        if (Directory.Exists(directory)) throw new IOException($"'{directory}' ya existe.");
        var vault = new VaultService(new SettingsService(Path.Combine(directory, "config")));
        vault.InitializeVault(Path.Combine(directory, "vault"), seedWelcomeNote: false);
        foreach (var kilobytes in new[] { 128, 256, 512, 1024, 2048, 5120 })
        {
            var folder = Directory.CreateDirectory(Path.Combine(vault.VaultPath, $"{kilobytes} KB")).FullName;
            File.WriteAllText(Path.Combine(folder, "Nota.md"), VaultGenerator.SampleNote(kilobytes * 1024));
            var failures = 0;
            var times = new List<double>();
            for (var i = 0; i < Iterations; i++)
            {
                vault.InvalidateCacheUnderPath(folder);
                var watch = Stopwatch.StartNew();
                try { vault.GetNotes(folder); }
                catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { failures++; }
                times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            Console.WriteLine(FormattableString.Invariant($"{kilobytes,5} KB: mediana {times[Iterations / 2],6:0} ms, {failures} de {Iterations} lecturas fallan"));
        }
    }

    private static void Header() =>
        Console.WriteLine($"{"Operación",-44}{"p50 ms",10}{"p95 ms",10}{"MB asign.",11}{"MB leídos",11}{"result.",9}{"n",4}");

    private static void Measure(string name, Func<int> action)
    {
        var count = action();
        var times = new List<double>();
        var allocated = GC.GetTotalAllocatedBytes(precise: true);
        var read = BytesRead();
        var total = Stopwatch.StartNew();
        while (times.Count < Iterations && (times.Count < 3 || total.Elapsed < Budget))
        {
            var watch = Stopwatch.StartNew();
            action();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }
        var n = times.Count;
        var readPerRun = (BytesRead() - read) / (double)n / 1e6;
        var allocatedPerRun = (GC.GetTotalAllocatedBytes(precise: true) - allocated) / (double)n / 1e6;
        times.Sort();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{name,-44}{(times[(n - 1) / 2] + times[n / 2]) / 2,10:0.0}{times[(int)Math.Ceiling(n * 0.95) - 1],10:0.0}{allocatedPerRun,11:0.0}{readPerRun,11:0.0}{count,9}{n,4}"));
    }

    private static void Retained(string name, Func<object> build)
    {
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var value = build();
        var bytes = GC.GetTotalMemory(forceFullCollection: true) - before;
        GC.KeepAlive(value);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}: {bytes / 1e6:0} MB retenidos"));
    }

    /// <summary>Bytes pedidos con <c>read</c>, estén o no en la caché del sistema. Solo en Linux.</summary>
    private static long BytesRead() => !OperatingSystem.IsLinux() ? 0
        : long.Parse(File.ReadLines("/proc/self/io").First().AsSpan("rchar: ".Length), CultureInfo.InvariantCulture);
}
