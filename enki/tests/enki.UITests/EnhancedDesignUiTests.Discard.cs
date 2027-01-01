using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Headless;
using Avalonia.VisualTree;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary><c>Esc</c> en los editores, en los dos diseños: sin cambios cierra; con cambios pregunta antes de
/// descartarlos.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private sealed record EditorCase(string Name, Action Open, Func<IEditorDraft?> Draft, Action Type, bool ClosesByDefault);

    private EditorCase[] Editors() =>
    [
        new("tarjeta-nueva", () => { Board(); _vm.Kanban!.OpenCreateCardCommand.Execute(_vm.Kanban.Columns[0]); },
            () => _vm.Kanban!.CardEditor, () => _vm.Kanban!.CardEditor!.Title = "Nueva", true),
        new("tarjeta-editar", () => { Board(); _vm.Kanban!.OpenEditCardCommand.Execute(Card()); },
            () => _vm.Kanban!.CardEditor, () => _vm.Kanban!.CardEditor!.Description = "Otra descripción", true),
        new("lista", () => { Tasks(); _vm.Kanban!.TaskManagement.OpenCreateListCommand.Execute(null); },
            () => _vm.Kanban!.TaskManagement.ListEditor, () => _vm.Kanban!.TaskManagement.ListEditor!.Title = "Compras", true),
        new("tarea", () => { Tasks(); _vm.Kanban!.TaskManagement.OpenCreateTaskCommand.Execute(null); },
            () => _vm.Kanban!.TaskManagement.TaskEditor, () => _vm.Kanban!.TaskManagement.TaskEditor!.Title = "Llamar", true),
        new("evento", () => { Show(AppPage.Calendar); _vm.Calendar!.OpenQuickCreateForReferenceDateCommand.Execute(null); },
            () => _vm.Calendar!.QuickCreate, () => _vm.Calendar!.QuickCreate!.Title = "Reunión", true),
        new("recordatorio", () => { Show(AppPage.Reminders); _vm.Reminders!.OpenCreateEditorCommand.Execute(null); },
            () => _vm.Reminders!.Editor, () => _vm.Reminders!.Editor!.Title = "Avisar", false),
        new("habito", () => { Show(AppPage.Habits); _vm.Habits!.NewHabitCommand.Execute(null); },
            () => _vm.Habits!.Editor, () => _vm.Habits!.Editor!.Name = "Leer", false),
        new("agente", () => { Show(AppPage.Assistant); _vm.Assistant!.NewAgentCommand.Execute(null); },
            () => _vm.Assistant!.IsAgentEditorOpen ? _vm.Assistant : null, () => _vm.Assistant!.AgentEditorName = "Revisor", false),
    ];

    private void Escape()
    {
        _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Spin(300);
    }

    private void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Spin(300);
    }

    [Theory]
    [InlineData(InterfaceDesign.Enhanced)]
    [InlineData(InterfaceDesign.Default)]
    public void Escape_OnAnEditorWithChanges_AsksBeforeDiscarding(InterfaceDesign design)
    {
        OpenDialogs(design, "es-ES", "Dark");
        foreach (var editor in Editors())
        {
            var closes = design == InterfaceDesign.Enhanced || editor.ClosesByDefault;

            editor.Open();
            Spin(350);
            Assert.True(editor.Draft() is { HasUnsavedChanges: false }, $"{editor.Name}: recién abierto y ya con cambios");
            Escape();
            Assert.True(editor.Draft() is null == closes, $"{editor.Name}: Esc sin cambios");
            Assert.Empty(Shown<DiscardChangesCard>());
            if (!closes) continue;

            editor.Open();
            Spin(350);
            editor.Type();
            var draft = editor.Draft();
            Escape();
            Assert.True(Shown<DiscardChangesCard>().Count() == 1, $"{editor.Name}: no pregunta");
            var prompt = Shown<DiscardChangesCard>().Single();
            Capture($"descartar-{design}-{editor.Name}");
            Assert.Same(draft, editor.Draft());
            Assert.Same(prompt.KeepButton, Focused);
            Assert.NotNull(prompt.Background);

            // El segundo Esc sigue editando, sin perder nada.
            Escape();
            Assert.Empty(Shown<DiscardChangesCard>());
            Assert.Same(draft, editor.Draft());
            Assert.True(draft!.HasUnsavedChanges);

            Escape();
            Click(Shown<DiscardChangesCard>().Single().DiscardButton);
            Assert.True(editor.Draft() is null, $"{editor.Name}: «Descartar» no cierra");
            Assert.Empty(Shown<DiscardChangesCard>());
        }
    }

    [Fact]
    public void Default_RemovingAnExternalCalendar_OpensItsDialog()
    {
        OpenDialogs(InterfaceDesign.Default, "es-ES", "Dark");
        SettingsPage(SettingsSection.Calendar);
        _vm.Settings!.PendingExternalCalendarRemoval = new ExternalCalendarSubscription { Name = "Festivos" };
        Spin(350);

        Assert.Single(Cards());
        _vm.Settings.CancelExternalCalendarRemovalCommand.Execute(null);
        Spin(200);
        Assert.Empty(Cards());
    }
}
