using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>Arnés de capturas de las secciones de conocimiento y organización (Archivos, Habilidades, Etiquetas,
/// Sesiones, Calendario, Kanban, Recordatorios, Hábitos, Estadísticas, Notificaciones y Papelera) con un almacén
/// desechable lleno de datos: nombres largos, carpetas anidadas, fechas vencidas y futuras y elementos en la
/// papelera.
///
/// Usa las mismas variables que <see cref="UiAuditCaptureTests"/>: solo actúa con <c>ENKI_UI_AUDIT</c> y
/// <c>ENKI_GRAPH_PREVIEW</c>; <c>ENKI_UI_AUDIT_DESIGN</c>, <c>ENKI_UI_AUDIT_LANG</c>, <c>ENKI_UI_AUDIT_SHAPE</c>,
/// <c>ENKI_UI_AUDIT_CUSTOM_THEME</c> y <c>ENKI_UI_AUDIT_ONLY</c> eligen la configuración.
/// <c>ENKI_UI_AUDIT_AREA=files,skills,…</c> captura solo esas áreas y <c>ENKI_UI_AUDIT_BULK=500</c> añade esa
/// cantidad de archivos, etiquetas, tarjetas, recordatorios y notificaciones.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class KnowledgeCaptureTests : IDisposable
{
    private const string LongText =
        "Un nombre deliberadamente larguísimo para comprobar cómo se recorta cuando no cabe en su sitio y sigue " +
        "y sigue hasta pasar de los trescientos caracteres que pide la especificación: tamaño, año, diseño, " +
        "contraseña, señal, pequeño, mañana, niño, español y un montón de palabras más para llegar al final sin partirse";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-knowledge-{Guid.NewGuid():N}");

    public KnowledgeCaptureTests() => HeadlessApp.EnsureInitialized();

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private static string Env(string name, string fallback = "") =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;

    private static int Bulk => int.TryParse(Env("ENKI_UI_AUDIT_BULK"), out var count) ? count : 0;

    private static void SavePng(string path, int width, int height, Color color)
    {
        using var target = new RenderTargetBitmap(new PixelSize(width, height));
        using (var context = target.CreateDrawingContext())
        {
            context.FillRectangle(new SolidColorBrush(color), new Rect(0, 0, width, height));
            context.FillRectangle(Brushes.White, new Rect(width / 8d, height / 8d, width / 3d, height / 3d));
        }
        target.Save(path, PngBitmapEncoderOptions.Default);
    }

    private static void Seed(SettingsService settings)
    {
        var vault = new VaultService(settings);
        var root = settings.Settings.VaultPath!;
        UiAuditCaptureTests.SeedVault(root);

        var sessions = new SessionService(vault);
        var work = sessions.Create("Trabajo");
        var trip = sessions.Create("Viaje a España con un nombre de sesión bastante largo");
        File.WriteAllText(Path.Combine(work.RootPath, "Objetivos.md"),
            "# Objetivos\n\nVer [[Calendario de entregas]] y [[Plan de diseño]]. #trabajo #año\n");
        File.WriteAllText(Path.Combine(work.RootPath, "Calendario de entregas.md"),
            "# Entregas\n\nDepende de [[Objetivos]]. #trabajo #planificación\n");
        File.WriteAllText(Path.Combine(trip.RootPath, "Equipaje.md"), "# Equipaje\n\n#viaje #mañana\n");
        File.WriteAllText(Path.Combine(root, "Etiquetas largas.md"),
            "# Etiquetas\n\n#una-etiqueta-muy-larga-que-no-cabe-en-su-columna-y-debe-recortarse #año #diseño #niño\n");

        // Archivos: imagen, código, texto, carpetas anidadas y un nombre largo.
        var documents = Path.Combine(root, "Documentos");
        var photos = Path.Combine(documents, "Fotografías");
        var empty = Path.Combine(root, "Carpeta vacía");
        Directory.CreateDirectory(photos);
        Directory.CreateDirectory(empty);
        SavePng(Path.Combine(root, "portada.png"), 640, 420, Color.Parse("#3B6EA5"));
        SavePng(Path.Combine(photos, "playa.png"), 420, 640, Color.Parse("#2E7D5B"));
        File.WriteAllText(Path.Combine(root, "Programa.cs"),
            "using System;\n\nvar año = 2026;\nConsole.WriteLine($\"Año {año}\");\n");
        File.WriteAllText(Path.Combine(documents, "datos.csv"), "nombre;tamaño\nuno;12\ndos;24\n");
        File.WriteAllText(Path.Combine(documents,
            "Informe anual de resultados con un nombre larguísimo que no cabe en la tarjeta 2026.txt"), LongText);
        File.WriteAllBytes(Path.Combine(documents, "copia.zip"), [80, 75, 5, 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        for (var i = 0; i < Bulk; i++)
        {
            File.WriteAllText(Path.Combine(root, $"adjunto {i:000}.txt"), "x");
            File.WriteAllText(Path.Combine(root, $"nota {i:000}.md"), $"# Nota {i}\n\n#etiqueta{i}\n");
        }

        // Habilidades: en la raíz y en carpetas, con descripción corta y larga.
        var skills = new SkillService(vault);
        Directory.CreateDirectory(skills.SkillsDirectory);
        var writing = skills.CreateFolder(skills.SkillsDirectory, "Escritura");
        skills.CreateFolder(skills.SkillsDirectory, "Vacía");
        void Skill(string folder, string file, string name, string description, string tags) =>
            File.WriteAllText(Path.Combine(folder, file),
                $"---\nname: {name}\ndescription: {description}\ntags: [{tags}]\n---\n# {name}\n\n{description}\n\n## Pasos\n\n1. Leer la nota.\n2. Proponer cambios.\n");
        Skill(writing.FullPath, "redactor.md", "Redactor de actas", "Convierte notas sueltas en un acta ordenada.", "escritura, actas");
        Skill(writing.FullPath, "corrector.md", "Corrector de estilo", LongText, "escritura");
        Skill(skills.SkillsDirectory, "resumen.md", "Resumen semanal", "Resume lo hecho durante la semana.", "planificación");
        Skill(skills.SkillsDirectory, "largo.md", "Habilidad con un nombre muy largo que no cabe en la tarjeta de la rejilla", "Corta.", "diseño");

        // Kanban: prioridades, vencidas, para hoy, subtareas, etiquetas y una terminada.
        var kanban = new KanbanService(vault);
        kanban.EnsureSeedBoard();
        var columns = kanban.Boards[0].Columns;
        KanbanCard Card(string title, KanbanPriority priority, int? days, params string[] tags) => new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = title,
            Priority = priority,
            DueDateUtc = days is { } offset ? DateTime.Today.AddDays(offset).AddHours(10).ToUniversalTime() : null,
            Tags = [.. tags],
        };
        var overdue = Card("Enviar el presupuesto", KanbanPriority.High, -3, "trabajo");
        overdue.Description = "Falta la firma del cliente.";
        overdue.Subtasks =
        [
            new KanbanSubtask { Id = "1", Title = "Revisar importes", IsDone = true },
            new KanbanSubtask { Id = "2", Title = "Pedir la firma" },
        ];
        var today = Card("Preparar la reunión de diseño", KanbanPriority.Medium, 0, "diseño", "trabajo");
        today.DurationMinutes = 45;
        var far = Card(LongText, KanbanPriority.Low, 6, "año");
        var plain = Card("Comprar billetes", KanbanPriority.Low, null, "viaje");
        var doing = Card("Escribir la documentación", KanbanPriority.Medium, 1);
        var done = Card("Publicar la versión", KanbanPriority.Medium, -1);
        done.CompletedAtUtc = DateTime.UtcNow.AddDays(-1);
        foreach (var card in new[] { overdue, today, far, plain }) columns[0].Cards.Add(card);
        columns[Math.Min(1, columns.Count - 1)].Cards.Add(doing);
        columns[^1].Cards.Add(done);
        for (var i = 0; i < Bulk; i++) columns[0].Cards.Add(Card($"Tarjeta {i:000}", KanbanPriority.Low, i % 20));
        var trashed = Card("Tarjeta descartada", KanbanPriority.Low, null);
        columns[0].Cards.Add(trashed);
        kanban.Save();
        kanban.TrashCard(trashed.Id);

        var reminders = new ReminderService(vault);
        reminders.Create("Llamar a la gestoría", "Preguntar por la declaración.", DateTime.UtcNow.AddDays(-2), "ic_notifications");
        reminders.Create("Regar las plantas", "", DateTime.Now.Date.AddHours(20).ToUniversalTime(), "ic_notifications");
        reminders.Create(LongText, LongText, DateTime.UtcNow.AddDays(3), "ic_notifications", 30);
        var past = reminders.Create("Pagar el alquiler", "", DateTime.UtcNow.AddDays(-9), "ic_notifications");
        reminders.ToggleCompleted(past.Id);
        for (var i = 0; i < Bulk; i++)
            reminders.Create($"Recordatorio {i:000}", "", DateTime.UtcNow.AddHours(i), "ic_notifications");
        var removed = reminders.Create("Recordatorio borrado", "", DateTime.UtcNow.AddDays(1), "ic_notifications");
        reminders.Delete(removed.Id);

        var habits = new HabitService(vault);
        var read = habits.AddHabit("Leer veinte páginas", HabitFrequency.Daily, []);
        var run = habits.AddHabit("Salir a correr por la mañana", HabitFrequency.SpecificDays,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);
        habits.AddHabit(LongText, HabitFrequency.Daily, []);
        var day = DateOnly.FromDateTime(DateTime.Today);
        foreach (var offset in new[] { 0, 1, 2, 3, 5, 6, 8, 9, 10, 14, 15, 20, 21, 22 })
            habits.ToggleCompletion(read, day.AddDays(-offset));
        foreach (var offset in new[] { 2, 4, 9, 11 }) habits.ToggleCompletion(run, day.AddDays(-offset));

        var notifications = new NotificationService(settings, vault);
        notifications.Push("Copia de seguridad creada", "Se ha guardado en la carpeta de copias.", NotificationSeverity.Success);
        notifications.Push("No se pudo sincronizar", "El servidor no responde. Se volverá a intentar.", NotificationSeverity.Error);
        notifications.Push("Archivo grande", LongText, NotificationSeverity.Warning);
        notifications.Push("Nota importada", "«Equipaje» ya está en el almacén.");
        for (var i = 0; i < Bulk; i++) notifications.Push($"Aviso {i:000}", "Texto de prueba.");

        // Papelera: una nota, un archivo y una carpeta.
        var gone = Path.Combine(root, "Borrador antiguo.md");
        File.WriteAllText(gone, "# Borrador antiguo\n");
        vault.DeleteNote(vault.GetNote(gone)!);
        var oldFile = Path.Combine(root, "factura antigua con un nombre bastante largo para la papelera.txt");
        File.WriteAllText(oldFile, "x");
        vault.DeleteFile(vault.GetFiles(root).First(file => file.FullPath == oldFile));
    }

    [Theory]
    [InlineData("dark", 980, 620)]
    [InlineData("light", 980, 620)]
    [InlineData("dark", 1320, 820)]
    [InlineData("light", 1320, 820)]
    public void CaptureKnowledge(string theme, int width, int height)
    {
        var output = Env("ENKI_UI_AUDIT");
        if (output.Length == 0 || Env("ENKI_GRAPH_PREVIEW").Length == 0) return;
        if (Env("ENKI_UI_AUDIT_ONLY") is { Length: > 0 } only && only != $"{theme}-{width}x{height}") return;
        Directory.CreateDirectory(output);

        using var profile = new IsolatedUserProfile(_directory);
        using var context = new UiAuditCaptureTests.UiContext();
        var variant = Application.Current!.RequestedThemeVariant;
        Application.Current.RequestedThemeVariant = theme == "light" ? ThemeVariant.Light : ThemeVariant.Dark;
        var firstInstance = typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;
        var previousInstance = SingleInstanceGuard.IsFirstInstance;
        var localization = enki.Localization.LocalizationService.Instance;
        var previousCulture = localization.CurrentCulture.Name;
        MainWindow? window = null;
        try
        {
            firstInstance.SetValue(null, true);
            var language = Env("ENKI_UI_AUDIT_LANG", "es-ES");
            localization.SetLanguage(language);
            var settings = new SettingsService(_directory);
            settings.Settings.Language = language;
            settings.Settings.Theme = theme == "light" ? "Light" : "Dark";
            settings.Settings.UseSubtleAnimations = true;
            settings.Settings.InterfaceCornerStyle = Env("ENKI_UI_AUDIT_SHAPE", "Square");
            ShapeService.Apply(ShapeService.Parse(settings.Settings.InterfaceCornerStyle));
            settings.Settings.InterfaceDesign = Env("ENKI_UI_AUDIT_DESIGN", "Default");
            InterfaceDesignService.Apply(InterfaceDesignService.Parse(settings.Settings.InterfaceDesign));
            settings.Settings.ActiveCustomThemeId = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_CUSTOM_THEME");
            settings.Settings.SkillsPanelEnabled = true;
            settings.Settings.VaultPath = Path.Combine(_directory, "vault");
            Directory.CreateDirectory(settings.Settings.VaultPath);
            Seed(settings);
            settings.Save();

            window = new MainWindow(settings) { Width = width, Height = height };
            window.Show();
            var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
            var deadline = DateTime.UtcNow.AddSeconds(8);
            UiAuditCaptureTests.Spin(300);
            while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline)
                UiAuditCaptureTests.Spin(100);
            var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);

            void Capture(string name)
            {
                UiAuditCaptureTests.Spin(350);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(output, $"{theme}-{width}x{height}-{name}.png"), PngBitmapEncoderOptions.Default);
            }

            var areas = Env("ENKI_UI_AUDIT_AREA").Split(',', StringSplitOptions.RemoveEmptyEntries);
            bool Wants(string area) => areas.Length == 0 || areas.Contains(area);
            var root = settings.Settings.VaultPath;

            if (Wants("files"))
            {
                vm.NavigateCommand.Execute(AppPage.Files);
                var files = vm.Files!;
                Capture("files");
                files.SelectFolderCommand.Execute(files.RootFolders.First(f => f.Name == "Carpeta vacía"));
                Capture("files-empty-folder");
                files.SelectFolderCommand.Execute(files.RootFolders.First(f => f.Name == "Documentos"));
                Capture("files-folder");
                files.SelectFolderCommand.Execute(null);
                files.SearchText = "no existe nada así";
                Capture("files-no-results");
                files.SearchText = string.Empty;
                UiAuditCaptureTests.Spin(350);
                var image = files.BrowserItems.OfType<FileCardViewModel>().First(c => c.FileName == "portada.png");
                files.OpenCardCommand.Execute(image);
                Capture("files-preview-image");
                var code = files.BrowserItems.OfType<FileCardViewModel>().First(c => c.FileName == "Programa.cs");
                files.OpenCardCommand.Execute(code);
                Capture("files-preview-code");
                files.ClosePreviewCommand.Execute(null);
                files.ShowTreeViewCommand.Execute(null);
                Capture("files-tree");
                files.ShowBrowserViewCommand.Execute(null);
            }

            if (Wants("skills"))
            {
                vm.NavigateCommand.Execute(AppPage.Skills);
                var skills = vm.Skills!;
                Capture("skills");
                skills.SelectSkillCommand.Execute(skills.Skills.First(s => s.Model.Name == "Resumen semanal"));
                Capture("skills-detail");
                skills.EditSkillCommand.Execute(skills.SelectedSkill);
                Capture("skills-editor");
                skills.CloseEditorCommand.Execute(null);
                skills.SelectSkillCommand.Execute(null);
                skills.SearchText = "no existe nada así";
                Capture("skills-no-results");
                skills.SearchText = string.Empty;
                skills.ShowTreeViewCommand.Execute(null);
                Capture("skills-tree");
                skills.ShowBrowserViewCommand.Execute(null);
            }

            if (Wants("tags"))
            {
                vm.NavigateCommand.Execute(AppPage.TagManager);
                Capture("tags");
                vm.TagManager!.SearchQuery = "no existe nada así";
                Capture("tags-no-results");
                vm.TagManager.SearchQuery = string.Empty;
                vm.TagManager.Items[0].IsSelected = true;
                vm.TagManager.Items[1].IsSelected = true;
                Capture("tags-selected");
                vm.TagManager.RequestRenameCommand.Execute(vm.TagManager.Items[0]);
                Capture("tags-rename");
                vm.TagManager.CancelRenameCommand.Execute(null);
            }

            if (Wants("folders"))
            {
                vm.NavigateCommand.Execute(AppPage.Files);
                vm.Files!.ManageFolderCommand.Execute(vm.Files.RootFolders.First(f => f.Name == "Documentos"));
                Capture("folders-manage");
                vm.Files.FolderManager.CloseCommand.Execute(null);
            }

            if (Wants("sessions"))
            {
                vm.NavigateCommand.Execute(AppPage.Sessions);
                UiAuditCaptureTests.Spin(1200);
                Capture("sessions");
                vm.Sessions!.SelectedSession = vm.Sessions.Sessions.First(s => s.Name == "Trabajo");
                UiAuditCaptureTests.Spin(1200);
                Capture("sessions-selected");
                vm.Sessions.ToggleGraphFilterPopoverCommand.Execute(null);
                Capture("sessions-filter");
                vm.Sessions.CloseGraphFilterCommand.Execute(null);
                vm.Sessions.BeginCreateSessionCommand.Execute(null);
                Capture("sessions-create");
                vm.Sessions.CancelCreateSessionCommand.Execute(null);
            }

            if (Wants("calendar"))
            {
                vm.NavigateCommand.Execute(AppPage.Calendar);
                var calendar = vm.Calendar!;
                calendar.SetViewCommand.Execute(CalendarViewMode.Month);
                Capture("calendar-month");
                calendar.SetViewCommand.Execute(CalendarViewMode.Week);
                Capture("calendar-week");
                calendar.SetViewCommand.Execute(CalendarViewMode.Day);
                Capture("calendar-day");
                calendar.SetViewCommand.Execute(CalendarViewMode.Agenda);
                Capture("calendar-agenda");
                calendar.SetViewCommand.Execute(CalendarViewMode.Month);
                calendar.ToggleSidebarCommand.Execute(null);
                Capture("calendar-month-no-panel");
                calendar.ToggleSidebarCommand.Execute(null);
                calendar.OpenQuickCreateForReferenceDateCommand.Execute(null);
                Capture("calendar-create");
                calendar.CancelQuickCreateCommand.Execute(null);
                calendar.OpenTodayPopoverCommand.Execute(null);
                Capture("calendar-today");
                calendar.CloseTodayPopoverCommand.Execute(null);
            }

            if (Wants("kanban"))
            {
                vm.NavigateCommand.Execute(AppPage.Kanban);
                var kanban = vm.Kanban!;
                Capture("kanban");
                kanban.IsListLayout = true;
                Capture("kanban-list");
                kanban.IsListLayout = false;
                var card = kanban.Columns[0].Cards.First(c => c.Title == "Enviar el presupuesto");
                kanban.OpenCardDetailCommand.Execute(card);
                Capture("kanban-detail");
                kanban.CloseCardDetailCommand.Execute(null);
                kanban.OpenEditCardCommand.Execute(card);
                Capture("kanban-edit");
                kanban.CancelCardEditorCommand.Execute(null);
                kanban.OpenArchiveCommand.Execute(null);
                Capture("kanban-archive");
                kanban.CloseArchiveCommand.Execute(null);
                kanban.SearchText = "no existe nada así";
                Capture("kanban-no-results");
                kanban.SearchText = string.Empty;
            }

            if (Wants("reminders"))
            {
                vm.NavigateCommand.Execute(AppPage.Reminders);
                var reminders = vm.Reminders!;
                Capture("reminders");
                reminders.OpenCreateEditorCommand.Execute(null);
                Capture("reminders-create");
                reminders.CancelEditorCommand.Execute(null);
                reminders.SearchText = "no existe nada así";
                Capture("reminders-no-results");
                reminders.SearchText = string.Empty;
            }

            if (Wants("habits"))
            {
                vm.NavigateCommand.Execute(AppPage.Habits);
                Capture("habits");
            }

            if (Wants("statistics"))
            {
                vm.NavigateCommand.Execute(AppPage.Statistics);
                UiAuditCaptureTests.Spin(800);
                Capture("statistics");
            }

            if (Wants("notifications"))
            {
                vm.NavigateCommand.Execute(AppPage.Notifications);
                Capture("notifications");
                vm.Notifications!.SearchText = "no existe nada así";
                Capture("notifications-no-results");
                vm.Notifications.SearchText = string.Empty;
            }

            if (Wants("trash"))
            {
                vm.NavigateCommand.Execute(AppPage.Trash);
                Capture("trash");
                vm.Trash!.RequestEmptyTrashCommand.Execute(null);
                Capture("trash-confirm");
                vm.Trash.CancelEmptyCommand.Execute(null);
            }
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            ShapeService.Apply(CornerStyle.Square);
            InterfaceDesignService.Apply(InterfaceDesign.Default);
            Application.Current!.RequestedThemeVariant = variant;
            firstInstance.SetValue(null, previousInstance);
            localization.SetLanguage(previousCulture);
        }
    }
}
