using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Controls;
using enki.ViewModels;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Lo que comparten la sección y el panel del Asistente de la mejorada: un solo recuadro de composición
/// con los ajustes del chat en chips debajo, el hilo en su columna de 720 con el margen de 64 y la bienvenida en el
/// mismo eje. En el panel lateral no hay margen: la hora va encima del mensaje y todo empieza en el mismo borde.
/// Recoloca los controles de siempre; no copia comportamiento.</summary>
internal static class EnhancedAssistant
{
    /// <summary>Margen con la hora y el estado, y columna de lectura que empieza a su derecha.</summary>
    private const double Gutter = 64;
    private const double ColumnWidth = Gutter + 720;

    /// <summary>Por debajo de este ancho no hay hueco para el margen: la hora pasa encima del mensaje.</summary>
    private const double GutterFrom = 440;

    /// <summary>Por debajo de este ancho de compositor, agente, personalidad e internet se quedan en icono; el ámbito
    /// conserva su nombre para que siempre se vea hasta dónde llega el chat.</summary>
    private const double FullChipsFrom = 560;

    public static void AddStyles(Control target) => target.Styles.Add(
        new StyleInclude(new Uri("avares://enki/views/enhanced/ai/"))
        {
            Source = new Uri("EnhancedAssistantStyles.axaml", UriKind.Relative)
        });

    /// <summary>En el recuadro quedan las acciones de icono del mensaje (adjuntar, habilidad, métricas, ayuda y
    /// enviar); agente, personalidad, ámbito, modelo, esfuerzo, internet y la nota abierta van en una fila debajo,
    /// fuera de él. Sus desplegables se abren hacia arriba.</summary>
    public static void ComposeComposer(AssistantComposerView composer, IReadOnlyList<Control> settings)
    {
        AddStyles(composer);
        var toolbar = composer.FindControl<Grid>("ComposerToolbar")!;
        var actions = (WrapPanel)toolbar.Children[0];
        // La fila de ajustes mide siempre lo mismo que el recuadro.
        var options = new JustifiedWrapPanel { Name = "ComposerOptions" };
        foreach (var control in settings)
        {
            Detach(control);
            options.Children.Add(control);
            foreach (var popup in control.GetLogicalDescendants().OfType<Popup>())
            {
                OpenUpwards(popup);
                FocusOnOpen(popup);
            }
            foreach (var trigger in control.GetLogicalDescendants().OfType<Button>().Where(button => button.Classes.Contains("ai-trigger")))
                Loosen(trigger);
        }
        foreach (var chip in actions.Children.OfType<Button>().Where(button => button.Classes.Contains("composer-chip")).ToList())
        {
            actions.Children.Remove(chip);
            options.Children.Add(chip);
        }

        // Modelo y esfuerzo salen sueltos de su fila para repartirse como los demás; su desplegable se queda.
        var controls = settings.OfType<AssistantModelControls>().Single();
        var model = controls.FindControl<ComboBox>("ModelPicker")!;
        var effort = controls.FindControl<Button>("EffortTrigger")!;
        var modelRow = (StackPanel)controls.Content!;
        model.ClearValue(Layoutable.WidthProperty);
        model.ClearValue(Layoutable.MinHeightProperty);
        model.HorizontalAlignment = HorizontalAlignment.Stretch;
        // Las métricas son una acción, no un ajuste: van con los demás iconos.
        var evaluation = modelRow.Children.OfType<Button>().Last();
        modelRow.Children.Remove(evaluation);
        actions.Children.Add(evaluation);
        var position = options.Children.IndexOf(controls);
        foreach (var control in new Control[] { model, effort })
        {
            modelRow.Children.Remove(control);
            options.Children.Insert(position++, control);
        }
        foreach (var chip in options.Children.OfType<Button>()) Loosen(chip);

        // Los que se quedan en icono en estrecho no se estiran: una caja ancha con un icono parece vacía.
        var icons = options.Children
            .Where(control => control is AssistantAgentButton or AssistantPersonaButton
                || control.Name == "WebAccessToggle")
            .ToList();
        // La nota abierta, en rejilla: en fila horizontal el nombre no se podía recortar y se cortaba a medias.
        var note = options.Children.OfType<Button>()
            .Single(chip => chip.Classes.Contains("composer-chip") && !icons.Contains(chip));
        var label = (StackPanel)note.Content!;
        var pieces = label.Children.ToList();
        label.Children.Clear();
        var trimmable = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        Grid.SetColumn(pieces[1], 1);
        pieces[1].ClearValue(Layoutable.MaxWidthProperty);
        trimmable.Children.AddRange(pieces);
        note.Content = trimmable;

        // En el panel, en la primera fila dónde trabaja y con qué modelo; en la segunda, el esfuerzo, los iconos y
        // la nota abierta. Dos filas a cualquier ancho: lo largo se recorta.
        if (composer.Classes.Contains("compact"))
        {
            var scope = options.Children.OfType<AssistantScopeButton>().Single();
            options.Children.Move(options.Children.IndexOf(scope), 0);
            options.Children.Move(options.Children.IndexOf(model), 1);
            options.Children.Move(options.Children.IndexOf(effort), 2);
            JustifiedWrapPanel.SetStartsRow(effort, true);
            JustifiedWrapPanel.SetShrinks(scope, true);
            JustifiedWrapPanel.SetShrinks(note, true);
        }

        // Esfuerzo, con la flecha al final como en los demás desplegables.
        var parts = ((StackPanel)effort.Content!).Children.ToList();
        ((StackPanel)effort.Content!).Children.Clear();
        var field = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        foreach (var part in parts) part.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(parts[^1], 1);
        field.Children.AddRange(parts);
        effort.Content = field;

        // Todos los iconos del recuadro al mismo tamaño y centrados: los pone el estilo, no cada botón.
        var help = composer.FindControl<Button>("ComposerHelpTrigger")!;
        foreach (var icon in actions.Children.OfType<Button>().Append(help))
        {
            icon.ClearValue(Layoutable.WidthProperty);
            icon.ClearValue(Layoutable.HeightProperty);
        }
        help.ClearValue(Layoutable.VerticalAlignmentProperty);
        // Su margen es local: en estrecho se lo tiene que poder quitar un estilo.
        help.ClearValue(Layoutable.MarginProperty);
        // Aparecía al enfocar y recolocaba los iconos; los atajos siguen en la ayuda del compositor.
        composer.FindControl<TextBlock>("ComposerHint")!.IsVisible = false;

        var frame = composer.FindControl<Border>("ComposerFrame")!;
        var surface = composer.FindControl<Border>("ComposerSurface")!;
        var stack = (StackPanel)surface.Parent!;
        stack.Children.Insert(stack.Children.IndexOf(surface) + 1, options);
        void Arrange()
        {
            var hero = composer.Classes.Contains("hero");
            var panel = composer.Classes.Contains("compact");
            var narrow = panel || composer.Bounds.Width < GutterFrom;
            var compactChips = composer.Bounds.Width < FullChipsFrom;
            composer.Classes.Set("narrow-chips", compactChips);
            foreach (var icon in icons) JustifiedWrapPanel.SetFixed(icon, compactChips);
            options.ItemSpacing = compactChips ? 4 : 8;
            var side = narrow ? 16 : 24;
            var gutter = hero || narrow ? 0 : Gutter;
            frame.Padding = hero ? default : new Thickness(side, 8, side, 12);
            stack.Margin = new Thickness(gutter, 0, 0, 0);
            stack.MaxWidth = hero ? double.PositiveInfinity : ColumnWidth - gutter;
        }
        composer.SizeChanged += (_, _) => Arrange();
        composer.Classes.CollectionChanged += (_, _) => Arrange();
        Arrange();
    }

