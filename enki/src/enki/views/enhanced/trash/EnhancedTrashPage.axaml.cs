using System;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using enki.Localization;

namespace enki.Views;

/// <summary>Cabecera y grupos de la Papelera en la interfaz mejorada.</summary>
public partial class EnhancedTrashPage : UserControl
{
    /// <summary>La fecha del margen. Al cambiar de idioma la Papelera recrea sus filas.</summary>
    public static readonly IValueConverter MarginDate = new FuncValueConverter<DateTime?, string>(
        utc => utc is { } value ? RelativeTimeFormatter.FormatMargin(value) : string.Empty);

    public EnhancedTrashPage()
    {
        InitializeComponent();
        EnhancedLayout.FollowWidth(Bar, narrow: 700, tight: 560);
    }
}
