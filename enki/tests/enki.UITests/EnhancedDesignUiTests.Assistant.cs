using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using enki.Controls;
using enki.Localization;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>El Asistente de la mejorada (fase 7a) sobre la ventana real, con un CLI de pega que solo responde a la
/// comprobación de versión, ayuda y sesión: no se envía nada a ningún proveedor.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private void UseFakeCli(SettingsService settings, bool loggedIn = true)
    {
        var path = Path.Combine(_directory, "cli", "claude");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $$"""
            #!/bin/sh
            case "$1" in
              --version) echo "2.1.280 (Claude Code)";;
              --help) echo "--output-format --include-partial-messages --resume --tools --safe-mode --model --system-prompt[-file] --effort --mcp-config --strict-mcp-config --allowedTools --setting-sources --permission-mode";;
              auth) echo '{"loggedIn":{{(loggedIn ? "true" : "false")}},"authMethod":"claude.ai","email":"ana@example.com","subscriptionType":"pro"}';;
            esac
            """.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        settings.Settings.Ai.ClaudeCliPath = path;
        settings.Settings.Ai.ConsentAcceptedUtc = DateTime.UtcNow;
    }

    private AssistantViewModel OpenAssistant(int width, int height, string language = "es-ES", string theme = "Dark",
        string corners = "Square", bool loggedIn = true, string? font = null)
    {
        Open(width, height, language, theme, corners, configure: settings =>
        {
            UseFakeCli(settings, loggedIn);
            settings.Settings.InterfaceFontFamily = font;
        });
        Show(AppPage.Assistant);
        var assistant = _vm.Assistant!;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((!assistant.Cli.IsKnown || assistant.Cli.IsChecking) && DateTime.UtcNow < deadline) Spin(100);
        Spin(300);
        _window.UpdateLayout();
        return assistant;
    }

    /// <summary>Una conversación con todo lo que puede llevar: adjunto, pasos en cada estado, consumo, una revisión
    /// por lotes y una confirmación pendiente.</summary>
    private void SeedConversation(AssistantViewModel assistant, bool requests)
    {
        var question = new AiChatMessage
        {
            Role = AiChatRole.User,
            Text = "Resume la reunión, crea las tareas en el tablero y borra el borrador antiguo.",
            Attachments = [new AiContextAttachment { Title = "Reunión lunes", RelativePath = "Reunión lunes.md", SentChars = 3200, WasTruncated = true }]
        };
        var answer = new AiChatMessage
        {
            Role = AiChatRole.Assistant,
            Text = "## Resumen\n\nSe decidió **lanzar el viernes** con el equipo de `beta`. Quedan dos cosas por cerrar antes: las notas de versión y la revisión de calidad.\n\n- [ ] Preparar notas de versión\n- [x] Revisar QA",
            Activities =
            [
                new AiToolActivity { Tool = "search_notes", Target = "reunión", State = AiToolActivityState.Succeeded },
                new AiToolActivity { Tool = "create_kanban_card", Target = "Preparar notas de versión para el lanzamiento del viernes con el equipo de beta y todo lo que quedó pendiente", State = AiToolActivityState.Succeeded },
                new AiToolActivity { Tool = "read_note", Target = "Proyectos/Notas de versión.md", State = AiToolActivityState.Failed, Error = "La nota ya no existe en el almacén, así que no se ha podido leer." }
            ]
        };
        assistant.Messages.Add(new AiChatMessageViewModel(question));
        var response = new AiChatMessageViewModel(answer) { IsActivitiesExpanded = requests };
        assistant.Messages.Add(response);
        if (!requests) return;

        var review = new AiChangeReview();
        review.Stage(new AiReviewChange
        {
            Kind = AiReviewChangeKind.Edit,
            Activity = new AiToolActivity { Tool = "edit_note", Target = "Informe trimestral", State = AiToolActivityState.Pending },
            FullPath = Path.Combine(_directory, "vault", "Informe trimestral.md"),
            Title = "Informe trimestral con un nombre bastante largo para comprobar que no se recorta al revisarlo",
            WorkspaceName = "vault",
            RelativePath = "Informe trimestral.md",
            OriginalContent = "Objetivos del trimestre.\n\n## Pendiente\n\n- [ ] Cifras\n",
            ProposedContent = "Objetivos del trimestre.\n\n## Pendiente\n\n- [x] Cifras\n- [ ] Notas de versión\n"
        });
        response.Review = new AiChangeReviewViewModel(review);
        response.Review.Items[0].ToggleExpandedCommand.Execute(null);
        response.PendingApproval = new AiApprovalViewModel(new AiApprovalRequest("delete_note",
            LocalizedTextFormatter.Literal("Borrar 3 elementos del almacén"),
            [.. Enumerable.Range(1, 9).Select(i => $"Proyectos/Borrador antiguo {i}.md")],
            LocalizedTextFormatter.Literal("Van a la papelera y se pueden recuperar.")));
    }

    [Theory]
    [InlineData(1320, 820, "Dark", "es-ES", "Square")]
    [InlineData(980, 620, "Dark", "de-DE", "Square")]
    [InlineData(1320, 820, "Light", "es-ES", "Rounded")]
    [InlineData(980, 620, "Light", "fr-FR", "Square")]
    public void Assistant_Captures(int width, int height, string theme, string language, string corners)
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(width, height, language, theme, corners);
        var name = $"asistente-{width}x{height}-{theme.ToLowerInvariant()}-{language}";
        Capture($"{name}-1-vacio");

        SeedConversation(assistant, requests: false);
        Spin(400);
        Capture($"{name}-2-hilo");

        assistant.Messages.Clear();
        SeedConversation(assistant, requests: true);
        Spin(500);
        Capture($"{name}-3-peticiones");
        var scroll = _window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "TranscriptScroll" && s.IsEffectivelyVisible);
        scroll.Offset = scroll.Offset.WithY(Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height - 380));
        Spin(300);
        Capture($"{name}-4-revision");

        assistant.Messages.Clear();
        SeedConversation(assistant, requests: false);
        _vm.NavigateCommand.Execute(AppPage.Notes);
        _vm.ToggleAssistantPanelCommand.Execute(null);
        Spin(600);
        Capture($"{name}-5-panel");

        _vm.ToggleAssistantPanelCommand.Execute(null);
        OpenNote("Informe trimestral");
        Show(AppPage.Assistant);
        Spin(500);
        Capture($"{name}-7-con-nota");
    }

    [Theory]
    [InlineData(1640, 1040, 543, "es-ES", "Dark")]
    [InlineData(1640, 1040, 543, "es-ES", "Dark", "Poppins")]
    [InlineData(1320, 820, 360, "de-DE", "Light")]
    [InlineData(980, 620, 360, "fr-FR", "Dark")]
    public void Assistant_PanelCaptures(int width, int height, int panel, string language, string theme, string? font = null)
    {
        if (OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        var assistant = OpenAssistant(width, height, language, theme, font: font);
        OpenNote("Informe trimestral");
        _vm.ToggleAssistantPanelCommand.Execute(null);
        _vm.AssistantPanelWidth = panel;
        Spin(600);
        var name = $"panel-{width}x{height}-{panel}-{theme.ToLowerInvariant()}-{language}{font}";
        Capture($"{name}-1-vacio");
        SeedConversation(assistant, requests: false);
        Spin(400);
        Capture($"{name}-2-hilo");
    }

    [Theory]
    [InlineData(980, 620, 360, "es-ES")]
    [InlineData(980, 620, 360, "de-DE")]
    [InlineData(1640, 1040, 543, "es-ES")]
    public void AssistantPanel_EverythingStartsAtTheSameEdge(int width, int height, int panel, string language)
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(width, height, language);
        OpenNote("Informe trimestral");
        _vm.ToggleAssistantPanelCommand.Execute(null);
        _vm.AssistantPanelWidth = panel;
        Spin(600);
        _window.UpdateLayout();
        var view = Assert.Single(Shown<EnhancedAssistantPanelView>());
        T Part<T>(string name) where T : Control =>
            view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.IsEffectivelyVisible);

        var box = InWindow(Part<Border>("ComposerSurface"));
        Assert.Equal(16, box.Left - InWindow(view).Left, 1.5);
        Assert.Equal(16, InWindow(view).Right - box.Right, 1.5);
        var title = view.GetVisualDescendants().OfType<TextBlock>()
            .First(text => text.Classes.Contains("page-title") && text.IsEffectivelyVisible);
        Assert.Equal(box.Left, InWindow(title).Left, 1.5);

        // Dos filas a cualquier ancho: dónde y con qué modelo, y debajo el esfuerzo, los iconos y la nota abierta.
        var options = view.GetVisualDescendants().OfType<JustifiedWrapPanel>().Single(row => row.Name == "ComposerOptions");
        var chips = AssistantOptions.Select(name => Assert.Single(Shown<Control>(), c => c.Name == name))
            .Append(Assert.Single(Shown<Button>(), button => button.Command == assistant.AttachActiveNoteCommand)).ToList();
        var rows = chips.Select(InWindow).GroupBy(bounds => Math.Round(bounds.Center.Y)).OrderBy(row => row.Key).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows[0].Count());
        AssertRowsSpan(chips, box);
        foreach (var name in new[] { "AgentTrigger", "PersonaTrigger", "WebAccessToggle" })
            Assert.InRange(InWindow(chips.Single(chip => chip.Name == name)).Width, 1, 48);
        Assert.True(InWindow(options).Bottom <= height, $"{InWindow(options)}");
    }

    [Fact]
    public void Assistant_SetupCaptures()
    {
        if (OperatingSystem.IsWindows()) return;
        OpenAssistant(980, 620, loggedIn: false);
        Capture("asistente-980x620-dark-es-ES-6-sesion");
    }

    private static string[] AssistantOptions => ["AgentTrigger", "PersonaTrigger", "ScopeTrigger", "ModelPicker",
        "EffortTrigger", "WebAccessToggle"];
    private static string[] AssistantActions => ["AttachNoteTrigger", "ComposerHelpTrigger", "SendButton"];

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Assistant_AtTheMinimumWindow_TheBoxHoldsOnlyTheIconActions(string language)
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(980, 620, language);
        // Con una nota abierta: el caso con más ajustes a la vista.
        OpenNote("Informe trimestral");
        Show(AppPage.Assistant);
        SeedConversation(assistant, requests: false);
        Spin(400);
        _window.UpdateLayout();
        var view = Assert.Single(Shown<EnhancedAssistantView>());
        var header = view.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("section-header"));
        Assert.Equal(48, header.Bounds.Height);
        var surface = InWindow(view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "ComposerSurface"));

        var evaluation = Assert.Single(Shown<Button>(), button => button.Command == assistant.OpenEvaluationCommand);
        var actions = AssistantActions.Select(name => (Control)Assert.Single(Shown<Button>(), b => b.Name == name)).Append(evaluation).ToList();
        foreach (var action in actions)
        {
            var bounds = InWindow(action);
            Assert.True(surface.Contains(bounds.TopLeft) && surface.Contains(bounds.BottomRight), $"{action.Name}: {bounds} fuera de {surface}");
        }
        // En una sola línea.
        Assert.Single(actions.Select(action => Math.Round(InWindow(action).Center.Y)).Distinct());

        var options = view.GetVisualDescendants().OfType<JustifiedWrapPanel>().Single(panel => panel.Name == "ComposerOptions");
        var chips = AssistantOptions.Select(name => Assert.Single(Shown<Control>(), c => c.Name == name))
            .Append(Assert.Single(Shown<Button>(), button => button.Command == assistant.AttachActiveNoteCommand));
        foreach (var chip in chips)
        {
            var bounds = InWindow(chip);
            Assert.True(bounds.Top >= surface.Bottom && bounds.Right <= surface.Right + 0.5 && bounds.Bottom <= 620,
                $"{chip.Name}: {bounds}, recuadro {surface}");
        }
        // Dos filas como mucho: no se come el hilo.
        Assert.InRange(options.Bounds.Height, 1, 72);
        AssertRowsSpan(chips.ToList(), surface);
    }

    /// <summary>Cada fila de ajustes empieza y acaba donde el recuadro.</summary>
    private void AssertRowsSpan(List<Control> chips, Rect surface)
    {
        foreach (var row in chips.Select(InWindow).GroupBy(bounds => Math.Round(bounds.Center.Y)))
        {
            Assert.InRange(row.Min(bounds => bounds.Left) - surface.Left, -1, 1);
            Assert.InRange(surface.Right - row.Max(bounds => bounds.Right), -1, 1);
        }
    }

    [Theory]
    [InlineData(1320, 820)]
    [InlineData(1640, 970)]
    public void Assistant_TheSettingsRowIsAsWideAsTheBox(int width, int height)
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(width, height);
        SeedConversation(assistant, requests: false);
        Spin(400);
        _window.UpdateLayout();
        var view = Assert.Single(Shown<EnhancedAssistantView>());
        var surface = InWindow(view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "ComposerSurface"));
        var chips = AssistantOptions.Select(name => Assert.Single(Shown<Control>(), c => c.Name == name)).ToList();
        AssertRowsSpan(chips, surface);
        // Con sitio de sobra, una sola fila.
        Assert.Single(chips.Select(chip => Math.Round(InWindow(chip).Center.Y)).Distinct());
    }

    private List<ICommand> CommandsIn(Visual root) => root.GetVisualDescendants().OfType<Button>()
        .Where(button => button.IsEffectivelyVisible && button.Command is not null)
        .Select(button => button.Command!).Distinct().ToList();

    [Fact]
    public void Assistant_KeepsEveryActionOfTheDefaultScreen()
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(1320, 820);
        SeedConversation(assistant, requests: true);
        Spin(600);
        var enhanced = CommandsIn(Assert.Single(Shown<EnhancedAssistantView>()));

        var reference = new Window { Width = 1072, Height = 780, Content = new AssistantView { DataContext = assistant }, DataContext = _vm };
        reference.Show();
        try
        {
            Spin(600);
            var expected = CommandsIn(reference);
            Assert.True(expected.Count > 10, expected.Count.ToString());
            Assert.Empty(expected.Except(enhanced));
        }
        finally { reference.Close(); }
    }

    [Fact]
    public void Assistant_AConfirmationShowsEveryItem_AndBothAnswers()
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(980, 620);
        SeedConversation(assistant, requests: true);
        Spin(600);
        var message = Shown<EnhancedAssistantMessage>().Last();
        var items = message.FindControl<ItemsControl>("ApprovalItems")!;
        Assert.Equal(9, items.GetVisualDescendants().OfType<TextBlock>().Count(text => text.Text?.Contains("Borrador antiguo") == true));
        // La lista entera a la vista: sin recorte propio, solo el desplazamiento del hilo.
        Assert.Equal("TranscriptScroll", items.FindAncestorOfType<ScrollViewer>()!.Name);
        var approval = assistant.Messages[^1].PendingApproval!;
        var commands = CommandsIn(message);
        Assert.Contains(approval.AllowCommand, commands);
        Assert.Contains(approval.DenyCommand, commands);
    }

    [Fact]
    public void Assistant_ByKeyboard_ReachesEveryControlFromTheTextBox()
    {
        if (OperatingSystem.IsWindows()) return;
        var assistant = OpenAssistant(980, 620);
        assistant.DraftText = "Resume la nota abierta";
        var box = Shown<TextBox>().Single(text => text.Name == "ComposerBox");
        Assert.True(box.Focus(NavigationMethod.Tab));
        var reached = new List<string>();
        for (var i = 0; i < 16; i++)
        {
            Press(Key.Tab);
            if (_window.FocusManager!.GetFocusedElement() is Control { Name: { } name }) reached.Add(name);
            if (reached.LastOrDefault() == "ScopeTrigger") Capture("asistente-foco-980x620");
        }
        Assert.All(AssistantActions.Concat(AssistantOptions), name => Assert.Contains(name, reached));

        // Cada desplegable del compositor recibe el foco al abrirse, y Esc lo cierra y lo devuelve a su chip.
        foreach (var name in new[] { "AgentTrigger", "PersonaTrigger", "ScopeTrigger", "EffortTrigger" })
        {
            var chip = Shown<Button>().Single(button => button.Name == name);
            Assert.True(chip.Focus(NavigationMethod.Tab));
            Press(Key.Enter);
            Assert.True(PickerOpen(assistant), name);
            var inside = Assert.IsAssignableFrom<Control>(_window.FocusManager!.GetFocusedElement());
            Assert.NotSame(chip, inside);
            Assert.NotEqual("ComposerBox", inside.Name);
            if (name == "ScopeTrigger") Capture("asistente-ambito-980x620");
            Press(Key.Escape);
            Assert.False(PickerOpen(assistant), name);
            Assert.Same(chip, _window.FocusManager!.GetFocusedElement());
        }
    }

    private static bool PickerOpen(AssistantViewModel assistant) => assistant.IsScopePickerOpen
        || assistant.IsAgentPickerOpen || assistant.IsPersonaEditorOpen || assistant.IsEffortPickerOpen;

    [Theory]
    [InlineData("Dark", "high-contrast-dark")]
    [InlineData("Light", "high-contrast-light")]
    public void Assistant_HighContrastCaptures(string theme, string customTheme)
    {
        if (OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        Open(980, 620, theme: theme, customTheme: customTheme, configure: settings => UseFakeCli(settings));
        Show(AppPage.Assistant);
        var assistant = _vm.Assistant!;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((!assistant.Cli.IsKnown || assistant.Cli.IsChecking) && DateTime.UtcNow < deadline) Spin(100);
        SeedConversation(assistant, requests: true);
        Spin(600);
        Capture($"asistente-980x620-{customTheme}-3-peticiones");
    }
}
