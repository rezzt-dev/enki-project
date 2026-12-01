using System.Globalization;
using enki.Localization;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Un elemento entendido por el intérprete de la captura (FC-03), tal como se enseña en la vista
/// previa. Pulsarlo lo ignora (el texto vuelve al título) o lo vuelve a aplicar. Inmutable: la vista previa
/// lo recrea en cada cambio del borrador y del idioma.</summary>
public sealed class QuickCapturePreviewChip(string key, MaterialIconKind icon, string label, bool isIgnored)
{
    public string Key { get; } = key;
    public MaterialIconKind Icon { get; } = icon;
    public string Label { get; } = label;
    public bool IsIgnored { get; } = isIgnored;

    public string AccessibleName => IsIgnored
        ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["QuickCapture_Preview_ChipIgnored"], Label)
        : string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["QuickCapture_Preview_ChipApplied"], Label);
}
