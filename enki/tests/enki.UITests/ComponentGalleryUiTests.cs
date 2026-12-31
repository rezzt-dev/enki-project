using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Controls;
using enki.Localization;
using enki.Services;
using Material.Icons;
using Material.Icons.Avalonia;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>La galería de componentes de la interfaz mejorada, todos juntos en los cuatro temas base (oscuro,
/// claro y los dos de alto contraste): contraste de textos, bordes y foco leído de lo que se pinta, estados
/// distinguibles, medidas, teclado y textos largos. Con <c>ENKI_UI_AUDIT=&lt;carpeta&gt;</c> y Skia real guarda
/// además las capturas.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class ComponentGalleryUiTests : IDisposable
{
    private readonly ThemeVariant? _previousVariant;
    private readonly string _previousCulture = LocalizationService.Instance.CurrentCulture.Name;
    private readonly UiContext _context;
    private Window? _window;

    public ComponentGalleryUiTests()
    {
        HeadlessApp.EnsureInitialized();
        _previousVariant = Application.Current!.RequestedThemeVariant;
        _context = new UiContext();
    }

    public void Dispose()
    {
        _window?.Close();
        Spin(50);
        ThemeRegistry.Clear();
        ShapeService.Apply(CornerStyle.Square);
        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Application.Current!.RequestedThemeVariant = _previousVariant;
        LocalizationService.Instance.SetLanguage(_previousCulture);
        _context.Dispose();
    }

    private static string Text(string key) => LocalizationService.Instance[key];

    private void Apply(string theme, string language = "es-ES", string corners = "Square")
    {
        LocalizationService.Instance.SetLanguage(language);
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        ShapeService.Apply(ShapeService.Parse(corners));
        ThemeRegistry.Clear();
        var light = theme is "light" or BuiltInThemeCatalog.HighContrastLightId;
        Application.Current!.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        if (BuiltInThemeCatalog.All.FirstOrDefault(definition => definition.Id == theme) is { } custom)
            ThemeRegistry.Apply(custom.Colors.ToDictionary(pair => pair.Key, pair => Color.Parse(pair.Value)));
    }

    // ===================================================================
    // Galería
    // ===================================================================

    private sealed record Sample(Control Control, string Name);

    private readonly List<Sample> _pressables = [];
    private readonly List<Control> _fields = [];
    private readonly List<Control> _pressed = [];

    private Window Show(int width = 1320, int height = 2400)
    {
        _window?.Close();
        _pressables.Clear();
        _fields.Clear();
        _pressed.Clear();

        var left = new StackPanel { Spacing = 24 };
        var right = new StackPanel { Spacing = 24 };
        left.Children.Add(Buttons());
        left.Children.Add(Choices());
        left.Children.Add(Fields());
        left.Children.Add(Toggles());
        right.Children.Add(Marks());
        right.Children.Add(Popups());
        right.Children.Add(Containers());
        right.Children.Add(Messages());
        right.Children.Add(Dialog());

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,32,*"), Margin = new Thickness(24) };
        Grid.SetColumn(right, 2);
        columns.Children.Add(left);
        columns.Children.Add(right);

        _window = new Window { Width = width, Height = height, Content = new ScrollViewer { Content = columns } };
        _window[!Window.BackgroundProperty] = Application.Current!.GetResourceObservable("AppBackgroundBrush").ToBinding();
        _window.Show();
        // Se fuerza ya a la vista: el botón recalcula «:pressed» al mostrarse.
        foreach (var control in _pressed) Force(control, ":pressed");
        Spin(450);
        _window.UpdateLayout();
        return _window;
    }

    private static Control Titled(string title, params Control[] children)
    {
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold });
        panel.Children.AddRange(children);
        return panel;
    }

    private static WrapPanel Row(params Control[] children)
    {
        var row = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        row.Children.AddRange(children);
        return row;
    }

    private static void Force(Control control, string pseudoClass) => ((IPseudoClasses)control.Classes).Set(pseudoClass, true);

    private static Button Button(string classes, object content)
    {
        var button = new Button { Content = content };
        button.Classes.AddRange(classes.Split(' '));
        return button;
    }

    private static MaterialIcon Icon(MaterialIconKind kind, double size = 16) => new() { Kind = kind, Width = size, Height = size };

    private Control Buttons()
    {
        var rows = new List<Control> { new TextBlock { Text = "reposo · puntero · pulsado · desactivado", Classes = { "faint" } } };
        foreach (var (classes, key) in new[]
                 {
                     ("pill-primary", "Common_Create"), ("pill-primary header-action", "Common_Create"),
                     ("pill", "Common_Save"), ("pill pill-compact", "Common_Edit"), ("ghost", "Common_Back"),
                     ("pill-primary-danger", "Common_Delete"),
                 })
        {
            var rest = Button(classes, Text(key));
            var hover = Button(classes, Text(key));
            var pressed = Button(classes, Text(key));
            var disabled = Button(classes, Text(key));
            Force(hover, ":pointerover");
            _pressed.Add(pressed);
            disabled.IsEnabled = false;
            ToolTip.SetTip(disabled, "Sin cambios que guardar");
            _pressables.Add(new Sample(rest, classes));
            rows.Add(Row(rest, hover, pressed, disabled));
        }

        var icon = Button("icon-btn", Icon(MaterialIconKind.PencilOutline));
        var iconHover = Button("icon-btn", Icon(MaterialIconKind.PencilOutline));
        var iconActive = Button("icon-btn active", Icon(MaterialIconKind.PencilOutline));
        var iconDisabled = Button("icon-btn", Icon(MaterialIconKind.PencilOutline));
        Force(iconHover, ":pointerover");
        iconDisabled.IsEnabled = false;
        _pressables.Add(new Sample(icon, "icon-btn"));

        var busy = Button("pill busy", new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Children = { new LoadingSpinner(), new TextBlock { Text = Text("Common_Loading") } },
        });
        busy.IsEnabled = false;
        rows.Add(Row(icon, iconHover, iconActive, iconDisabled, busy));
        rows.Add(new TextBlock { Text = "Sin cambios que guardar", Classes = { "reason" } });
        return Titled("Botones", [.. rows]);
    }

    private RadioButton Segment(string key, string group, bool chosen = false) =>
        new() { Classes = { "segment" }, Content = Text(key), GroupName = group, IsChecked = chosen };

    private Control Choices()
    {
        var month = Segment("Common_Create", "vista", true);
        var week = Segment("Common_Save", "vista");
        var day = Segment("Common_Edit", "vista");
        _pressables.Add(new Sample(week, "segment"));
        var segments = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { month, week, day },
        };

        var chip = new ToggleButton { Classes = { "tag-chip" }, Content = Text("Common_Search") };
        var chosen = new ToggleButton { Classes = { "tag-chip" }, Content = Text("Common_Search"), IsChecked = true };
        _pressables.Add(new Sample(chip, "tag-chip"));
        var tag = new Border { Classes = { "tag" }, Child = new TextBlock { Text = "diseño" } };
        var longTag = new Border
        {
            Classes = { "tag" }, MaxWidth = 180,
            Child = new TextBlock { Text = "una-etiqueta-especialmente-larga-que-no-cabe" },
        };
        return Titled("Selector, etiquetas", segments, Row(chip, chosen, tag, longTag));
    }

    private Control Fields()
    {
        TextBox Box(string? text = null) => new() { Text = text, PlaceholderText = "Nombre de la nota", Width = 260 };
        var rest = Box();
        var filled = Box("Informe trimestral");
        var hover = Box("Puntero");
        var focus = Box("Foco");
        var disabled = Box("Desactivado");
        Force(hover, ":pointerover");
        Force(focus, ":focus");
        disabled.IsEnabled = false;
        var named = new Field { Header = Text("Common_Edit"), Content = filled, Description = "Se usa como nombre del archivo." };
        var invalid = new Field { Header = Text("Common_Edit"), Content = Box("a/b"), Error = "El nombre no puede llevar barras." };

        var emptySearch = new SearchBox { PlaceholderText = Text("Common_Search"), Width = 260 };
        var search = new SearchBox { Text = "diseño", Width = 260 };
        var combo = new ComboBox { ItemsSource = new[] { "Sin prioridad", "Alta" }, SelectedIndex = 0, Width = 200 };
        var numeric = new NumericUpDown { Value = 3, Width = 120, FormatString = "0" };
        var date = Button("date-picker-trigger", "31-12-2026");
        date.Width = 200;
        var area = new TextBox
        {
            Text = "Una descripción de varias líneas que crece con lo que se escribe y se ajusta al ancho.",
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Width = 260, MinHeight = 72,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
        };
        _fields.AddRange([rest, filled, emptySearch, search, combo, numeric, date, area]);
        return Titled("Campos", Row(rest, hover, focus, disabled), Row(named, invalid),
            Row(emptySearch, search), Row(combo, numeric, date), area);
    }

    private Control Toggles()
    {
        ToggleSwitch Switch(bool on, bool enabled = true) =>
            new() { IsChecked = on, IsEnabled = enabled, OnContent = "Activado", OffContent = "Desactivado" };
        CheckBox Check(bool on, bool enabled = true) =>
            new() { IsChecked = on, IsEnabled = enabled, Content = "Mostrar", Theme = RectangularCheckBox() };
        var off = Switch(false);
        var box = Check(false);
        _pressables.Add(new Sample(off, "switch"));
        _pressables.Add(new Sample(box, "checkbox"));
        var row = new ToggleSwitch { Classes = { "row" }, Content = "Toda la fila se puede pulsar", IsChecked = true, Width = 420 };
        row.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        var checkRow = new CheckBox { Classes = { "row" }, Content = "Toda la fila se puede pulsar", Width = 420, Theme = RectangularCheckBox() };
        checkRow.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        _fields.AddRange([off, box]);
        return Titled("Interruptor y casilla", Row(off, Switch(true), Switch(false, false), Switch(true, false)),
            Row(box, Check(true), Check(false, false), Check(true, false)), row, checkRow);
    }

    private static ControlTheme RectangularCheckBox()
    {
        Assert.True(Application.Current!.TryFindResource("RectangularCheckBox", out var theme));
        return (ControlTheme)theme!;
    }

    private Control Marks()
    {
        var marks = Row(
            new StatusMark { Kind = StatusKind.Neutral, Text = "Sin empezar" },
            new StatusMark { Kind = StatusKind.Active, Text = "En curso" },
            new StatusMark { Kind = StatusKind.Done, Text = "Hecha" },
            new StatusMark { Kind = StatusKind.Warning, Text = "Vence hoy" },
            new StatusMark { Kind = StatusKind.Error, Text = "Vencida" });

        var bars = new StackPanel { Spacing = 8, Width = 320, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        foreach (var value in new[] { 0, 40, 100 })
            bars.Children.Add(new ProgressBar { Classes = { "labeled" }, Value = value, Maximum = 100 });
        bars.Children.Add(new ProgressBar { Value = 62, Maximum = 100 });

        GridSplitter Splitter(bool over)
        {
            var splitter = new GridSplitter { Classes = { "folder-panel-splitter" }, Width = 7, Height = 40 };
            if (over) Force(splitter, ":pointerover");
            return splitter;
        }

        return Titled("Estado, progreso y tirador", marks, bars, Row(Splitter(false), Splitter(true)));
    }

    private Control Popups()
    {
        Button Item(string text, string? extra = null)
        {
            var item = Button("dropdown-item", new TextBlock { Text = text });
            if (extra is not null) item.Classes.Add(extra);
            item.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            return item;
        }

        var menu = new Border
        {
            Classes = { "dropdown-popover" }, Width = 260,
            Child = new StackPanel { Children = { Item("Abrir en pestaña nueva", "active"), Item("Renombrar"), Item("Mover a…") } },
        };
        var key = new Border { Classes = { "keycap" }, Child = new TextBlock { Text = "Ctrl" } };
        var enter = new Border { Classes = { "keycap" }, Child = new TextBlock { Text = "↵" } };
        var palette = new Border
        {
            Classes = { "palette" }, Width = 380,
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new SearchBox { Text = "nota" },
                    Item("Crear nota", "active"),
                    Item("Ir a Notas"),
                    new Border { Classes = { "palette-foot" }, Child = Row(enter, new TextBlock { Text = "abrir" }, key, new TextBlock { Text = "K" }) },
                },
            },
        };
        _tipAnchor = Button("icon-btn", Icon(MaterialIconKind.HelpCircleOutline));
        ToolTip.SetTip(_tipAnchor, "Guardar ahora (Ctrl+S)");
        ToolTip.SetPlacement(_tipAnchor, PlacementMode.Right);
        return Titled("Desplegable, paleta, ayuda y teclas", Row(menu, palette), Row(_tipAnchor));
    }

    private Button _tipAnchor = null!;

    private Control Containers()
    {
        var first = new Section
        {
            Header = "Apariencia", Description = "Cómo se ve la aplicación.",
            Content = new TextBlock { Text = "Contenido de la sección" },
        };
        var second = new Section { Header = "Notas y editor", Content = new TextBlock { Text = "Contenido de la sección" } };

        Button ListItem(string time, string title, string meta, bool chosen = false, bool enabled = true)
        {
            var row = Button("list-row", new ListRow
            {
                Gutter = time, Meta = new TextBlock { Text = meta, Classes = { "muted" } },
                Content = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis },
            });
            if (chosen) row.Classes.Add("active");
            row.IsEnabled = enabled;
            return row;
        }

        var plain = ListItem("09:30", "Revisar la propuesta", "Trabajo");
        _pressables.Add(new Sample(plain, "list-row"));
        var list = new StackPanel
        {
            Children =
            {
                plain,
                ListItem("12:00", "Comida con el equipo", "Personal", true),
                ListItem("18:15", new string('a', 40) + " texto de trescientos caracteres que se corta " + new string('b', 200), "Trabajo"),
                new ListRow { Gutter = "31 dic", Content = new TextBlock { Text = "Fila sin acción" }, Meta = "hoy" },
            },
        };

        var card = new Button { Classes = { "note-card" }, Width = 180, Height = 80, Content = new TextBlock { Text = "Tarjeta de nota" } };
        var kanban = new Button { Classes = { "kanban-card" }, Width = 180, Content = new TextBlock { Text = "Tarjeta de tablero" } };
        var sheet = new Border { Classes = { "sheet" }, Child = new TextBlock { Text = "Hoja: lo que se aprueba, se edita o flota." } };
        return Titled("Sección, fila, tarjeta y hoja", new StackPanel { Children = { first, second } }, list,
            Row(card, kanban), sheet);
    }

    private SkeletonRows _skeleton = null!;

    private Control Messages()
    {
        var notice = new InlineNotice
        {
            Message = "La nota ha cambiado fuera de Enki.", Detail = "Informe trimestral.md, modificado a las 12:03.",
            Content = Button("pill pill-compact", "Revisar"),
        };
        var failed = new InlineNotice { Kind = StatusKind.Error, Message = "No se pudo guardar la nota. Comprueba el espacio libre." };
        var empty = new EmptyState
        {
            Title = "Todavía no hay recordatorios", Description = "Los que crees aparecerán aquí, ordenados por fecha.",
            Content = Button("pill", Text("Common_Create")),
        };
        var error = new ErrorState
        {
            Title = "No se pudo abrir el almacén", Description = "La carpeta no existe. Elige otra o vuelve a crearla.",
            Detail = "System.IO.DirectoryNotFoundException: /home/usuario/Notas",
            Content = Button("pill", Text("Common_Back")),
        };
        _skeleton = new SkeletonRows { Rows = 3, Width = 320, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        return Titled("Avisos, vacío, carga y error", notice, failed, empty, error, _skeleton);
    }

    private Control Dialog()
    {
        var card = new Border
        {
            Classes = { "modal-card" },
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            Child = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = "¿Eliminar la nota?", Classes = { "state-title" } },
                    new TextBlock { Text = "Irá a la Papelera y podrás recuperarla.", TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8,
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                        Children = { Button("ghost modal-cancel", Text("Common_Cancel")), Button("pill-primary-danger", Text("Common_Delete")) },
                    },
                },
            },
        };
        return Titled("Diálogo", card);
    }

    // ===================================================================
    // Lectura de lo que se pinta
    // ===================================================================

    private static (double R, double G, double B, double A) Parts(IBrush? brush) =>
        brush is ISolidColorBrush solid
            ? (solid.Color.R, solid.Color.G, solid.Color.B, solid.Color.A / 255.0 * solid.Opacity)
            : (0, 0, 0, 0);

    private static (double R, double G, double B) Over((double R, double G, double B, double A) top, (double R, double G, double B) under) =>
        (top.R * top.A + under.R * (1 - top.A), top.G * top.A + under.G * (1 - top.A), top.B * top.A + under.B * (1 - top.A));

    private static IBrush? Fill(Visual visual) => visual switch
    {
        Border border => border.Background,
        Panel panel => panel.Background,
        ContentPresenter presenter => presenter.Background,
        Window window => window.Background,
        _ => null,
    };

    /// <summary>Color que queda detrás de <paramref name="visual"/>, mezclando los fondos de sus antecesores.</summary>
    private static (double R, double G, double B) Behind(Visual visual, bool includeSelf = false)
    {
        var chain = (includeSelf ? visual.GetSelfAndVisualAncestors() : visual.GetVisualAncestors())
            .Select(item => Parts(Fill(item))).Where(fill => fill.A > 0).ToList();
        var color = (R: 0.0, G: 0.0, B: 0.0);
        for (var index = chain.Count - 1; index >= 0; index--) color = Over(chain[index], color);
        return color;
    }

    private static double Ratio((double R, double G, double B) a, (double R, double G, double B) b)
    {
        static double Luminance((double R, double G, double B) color)
        {
            static double Channel(double value)
            {
                var c = value / 255;
                return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        }
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static bool Dimmed(Visual visual) =>
        visual.GetSelfAndVisualAncestors().OfType<InputElement>().Any(element => !element.IsEffectivelyEnabled);

    private static void Against(List<string> failures, IBrush? brush, (double R, double G, double B) background, double minimum, string what)
    {
        var ratio = Ratio(Over(Parts(brush), background), background);
        if (ratio < minimum) failures.Add($"{what}: {ratio:0.00}:1, hace falta {minimum}:1");
    }

    // ===================================================================
    // Pruebas
    // ===================================================================

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData(BuiltInThemeCatalog.HighContrastDarkId)]
    [InlineData(BuiltInThemeCatalog.HighContrastLightId)]
    public void Gallery_InTheBaseThemes_ReachesContrast(string theme)
    {
        Apply(theme);
        var window = Show();
        var failures = new List<string>();

        // Textos y sus iconos: 4,5:1 sobre lo que tengan detrás. Lo desactivado está exento.
        foreach (var block in window.GetVisualDescendants().OfType<TextBlock>()
                     .Where(t => t.IsEffectivelyVisible && !Dimmed(t) && !string.IsNullOrWhiteSpace(t.Text)))
            Against(failures, block.Foreground, Behind(block), 4.5, $"texto «{block.Text}»");

        foreach (var box in window.GetVisualDescendants().OfType<TextBox>()
                     .Where(b => b.IsEffectivelyVisible && !Dimmed(b)))
        {
            var border = box.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_BorderElement");
            if (box.GetVisualAncestors().OfType<NumericUpDown>().Any()) continue;
            Against(failures, border.BorderBrush, Behind(border), 3, $"borde del campo «{box.Text ?? box.PlaceholderText}»");
        }

        foreach (var sample in _fields)
        {
            var (part, brush) = sample switch
            {
                ComboBox combo => Outline(combo, "Background"),
                NumericUpDown numeric => Outline(numeric, "border"),
                ToggleSwitch toggle => Outline(toggle, "SwitchTrack"),
                CheckBox check => Outline(check, "CheckIndicator"),
                Button button => Presenter(button),
                _ => (null, null),
            };
            if (part is not null) Against(failures, brush, Behind(part), 3, $"borde de {sample.GetType().Name}");
        }

        // El mando del interruptor se distingue de su pista en las dos posiciones.
        foreach (var toggle in window.GetVisualDescendants().OfType<ToggleSwitch>().Where(t => !Dimmed(t)))
        {
            var knob = toggle.GetVisualDescendants().OfType<Border>().First(b => b.Name == "SwitchKnob");
            var track = toggle.GetVisualDescendants().OfType<Border>().First(b => b.Name == "SwitchTrack");
            Against(failures, knob.Background, Behind(track, includeSelf: true), 3, $"mando del interruptor ({toggle.IsChecked})");
        }

        foreach (var button in window.GetVisualDescendants().OfType<Button>()
                     .Where(b => b.Classes.Contains("pill") && !Dimmed(b)))
        {
            var (part, brush) = Presenter(button);
            Against(failures, brush, Behind(part!), 3, "contorno del botón secundario");
        }

        foreach (var segment in window.GetVisualDescendants().OfType<RadioButton>().Where(b => b.Classes.Contains("segment")))
        {
            var (part, brush) = Outline(segment, "Segment");
            Against(failures, brush, Behind(part!), 3, "contorno del selector");
        }

        foreach (var mark in window.GetVisualDescendants().OfType<StatusMark>())
        {
            var glyph = mark.GetVisualDescendants().OfType<MaterialIcon>().First();
            Against(failures, glyph.Foreground, Behind(glyph), 3, $"marca de estado «{mark.Text}»");
        }

        Assert.True(failures.Count == 0, $"{theme}\n" + string.Join('\n', failures.Distinct()));
        Capture($"galeria-{theme}");
    }

    private static (Visual?, IBrush?) Outline(Control control, string name)
    {
        var part = control.GetVisualDescendants().OfType<Border>().First(b => b.Name == name);
        return (part, part.BorderBrush);
    }

    private static (Visual?, IBrush?) Presenter(ContentControl control)
    {
        var part = control.GetVisualDescendants().OfType<ContentPresenter>().First();
        return (part, part.BorderBrush);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData(BuiltInThemeCatalog.HighContrastDarkId)]
    [InlineData(BuiltInThemeCatalog.HighContrastLightId)]
    public void Keyboard_ShowsARingOrAnInkBorder_OnEveryControl(string theme)
    {
        Apply(theme);
        var window = Show();
        Assert.True(Application.Current!.TryFindResource("InkColor", Application.Current!.ActualThemeVariant, out var value));
        var ink = (Color)value!;
        var failures = new List<string>();

        foreach (var (control, name) in _pressables)
        {
            Assert.True(control.Focus(NavigationMethod.Tab), name);
            Spin(20);
            var ring = AdornerLayer.GetAdornerLayer(control)!.Children.OfType<Border>()
                .SingleOrDefault(adorner => AdornerLayer.GetAdornedElement(adorner) == control);
            if (ring is null) failures.Add($"{name}: sin anillo de foco");
            else
            {
                Assert.Equal(new Thickness(2), ring.BorderThickness);
                // El anillo de los rellenos va por fuera, sobre el lienzo; el resto, sobre el propio control.
                var outside = ring.Margin.Left < 0;
                var background = outside ? Behind(control) : Behind(control.GetVisualDescendants().First(), includeSelf: true);
                Against(failures, ring.BorderBrush, background, 3, $"{name}: anillo de foco");
            }
        }

        foreach (var box in _fields.OfType<TextBox>())
        {
            Assert.True(box.Focus(NavigationMethod.Tab));
            Spin(20);
            var border = box.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_BorderElement");
            Assert.Equal(new Thickness(2), border.BorderThickness);
            Assert.Equal(ink, ((ISolidColorBrush)border.BorderBrush!).Color);
        }

        Assert.True(failures.Count == 0, $"{theme}\n" + string.Join('\n', failures));
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void States_LookDifferentFromEachOther(string theme)
    {
        Apply(theme);
        Show();
        var failures = new List<string>();

        foreach (var (control, name) in _pressables)
        {
            var seen = new Dictionary<string, string> { ["reposo"] = Signature(control) };
            foreach (var (state, pseudo) in new[] { ("puntero", ":pointerover"), ("pulsado", ":pressed") })
            {
                Force(control, pseudo);
                Spin(400);
                seen[state] = Signature(control);
                ((IPseudoClasses)control.Classes).Set(pseudo, false);
                Spin(400);
            }
            control.IsEnabled = false;
            Spin(400);
            seen["desactivado"] = Signature(control);
            control.IsEnabled = true;
            Spin(400);

            // Interruptor y casilla cuentan el puntero en el borde del mando; el pulsado es el propio cambio.
            var required = name is "switch" or "checkbox" ? new[] { "puntero", "desactivado" } : new[] { "puntero", "pulsado", "desactivado" };
            failures.AddRange(required.Where(state => seen[state] == seen["reposo"]).Select(state => $"{name}: {state} igual que reposo"));
        }

        Assert.True(failures.Count == 0, $"{theme}\n" + string.Join('\n', failures));
    }

    /// <summary>Lo que distingue a la vista un estado de otro: opacidad y colores y bordes de cada parte.</summary>
    private static string Signature(Control control) =>
        string.Join('|', control.GetSelfAndVisualDescendants().Select(visual => visual switch
        {
            Border border => $"{Parts(border.Background)}{Parts(border.BorderBrush)}{border.BorderThickness}{border.Opacity}",
            ContentPresenter presenter => $"{Parts(presenter.Background)}{Parts(presenter.BorderBrush)}{presenter.BorderThickness}{presenter.Opacity}",
            TextBlock text => $"{Parts(text.Foreground)}{text.Opacity}",
            MaterialIcon icon => $"{Parts(icon.Foreground)}{icon.Opacity}",
            _ => $"{visual.Opacity}",
        }));

    [Fact]
    public void Sizes_FollowTheSpecification()
    {
        Apply("dark");
        var window = Show();
        var buttons = window.GetVisualDescendants().OfType<Button>().Where(b => b.GetType() == typeof(Button)).ToList();

        Assert.All(buttons.Where(b => b.Classes.Contains("header-action")), b => Assert.Equal(36, b.Bounds.Height));
        Assert.All(buttons.Where(b => (b.Classes.Contains("pill") && !b.Classes.Contains("pill-compact") && !b.Classes.Contains("busy"))
                || (b.Classes.Contains("pill-primary") && !b.Classes.Contains("header-action"))
                || b.Classes.Contains("ghost") || b.Classes.Contains("pill-primary-danger")),
            b => Assert.Equal(32, b.Bounds.Height));
        Assert.All(buttons.Where(b => b.Classes.Contains("pill-compact")), b => Assert.Equal(28, b.Bounds.Height));
        Assert.All(buttons.Where(b => b.Classes.Contains("icon-btn") && !b.Classes.Contains("search-clear")),
            b => Assert.Equal(new Size(28, 28), b.Bounds.Size));
        // Nada que se pulse baja de 24 × 24.
        Assert.All(buttons.Where(b => b.IsEffectivelyVisible), b => Assert.True(b.Bounds.Height >= 24 && b.Bounds.Width >= 24,
            $"{string.Join('.', b.Classes)} mide {b.Bounds.Size}"));

        Assert.All(_fields.Where(f => f is SearchBox or ComboBox or NumericUpDown || f.GetType() == typeof(Avalonia.Controls.Button)),
            field => Assert.Equal(32, field.Bounds.Height));
        // El número tiene un solo borde, el del control.
        var inner = window.GetVisualDescendants().OfType<NumericUpDown>().Single()
            .GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_BorderElement");
        Assert.Equal(new Thickness(0), inner.BorderThickness);
        Assert.All(window.GetVisualDescendants().OfType<RadioButton>(), b => Assert.Equal(32, b.Bounds.Height));
        Assert.All(buttons.Where(b => b.Classes.Contains("dropdown-item")), b => Assert.InRange(b.Bounds.Height, 32, 36));
        Assert.All(window.GetVisualDescendants().OfType<ProgressBar>(), bar =>
        {
            var track = bar.Classes.Contains("labeled")
                ? bar.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Indicator").GetVisualParent<Border>()!
                : (Visual)bar;
            Assert.Equal(4, track.Bounds.Height);
        });
        // La barra crece con el valor y lleva su cifra al lado.
        var labeled = window.GetVisualDescendants().OfType<ProgressBar>().Where(b => b.Classes.Contains("labeled")).ToList();
        var widths = labeled.Select(b => b.GetVisualDescendants().OfType<Border>().First(p => p.Name == "PART_Indicator")).ToList();
        Assert.Equal(0, widths[0].Bounds.Width);
        Assert.Equal(widths[1].GetVisualParent()!.Bounds.Width * 0.4, widths[1].Bounds.Width, 1.0);
        Assert.Equal(widths[2].GetVisualParent()!.Bounds.Width, widths[2].Bounds.Width, 1.0);
        Assert.Equal(["0 %", "40 %", "100 %"],
            labeled.Select(b => b.GetVisualDescendants().OfType<TextBlock>().Single().Text));

        var rows = window.GetVisualDescendants().OfType<ListRow>().ToList();
        Assert.All(rows, row => Assert.InRange(row.Bounds.Height, 32, 48));
        Assert.All(rows.Select(row => row.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "GutterText")),
            gutter => Assert.Equal(64, gutter.Bounds.Width));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Gallery_AtTheMinimumWidth_CutsNoButtonText(string language)
    {
        Apply("dark", language);
        var window = Show(980);
        foreach (var block in window.GetVisualDescendants().OfType<Button>()
                     .Where(b => b.Classes.Any(c => c is "pill" or "pill-primary" or "ghost" or "segment" or "tag-chip" or "pill-primary-danger"))
                     .SelectMany(b => b.GetVisualDescendants().OfType<TextBlock>()))
        {
            var button = block.FindAncestorOfType<Button>()!;
            Assert.True(block.DesiredSize.Width <= button.Bounds.Width + 0.5, $"{language}: «{block.Text}» no cabe");
        }
        Capture($"galeria-980-{language}");
    }

    [Fact]
    public void Gallery_Rounded_UsesTheRadiusTokens()
    {
        Apply("dark", corners: "Rounded");
        var window = Show();
        var (part, _) = Presenter(window.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("pill")));
        Assert.Equal(new CornerRadius(8), ((ContentPresenter)part!).CornerRadius);
        Capture("galeria-redondeada");
    }

    [Fact]
    public void Dialog_FillsTheDangerButtonOnlyInside_AndKeepsAnOutlinedCancel()
    {
        Apply("dark");
        var window = Show();
        var card = window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("modal-card"));
        Assert.Equal(420, card.MaxWidth);
        Assert.InRange(card.Bounds.Width, 1, 420);

        var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
        var inside = card.GetVisualDescendants().OfType<Button>().ToList();
        var confirm = inside.Single(b => b.Classes.Contains("pill-primary-danger"));
        var outside = buttons.First(b => b.Classes.Contains("pill-primary-danger") && !inside.Contains(b));
        var cancel = inside.Single(b => b.Classes.Contains("modal-cancel"));
        var ghost = buttons.First(b => b.Classes.Contains("ghost") && !inside.Contains(b));

        Assert.True(Parts(((ContentPresenter)Presenter(confirm).Item1!).Background).A > 0.9);
        Assert.Equal(0, Parts(((ContentPresenter)Presenter(outside).Item1!).Background).A);
        Assert.True(Parts(Presenter(cancel).Item2).A > 0);
        Assert.Equal(0, Parts(Presenter(ghost).Item2).A);
    }

    [Fact]
    public void Disabled_ControlsCanStillExplainThemselves()
    {
        Apply("dark");
        var window = Show();
        Assert.All(window.GetVisualDescendants().OfType<Button>().Where(b => !b.IsEnabled && ToolTip.GetTip(b) is not null),
            button => Assert.True(ToolTip.GetShowOnDisabled(button)));
    }

    [Fact]
    public void SearchBox_ClearsWithItsButtonOrEscape_AndLetsEscapeThroughWhenEmpty()
    {
        Apply("dark");
        var box = new SearchBox();
        var escapes = 0;
        var host = new Border { Child = box };
        host.KeyDown += (_, e) => { if (e.Key == Key.Escape) escapes++; };
        _window = new Window { Content = host, Width = 400, Height = 100 };
        _window.Show();
        Spin(50);
        var clear = box.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("search-clear"));
        Assert.False(clear.IsVisible);

        box.Text = "nota";
        Assert.True(clear.IsVisible);
        Assert.Equal(Text("Common_ClearSearch"), ToolTip.GetTip(clear));
        clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Assert.True(string.IsNullOrEmpty(box.Text));

        box.Text = "nota";
        Assert.True(box.Focus(NavigationMethod.Tab));
        Press(Key.Escape);
        Assert.True(string.IsNullOrEmpty(box.Text));
        Assert.Equal(0, escapes);
        Press(Key.Escape);
        Assert.Equal(1, escapes);
    }

    [Fact]
    public void Skeleton_ShowsNothingUntilTheDelayHasPassed()
    {
        Apply("dark");
        var skeleton = new SkeletonRows { Rows = 4 };
        skeleton.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        _window = new Window { Content = skeleton, Width = 400, Height = 300 };
        var shown = DateTime.UtcNow;
        _window.Show();
        Spin(40);
        // Si la máquina va tan cargada que ya pasó la espera, no hay nada que comprobar antes.
        if (DateTime.UtcNow - shown < SkeletonRows.Delay) Assert.False(skeleton.IsShowing);
        // Los temporizadores solo vencen con el bucle del despachador en marcha.
        using var timeout = new CancellationTokenSource(SkeletonRows.Delay * 3);
        Dispatcher.UIThread.MainLoop(timeout.Token);
        Assert.True(skeleton.IsShowing);
        Assert.Equal(128, skeleton.Bounds.Height);
    }

    [Fact]
    public void Field_NamesItsControl_AndShowsTheErrorUnderIt()
    {
        Apply("dark");
        var input = new TextBox();
        var field = new Field { Header = "Nombre", Content = input };
        _window = new Window { Content = field, Width = 400, Height = 200 };
        _window.Show();
        Spin(50);
        var error = field.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "ErrorRow");
        Assert.Equal("Nombre", Avalonia.Automation.AutomationProperties.GetName(input));
        Assert.False(error.IsVisible);

        field.Error = "Falta el nombre.";
        Spin(50);
        Assert.True(error.IsVisible);
        Assert.True(error.Bounds.Top > input.Bounds.Bottom - 0.5);

        // La etiqueta cambia con el idioma, y el nombre con ella; uno propio del control no se pisa.
        field.Header = "Name";
        Assert.Equal("Name", Avalonia.Automation.AutomationProperties.GetName(input));
        Avalonia.Automation.AutomationProperties.SetName(input, "Propio");
        field.Header = "Otra";
        Assert.Equal("Propio", Avalonia.Automation.AutomationProperties.GetName(input));
    }

    [Fact]
    public void StatusMark_WithoutText_KeepsItsNameInTheToolTip()
    {
        var mark = new StatusMark { Kind = StatusKind.Error, Text = "Vencida" };
        Assert.Null(ToolTip.GetTip(mark));
        mark.ShowText = false;
        Assert.Equal("Vencida", ToolTip.GetTip(mark));
        Assert.Equal("Vencida", Avalonia.Automation.AutomationProperties.GetName(mark));
    }

    [Fact]
    public void Popups_ToolTipMenuAndToast_UseTheSharedSurfaces()
    {
        Apply("dark");
        var window = Show(1320, 900);
        ToolTip.SetIsOpen(_tipAnchor, true);

        var menu = new MenuFlyout();
        menu.Items.Add(new MenuItem { Header = "Renombrar" });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = Text("Common_Delete"), Classes = { "danger" } });
        var anchor = window.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("ghost"));
        menu.ShowAt(anchor);

        var toasts = new WindowNotificationManager(window) { Position = NotificationPosition.BottomRight, MaxItems = 3 };
        Spin(100);
        for (var index = 1; index <= 4; index++)
            toasts.Show(new Notification($"Aviso {index}", "Se ha guardado la copia de seguridad.", NotificationType.Success));
        Spin(800);

        var cards = window.GetVisualDescendants().OfType<NotificationCard>().ToList();
        Assert.NotEmpty(cards);
        Assert.All(cards.SelectMany(card => card.GetVisualDescendants().OfType<Border>()),
            border => Assert.Equal(0, border.BoxShadow.Count));
        var items = window.GetVisualDescendants().OfType<MenuItem>().ToList();
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.InRange(item.Bounds.Height, 32, 36));
        Capture("galeria-emergentes");
    }

    private void Press(Key key)
    {
        _window!.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        _window!.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Spin(50);
    }

    private void Capture(string name)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);
        Spin(250);
        _window!.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = _window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(output, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }
}
