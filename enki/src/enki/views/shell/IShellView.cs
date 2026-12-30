using Avalonia.Media;

namespace enki.Views;

/// <summary>Lo que la ventana le pide a la shell, sea la predeterminada (<see cref="ShellView"/>) o la de la
/// interfaz mejorada.</summary>
public interface IShellView
{
    /// <summary>Pinta la marca en la cabecera de la barra lateral.</summary>
    void SetBrandIcon(IImage? logo);

    /// <summary>Construye la vista de una sección sin mostrarla.</summary>
    void Preload(object page);

    /// <summary>Suelta las vistas de las secciones y las suscripciones al ViewModel antes de retirar la shell.
    /// El estado vive en los ViewModels, así que la shell que la sustituye lo recupera.</summary>
    void Release();
}
