using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using AvaloniaEdit;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Cambiar de diseño reconstruye la shell de la ventana real: nada de lo que el usuario tiene abierto se
/// pierde, las vistas retiradas sueltan sus suscripciones y la interfaz predeterminada vuelve a ser la misma.
/// Usa un almacén y un perfil desechables.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class InterfaceDesignSwitchUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-design-switch-{Guid.NewGuid():N}");
    private readonly IsolatedUserProfile _profile;
    private readonly UiContext _context;
    private readonly bool _wasFirstInstance = SingleInstanceGuard.IsFirstInstance;
    private readonly string _previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
    private readonly MainWindow _window;
    private readonly MainWindowViewModel _vm;
    private readonly HashSet<Delegate> _leftovers;

    private static readonly PropertyInfo FirstInstance =
        typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;

    public InterfaceDesignSwitchUiTests()
    {
        HeadlessApp.EnsureInitialized();
        InterfaceDesignService.Apply(InterfaceDesign.Default);
        _profile = new IsolatedUserProfile(_directory);
        _context = new UiContext();
        FirstInstance.SetValue(null, true);
        enki.Localization.LocalizationService.Instance.SetLanguage("es-ES");

        var settings = new SettingsService(_directory);
        settings.Settings.Language = "es-ES";
        settings.Settings.Theme = "Dark";
        settings.Settings.UseSubtleAnimations = true;
        settings.Settings.VaultPath = Path.Combine(_directory, "vault");
        // Con el asistente y las habilidades a la vista, sus vistas también entran en la reconstrucción.
        settings.Settings.Ai.Enabled = true;
        settings.Settings.SkillsPanelEnabled = true;
        SeedVault(settings.Settings.VaultPath);
        File.WriteAllText(Path.Combine(settings.Settings.VaultPath, "Segunda nota.md"), "# Segunda nota\n");
        // Con fechas recientes las tarjetas dicen «ahora mismo» y el texto cambia solo si la prueba tarda. Se envejecen
        // todas por igual, sin alterar su orden.
        foreach (var file in Directory.EnumerateFiles(settings.Settings.VaultPath, "*", SearchOption.AllDirectories))
            File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddDays(-30));
        settings.Save();

        // Lo que otras pruebas hayan dejado suscrito a eventos globales no cuenta como de esta ventana.
        _leftovers = RetiredSubscribers().Select(item => item.Handler).ToHashSet();

        _window = new MainWindow(settings) { Width = 1320, Height = 820 };
        _window.Show();
        Spin(300);
        var overlay = _window.FindControl<StartupScreen>("StartupOverlay")!;
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while ((overlay.IsVisible || _window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
        _vm = Assert.IsType<MainWindowViewModel>(_window.DataContext);
        Spin(300);
    }

    public void Dispose()
    {
        _window.Close();
        Spin(100);
        InterfaceDesignService.Apply(InterfaceDesign.Default);
        DesignViews.Enhanced.Clear();
        FirstInstance.SetValue(null, _wasFirstInstance);
        enki.Localization.LocalizationService.Instance.SetLanguage(_previousCulture);
        _context.Dispose();
        _profile.Dispose();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    [Fact]
    public void Switching_KeepsSectionTabsUnsavedTextCaretAndUndo()
    {
        _vm.NavigateCommand.Execute(AppPage.Notes);
        OpenNote("Segunda nota");
        OpenNote("Bienvenida");
        var note = _vm.Notes!.ActiveEditor!;
        var text = EditorText();
        var original = text.Document.Text;
        text.Document.Insert(text.Document.TextLength, "Borrador sin guardar");
        text.CaretOffset = 5;

        foreach (var enhanced in new[] { true, false, true, false })
        {
            var shell = Shell();
            Switch(enhanced);

            Assert.NotSame(shell, Shell());
            Assert.Same(_vm.Notes, _vm.CurrentPage);
            Assert.Equal(2, _vm.Notes.OpenEditors.Count);
            Assert.Same(note, _vm.Notes.ActiveEditor);
            text = EditorText();
            Assert.Same(note.Document, text.Document);
            Assert.Equal(5, text.CaretOffset);
            Assert.EndsWith("Borrador sin guardar", text.Document.Text);
        }

        Assert.True(text.Undo());
        Assert.Equal(original, text.Document.Text);
    }

    /// <summary>Las secciones se precargan ocultas al arrancar. El editor de Notas, sin haberse visto, ya está
    /// suscrito y enlazado: si no lo soltara su shell, aplicaría por segunda vez las órdenes de la nota que se
    /// abra después.</summary>
    [Fact]
    public void Switching_BeforeOpeningNotes_LeavesNoHiddenEditorBehind()
    {
        // La precarga llega cuando la aplicación queda en reposo.
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (HiddenEditors().Count == 0 && DateTime.UtcNow < deadline) Spin(100);
        // Se retienen para que el recolector de basura no oculte lo que harían mientras tanto.
        var retired = HiddenEditors();
        Assert.NotEmpty(retired);

        Switch(true);
        OpenNote("Bienvenida");

        Assert.Empty(RetiredByThisWindow());
        GC.KeepAlive(retired);
    }

    [Fact]
    public void Switching_LeavesNoRetiredViewSubscribed()
    {
        _vm.ToggleAssistantPanelCommand.Execute(null);
        VisitEverySection();
        _vm.Files!.ShowTreeViewCommand.Execute(null);
        _vm.Skills!.ShowTreeViewCommand.Execute(null);
        VisitEverySection();
        OpenNote("Bienvenida");
        Assert.Single(Attached<AssistantPanelView>());
        Assert.NotEmpty(Attached<SkillsView>());

        for (var i = 0; i < 3; i++)
        {
            Switch(true);
            VisitEverySection();
            Switch(false);
            VisitEverySection();
        }

        Assert.Single(Attached<AssistantPanelView>());
        Assert.Empty(RetiredByThisWindow());
    }

    /// <summary>Una vista retirada sigue en memoria un tiempo. Si siguiera enlazada, sus opciones reescribirían
    /// el ajuste al verlo cambiar y el diseño rebotaría entre uno y otro.</summary>
    [Fact]
    public void Switching_ChangesTheDesignOncePerChoice()
    {
        _vm.OpenSettingsCommand.Execute(null);
        _vm.Settings!.SelectSectionCommand.Execute(SettingsSection.Appearance);
        Spin(300);
        var changes = 0;
        void Count() => changes++;
        InterfaceDesignService.Changed += Count;
        var retired = new List<object>();
        try
        {
            foreach (var enhanced in new[] { true, false, true, false })
            {
                retired.Add(Shell());
                Switch(enhanced);
                Assert.Equal(enhanced, _vm.Settings.UseEnhancedInterface);
            }
        }
        finally
        {
            InterfaceDesignService.Changed -= Count;
        }

        Assert.Equal(4, changes);
        GC.KeepAlive(retired);
    }

    [Fact]
    public void Switching_KeepsScrollPositions()
    {
        // En la ventana mínima hay contenido que no cabe en casi todas las secciones.
        _window.Width = 980;
        _window.Height = 620;

        _vm.NavigateCommand.Execute(AppPage.Dashboard);
        Spin(300);
        var dashboard = ScrollAll();
        _vm.OpenSettingsCommand.Execute(null);
        _vm.Settings!.SelectSectionCommand.Execute(SettingsSection.Appearance);
        Spin(300);
        var settings = ScrollAll();
        // El marco (la barra lateral) y el contenido: sin varias posiciones la prueba no dice nada.
        Assert.True(settings.Count >= 2, $"Solo hay {settings.Count} zonas con desplazamiento.");
        Assert.NotEmpty(dashboard);

        // Inicio no se abre entre los dos cambios: su posición tiene que aguantar en espera.
        Switch(true);
        Assert.Equal(settings, Offsets());
        Switch(false);
        Assert.Equal(settings, Offsets());

        _vm.NavigateCommand.Execute(AppPage.Dashboard);
        Spin(300);
        // Solo el contenido: al elegir una sección, la barra lateral se mueve para enseñarla.
        Assert.Equal(Content(dashboard), Content(Offsets()));

        static IEnumerable<string> Content(List<string> offsets) => offsets.Where(o => !o.StartsWith("NavScroll", StringComparison.Ordinal));
    }

    private IEnumerable<ScrollViewer> Scrollables() => Attached<ScrollViewer>().Where(viewer =>
        viewer.IsEffectivelyVisible && viewer.Extent.Height - viewer.Viewport.Height > 30);

    private List<string> ScrollAll()
    {
        foreach (var viewer in Scrollables().ToList()) viewer.Offset = new Vector(0, 25);
        Spin(100);
        return Offsets();
    }

    private List<string> Offsets() => Scrollables().Select(viewer => $"{viewer.Name}/{Owner(viewer)}: {viewer.Offset.Y}").ToList();

    // La barra lateral y Ajustes de la mejorada son controles propios: son las mismas listas, así que se nombran igual.
    private static string Owner(ScrollViewer viewer)
    {
        var owner = viewer.GetVisualAncestors().OfType<UserControl>().First().GetType().Name;
        if (owner == nameof(enki.Views.EnhancedSettingsView)) return nameof(enki.Views.SettingsView);
        return viewer.Name == "NavScroll" && owner == nameof(enki.Views.EnhancedSidebar) ? nameof(enki.Views.ShellView) : owner;
    }

    /// <summary>La mejorada escribe en frase: ni los recursos, ni lo que componen los ViewModels, ni lo que
    /// quedó calculado antes del cambio pueden seguir en mayúsculas.</summary>
    [Fact]
    public void Enhanced_ShowsNoTextInCapitals()
    {
        // Primero en la predeterminada, para que los ViewModels ya tengan sus textos calculados.
        VisitEverySection();
        _vm.NavigateCommand.Execute(AppPage.Calendar);
        Spin(200);
        Assert.NotEmpty(Capitals());

        Switch(true);

        var found = new SortedSet<string>(StringComparer.Ordinal);
        void Look(string where)
        {
            Spin(250);
            foreach (var text in Capitals()) found.Add($"{where}: {text}");
        }

        foreach (var page in Enum.GetValues<AppPage>())
        {
            _vm.NavigateCommand.Execute(page);
            Look(page.ToString());
        }
        _vm.NavigateCommand.Execute(AppPage.Calendar);
        foreach (var view in Enum.GetValues<CalendarViewMode>())
        {
            _vm.Calendar!.SetViewCommand.Execute(view);
            Look($"Calendar {view}");
        }
        _vm.Calendar!.OpenQuickCreateForReferenceDateCommand.Execute(null);
        Look("Calendar create");
        _vm.Calendar.CancelQuickCreateCommand.Execute(null);

        _vm.NavigateCommand.Execute(AppPage.Kanban);
        var card = _vm.Kanban!.Columns[0].Cards[0];
        _vm.Kanban.OpenCardDetailCommand.Execute(card);
        Look("Kanban detail");
        _vm.Kanban.CloseCardDetailCommand.Execute(null);
        _vm.Kanban.OpenEditCardCommand.Execute(card);
        Look("Kanban edit");
        _vm.Kanban.CancelCardEditorCommand.Execute(null);
        _vm.Kanban.IsListLayout = true;
        Look("Kanban list");
        _vm.Kanban.IsListLayout = false;

        _vm.NavigateCommand.Execute(AppPage.Reminders);
        _vm.Reminders!.OpenCreateEditorCommand.Execute(null);
        Look("Reminder editor");
        _vm.Reminders.Editor!.Title = "Enviar el informe";
        _vm.Reminders.SaveEditorCommand.Execute(null);
        Look("Reminders");
        _vm.ReminderInbox.IsOpen = true;
        Look("Reminder inbox");
        _vm.ReminderInbox.IsOpen = false;

        _vm.NavigateCommand.Execute(AppPage.Habits);
        _vm.Habits!.NewHabitCommand.Execute(null);
        Look("Habit editor");
        _vm.Habits.Editor!.Name = "Leer";
        _vm.Habits.SaveEditorCommand.Execute(null);
        Look("Habits");

        OpenNote("Bienvenida");
        Look("Editor");

        _vm.OpenSettingsCommand.Execute(null);
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            _vm.Settings!.SelectSectionCommand.Execute(section);
            Look($"Settings {section}");
        }

        Assert.True(found.Count == 0, "Textos en mayúsculas:\n" + string.Join('\n', found));
    }

    // Siglas, marcas y extensiones que se escriben así en cualquier diseño.
    private static readonly HashSet<string> Acronyms = new(StringComparer.Ordinal)
    {
        "ENKI", "OK", "PDF", "MD", "AI", "IA", "URL", "PIN"
    };

    private IEnumerable<string> Capitals() => _window.GetVisualDescendants().OfType<TextBlock>()
        .Where(block => block.IsEffectivelyVisible && block.Text is not null)
        .Select(block => block.Text!.Trim())
        .Where(text => text.Count(char.IsLetter) >= 2 && !text.Any(char.IsLower))
        .Where(text => !Acronyms.Contains(text) && !FileSize.IsMatch(text));

    private static readonly Regex FileSize = new(@"^[\d.,]+\s?[KMGT]?B$", RegexOptions.CultureInvariant);

    [Fact]
    public void Switching_FromTheKeyboard_KeepsTheFocusOnTheSameOption()
    {
        _vm.OpenSettingsCommand.Execute(null);
        _vm.Settings!.SelectSectionCommand.Execute(SettingsSection.Appearance);
        Spin(300);

        foreach (var (name, expected) in new[]
        {
            ("EnhancedDesignOption", InterfaceDesign.Enhanced), ("DefaultDesignOption", InterfaceDesign.Default)
        })
        {
            var option = Named<RadioButton>(name);
            Assert.True(option.Focus(NavigationMethod.Tab));
            _window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
            _window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
            Spin(400);

            Assert.Equal(expected, InterfaceDesignService.Current);
            var rebuilt = Named<RadioButton>(name);
            Assert.NotSame(option, rebuilt);
            Assert.True(rebuilt.IsChecked);
            Assert.Same(rebuilt, _window.FocusManager!.GetFocusedElement());
            Assert.Contains(":focus-visible", rebuilt.Classes);
            // Y a la vista: el foco no puede quedar en un control que la sección nueva tenga fuera de pantalla.
            Assert.InRange(rebuilt.TranslatePoint(default, _window)!.Value.Y, 0, _window.Height - rebuilt.Bounds.Height);
            Assert.Equal(SettingsSection.Appearance, _vm.Settings.SelectedSection);
            Assert.Same(_vm.Settings, _vm.CurrentPage);
        }
    }

    [Fact]
    public void EnhancedVariant_ReplacesTheViewOnlyWhileTheEnhancedDesignIsActive()
    {
        DesignViews.Enhanced[typeof(HabitsViewModel)] = () => new Border { Name = "EnhancedHabits" };
        _vm.NavigateCommand.Execute(AppPage.Habits);
        Spin(300);
        Assert.Single(Attached<HabitsView>());

        Switch(true);
        // La franja también se reconstruye: los tamaños se leen al crear cada vista.
        var bar = Assert.Single(_window.GetLogicalDescendants().OfType<TitleBarView>());
        Assert.IsType<EnhancedTitleBarView>(bar);
        Assert.Empty(Attached<HabitsView>());
        Assert.Same(_vm.Habits, Named<Border>("EnhancedHabits").DataContext);

        Switch(false);
        Assert.IsType<TitleBarView>(Assert.Single(_window.GetLogicalDescendants().OfType<TitleBarView>()));
        Assert.Single(Attached<HabitsView>());
        Assert.DoesNotContain(Attached<Border>(), border => border.Name == "EnhancedHabits");
    }

    [Fact]
    public void RetiredShell_BuildsNothingWhenTheSectionChangesLater()
    {
        var built = 0;
        DesignViews.Enhanced[typeof(HabitsViewModel)] = () => { built++; return new Border(); };
        _vm.NavigateCommand.Execute(AppPage.Dashboard);
        Spin(200);

        // Las shells retiradas siguen enlazadas al mismo ViewModel hasta que se recogen. Se retienen aquí para
        // que el recolector de basura no oculte lo que harían mientras tanto.
        var retired = new List<object>();
        foreach (var enhanced in new[] { true, false, true })
        {
            retired.Add(Shell());
            Switch(enhanced);
        }
        _vm.NavigateCommand.Execute(AppPage.Habits);
        Spin(300);

        Assert.Equal(1, built);
        GC.KeepAlive(retired);
    }

    /// <summary>Un desplegable de una vista retirada que viera cambiar su lista podría escribir un vacío en el
    /// ViewModel. El cambio de idioma renueva las listas de Ajustes, Calendario o Kanban.</summary>
    [Fact]
    public void RetiredViews_DoNotWriteBackWhenTheListsChange()
    {
        VisitEverySection();
        _vm.OpenSettingsCommand.Execute(null);
        Spin(300);
        var settings = ReadSettings();

        var retired = new List<object>();
        foreach (var enhanced in new[] { true, false, true, false })
        {
            retired.Add(Shell());
            Switch(enhanced);
            VisitEverySection();
            _vm.OpenSettingsCommand.Execute(null);
            Spin(200);
        }

        foreach (var language in new[] { "de-DE", "es-ES" })
        {
            enki.Localization.LocalizationService.Instance.SetLanguage(language);
            Spin(300);
        }

        Assert.Equal(settings, ReadSettings());
        GC.KeepAlive(retired);
    }

    private string ReadSettings()
    {
        var values = typeof(SettingsViewModel).GetProperties()
            .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead && p.Name.StartsWith("Selected", StringComparison.Ordinal))
            .OrderBy(p => p.Name)
            .Select(p => $"{p.Name}={Label(p.GetValue(_vm.Settings))}");
        return string.Join('\n', values) + $"\ncalendar={_vm.Calendar!.ActiveView}\nboard={_vm.Kanban!.Columns.Count}";

        // Las opciones se vuelven a crear al cambiar de idioma: se compara su valor, no la instancia.
        static string Label(object? value) => value switch
        {
            null => "null",
            string or ValueType => value.ToString()!,
            _ => value.GetType().GetProperty("Value")?.GetValue(value)?.ToString()
                 ?? value.GetType().GetProperty("Code")?.GetValue(value)?.ToString() ?? value.GetType().Name
        };
    }

    /// <summary>El dibujo se compara píxel a píxel solo con Skia real (<c>ENKI_GRAPH_PREVIEW</c>); el árbol
    /// visual —tipos, posiciones, textos y colores—, siempre.</summary>
    [Fact]
    public void GoingBackAndForth_LeavesTheDefaultInterfaceAsItWas()
    {
        var before = Snapshots();

        for (var i = 0; i < 3; i++)
        {
            Switch(true);
            Switch(false);
        }

        var after = Snapshots();
        // Con Skia real las capturas no pueden salir vacías ni iguales entre páginas distintas.
        if (before[AppPage.Settings].Pixels.Length > 0)
            Assert.False(before[AppPage.Settings].Pixels.SequenceEqual(before[AppPage.Kanban].Pixels));
        foreach (var (page, snapshot) in before)
        {
            Assert.Equal(snapshot.Tree, after[page].Tree);
            Assert.True(snapshot.Pixels.SequenceEqual(after[page].Pixels), $"Cambian los píxeles de {page}.");
        }
    }

    private Dictionary<AppPage, (string Tree, byte[] Pixels)> Snapshots()
    {
        var result = new Dictionary<AppPage, (string, byte[])>();
        foreach (var page in new[] { AppPage.Dashboard, AppPage.Notes, AppPage.Kanban, AppPage.Settings })
        {
            _vm.NavigateCommand.Execute(page);
            // La entrada de una sección es un fundido: se espera a que termine.
            Spin(800);
            _window.UpdateLayout();
            result[page] = (Describe(_window), Pixels());
        }
        return result;
    }

    // Se dibuja la ventana entera de nuevo: el fotograma del compositor repinta por zonas y el suavizado de un
    // borde puede variar en un píxel entre dos visitas sin que haya cambiado nada.
    private byte[] Pixels()
    {
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return [];
        using var frame = new RenderTargetBitmap(new PixelSize((int)_window.Width, (int)_window.Height));
        frame.Render(_window);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }

    private static string Describe(Visual root)
    {
        var builder = new StringBuilder();
        foreach (var control in root.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible))
        {
            builder.Append(control.GetType().Name).Append(' ').Append(control.Bounds);
            if (control is TextBlock text) builder.Append(' ').Append(text.Text).Append(' ').Append(text.FontSize).Append(' ').Append(Describe(text.Foreground));
            if (control is Border border) builder.Append(' ').Append(Describe(border.Background)).Append(' ').Append(Describe(border.BorderBrush));
            builder.AppendLine();
        }
        return builder.ToString();
    }

    private static string Describe(IBrush? brush) =>
        brush is ISolidColorBrush solid ? $"{solid.Color}/{solid.Opacity}" : brush?.GetType().Name ?? "-";

    private void Switch(bool enhanced)
    {
        _vm.Settings!.UseEnhancedInterface = enhanced;
        Spin(400);
    }

    private void VisitEverySection()
    {
        foreach (var page in Enum.GetValues<AppPage>())
        {
            _vm.NavigateCommand.Execute(page);
            Spin(60);
        }
        _vm.NavigateCommand.Execute(AppPage.Notes);
        Spin(120);
    }

    private void OpenNote(string title)
    {
        _vm.Notes!.OpenNote(_vm.Notes.Notes.First(card => card.Note.Title == title).Note);
        Spin(300);
    }

    private List<EditorView> HiddenEditors() => ((ShellView)Shell()).FindControl<SectionHost>("PageHost")!.Children
        .SelectMany(view => view.GetLogicalDescendants()).OfType<EditorView>().ToList();

    private object Shell() => _window.FindControl<ContentControl>("ShellHost")!.Content!;

    private IEnumerable<T> Attached<T>() where T : Control => _window.GetVisualDescendants().OfType<T>();

    private T Named<T>(string name) where T : Control =>
        Attached<T>().Single(control => control.Name == name && control.IsEffectivelyVisible);

    private TextEditor EditorText() => Assert.Single(Attached<EditorView>()).FindControl<TextEditor>("Editor")!;

    /// <summary>Vistas fuera de la ventana que siguen suscritas a un ViewModel o a un evento global: cada una
    /// repetiría lo que hace la vista que la sustituyó.</summary>
    private List<(Delegate Handler, string Description)> RetiredSubscribers()
    {
        var sources = new List<object>();
        // En el constructor todavía no hay ventana: solo se miran los eventos globales.
        var pending = new Queue<object>(_vm is null ? [] : [_vm]);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        while (pending.TryDequeue(out var source))
        {
            if (!seen.Add(source)) continue;
            sources.Add(source);
            foreach (var property in source.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0))
            {
                if (property.PropertyType.Name.EndsWith("ViewModel", StringComparison.Ordinal) && property.GetValue(source) is { } child)
                    pending.Enqueue(child);
                else if (property.Name == "OpenEditors" && property.GetValue(source) is IEnumerable<EditorViewModel> editors)
                    foreach (var editor in editors) pending.Enqueue(editor);
            }
        }
        sources.Add(enki.Localization.LocalizationService.Instance);
        var staticSources = new[]
        {
            typeof(ShortcutRegistry), typeof(EditorPreferences), typeof(ShapeService), typeof(InterfaceDesignService)
        };

        var retired = new List<(Delegate, string)>();
        foreach (var source in sources)
            for (var type = source.GetType(); type is not null; type = type.BaseType)
                Collect(type, source, BindingFlags.Instance);
        foreach (var type in staticSources) Collect(type, null, BindingFlags.Static);
        return retired;

        void Collect(Type type, object? source, BindingFlags scope)
        {
            foreach (var declared in type.GetEvents(scope | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var field = type.GetField(declared.Name, scope | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field?.GetValue(source) is not Delegate handlers) continue;
                foreach (var handler in handlers.GetInvocationList())
                    if (OwningVisual(handler.Target) is { } visual && TopLevel.GetTopLevel(visual) is null)
                        retired.Add((handler, $"{type.Name}.{declared.Name} → {visual.GetType().Name}.{handler.Method.Name}"));
            }
        }
    }

    private IEnumerable<string> RetiredByThisWindow() =>
        RetiredSubscribers().Where(item => !_leftovers.Contains(item.Handler)).Select(item => item.Description);

    // Un manejador puede ser un método de la vista, de un ayudante suyo o una lambda que la captura.
    private static Visual? OwningVisual(object? target)
    {
        if (target is Visual visual) return visual;
        return target?.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(field => field.GetValue(target)).OfType<Visual>().FirstOrDefault();
    }
}
