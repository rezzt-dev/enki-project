using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Panel de la rejilla del Dashboard: N columnas de igual ancho y tantas filas como haga falta,
/// donde cada hijo declara su celda y su tamaño con las adjuntas <c>Grid.Row</c>/<c>Grid.Column</c>/
/// <c>Grid.RowSpan</c>/<c>Grid.ColumnSpan</c> de siempre.
///
/// Sustituye al <c>Grid ColumnDefinitions="*,*,*,*,*,*" RowDefinitions="Auto,…"</c> escrito a mano que
/// tenían <c>DashboardView.axaml</c> y la vista previa de Ajustes, por tres motivos que el Grid no podía
/// dar una vez la organización pasó a ser configurable de verdad:
///
/// - El número de columnas y de filas ahora lo elige el usuario. Un <c>Grid</c> necesita sus
///   <c>ColumnDefinitions</c> en XAML (o reconstruirlas a mano desde code-behind en cada cambio); aquí es
///   una propiedad más, <see cref="Columns"/>, que se enlaza al ajuste del vault.
/// - Las filas se miden por su contenido igual que <c>Auto</c>, pero un hijo con <c>RowSpan &gt; 1</c>
///   solo engorda la última fila que ocupa, así que una ficha alta nunca estira las filas de sus vecinas.
/// - Con <see cref="RowHeight"/> las filas pasan a medir todas exactamente lo mismo, que es lo que
///   necesita el editor de Ajustes: superpone dos de estos paneles (celdas vacías debajo, fichas encima)
///   y solo cuadran al píxel si la altura de fila no depende del contenido de cada capa. El Dashboard
///   real lo deja a 0 y cada fila se ajusta a lo suyo.
///
/// Reutiliza a propósito las adjuntas de <c>Grid</c> en vez de declarar unas propias: los
/// <c>ItemContainerTheme</c> que ya posicionaban los <c>ContentPresenter</c> siguen valiendo tal cual, y
/// cualquier ficha suelta escrita en XAML se coloca con la sintaxis que cualquiera espera.</summary>
public sealed class DashboardGridPanel : Panel
{
    /// <summary>Número de columnas de igual ancho. Se recorta a 1 como mínimo.</summary>
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<DashboardGridPanel, int>(nameof(Columns), 6);

