using System.Globalization;
using Avalonia.Media;
using enki.Localization;

namespace enki.ViewModels;

/// <summary>Fila del desglose por sesión de la tarjeta "SESIONES" del Dashboard: nombre, color (el mismo
/// que pinta el grafo), número de notas y su peso relativo sobre el total del grafo global.</summary>
public sealed class SessionBreakdownItemViewModel
{
    /// <summary>Sesión de la fila, o null para las notas sueltas del almacén.</summary>
    public string? SessionId { get; init; }

    public required string Name { get; init; }
    public required int NoteCount { get; init; }

    /// <summary>0–100: notas de esta sesión sobre el total de notas del grafo.</summary>
    public required double SharePercent { get; init; }

    public required IBrush ColorBrush { get; init; }

    public string NoteCountLabel => Plural.Get("Sessions_NoteCount", NoteCount, NoteCount);

    /// <summary>Convierte el <c>rgba(r,g,b,a)</c> de <c>NodeBrightness.ColorFor</c> en un pincel, para que
    /// el punto de la fila coincida exactamente con el color de los nodos de esa sesión en el grafo.</summary>
    public static IBrush BrushFor(string sessionId, string? explicitColor)
    {
        var rgba = Views.Sessions.SessionGraphRenderer.NodeBrightness.ColorFor(sessionId, explicitColor);
        var parts = rgba.Replace("rgba(", "").Replace(")", "").Split(',');
        return new SolidColorBrush(Color.FromRgb(
            byte.Parse(parts[0], CultureInfo.InvariantCulture),
            byte.Parse(parts[1], CultureInfo.InvariantCulture),
            byte.Parse(parts[2], CultureInfo.InvariantCulture)));
    }
}
