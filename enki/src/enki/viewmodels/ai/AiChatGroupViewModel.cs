using System.Collections.Generic;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Grupo del historial: fijadas, conversaciones del vault o de una misma sesión, un tramo de fecha o, aparte,
/// las antiguas que aún no tienen vault asignado.</summary>
public sealed record AiChatGroupViewModel(string Title, IReadOnlyList<AiChatSessionItemViewModel> Chats, bool IsUnassigned = false,
    MaterialIconKind? Icon = null)
{
    public bool HasIcon => Icon is not null;
    public MaterialIconKind IconKind => Icon ?? MaterialIconKind.ForumOutline;
    public string CountLabel => Chats.Count.ToString(enki.Localization.LocalizationService.Instance.CurrentCulture);
}