    /// <summary>Sin los anchos ni rellenos fijos de la predeterminada: el chip se estira con su fila.</summary>
    private static void Loosen(Button chip)
    {
        chip.ClearValue(TemplatedControl.PaddingProperty);
        chip.ClearValue(Layoutable.MaxWidthProperty);
        chip.ClearValue(ContentControl.HorizontalContentAlignmentProperty);
        chip.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (chip.Classes.Contains("composer-chip"))
            foreach (var text in chip.GetLogicalDescendants().OfType<TextBlock>()) text.ClearValue(TextBlock.FontSizeProperty);
    }

    private static void OpenUpwards(Popup popup)
    {
        popup.Placement = popup.Placement == PlacementMode.BottomEdgeAlignedRight
            ? PlacementMode.TopEdgeAlignedRight
            : PlacementMode.TopEdgeAlignedLeft;
        popup.VerticalOffset = -6;
    }

    /// <summary>Con el foco en el chip, ni Tab entraba en su desplegable ni Esc lo cerraba: al abrirse, el foco
    /// pasa a su primer control, con el anillo visible si se llegó con el teclado.</summary>
    private static void FocusOnOpen(Popup popup) => popup.Opened += (_, _) =>
    {
        var method = (popup.PlacementTarget as StyledElement)?.Classes.Contains(":focus-visible") == true
            ? NavigationMethod.Tab
            : NavigationMethod.Unspecified;
        Dispatcher.UIThread.Post(() => popup.Child?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control is Button or TextBox or Slider
                && control.Focusable && control.IsEffectivelyVisible && control.IsEffectivelyEnabled)
            ?.Focus(method), DispatcherPriority.Loaded);
    };

    public static void ComposeTranscript(AssistantTranscriptView transcript)
    {
        transcript.MessageList.ItemTemplate =
            new FuncDataTemplate<AiChatMessageViewModel>((_, _) => new EnhancedAssistantMessage());
        transcript.MessageList.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 24 });
        transcript.MessageList.MaxWidth = ColumnWidth;

        var setup = transcript.FindControl<StackPanel>("SetupPanel")!;
        // Sin antetítulo sobre el titular de la puesta en marcha.
        setup.GetLogicalDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("eyebrow")).IsVisible = false;

        var usage = transcript.FindControl<TextBlock>("ChatUsage")!;
        usage.TextAlignment = TextAlignment.Left;
        usage.HorizontalAlignment = HorizontalAlignment.Stretch;
        var error = transcript.FindControl<Border>("ErrorBox")!;

        void Arrange()
        {
            var narrow = transcript.Classes.Contains("compact") || transcript.Bounds.Width < GutterFrom;
            transcript.Classes.Set("narrow", narrow);
            var side = narrow ? 16 : 24;
            var gutter = narrow ? 0 : Gutter;
            transcript.MessageList.Margin = new Thickness(side, side, side, 12);
            setup.Margin = new Thickness(side, 32);
            usage.Margin = new Thickness(side + gutter, 0, side, 8);
            error.Margin = new Thickness(side + gutter, 0, side, 8);
            usage.MaxWidth = error.MaxWidth = ColumnWidth - gutter;
        }
        transcript.SizeChanged += (_, _) => Arrange();
        Arrange();

        ComposeWelcome((AssistantWelcomeView)((ScrollViewer)transcript.FindControl<Panel>("WelcomeHost")!.Children[0]).Content!);
    }

    /// <summary>La bienvenida, sin marca ni antetítulos, alineada al eje del hilo y sin repetir los chips que ya
    /// están en el recuadro. El aviso de qué recibe el proveedor sube junto al compositor.</summary>
    public static void ComposeWelcome(AssistantWelcomeView welcome)
    {
        AddStyles(welcome);
        foreach (var name in new[] { "WelcomeMark", "WelcomeEyebrow", "WelcomeGreeting" })
            welcome.FindControl<Control>(name)!.IsVisible = false;

        var layout = welcome.FindControl<Grid>("WelcomeLayout")!;
        // Compartir alto entre cabecera y pie centraba el compositor a costa de media vista en blanco.
        layout.RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
        var header = welcome.FindControl<StackPanel>("WelcomeHeader")!;
        var slot = welcome.FindControl<Decorator>("ComposerSlot")!;
        var footer = welcome.FindControl<StackPanel>("WelcomeFooter")!;

        var context = welcome.FindControl<WrapPanel>("ContextStrip")!;
        // Ámbito, modelo, internet y la nota abierta ya están junto al recuadro: queda el aviso de las herramientas.
        foreach (var index in new[] { 4, 3, 1, 0 }) context.Children.RemoveAt(index);
        context.HorizontalAlignment = HorizontalAlignment.Left;

        var privacy = welcome.FindControl<Grid>("PrivacyNote")!;
        Detach(privacy);
        privacy.HorizontalAlignment = HorizontalAlignment.Left;
        footer.Children.Insert(0, privacy);
        // A dos o tres líneas, el escudo va con la primera: sin el centrado de icono y etiqueta, que lo bajaba.
        var shield = privacy.Children[0];
        IconTextAlignment.SetIsEnabled(shield, false);
        // Es una frase que hay que leer: en la letra de la interfaz y no en la monoespaciada de los datos.
        foreach (var text in privacy.Children.OfType<TextBlock>())
        {
            text.Classes.Remove("faint");
            text.Classes.Add("muted");
        }
        shield.VerticalAlignment = VerticalAlignment.Top;
        shield.Margin = new Thickness(0, 2, 8, 0);

        var texts = header.GetLogicalDescendants().OfType<TextBlock>()
            .Where(text => !context.IsLogicalAncestorOf(text)).ToList();

        void Arrange()
        {
            var hero = welcome.Classes.Contains("hero");
            var gutter = hero && welcome.Bounds.Width >= GutterFrom ? Gutter : 0;
            var side = !hero ? 16 : welcome.Bounds.Width < GutterFrom ? 16 : 24;
            layout.Margin = new Thickness(side, 24, side, 16);
            layout.MaxWidth = ColumnWidth;
            header.Margin = new Thickness(gutter, 0, 0, 16);
            slot.Margin = new Thickness(gutter, 0, 0, 0);
            footer.Margin = new Thickness(gutter, 16, 0, 0);
            header.HorizontalAlignment = HorizontalAlignment.Left;
            foreach (var text in texts)
            {
                text.HorizontalAlignment = HorizontalAlignment.Left;
                text.TextAlignment = TextAlignment.Left;
            }
        }
        welcome.SizeChanged += (_, _) => Arrange();
        welcome.Classes.CollectionChanged += (_, _) => Arrange();
        Arrange();
    }

    /// <summary>El título de una columna, como nombre y no como antetítulo.</summary>
    public static void AsPanelTitle(TextBlock title)
    {
        title.Classes.Remove("eyebrow");
        title.Classes.Add("panel-title");
        title.ClearValue(TextBlock.LetterSpacingProperty);
    }
}
