using System;
using System.Collections.Generic;
using Avalonia.Controls;
using enki.Services;

namespace enki.Views;

/// <summary>Único punto que elige qué vista se construye según el diseño activo, para que las vistas no lleven
/// condicionales de diseño. La predeterminada es la de siempre; la mejorada declara aquí sus variantes propias
/// (<c>views/enhanced/</c>), que usan los mismos ViewModels.</summary>
public static class DesignViews
{
    /// <summary>Variantes de la mejorada. La clave es lo que sustituyen: el ViewModel de una sección (la busca
    /// <see cref="SectionHost"/>) o el tipo de la vista predeterminada que se crea desde código.</summary>
    private static readonly Dictionary<Type, Func<Control>> Variants = new()
    {
        [typeof(ShellView)] = () => new EnhancedShellView(),
        [typeof(TitleBarView)] = () => new EnhancedTitleBarView(),
        [typeof(EditorView)] = () => new EnhancedEditorView(),
        [typeof(EditorTabStripView)] = () => new EnhancedEditorTabStripView(),
        [typeof(FullNotesView)] = () => new EnhancedFullNotesView(),
        [typeof(FilesBrowserView)] = () => new EnhancedFilesBrowserView(),
        [typeof(SkillsBrowserView)] = () => new EnhancedSkillsBrowserView(),
        [typeof(SkillDetailView)] = () => new EnhancedSkillDetailView(),
        [typeof(SkillEditorView)] = () => new EnhancedSkillEditorView(),
        [typeof(enki.ViewModels.CalendarViewModel)] = () => new EnhancedCalendarView(),
        [typeof(enki.ViewModels.KanbanViewModel)] = () => new EnhancedKanbanView(),
        [typeof(enki.ViewModels.SessionsViewModel)] = () => new EnhancedSessionsView(),
        [typeof(enki.ViewModels.TagManagerViewModel)] = () => new EnhancedTagManagerView(),
        [typeof(enki.ViewModels.DashboardViewModel)] = () => new EnhancedDashboardView(),
        [typeof(enki.ViewModels.RemindersViewModel)] = () => new EnhancedRemindersView(),
        [typeof(enki.ViewModels.HabitsViewModel)] = () => new EnhancedHabitsView(),
        [typeof(enki.ViewModels.StatisticsViewModel)] = () => new EnhancedStatisticsView(),
        [typeof(enki.ViewModels.NotificationsViewModel)] = () => new EnhancedNotificationsView(),
        [typeof(enki.ViewModels.TrashViewModel)] = () => new EnhancedTrashView(),
        [typeof(enki.ViewModels.AssistantViewModel)] = () => new EnhancedAssistantView(),
        [typeof(enki.ViewModels.SettingsViewModel)] = () => new EnhancedSettingsView(),
        [typeof(AssistantPanelView)] = () => new EnhancedAssistantPanelView(),
        [typeof(LanguageSetupView)] = () => new EnhancedLanguageSetupView(),
        [typeof(VaultSetupView)] = () => new EnhancedVaultSetupView(),
        [typeof(QuickCaptureWindow)] = () => new EnhancedCaptureWindowView()
    };

    /// <summary>Variantes que añaden las pruebas; ganan a las propias y se pueden vaciar sin perderlas.</summary>
    internal static readonly Dictionary<Type, Func<Control>> Enhanced = [];

    /// <summary>Crea la variante mejorada de <paramref name="key"/>; <c>null</c> si el diseño activo es el
    /// predeterminado o esa pantalla todavía no tiene la suya.</summary>
    public static Control? CreateEnhanced(Type key) =>
        InterfaceDesignService.Current == InterfaceDesign.Enhanced
        && (Enhanced.TryGetValue(key, out var create) || Variants.TryGetValue(key, out create))
            ? create()
            : null;
}
