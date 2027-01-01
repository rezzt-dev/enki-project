using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using enki.Localization;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Los diálogos (fase 7c) en la mejorada: cada uno se abre sobre la ventana real con datos de
/// prueba.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private static void SeedDialogs(string vault)
    {
        SeedKnowledge(vault);
        SeedBoard(3, busy: true)(vault);

        var settings = new SettingsService(Path.Combine(Path.GetDirectoryName(vault)!, "seed-dialogs"));
        settings.Settings.VaultPath = vault;
        var vaultService = new VaultService(settings);

        var reminders = new ReminderService(vaultService);
        reminders.Create("Enviar el informe trimestral con las cifras cerradas", "Con las cifras cerradas y la revisión hecha.",
            DateTime.Today.AddHours(12).ToUniversalTime().AddDays(3), "BellRingOutline", recurrence: PolarRecurrence.Weekly);

        var notifications = new NotificationService(settings, vaultService);
        notifications.Push("Copia creada", "Se ha guardado una copia del almacén.", NotificationSeverity.Success);

        var sessions = new SessionService(vaultService);
        sessions.Create("Viaje a Lisboa");

        var note = vaultService.CreateNote("Borrador", initialContent: "Primer párrafo.");
        vaultService.DeleteNote(note);

        File.WriteAllText(Path.Combine(vault, ".enki", "skills", "Escritura", "Correo.md"),
            "---\nname: Correo\ndescription: Redacta un correo.\n---\n# Correo\n");
    }

    private sealed record DialogCase(string Name, Action Open, Action Close);

    private void Wait(Func<bool> until)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (!until() && DateTime.UtcNow < deadline) Spin(100);
    }

    private IEnumerable<DialogCase> Dialogs()
    {
        // ===== Papelera, etiquetas, archivos y carpetas =====
        yield return new("papelera-vaciar", () => { Show(AppPage.Trash); _vm.Trash!.PendingEmptyTarget = TrashEmptyTarget.Documents; },
            () => _vm.Trash!.PendingEmptyTarget = null);
        yield return new("papelera-eliminar", () => { Show(AppPage.Trash); _vm.Trash!.PendingPermanentDelete = _vm.Trash.Notes[0]; },
            () => _vm.Trash!.PendingPermanentDelete = null);

        yield return new("etiqueta-renombrar", () => { Show(AppPage.TagManager); _vm.TagManager!.RequestRenameCommand.Execute(_vm.TagManager.Items[0]); },
            () => _vm.TagManager!.PendingRename = null);
        yield return new("etiqueta-fusionar", () => { Show(AppPage.TagManager); _vm.TagManager!.IsMergeDialogOpen = true; },
            () => _vm.TagManager!.IsMergeDialogOpen = false);
        yield return new("etiqueta-eliminar", () => { Show(AppPage.TagManager); _vm.TagManager!.RequestDeleteCommand.Execute(_vm.TagManager.Items[0]); },
            () => _vm.TagManager!.PendingDelete = null);

        yield return new("archivo-eliminar", () => { Show(AppPage.Files); _vm.Files!.FilePendingDelete = _vm.Files.Files[0]; },
            () => _vm.Files!.FilePendingDelete = null);
        yield return new("carpeta-eliminar", () => { Show(AppPage.Files); _vm.Files!.FolderPendingDelete = _vm.Files.BrowserItems.OfType<FileFolderCardViewModel>().First(); },
            () => _vm.Files!.FolderPendingDelete = null);
        yield return new("carpetas-crear", () =>
            {
                Show(AppPage.Files);
                var root = Path.Combine(_directory, "vault");
                _vm.Files!.FolderManager.Open(root, root, create: true);
            }, () => _vm.Files!.FolderManager.IsOpen = false);
        yield return new("carpetas-gestionar", () =>
            {
                Show(AppPage.Files);
                var root = Path.Combine(_directory, "vault");
                _vm.Files!.FolderManager.Open(Path.Combine(root, "Proyectos"), root);
            }, () => _vm.Files!.FolderManager.IsOpen = false);

        // ===== Habilidades =====
        yield return new("habilidad-eliminar", () => { Show(AppPage.Skills); _vm.Skills!.PendingDeleteSkill = _vm.Skills.Skills[0]; },
            () => _vm.Skills!.PendingDeleteSkill = null);
        yield return new("habilidad-carpeta-eliminar", () => { Show(AppPage.Skills); _vm.Skills!.PendingDeleteFolder = _vm.Skills.RootFolders[0]; },
            () => _vm.Skills!.PendingDeleteFolder = null);
        yield return new("habilidad-nombre", () =>
            {
                Show(AppPage.Skills);
                _vm.Skills!.NamePrompt = new SkillNamePromptViewModel(LocalizationService.Instance["Skills_NewSkill"],
                    LocalizationService.Instance["Common_Create"], "Escritura");
            }, () => _vm.Skills!.NamePrompt = null);
        yield return new("habilidad-instalar", () => { Show(AppPage.Skills); _vm.Skills!.OpenInstallDialogCommand.Execute(_vm.Skills.Skills[0]); },
            () => _vm.Skills!.InstallDialog = null);
        yield return new("habilidades-sistema", () => { Show(AppPage.Skills); _vm.Skills!.OpenSystemSkillsCommand.Execute(null); },
            () => _vm.Skills!.SystemSkillsDialog = null);
        yield return new("habilidad-conflicto", () => { Show(AppPage.Skills); _vm.Skills!.ImportConflictFileNames = ["Correo.md", "Resumen semanal.md"]; },
            () => _vm.Skills!.ImportConflictFileNames = null);
        yield return new("habilidad-recargar", () =>
            {
                Show(AppPage.Skills);
                _vm.Skills!.EditSkillCommand.Execute(_vm.Skills.Skills[0]);
                Spin(400);
                _vm.Skills.ActiveEditor!.IsReloadConfirmationOpen = true;
            }, () =>
            {
                _vm.Skills!.ActiveEditor!.IsReloadConfirmationOpen = false;
                _vm.Skills.ActiveEditor = null;
            });

        // ===== Hábitos, notificaciones y recordatorios =====
        yield return new("habito-nuevo", () => { Show(AppPage.Habits); _vm.Habits!.NewHabitCommand.Execute(null); _vm.Habits.Editor!.Name = "Leer veinte páginas"; },
            () => _vm.Habits!.Editor = null);
        yield return new("habito-archivar", () =>
            {
                Show(AppPage.Habits);
                if (_vm.Habits!.Habits.Count == 0)
                {
                    _vm.Habits.NewHabitCommand.Execute(null);
                    _vm.Habits.Editor!.Name = "Leer veinte páginas";
                    _vm.Habits.SaveEditorCommand.Execute(null);
                    Spin(300);
                }
                _vm.Habits.RequestArchiveHabitCommand.Execute(_vm.Habits.Habits[0]);
            }, () => _vm.Habits!.HabitPendingArchive = null);
        yield return new("aviso-detalle", () => { Show(AppPage.Notifications); _vm.Notifications!.Detail = _vm.Notifications.Items[0]; },
            () => _vm.Notifications!.Detail = null);
        yield return new("avisos-borrar", () => { Show(AppPage.Notifications); _vm.Notifications!.PendingClearAll = true; },
            () => _vm.Notifications!.PendingClearAll = false);
        yield return new("recordatorio-nuevo", () => { Show(AppPage.Reminders); _vm.Reminders!.OpenCreateEditorCommand.Execute(null); },
            () => _vm.Reminders!.Editor = null);
        yield return new("recordatorio-detalle", () => { Show(AppPage.Reminders); _vm.Reminders!.OpenDetailCommand.Execute(_vm.Reminders.Items[0]); },
            () => _vm.Reminders!.Detail = null);
        yield return new("recordatorios-borrar", () => { Show(AppPage.Reminders); _vm.Reminders!.PendingClearAll = true; },
            () => _vm.Reminders!.PendingClearAll = false);

        // ===== Notas y editor =====
        yield return new("nota-eliminar", () => { Show(AppPage.Notes); _vm.Notes!.RequestDeleteNoteCommand.Execute(_vm.Notes.Notes[0]); },
            () => _vm.Notes!.NotePendingDelete = null);
        yield return new("plantillas", () => { Show(AppPage.Notes); _vm.Notes!.ShowTemplatePickerCommand.Execute(null); },
            () => _vm.Notes!.IsTemplatePickerOpen = false);
        yield return new("plantilla-eliminar", () =>
            {
                Show(AppPage.Notes);
                _vm.Notes!.ShowTemplatePickerCommand.Execute(null);
                Spin(300);
                if (_vm.Notes.Templates.Count == 0) { _vm.Notes.AddSuggestedTemplatesCommand.Execute(null); Spin(400); }
                _vm.Notes.IsTemplatePickerOpen = false;
                _vm.Notes.RequestDeleteTemplateCommand.Execute(_vm.Notes.Templates[0]);
            }, () => { _vm.Notes!.TemplatePendingDelete = null; _vm.Notes.IsTemplatePickerOpen = false; });
        yield return new("editor-eliminar", () => { OpenNote("Informe trimestral"); _vm.Notes!.ActiveEditor!.RequestDeleteCommand.Execute(null); },
            () => _vm.Notes!.ActiveEditor!.IsPendingDelete = false);
        yield return new("historial", OpenHistory,
            () => _vm.Notes!.ActiveEditor!.History.ClosePreviewCommand.Execute(null));
        yield return new("historial-restaurar", () => { OpenHistory(); _vm.Notes!.ActiveEditor!.History.RequestRestoreCommand.Execute(null); },
            () => _vm.Notes!.ActiveEditor!.History.ClosePreviewCommand.Execute(null));
        yield return new("conflicto", () =>
            {
                OpenNote("Informe trimestral");
                _vm.Notes!.ActiveEditor!.IsExternalConflictOpen = true;
            }, () => _vm.Notes!.ActiveEditor!.IsExternalConflictOpen = false);
        yield return new("nota-borrada-fuera", () => { OpenNote("Informe trimestral"); _vm.Notes!.ActiveEditor!.IsExternallyDeleted = true; },
            () => _vm.Notes!.ActiveEditor!.IsExternallyDeleted = false);
        yield return new("adjuntos", () => { OpenNote("Informe trimestral"); _vm.Notes!.ActiveEditor!.IsAttachmentsOpen = true; },
            () => _vm.Notes!.ActiveEditor!.IsAttachmentsOpen = false);

        // ===== Sesiones =====
        yield return new("grafo-filtros", () => { Show(AppPage.Sessions); _vm.Sessions!.IsGraphFilterOpen = true; },
            () => _vm.Sessions!.IsGraphFilterOpen = false);
        yield return new("sesion-nueva", () =>
            {
                Show(AppPage.Sessions);
                _vm.Sessions!.BeginCreateSessionCommand.Execute(null);
                _vm.Sessions.NewSessionName = "Viaje";
                _vm.Sessions.NewSessionIsProtected = true;
                _vm.Sessions.NewSessionPassword = "abc";
            }, () => _vm.Sessions!.IsCreateDialogOpen = false);
        yield return new("sesion-color", () => { Show(AppPage.Sessions); _vm.Sessions!.BeginChangeSessionColorCommand.Execute(Session()); },
            () => _vm.Sessions!.SessionPendingColor = null);
        yield return new("sesion-codigos", () =>
            {
                Show(AppPage.Sessions);
                _vm.Sessions!.PendingRecoveryCodes.Clear();
                foreach (var i in Enumerable.Range(1, 8)) _vm.Sessions.PendingRecoveryCodes.Add($"AB{i}CD-EF{i}GH");
                _vm.Sessions.IsRecoveryCodesDialogOpen = true;
            }, () => _vm.Sessions!.IsRecoveryCodesDialogOpen = false);
        yield return new("sesion-desbloquear", () => { Show(AppPage.Sessions); _vm.Sessions!.SessionPendingUnlock = Session(); },
            () => _vm.Sessions!.SessionPendingUnlock = null);
        yield return new("sesion-olvido", () =>
            {
                Show(AppPage.Sessions);
                _vm.Sessions!.SessionPendingUnlock = Session();
                _vm.Sessions.BeginForgotPasswordCommand.Execute(null);
            }, () => { _vm.Sessions!.SessionPendingUnlock = null; _vm.Sessions.IsForgotPasswordMode = false; });
        yield return new("sesion-eliminar", () => { Show(AppPage.Sessions); _vm.Sessions!.RequestDeleteSessionCommand.Execute(Session()); },
            () => _vm.Sessions!.SessionPendingDelete = null);

        // ===== Ajustes =====
        yield return new("calendario-quitar", () =>
            {
                SettingsPage(SettingsSection.Calendar);
                _vm.Settings!.PendingExternalCalendarRemoval = new ExternalCalendarSubscription { Name = "Festivos del equipo" };
            }, () => _vm.Settings!.PendingExternalCalendarRemoval = null);
        yield return new("perfil-vista-previa", () =>
            {
                SettingsPage(SettingsSection.General);
                _vm.Settings!.PersonalizationPreviewText = "Tema: Oscuro\nSecciones visibles: 12\nDisposición de Inicio: propia";
                _vm.Settings.IsPersonalizationPreviewOpen = true;
            }, () => _vm.Settings!.IsPersonalizationPreviewOpen = false);
        yield return new("widget-vista-previa", () =>
            {
                SettingsPage(SettingsSection.Dashboard);
                _vm.Settings!.OpenDashboardWidgetPreviewCommand.Execute(_vm.Settings.DashboardSections[0].Key);
            }, () => _vm.Settings!.CloseDashboardWidgetPreviewCommand.Execute(null));
        yield return new("diagnostico", () =>
            {
                SettingsPage(SettingsSection.Maintenance);
                _vm.Settings!.PrepareDiagnosticsCommand.Execute(null);
                Wait(() => _vm.Settings.IsDiagnosticsPreviewOpen);
            }, () => _vm.Settings!.CancelDiagnosticsCommand.Execute(null));
        yield return new("restaurar-copia", () => { SettingsPage(SettingsSection.Backups); _vm.Settings!.PendingRestoreBackup = true; },
            () => _vm.Settings!.PendingRestoreBackup = false);
        yield return new("restablecer-ajustes", () => { SettingsPage(SettingsSection.General); _vm.Settings!.PendingResetSettings = true; },
            () => _vm.Settings!.PendingResetSettings = false);
        yield return new("ia-consentimiento", () => { SettingsPage(SettingsSection.Ai); _vm.Settings!.IsAiConsentDialogOpen = true; },
            () => _vm.Settings!.IsAiConsentDialogOpen = false);
        yield return new("ia-borrar-historial", () => { SettingsPage(SettingsSection.Ai); _vm.Settings!.IsClearAiHistoryConfirmOpen = true; },
            () => _vm.Settings!.IsClearAiHistoryConfirmOpen = false);

        // ===== Asistente =====
        yield return new("asistente-evaluacion", () => { Show(AppPage.Assistant); _vm.Assistant!.IsEvaluationOpen = true; },
            () => _vm.Assistant!.IsEvaluationOpen = false);
        yield return new("asistente-eliminar-chat", () =>
            {
                Show(AppPage.Assistant);
                _vm.Assistant!.PendingDeleteSession = new AiChatSessionItemViewModel(
                    new AiChatSession { Title = "Resumen de la reunión del lunes" });
            }, () => _vm.Assistant!.PendingDeleteSession = null);
        yield return new("asistente-revertir", () =>
            {
                Show(AppPage.Assistant);
                _vm.Assistant!.PendingRevertMessage = new AiChatMessageViewModel(new AiChatMessage { Role = AiChatRole.Assistant, Text = "Hecho." });
            }, () => _vm.Assistant!.PendingRevertMessage = null);
        yield return new("asistente-enviar", () => { Show(AppPage.Assistant); _vm.Assistant!.IsConfirmSendOpen = true; },
            () => _vm.Assistant!.IsConfirmSendOpen = false);
        yield return new("asistente-anadir", () => { Show(AppPage.Assistant); _vm.Assistant!.IsAppendPreviewOpen = true; },
            () => _vm.Assistant!.IsAppendPreviewOpen = false);
        yield return new("agente-nuevo", () => { Show(AppPage.Assistant); _vm.Assistant!.NewAgentCommand.Execute(null); },
            () => _vm.Assistant!.IsAgentEditorOpen = false);
        yield return new("agente-eliminar", () =>
            {
                Show(AppPage.Assistant);
                _vm.Assistant!.PendingDeleteAgent = new AiAgentItemViewModel(new AiAgent { Name = "Revisor de actas" }, 2);
            }, () => _vm.Assistant!.PendingDeleteAgent = null);

        // ===== Calendario =====
        yield return new("evento-nuevo", () => { Show(AppPage.Calendar); _vm.Calendar!.OpenQuickCreateForReferenceDateCommand.Execute(null); },
            () => _vm.Calendar!.QuickCreate = null);
        yield return new("hoy", () => { Show(AppPage.Calendar); _vm.Calendar!.OpenTodayPopoverCommand.Execute(null); },
            () => _vm.Calendar!.IsTodayPopoverOpen = false);
        yield return new("evento-eliminar", () =>
            {
                Show(AppPage.Calendar);
                _vm.Calendar!.ItemPendingDelete = _vm.Calendar.Days.SelectMany(day => day.Items).First();
            }, () => _vm.Calendar!.ItemPendingDelete = null);

        // ===== Tareas de Polar =====
        yield return new("lista-nueva", () => { Tasks(); _vm.Kanban!.TaskManagement.OpenCreateListCommand.Execute(null); },
            () => _vm.Kanban!.TaskManagement.ListEditor = null);
        yield return new("lista-eliminar", () => { Tasks(); _vm.Kanban!.TaskManagement.RequestDeleteListCommand.Execute(_vm.Kanban.TaskManagement.Lists[0]); },
            () => _vm.Kanban!.TaskManagement.ListPendingDelete = null);
        yield return new("tarea-nueva", () => { Tasks(); _vm.Kanban!.TaskManagement.OpenCreateTaskCommand.Execute(null); },
            () => _vm.Kanban!.TaskManagement.TaskEditor = null);
        yield return new("tarea-detalle", () => { Tasks(); _vm.Kanban!.TaskManagement.OpenTaskDetailCommand.Execute(_vm.Kanban.TaskManagement.PendingTaskRows[0]); },
            () => _vm.Kanban!.TaskManagement.TaskDetail = null);
        yield return new("tarea-eliminar", () => { Tasks(); _vm.Kanban!.TaskManagement.RequestDeleteTaskCommand.Execute(_vm.Kanban.TaskManagement.PendingTaskRows[0]); },
            () => _vm.Kanban!.TaskManagement.TaskPendingDelete = null);

        // ===== Kanban =====
        yield return new("tarjeta-nueva", () => { Board(); _vm.Kanban!.OpenEditCardCommand.Execute(Card()); },
            () => _vm.Kanban!.CardEditor = null);
        yield return new("tarjeta-detalle", () => { Board(); _vm.Kanban!.OpenCardDetailCommand.Execute(Card()); },
            () => _vm.Kanban!.CardDetail = null);
        yield return new("archivadas", () => { Board(); _vm.Kanban!.IsArchiveOpen = true; },
            () => _vm.Kanban!.IsArchiveOpen = false);
        yield return new("archivar-completadas", () => { Board(); _vm.Kanban!.IsArchiveAllPending = true; },
            () => _vm.Kanban!.IsArchiveAllPending = false);
        yield return new("tarjeta-eliminar", () => { Board(); _vm.Kanban!.RequestDeleteCardCommand.Execute(Card()); },
            () => _vm.Kanban!.CardPendingDelete = null);
        yield return new("movimiento-bloqueado", () =>
            {
                Board();
                _vm.Kanban!.PendingBlockedMove = new BlockedMoveRequest(Card(), _vm.Kanban.Columns[2], null, ["Tarjeta 2", "En marcha"]);
            }, () => _vm.Kanban!.PendingBlockedMove = null);
        yield return new("columna-eliminar", () => { Board(); _vm.Kanban!.AddColumnCommand.Execute(null); Spin(300); _vm.Kanban.RequestDeleteColumnCommand.Execute(_vm.Kanban.Columns[^1]); },
            () => _vm.Kanban!.ColumnPendingDelete = null);
        yield return new("tablero-nombre", () => { Board(); _vm.Kanban!.IsBoardNameEditorOpen = true; },
            () => _vm.Kanban!.IsBoardNameEditorOpen = false);
        yield return new("tablero-eliminar", () => { Board(); _vm.Kanban!.IsBoardDeletePending = true; },
            () => _vm.Kanban!.IsBoardDeletePending = false);
        yield return new("tarjeta-mover", () => { Board(); _vm.Kanban!.IsMoveCardOpen = true; },
            () => _vm.Kanban!.IsMoveCardOpen = false);
        yield return new("tablero-sin-guardar", () => { Board(); _vm.Kanban!.IsBoardSwitchPending = true; },
            () => _vm.Kanban!.IsBoardSwitchPending = false);
    }

    private SessionListItemViewModel Session() => _vm.Sessions!.Sessions.First(session => session.Name == "Viaje a Lisboa");

    private KanbanCardViewModel Card() => _vm.Kanban!.Columns[0].Cards[0];

    private void Board()
    {
        Show(AppPage.Kanban);
        _vm.Kanban!.IsTaskManagementUnlocked = true;
    }

    private void Tasks()
    {
        Board();
        _vm.Kanban!.SetDisplayModeCommand.Execute(nameof(KanbanDisplayMode.TaskManagement));
        var tasks = _vm.Kanban.TaskManagement;
        tasks.SelectListCommand.Execute(tasks.Lists[0]);
        Spin(300);
    }

    private void OpenHistory()
    {
        OpenNote("Informe trimestral");
        var editor = _vm.Notes!.ActiveEditor!;
        var text = Assert.Single(Shown<EditorView>()).FindControl<AvaloniaEdit.TextEditor>("Editor")!;
        if (editor.History.Items.Count == 0)
        {
            text.Document.Insert(0, "Primera revisión.\n");
            editor.SaveNowCommand.Execute(null);
            Spin(300);
            text.Document.Insert(0, "Segunda revisión.\n");
            editor.SaveNowCommand.Execute(null);
            Spin(300);
            editor.History.Reload();
            Wait(() => editor.History.Items.Count > 0);
        }
        editor.History.OpenPreviewCommand.Execute(editor.History.Items[^1]);
        Spin(300);
    }

    // La de Ajustes de siempre sirve a los dos diseños.
    private void SettingsPage(SettingsSection section)
    {
        if (_vm.CurrentPage is not SettingsViewModel) _vm.OpenSettingsCommand.Execute(null);
        _vm.Settings!.SelectSectionCommand.Execute(section);
        Spin(350);
        _window!.UpdateLayout();
    }

    private List<Border> Cards() => Shown<Border>().Where(border => border.Classes.Contains("modal-card")).ToList();

    [Theory]
    [InlineData("es-ES", "Dark")]
    [InlineData("de-DE", "Light")]
    [InlineData("fr-FR", "Dark")]
    public void Dialogs_Captures(string language, string theme)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        CaptureDialogs(InterfaceDesign.Enhanced, language, theme, "dialogo");
    }

    // La predeterminada no cambia: las mismas capturas, antes y después, se comparan píxel a píxel.
    [Theory]
    [InlineData("es-ES", "Dark")]
    [InlineData("de-DE", "Light")]
    public void Dialogs_DefaultCaptures(string language, string theme)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        CaptureDialogs(InterfaceDesign.Default, language, theme, "predeterminada");
    }

    private void CaptureDialogs(InterfaceDesign design, string language, string theme, string prefix)
    {
        OpenDialogs(design, language, theme);
        var failures = new List<string>();
        foreach (var dialog in Dialogs())
        {
            try
            {
                dialog.Open();
                Spin(350);
                _window.UpdateLayout();
                Capture($"{prefix}-{language}-{dialog.Name}");
                if (Cards().Count != 1) failures.Add($"{dialog.Name}: {Cards().Count} diálogos");
                dialog.Close();
                Spin(200);
            }
            catch (Exception error)
            {
                failures.Add($"{dialog.Name}: {error.GetType().Name} {error.Message}\n{error.StackTrace}");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>Dejan algo sin decidir o solo se ven una vez: no se cierran con <c>Esc</c>.</summary>
    private static readonly string[] MustChoose = ["nota-borrada-fuera"];

    /// <summary>Especificación 4.3 y 6.3 en cada diálogo a 980 × 620: cabe en la ventana, sus botones no se salen,
    /// hay como mucho una acción rellena, el foco empieza en una que no cambia nada y <c>Esc</c> cancela.</summary>
    [Theory]
    [InlineData("es-ES", "Dark")]
    [InlineData("de-DE", "Light")]
    [InlineData("fr-FR", "Dark")]
    public void Dialogs_FollowTheRules(string language, string theme)
    {
        OpenDialogs(InterfaceDesign.Enhanced, language, theme);
        var failures = new List<string>();
        foreach (var dialog in Dialogs())
        {
            dialog.Open();
            Spin(350);
            _window!.UpdateLayout();
            var cards = Cards();
            if (cards.Count != 1)
            {
                failures.Add($"{dialog.Name}: {cards.Count} diálogos");
                dialog.Close();
                Spin(200);
                continue;
            }

            var card = cards[0];
            var bounds = InWindow(card);
            if (bounds.Left < -0.5 || bounds.Top < -0.5 || bounds.Right > 980.5 || bounds.Bottom > 620.5)
                failures.Add($"{dialog.Name}: no cabe ({bounds})");

            var buttons = card.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.Bounds.Width > 0).ToList();
            failures.AddRange(buttons.Where(button => InWindow(button).Left < bounds.Left - 0.5 || InWindow(button).Right > bounds.Right + 0.5)
                .Select(button => $"{dialog.Name}: un botón se sale ({InWindow(button)} en {bounds})"));

            var filled = buttons.Where(button => button.IsEffectivelyEnabled && IsFilled(button)).ToList();
            if (filled.Count > 1) failures.Add($"{dialog.Name}: {filled.Count} acciones rellenas");

            if (Focused is not Visual focused || !(ReferenceEquals(focused, card) || card.IsVisualAncestorOf(focused)))
                failures.Add($"{dialog.Name}: el foco está fuera ({Focused?.GetType().Name})");
            else if (focused is Button target && IsFilled(target))
                failures.Add($"{dialog.Name}: el foco está en la acción rellena");

            // Restaurar es un segundo paso del historial: el primer Esc vuelve y el segundo cierra.
            for (var press = dialog.Name == "historial-restaurar" ? 2 : 1; press > 0; press--)
            {
                _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Spin(250);
            }
            // Con lo escrito en «habito-nuevo», el primer Esc pregunta antes de descartarlo.
            if (Shown<DiscardChangesCard>().SingleOrDefault() is { } prompt) Click(prompt.DiscardButton);
            var closed = Cards().Count == 0;
            if (closed == MustChoose.Contains(dialog.Name))
                failures.Add($"{dialog.Name}: Esc {(closed ? "lo cierra" : "no lo cierra")}");

            dialog.Close();
            Spin(200);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private bool IsFilled(Button button)
    {
        var background = (button.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault()?.Background
            as ISolidColorBrush)?.Color;
        return new[] { "TextPrimaryBrush", "DangerBrush" }.Any(key =>
            Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out var value)
            && value is ISolidColorBrush brush && brush.Color == background);
    }

    private void OpenDialogs(InterfaceDesign design, string language, string theme) =>
        Open(980, 620, language, theme, configure: settings =>
            {
                settings.Settings.Ai.ConsentAcceptedUtc = DateTime.UtcNow;
                settings.Settings.SkillSystemIntegrationEnabled = true;
                settings.Settings.KanbanMultipleBoardsEnabled = design == InterfaceDesign.Enhanced;
            }, seed: SeedDialogs, design: design);
}
