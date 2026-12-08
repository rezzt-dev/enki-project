using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace enki.Services;

/// <summary>Forma de las esquinas de la interfaz. Es independiente de la paleta: cambiar uno no toca el otro.</summary>
public enum CornerStyle
{
    /// <summary>Diseño original (brutalismo editorial suizo): todos los radios valen 0. Valor predeterminado.</summary>
    Square,
    /// <summary>Esquinas redondeadas sobre la escala 10 / 15 / 20. Nunca produce cápsulas.</summary>
    Rounded,
}

/// <summary>Aplica la forma de la interfaz escribiendo los tokens de radio (<c>styles/Shape.axaml</c>) en
/// <c>Application.Resources</c> — la misma técnica que <see cref="ThemeRegistry"/> usa con los colores y
/// <see cref="MotionService"/> con el movimiento. Todo estilo y vista lee los tokens con
/// <c>{DynamicResource}</c>, así que el cambio llega a ventanas, popups y diálogos ya abiertos sin
/// reiniciar y sin animar elemento a elemento.</summary>
public static class ShapeService
{
    /// <summary>Escala del modo Redondeado: base 8, con una variación más pequeña (5) y otra mayor (12).
    /// Se mantiene baja a propósito: con radios mayores los controles de 24 a 34 de alto acababan en cápsula.</summary>
    public const double Base = 8;
    public const double Small = 5;
    public const double Large = 12;

    /// <summary>Clave de cada token y su valor en cada modo. El modo Cuadrado coincide con los valores por
    /// defecto de <c>styles/Shape.axaml</c>.</summary>
    internal static readonly IReadOnlyDictionary<string, (CornerRadius Square, CornerRadius Rounded)> Tokens =
        new Dictionary<string, (CornerRadius, CornerRadius)>
        {
            ["RadiusNone"] = (new CornerRadius(0), new CornerRadius(0)),
            ["RadiusControlS"] = (new CornerRadius(0), new CornerRadius(Small)),
            ["RadiusControl"] = (new CornerRadius(0), new CornerRadius(Base)),
            ["RadiusSurface"] = (new CornerRadius(0), new CornerRadius(Base)),
            ["RadiusSurfaceL"] = (new CornerRadius(0), new CornerRadius(Large)),
            // Casilla de Fluent de 20: en Cuadrado conserva el 3 de fábrica; en Redondeado usa la escala S.
            ["RadiusFluentGlyph"] = (new CornerRadius(3), new CornerRadius(Small)),
            // Derivados: mismos valores, solo en algunas esquinas (ver Shape.axaml).
            ["RadiusControlSTop"] = (new CornerRadius(0), new CornerRadius(Small, Small, 0, 0)),
            ["RadiusControlStart"] = (new CornerRadius(0), new CornerRadius(Base, 0, 0, Base)),
            ["RadiusControlEnd"] = (new CornerRadius(0), new CornerRadius(0, Base, Base, 0)),
            ["RadiusControlAccentRow"] = (new CornerRadius(0), new CornerRadius(0, Base, Base, 0)),
        };

    /// <summary>Claves de Fluent que gobiernan el radio de los controles que no tienen estilo propio en
    /// <c>Styles.axaml</c> (tooltips, desplegables, flyouts, deslizadores…). En modo Cuadrado se quitan y
    /// Fluent conserva sus valores de siempre, así que ese modo sigue idéntico al diseño original; en
    /// Redondeado se sustituyen por tokens de la escala.</summary>
    private static readonly (string Key, string Token)[] FluentOverrides =
    {
        ("ControlCornerRadius", "RadiusControlS"),
        ("OverlayCornerRadius", "RadiusSurface"),
    };

    public static CornerStyle Current { get; private set; } = CornerStyle.Square;

    /// <summary>Se dispara tras aplicar una forma. Lo usan los elementos que se dibujan a mano (fondos del
    /// editor Markdown) y no leen recursos: tienen que repintarse cuando cambia.</summary>
    public static event Action? Changed;

    /// <summary>Radio de una esquina para un token, en el modo activo; para dibujar con geometrías directas.</summary>
    public static double CurrentRadius(string token) => GetRadius(token, Current).TopLeft;

    /// <summary>Interpreta el valor guardado en los ajustes; cualquier valor desconocido vuelve al predeterminado.</summary>
    public static CornerStyle Parse(string? value) =>
        Enum.TryParse<CornerStyle>(value, ignoreCase: true, out var style) && Enum.IsDefined(style)
            ? style
            : CornerStyle.Square;

    public static CornerRadius GetRadius(string token, CornerStyle style) =>
        Tokens.TryGetValue(token, out var pair)
            ? (style == CornerStyle.Rounded ? pair.Rounded : pair.Square)
            : new CornerRadius(0);

    public static void Apply(CornerStyle style)
    {
        Current = style;
        if (Application.Current is not { } app) return;
        foreach (var (key, pair) in Tokens)
            app.Resources[key] = style == CornerStyle.Rounded ? pair.Rounded : pair.Square;
        foreach (var (key, token) in FluentOverrides)
        {
            if (style == CornerStyle.Rounded) app.Resources[key] = Tokens[token].Rounded;
            else app.Resources.Remove(key);
        }
        Changed?.Invoke();
    }

    /// <summary>Enlaza el radio de una esquina creada desde código (editor Markdown, bloques del asistente)
    /// a un token, para que siga el cambio de forma en caliente igual que las vistas con <c>DynamicResource</c>.</summary>
    public static void BindRadius(Border border, string token) =>
        border.Bind(Border.CornerRadiusProperty, border.GetResourceObservable(token));

    /// <summary>Variante encadenable de <see cref="BindRadius"/> para usarla justo tras un inicializador.</summary>
    public static T WithRadius<T>(this T border, string token) where T : Border
    {
        BindRadius(border, token);
        return border;
    }
}
