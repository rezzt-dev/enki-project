using System.Diagnostics;
using System.Text;
using System.Text.Json;
using enki.Services;
using enki.ViewModels;
using enki.Views.Editor.Markdown;

// Datos sintéticos y almacenamiento temporal: nunca abre el vault configurado del usuario.
var directory = Path.Combine(Path.GetTempPath(), "enki-benchmark-" + Guid.NewGuid().ToString("N"));
var results = new List<object>();
try
{
    foreach (var target in new[] { 4 * 1024, 128 * 1024, 1024 * 1024 })
    {
        var settings = new SettingsService(Path.Combine(directory, target.ToString()));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(directory, target.ToString(), "vault"), seedWelcomeNote: false);
        var text = new StringBuilder("---\r\nunknown: [uno, dos]\r\n---\r\n");
        const string fragment = "## Encabezado ñ\r\n\r\nTexto **negrita**, _cursiva_ y [[Nota#sección]]. 🧠\r\n\r\n| Uno | Dos |\r\n| --- | ---: |\r\n| Texto | 12 |\r\n\r\n```csharp\r\nvar dato = 42;\r\n```\r\n\r\n![imagen](ausente.png)\r\n\r\n";
        while (text.Length < target) text.Append(fragment);
        var content = text.ToString();
        var note = vault.CreateNote("Sintética", initialContent: content);
        EditorViewModel Open() => new(vault, note.Clone(), () => { }, () => { });
        var opening = Measure(() => { var editor = Open(); if (!editor.Close()) throw new IOException("No se pudo cerrar"); });
        var parser = Measure(() =>
        {
            var fences = MarkdownLineParser.ComputeFences(content);
            _ = MarkdownHtmlParser.ComputeLineStates(content, fences);
            _ = MarkdownTableParser.Scan(content, fences);
            _ = MarkdownCallouts.Scan(content, fences);
        });
        var vm = Open();
        var unchanged = Measure(() => vm.Save(vm.Document.Text));
        var edit = 0;
        var saving = Measure(() => { vm.Document.Text = content + (++edit); vm.OnTextChanged(vm.Document.Text); vm.FlushPendingSave(); });
        if (!vm.Close()) throw new IOException("No se pudo cerrar");
        results.Add(new { chars = content.Length, utf8Bytes = Encoding.UTF8.GetByteCount(content), opening, parser, unchanged, saving });
    }
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        runtime = Environment.Version.ToString(), os = Environment.OSVersion.ToString(), cpuCount = Environment.ProcessorCount,
        iterations = 5, processPeakWorkingSetBytes = Process.GetCurrentProcess().PeakWorkingSet64, results
    }, new JsonSerializerOptions { WriteIndented = true }));
}
finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }

static object Measure(Action action)
{
    action(); // Calentamiento de JIT y cachés.
    var times = new List<double>();
    var allocations = new List<long>();
    for (var i = 0; i < 5; i++)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        action();
        times.Add(watch.Elapsed.TotalMilliseconds);
        allocations.Add(GC.GetAllocatedBytesForCurrentThread() - before);
    }
    times.Sort(); allocations.Sort();
    return new { medianMs = times[2], maxMs = times[^1], medianAllocatedBytes = allocations[2] };
}