    /// <summary>Número mínimo de filas a reservar. El panel siempre pinta al menos tantas como necesiten
    /// sus hijos; esto solo fuerza filas vacías de más — el editor de Ajustes las necesita para poder
    /// soltar una ficha en una fila todavía vacía, el Dashboard real lo deja a 0.</summary>
    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<DashboardGridPanel, int>(nameof(Rows));

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(ColumnSpacing));

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(RowSpacing));

    /// <summary>Alto mínimo de cada fila. En el editor mantiene visibles las celdas vacías (sin esto, una
    /// fila sin fichas mediría 0 y no habría dónde soltar).</summary>
    public static readonly StyledProperty<double> MinRowHeightProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(MinRowHeight));

    /// <summary>Alto fijo de fila, en píxeles. Con 0 (lo normal) cada fila se mide por su contenido.</summary>
    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(RowHeight));

    /// <summary>Reparte exactamente el alto disponible entre las filas, en vez de medirlas por contenido y
    /// crecer hacia abajo. Es el modo del Dashboard real: la rejilla ocupa el alto visible y cada sección
    /// se adapta a la celda que le toque. El editor de Ajustes lo deja a false. Sin efecto si
    /// <see cref="RowHeight"/> fija la altura.</summary>
    public static readonly StyledProperty<bool> FillHeightProperty =
        AvaloniaProperty.Register<DashboardGridPanel, bool>(nameof(FillHeight));

    /// <summary>Alto visible del ScrollViewer que contiene el panel. Dentro de un ScrollViewer el panel se
    /// mide con alto infinito y no sabe cuánto se ve; con esto, <see cref="FillHeight"/> rellena ese alto
    /// si los mínimos de todas las filas caben en él (sin scroll), y si no caben vuelve a medir cada fila
    /// por su contenido, como siempre, para que el ScrollViewer desplace en vez de aplastar secciones.</summary>
    public static readonly StyledProperty<double> ViewportHeightProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(ViewportHeight));

    /// <summary>Parte de <see cref="ViewportHeight"/> que no es del panel (márgenes del contenido del
    /// ScrollViewer): se descuenta para que panel y márgenes sumen exactamente el alto visible.</summary>
    public static readonly StyledProperty<double> ViewportReserveProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(ViewportReserve));

    /// <summary>En modo relleno, si todas las filas caben a su alto natural, no las estira: cada sección
    /// queda ajustada a su contenido (el Almacén sin bandas vacías arriba y abajo) y el panel mide solo
    /// ese alto, para que su contenedor lo centre en vertical y el sobrante quede como aire encima y
    /// debajo. Si no caben, el reparto es el de siempre. El Dashboard real lo activa; el editor de
    /// Ajustes no usa el relleno.</summary>
    public static readonly StyledProperty<bool> CenterNaturalRowsProperty =
        AvaloniaProperty.Register<DashboardGridPanel, bool>(nameof(CenterNaturalRows));

    /// <summary>La sección ya está completa a su alto natural (accesos rápidos): una fila solo con secciones
    /// así no toma parte del alto sobrante, que va a las demás.</summary>
    public static readonly AttachedProperty<bool> KeepsHeightProperty =
        AvaloniaProperty.RegisterAttached<DashboardGridPanel, Control, bool>("KeepsHeight");

    public static bool GetKeepsHeight(Control control) => control.GetValue(KeepsHeightProperty);
    public static void SetKeepsHeight(Control control, bool value) => control.SetValue(KeepsHeightProperty, value);

    static DashboardGridPanel()
    {
        AffectsParentMeasure<DashboardGridPanel>(KeepsHeightProperty);
        AffectsMeasure<DashboardGridPanel>(
            ColumnsProperty, RowsProperty, ColumnSpacingProperty, RowSpacingProperty,
            MinRowHeightProperty, RowHeightProperty, FillHeightProperty, ViewportHeightProperty, ViewportReserveProperty,
            CenterNaturalRowsProperty);

        // Mover o redimensionar una ficha cambia una adjunta del hijo, no una propiedad del panel: sin
        // esto el panel no se enteraría y la ficha se quedaría donde estaba hasta el siguiente relayout
        // por otro motivo. Grid registra lo mismo para sí, pero depender de que su constructor estático
        // haya corrido ya sería depender de un detalle ajeno.
        AffectsParentMeasure<DashboardGridPanel>(Grid.RowProperty, Grid.ColumnProperty, Grid.RowSpanProperty, Grid.ColumnSpanProperty);
    }

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public int Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    public double MinRowHeight
    {
        get => GetValue(MinRowHeightProperty);
        set => SetValue(MinRowHeightProperty, value);
    }

    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    public bool FillHeight
    {
        get => GetValue(FillHeightProperty);
        set => SetValue(FillHeightProperty, value);
    }

    public double ViewportHeight
    {
        get => GetValue(ViewportHeightProperty);
        set => SetValue(ViewportHeightProperty, value);
    }

    public double ViewportReserve
    {
        get => GetValue(ViewportReserveProperty);
        set => SetValue(ViewportReserveProperty, value);
    }

    public bool CenterNaturalRows
    {
        get => GetValue(CenterNaturalRowsProperty);
        set => SetValue(CenterNaturalRowsProperty, value);
    }

    private const double ProbeHeight = 1_000_000;

    /// <summary>Separación mínima entre filas a la que puede bajar el modo relleno en ventanas bajas.</summary>
    private const double MinFillRowSpacing = 12;

    private double _fillRowSpacing;

    /// <summary>Separación entre filas en uso: <see cref="RowSpacing"/>, o la estrechada por el modo relleno.</summary>
    private double EffectiveRowSpacing => _filled ? _fillRowSpacing : RowSpacing;

    private double[] _rowHeights = [];
    private double _columnWidth;
    private double _layoutWidth = double.NaN;
    private double _layoutHeight = double.NaN;
    private bool _filled;
    private bool _scrollFallback;
    private bool _natural;

    /// <summary>Si el último reparto en modo relleno dejó las filas a su alto natural
    /// (<see cref="CenterNaturalRows"/>) en vez de estirarlas o encogerlas.</summary>
    public bool IsNaturalHeight => _filled && _natural;

    /// <summary>Si el último reparto rellenó el alto disponible (true) o midió las filas por contenido.</summary>
    public bool IsFillingHeight => _filled;

    /// <summary>Filas que el panel está pintando ahora mismo — <see cref="Rows"/> o las que exijan los
    /// hijos, lo que sea mayor. El editor la usa para saber hasta dónde llega la rejilla al convertir la
    /// posición del puntero en celda.</summary>
    public int EffectiveRowCount => _rowHeights.Length;

    protected override Size MeasureOverride(Size availableSize)
    {
        // Alto a rellenar: el que nos den o, dentro de un ScrollViewer (alto infinito), el visible. En el
        // segundo caso se puede volver a la medición por contenido si no cabe (y entonces hay scroll).
        _scrollFallback = !double.IsFinite(availableSize.Height);
        var target = _scrollFallback
            ? (ViewportHeight > 0 ? Math.Max(0, Math.Floor(ViewportHeight - ViewportReserve)) : double.NaN)
            : availableSize.Height;
        ComputeLayout(availableSize.Width, target, measureChildren: true);

        var height = 0.0;
        for (var i = 0; i < _rowHeights.Length; i++)
            height += _rowHeights[i];
        if (_rowHeights.Length > 1)
            height += (_rowHeights.Length - 1) * EffectiveRowSpacing;

        var cols = Math.Max(1, Columns);
        var width = double.IsFinite(availableSize.Width)
            ? availableSize.Width
            : _columnWidth * cols + (cols - 1) * ColumnSpacing;

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // El alto de cada fila se midió contra el ancho disponible en MeasureOverride; si el arrange
        // llega con otro (el panel se estiró dentro de su contenedor), esas alturas ya no valen y hay
        // que rehacer el reparto — si no, una tarjeta con texto que ajusta a varias líneas se recorta.
        // En modo relleno lo mismo vale para el alto: las filas se repartieron contra el alto medido.
        if (!double.IsFinite(_layoutWidth) || Math.Abs(_layoutWidth - finalSize.Width) > 0.5)
            ComputeLayout(finalSize.Width, _filled ? finalSize.Height : double.NaN, measureChildren: true);
        else if (_filled && !_natural && Math.Abs(_layoutHeight - finalSize.Height) > 0.5)
            ComputeLayout(finalSize.Width, finalSize.Height, measureChildren: true);
        // Página que se desplaza, junto a una columna más alta: se reparte también hasta el mismo final.
        else if (!_filled && FillHeight && !CenterNaturalRows && finalSize.Height > DesiredSize.Height + 0.5)
            ComputeLayout(finalSize.Width, finalSize.Height, measureChildren: true);

        var cols = Math.Max(1, Columns);

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;

            var (row, column, rowSpan, columnSpan) = GetPlacement(child, cols);
            var cell = GetCellBounds(row, column, rowSpan, columnSpan);
            // Repartiendo todo el alto las celdas salen con decimales y el recorte de cada sección se comía el
            // borde de su tarjeta: se llevan a píxel entero.
            if (FillHeight && !CenterNaturalRows)
                cell = new Rect(new Point(Math.Floor(cell.X), Math.Floor(cell.Y)),
                    new Point(Math.Floor(cell.Right + 0.01), Math.Floor(cell.Bottom + 0.01)));
            child.Arrange(cell);
        }

        var height = 0.0;
        for (var i = 0; i < _rowHeights.Length; i++)
            height += _rowHeights[i];
        if (_rowHeights.Length > 1)
            height += (_rowHeights.Length - 1) * EffectiveRowSpacing;

        return new Size(finalSize.Width, Math.Max(finalSize.Height, height));
    }

    /// <summary>Rectángulo exacto que ocupa una colocación dentro del panel, en sus propias coordenadas.
    /// Público porque el editor de Ajustes dibuja con él la silueta de destino mientras se arrastra una
    /// ficha, y así esa silueta no puede desalinearse de dónde acabará la ficha de verdad.</summary>
    public Rect GetCellBounds(int row, int column, int rowSpan, int columnSpan)
    {
        var cols = Math.Max(1, Columns);
        var colSpacing = ColumnSpacing;
        var rowSpacing = EffectiveRowSpacing;

        var c = Math.Clamp(column, 0, cols - 1);
        var cs = Math.Clamp(columnSpan, 1, cols - c);
        var r = Math.Clamp(row, 0, Math.Max(0, _rowHeights.Length - 1));
        var rs = Math.Clamp(rowSpan, 1, Math.Max(1, _rowHeights.Length - r));

        var x = c * (_columnWidth + colSpacing);
        var width = cs * _columnWidth + (cs - 1) * colSpacing;

        var y = 0.0;
        for (var i = 0; i < r && i < _rowHeights.Length; i++)
            y += _rowHeights[i] + rowSpacing;

        var height = 0.0;
        for (var i = r; i < r + rs && i < _rowHeights.Length; i++)
            height += _rowHeights[i];
        height += Math.Max(0, rs - 1) * rowSpacing;

        return new Rect(x, y, Math.Max(0, width), Math.Max(0, height));
    }

    /// <summary>Celda bajo un punto del panel. Devuelve false fuera de la rejilla; el editor lo trata como
    /// "soltar aquí no vale" en vez de recortar al borde, para que arrastrar una ficha fuera del lienzo no
    /// la teletransporte a una esquina.</summary>
    public bool TryGetCell(Point point, out int row, out int column)
    {
        row = 0;
        column = 0;

        var cols = Math.Max(1, Columns);
        if (_rowHeights.Length == 0 || _columnWidth <= 0) return false;
        if (point.X < 0 || point.Y < 0) return false;

        var pitchX = _columnWidth + ColumnSpacing;
        var col = pitchX > 0 ? (int)(point.X / pitchX) : 0;
        if (col < 0 || col >= cols) return false;
        column = col;

        var y = 0.0;
        for (var i = 0; i < _rowHeights.Length; i++)
        {
            var bottom = y + _rowHeights[i] + (i < _rowHeights.Length - 1 ? EffectiveRowSpacing : 0);
            if (point.Y < bottom)
            {
                row = i;
                return true;
            }
            y = bottom;
        }

        return false;
    }

    /// <summary>Reparte ancho de columna y alto de fila para un ancho dado. Se llama en la medición y, si
    /// el arrange llega con otro ancho, otra vez allí.</summary>
    private void ComputeLayout(double availableWidth, double fillHeight, bool measureChildren)
    {
        var cols = Math.Max(1, Columns);
        var colSpacing = ColumnSpacing;
        var rowSpacing = RowSpacing;

        _layoutWidth = availableWidth;
        _layoutHeight = fillHeight;
        _columnWidth = double.IsFinite(availableWidth)
            ? Math.Max(0, (availableWidth - (cols - 1) * colSpacing) / cols)
            : 0;

        // Cuántas filas: las que pida el ajuste del usuario y, por encima, las que exija cualquier ficha
        // que se salga (el normalizador del motor puede haber tenido que desbordar hacia abajo).
        var rowCount = Math.Max(0, Rows);
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            var (row, _, rowSpan, _) = GetPlacement(child, cols);
            rowCount = Math.Max(rowCount, row + rowSpan);
        }
        rowCount = Math.Max(rowCount, 1);

        // Sin ancho acotado (el panel dentro de algo que mide a lo infinito) el ancho de columna sale de
        // lo que pidan los propios hijos, para no colapsar la rejilla a 0.
        if (!double.IsFinite(availableWidth) && measureChildren)
        {
            foreach (var child in Children)
            {
                if (!child.IsVisible) continue;
                child.Measure(Size.Infinity);
                var (_, _, _, columnSpan) = GetPlacement(child, cols);
                var perColumn = (child.DesiredSize.Width - (columnSpan - 1) * colSpacing) / columnSpan;
                _columnWidth = Math.Max(_columnWidth, perColumn);
            }
        }

        var filling = FillHeight && RowHeight <= 0 && double.IsFinite(fillHeight);

        // En modo relleno se mide además el alto mínimo de cada fila: lo que cada sección no sabe encoger
        // (cabecera, marco de la tarjeta, accesos rápidos) más una fila de cada lista (FitStackPanel en
        // modo sonda). Se mide con un alto enorme pero finito, no con 0 (Avalonia recortaría el resultado
        // a 0) ni con infinito (la medición libre de justo después lo daría por ya medido y no repetiría).
        // Va antes de la medición libre para que DesiredSize quede con el alto natural.
        double[]? minimums = null;
        if (filling && measureChildren)
        {
            FitStackPanel.MinimumProbe = true;
            try { minimums = MeasureRowHeights(rowCount, cols, ProbeHeight); }
            finally { FitStackPanel.MinimumProbe = false; }
        }
        var heights = MeasureRowHeights(rowCount, cols, measureChildren ? double.PositiveInfinity : double.NaN);

        var minRowHeight = MinRowHeight;
        var fixedRowHeight = RowHeight;
        if (fixedRowHeight > 0)
        {
            for (var i = 0; i < heights.Length; i++)
                heights[i] = fixedRowHeight;
        }
        else if (minRowHeight > 0)
        {
            for (var i = 0; i < heights.Length; i++)
                heights[i] = Math.Max(heights[i], minRowHeight);
        }

        // Separación entre filas: la configurada, salvo que ni los mínimos quepan con ella; entonces se
        // estrecha hasta MinFillRowSpacing antes de rendirse, que es espacio que no le cuesta contenido a
        // ninguna sección.
        var gaps = Math.Max(0, heights.Length - 1);
        var totalMin = 0.0;
        if (minimums is not null)
            foreach (var m in minimums) totalMin += m;
        _fillRowSpacing = rowSpacing;
        if (filling && minimums is not null && gaps > 0 && totalMin + gaps * rowSpacing > fillHeight)
            _fillRowSpacing = Math.Clamp((fillHeight - totalMin) / gaps, Math.Min(rowSpacing, MinFillRowSpacing), rowSpacing);
        var usable = filling ? Math.Max(0, fillHeight - gaps * _fillRowSpacing) : 0;

        // Dentro de un ScrollViewer, si ni los mínimos caben en lo visible, se renuncia a rellenar: las
        // filas vuelven a su alto natural y el ScrollViewer desplaza (p. ej. la plantilla Clásica con
        // todas las secciones apiladas en una ventana baja). Los hijos ya quedaron medidos con alto
        // infinito en MeasureRowHeights, así que no hay que remedirlos.
        if (filling && _scrollFallback && minimums is not null && totalMin > usable + 0.5)
            filling = false;

        _filled = filling;
        _natural = false;

        // Todo cabe a su alto natural: las filas no se estiran y el panel mide solo ese alto; el
        // sobrante lo deja como aire el contenedor, que centra el bloque, en vez de convertirse en
        // bandas vacías dentro de cada tarjeta.
        if (filling && CenterNaturalRows)
        {
            var natural = 0.0;
            foreach (var h in heights) natural += h;
            if (natural + gaps * rowSpacing <= fillHeight)
            {
                _natural = true;
                _fillRowSpacing = rowSpacing;
            }
        }

        if (filling)
        {
            if (!_natural)
                heights = DistributeHeights(heights, minimums ?? heights, usable, GrowingRows(rowCount, cols));
            _rowHeights = heights;

            // Pasada final con el alto real de cada celda: así las secciones se adaptan a lo que les ha
            // tocado (listas que muestran menos filas, texto que recorta) en vez de desbordar.
            if (measureChildren)
            {
                foreach (var child in Children)
                {
                    if (!child.IsVisible) continue;
                    var (row, column, rowSpan, columnSpan) = GetPlacement(child, cols);
                    var cell = GetCellBounds(row, column, rowSpan, columnSpan);
                    child.Measure(cell.Size);
                }
            }
            return;
        }

        _rowHeights = heights;
    }

    /// <summary>Filas que pueden crecer: las que tienen alguna sección sin <c>KeepsHeight</c>. Si no hay
    /// ninguna, crecen todas.</summary>
    private bool[]? GrowingRows(int rowCount, int cols)
    {
        var grows = new bool[rowCount];
        var any = false;
        foreach (var child in Children)
        {
            if (!child.IsVisible || GetKeepsHeight(child)) continue;
            var (row, _, rowSpan, _) = GetPlacement(child, cols);
            for (var i = row; i < row + rowSpan && i < rowCount; i++) grows[i] = any = true;
        }
        return any ? grows : null;
    }

    /// <summary>Alto de cada fila según lo que pidan sus hijos. Con <paramref name="childHeight"/> NaN no
    /// vuelve a medir y usa el DesiredSize que ya tengan; si no, mide cada hijo con el ancho de su celda
    /// y ese alto (infinito para el alto natural, 0 para el mínimo).</summary>
    private double[] MeasureRowHeights(int rowCount, int cols, double childHeight)
    {
        var colSpacing = ColumnSpacing;
        var rowSpacing = RowSpacing;
        var heights = new double[rowCount];
        var spanning = new List<(Control Child, int Row, int RowSpan)>();

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;

            var (row, _, rowSpan, columnSpan) = GetPlacement(child, cols);
            var width = columnSpan * _columnWidth + (columnSpan - 1) * colSpacing;

            if (!double.IsNaN(childHeight))
                child.Measure(new Size(Math.Max(0, width), childHeight));

            if (rowSpan <= 1)
                heights[row] = Math.Max(heights[row], child.DesiredSize.Height);
            else
                spanning.Add((child, row, rowSpan));
        }

        // Una ficha que ocupa varias filas solo empuja la última que ocupa: así una tarjeta alta no
        // infla las filas de arriba, donde puede haber vecinas de una sola fila que se verían con un
        // hueco muerto debajo.
        spanning.Sort((a, b) => a.RowSpan.CompareTo(b.RowSpan));
        foreach (var (child, row, rowSpan) in spanning)
        {
            var available = 0.0;
            for (var i = row; i < row + rowSpan && i < heights.Length; i++)
                available += heights[i];
            available += (rowSpan - 1) * rowSpacing;

            var deficit = child.DesiredSize.Height - available;
            if (deficit > 0)
            {
                var last = Math.Min(row + rowSpan - 1, heights.Length - 1);
                heights[last] += deficit;
            }
        }

        return heights;
    }

    /// <summary>Reparte <paramref name="available"/> entre filas de alto natural <paramref name="desired"/>
    /// y alto mínimo <paramref name="minimum"/> (lo que no sabe encoger).
    ///
    /// - Si cabe todo, cada fila recibe su alto natural más una parte del sobrante proporcional a él, para
    ///   que la rejilla llene el alto sin huecos.
    /// - Si no, cada fila recibe primero su mínimo y lo que queda se reparte de forma justa (max-min) entre
    ///   lo que a cada una le falta: las filas que piden poco lo reciben entero y las grandes —listas, que
    ///   saben enseñar menos elementos— se reparten el resto a partes iguales.
    /// - Si ni los mínimos caben, se respetan de arriba abajo: las primeras filas se ven enteras y las que
    ///   no caben quedan recortadas, en vez de aplastar todas las secciones hasta dejarlas ilegibles.</summary>
    internal static double[] DistributeHeights(double[] desired, double[] minimum, double available, bool[]? grows = null)
    {
        var count = desired.Length;
        var result = new double[count];
        if (count == 0) return result;
        available = Math.Max(0, available);

        var mins = new double[count];
        var wants = new double[count];
        double totalDesired = 0, totalMin = 0;
        for (var i = 0; i < count; i++)
        {
            wants[i] = Math.Max(0, desired[i]);
            mins[i] = Math.Clamp(i < minimum.Length ? minimum[i] : 0, 0, wants[i]);
            totalDesired += wants[i];
            totalMin += mins[i];
        }

        if (totalDesired <= available)
        {
            var extra = available - totalDesired;
            var growing = 0.0;
            for (var i = 0; i < count; i++)
                if (grows?[i] ?? true) growing += wants[i];
            for (var i = 0; i < count; i++)
                result[i] = growing > 0 ? wants[i] + ((grows?[i] ?? true) ? extra * wants[i] / growing : 0)
                    : totalDesired > 0 ? wants[i] + extra * wants[i] / totalDesired
                    : available / count;
            return result;
        }

        if (totalMin > available)
        {
            var left = available;
            for (var i = 0; i < count; i++)
            {
                result[i] = Math.Min(mins[i], left);
                left -= result[i];
            }
            return result;
        }

        var order = new int[count];
        for (var i = 0; i < count; i++) order[i] = i;
        Array.Sort(order, (a, b) => (wants[a] - mins[a]).CompareTo(wants[b] - mins[b]));

        var remaining = available - totalMin;
        for (var k = 0; k < count; k++)
        {
            var index = order[k];
            var share = remaining / (count - k);
            var grant = Math.Min(wants[index] - mins[index], share);
            result[index] = mins[index] + grant;
            remaining -= grant;
        }
        return result;
    }

    /// <summary>Lee la colocación declarada por un hijo y la recorta a la rejilla. Un valor imposible
    /// (columna fuera de rango tras reducir columnas, span de 0) se recorta en vez de tirar la excepción
    /// que lanzaría <c>Grid</c>: la geometría puede venir de un settings.json de otra versión o editado a
    /// mano, y una ficha mal colocada nunca debe impedir que el Dashboard se pinte.</summary>
    private static (int Row, int Column, int RowSpan, int ColumnSpan) GetPlacement(Control child, int columns)
    {
        var column = Math.Clamp(Grid.GetColumn(child), 0, columns - 1);
        var columnSpan = Math.Clamp(Grid.GetColumnSpan(child), 1, columns - column);
        var row = Math.Max(0, Grid.GetRow(child));
        var rowSpan = Math.Max(1, Grid.GetRowSpan(child));
        return (row, column, rowSpan, columnSpan);
    }
}
