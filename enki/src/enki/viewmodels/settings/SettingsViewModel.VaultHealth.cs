using enki.Services;

namespace enki.ViewModels;

/// <summary>Ajustes › Mantenimiento › Salud del vault (FC-07). El informe vive en su propio viewmodel; Ajustes
/// solo lo aloja, lo crea al primer uso y lo reinicia al cambiar de vault o de idioma.</summary>
public sealed partial class SettingsViewModel
{
    private VaultHealthViewModel? _vaultHealth;

    public VaultHealthViewModel VaultHealth => _vaultHealth ??= new VaultHealthViewModel(
        new VaultHealthService(_vaultService), _vaultService, _vaultSettingsService, _noteTemplateService, _notificationService);
}
