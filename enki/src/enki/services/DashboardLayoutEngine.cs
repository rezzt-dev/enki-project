using System;
using System.Collections.Generic;
using System.Linq;

namespace enki.Services;

/// <summary>Whether a dashboard section's own content needs generous width to read well. <c>Wide</c>
/// sections (accesos rápidos, tareas del tablero, notas recientes) each have their own internal
/// multi-column layout (a 4-up grid, a 3-column board, a featured-card + list split) that would look
/// cramped squeezed into a narrow slot; <c>Compact</c> sections (hoy, almacén, actividad, sesiones) are
/// a single stat block or short list and read fine narrow.</summary>
public enum DashboardSectionSize
{
    Wide,
    Compact
}

/// <summary>One section's placement on the Dashboard's 6-column grid.</summary>
public readonly record struct DashboardGridSlot(int Row, int Column, int RowSpan, int ColumnSpan);

/// <summary>Computes where each visible Dashboard section lands on screen for a chosen layout template
/// (Ajustes › Dashboard › Organización). <see cref="Models.VaultSettings.DashboardSectionOrder"/> and
/// <see cref="Models.VaultSettings.DashboardHiddenSections"/> still decide which sections show and in
/// what priority order — this only decides the geometry they're poured into, so switching templates
/// never requires reconfiguring the section list.
///
/// Every non-<see cref="Classic"/> template defines exactly 3 <see cref="DashboardSectionSize.Wide"/>
/// slots and 4 <see cref="DashboardSectionSize.Compact"/> slots — matching the exact count of wide/compact
/// section keys that exist — so every section gets a slot when all 7 are visible. Hiding sections just
/// leaves the matching slots empty (a template never re-packs around a gap): acceptable, since the common
/// case is most/all sections visible, and an underfilled row reads as intentional whitespace rather than
/// a broken layout.</summary>
public static class DashboardLayoutEngine
{
    public const string Classic = "Classic";
    public const string InvertedPyramid = "InvertedPyramid";
    public const string Lateral = "Lateral";
    public const string ModularGrid = "ModularGrid";
    public const string Mosaic = "Mosaic";
    public const string Custom = "Custom";

    /// <summary>Every known style key, in the order offered to the user in Ajustes › Dashboard.</summary>
    public static readonly string[] AllStyles = [Classic, InvertedPyramid, Lateral, ModularGrid, Mosaic, Custom];

    /// <summary>Orden por defecto de todas las secciones conocidas del Dashboard. Es la única lista: la usan
    /// el propio Dashboard, Ajustes › Dashboard y la importación de perfiles de personalización, así que una
    /// sección nueva solo se registra aquí (más su tamaño en <see cref="SectionSizes"/>). Las que se añaden en
    /// versiones nuevas van al final para que un vault con un orden guardado las reciba debajo de lo suyo.</summary>
    public static readonly IReadOnlyList<string> DefaultSectionOrder = Array.AsReadOnly(new[]
    {
        "QuickAccess", "Today", "Vault", "Activity", "Sessions", "BoardTasks", "RecentNotes", "Habits",
        "Pinned", "Rediscover"
    });

    /// <summary>Widgets complementarios: dos por cada sección de <see cref="DefaultSectionOrder"/>, pensados
    /// para combinarse con ella y no para sustituirla (cada uno lee otra faceta de los mismos datos). Están
    /// ocultos hasta que el usuario los activa en Ajustes › Dashboard: un vault existente no ve de golpe
    /// treinta tarjetas en un panel que se ajusta al alto de la ventana. Ver <see cref="IsShown"/>.</summary>
    public static readonly IReadOnlyList<string> OptionalSectionOrder = Array.AsReadOnly(new[]
    {
        "QuickCreate", "Modules",
        "Week", "Upcoming",
        "VaultTags", "VaultComposition",
        "Alerts", "Polar",
        "GraphHubs", "GraphOrphans",
        "Boards", "Throughput",
        "DailyNote", "Writing",
        "HabitStreaks", "HabitWeek",
        "SavedSearches", "SavedViews",
        "Forgotten", "Drafts"
    });

    /// <summary>Todas las claves que el Dashboard sabe pintar: las secciones de siempre y los widgets
    /// complementarios. Es el catálogo que valida un perfil de personalización importado.</summary>
    public static readonly IReadOnlyList<string> AllSectionKeys =
        Array.AsReadOnly(DefaultSectionOrder.Concat(OptionalSectionOrder).ToArray());

    /// <summary>Sección de la que es complemento cada widget opcional. La lista de Ajustes la usa para
    /// agrupar los tres widgets de una misma sección y para colocar un widget nuevo junto a los suyos.</summary>
    private static readonly Dictionary<string, string> Families = new()
    {
        ["QuickCreate"] = "QuickAccess", ["Modules"] = "QuickAccess",
        ["Week"] = "Today", ["Upcoming"] = "Today",
        ["VaultTags"] = "Vault", ["VaultComposition"] = "Vault",
        ["Alerts"] = "Activity", ["Polar"] = "Activity",
        ["GraphHubs"] = "Sessions", ["GraphOrphans"] = "Sessions",
        ["Boards"] = "BoardTasks", ["Throughput"] = "BoardTasks",
        ["DailyNote"] = "RecentNotes", ["Writing"] = "RecentNotes",
        ["HabitStreaks"] = "Habits", ["HabitWeek"] = "Habits",
        ["SavedSearches"] = "Pinned", ["SavedViews"] = "Pinned",
        ["Forgotten"] = "Rediscover", ["Drafts"] = "Rediscover"
    };

    /// <summary>Si <paramref name="key"/> es un widget complementario (oculto hasta que se activa).</summary>
    public static bool IsOptional(string key) => Families.ContainsKey(key);

    /// <summary>Sección principal a la que pertenece <paramref name="key"/>: ella misma si es una sección
    /// de siempre, la sección a la que complementa si es un widget opcional.</summary>
    public static string FamilyOf(string key) => Families.GetValueOrDefault(key, key);

    /// <summary>Orden efectivo de todas las claves conocidas a partir del orden guardado en el vault: lo
    /// guardado primero (sin claves desconocidas ni repetidas) y después lo que falte. Un widget opcional
    /// que falta se coloca detrás del último miembro de su familia ya presente, para que en Ajustes aparezca
    /// junto a su sección y no al final de la lista; el resto se añade al final, como siempre.</summary>
    public static List<string> ResolveOrder(IReadOnlyList<string>? savedOrder)
    {
        var result = (savedOrder is { Count: > 0 } ? savedOrder : DefaultSectionOrder)
            .Where(AllSectionKeys.Contains)
            .Distinct()
            .ToList();

        foreach (var key in AllSectionKeys.Where(k => !result.Contains(k)))
        {
            var family = FamilyOf(key);
            var anchor = IsOptional(key) ? result.FindLastIndex(k => FamilyOf(k) == family) : -1;
            if (anchor >= 0) result.Insert(anchor + 1, key);
            else result.Add(key);
        }

        return result;
    }

    /// <summary>Si <paramref name="key"/> se muestra según lo guardado en el vault. Una sección de siempre
    /// se ve salvo que esté en <paramref name="hidden"/>; un widget opcional, además, solo si el usuario ya
    /// lo tuvo delante en Ajustes (está en <paramref name="savedOrder"/>, que Ajustes guarda completo al
    /// mostrar, ocultar o reordenar). Así un vault de antes de existir el widget, uno nuevo y el
    /// restablecimiento a los valores por defecto lo dejan oculto sin necesitar otro campo persistido.</summary>
    public static bool IsShown(string key, IReadOnlyCollection<string>? savedOrder, IReadOnlyCollection<string>? hidden)
    {
        if (hidden is not null && hidden.Contains(key)) return false;
        return !IsOptional(key) || (savedOrder?.Contains(key) ?? false);
    }

    public const int DefaultRows = 4;
    public const int DefaultColumns = 6;

    /// <summary>Disposición de fábrica de la interfaz mejorada: lo pendiente en la columna ancha y el
    /// contexto en la estrecha. Solo se pinta (ver <see cref="HasOwnLayout"/>); no se guarda en el vault.</summary>
    public static readonly IReadOnlyList<string> FactoryLeadOrder =
        Array.AsReadOnly(new[] { "Today", "BoardTasks", "RecentNotes", "QuickAccess" });

    public static readonly IReadOnlyList<string> FactoryAsideOrder =
        Array.AsReadOnly(new[] { "Habits", "Pinned", "Activity", "Rediscover", "Vault", "Sessions" });

    /// <summary>Filas de la rejilla que reproduce la disposición de fábrica de dos columnas.</summary>
    public static int FactoryGridRows(IReadOnlyCollection<string> visibleKeys) => ClampDimension(Math.Max(1,
        Math.Max(FactoryLeadOrder.Count(visibleKeys.Contains), FactoryAsideOrder.Count(visibleKeys.Contains))));

    /// <summary>La disposición de fábrica de la mejorada como rejilla personalizada de
    /// <see cref="DefaultColumns"/> columnas: lo pendiente en los dos tercios de la izquierda y el contexto en el
    /// resto, cada columna repartida en las <see cref="FactoryGridRows"/> filas.</summary>
    public static Dictionary<string, int[]> BuildFactoryLayout(IReadOnlyCollection<string> visibleKeys)
    {
        var rows = FactoryGridRows(visibleKeys);
        var leadColumns = DefaultColumns * 2 / 3;
        var layout = new Dictionary<string, int[]>();

        void Fill(IEnumerable<string> order, int column, int columnSpan)
        {
            var keys = order.Where(visibleKeys.Contains).ToList();
            for (int index = 0, row = 0; index < keys.Count; index++)
            {
                // Las filas que sobran del reparto van a las primeras secciones.
                var span = rows / keys.Count + (index < rows % keys.Count ? 1 : 0);
                layout[keys[index]] = [row, column, span, columnSpan];
                row += span;
            }
        }

        Fill(FactoryLeadOrder, 0, leadColumns);
        Fill(FactoryAsideOrder, leadColumns, DefaultColumns - leadColumns);
        return layout;
    }

    /// <summary>Si el vault guarda una disposición distinta de la de fábrica: plantilla, rejilla, posiciones,
    /// secciones visibles u orden. Haber guardado justo lo de fábrica (p. ej. tras restablecer, o al activar
    /// un widget y volver a ocultarlo) no cuenta.</summary>
    public static bool HasOwnLayout(Models.VaultSettings? settings)
    {
        if (settings is null) return false;
        if ((settings.DashboardLayoutStyle ?? Classic) != Classic) return true;
        if (settings.DashboardGridRows != DefaultRows || settings.DashboardGridColumns != DefaultColumns) return true;
        if (settings.DashboardCustomLayout is { Count: > 0 }) return true;
        var order = settings.DashboardSectionOrder;
        return !ResolveOrder(order)
            .Where(key => IsShown(key, order, settings.DashboardHiddenSections))
            .SequenceEqual(DefaultSectionOrder);
    }

    /// <summary>Largest either grid dimension can be. El tope era 6 mientras el Dashboard vertía las
    /// secciones en un <c>Grid</c> de columnas estrella escrito a mano en XAML (Avalonia puede quedarse
    /// midiendo en bucle una rejilla estrella grande dentro de un ScrollViewer). Desde el editor de
    /// rejilla lo pinta <see cref="Controls.DashboardGridPanel"/>, que mide en una sola pasada y reparte
    /// anchos él mismo, así que la restricción real pasa a ser de legibilidad: por debajo de ~1/12 del
    /// ancho una tarjeta ya no muestra nada útil.</summary>
    public const int MaxGridDimension = 12;

    /// <summary>Tamaño por defecto (en columnas) de una ficha recién colocada en la rejilla
    /// personalizada: media rejilla para las secciones <see cref="DashboardSectionSize.Wide"/> (tienen su
    /// propio layout multi-columna dentro) y un tercio para las <see cref="DashboardSectionSize.Compact"/>,
    /// siempre al menos 1 columna. Se usa tanto al auto-colocar una sección sin posición guardada como al
    /// devolver una sección oculta a la rejilla desde la bandeja de Ajustes.</summary>
    public static int DefaultSpanFor(string key, int columns)
    {
        var cols = Math.Max(1, Math.Min(columns, MaxGridDimension));
        var span = IsWideSection(key) ? (int)Math.Ceiling(cols / 2.0) : (int)Math.Ceiling(cols / 3.0);
        return Math.Clamp(span, 1, cols);
    }

    /// <summary>Backwards-compatible alias for <see cref="DefaultColumns"/> — the Classic layout and
    /// the template engine's leftover row still pour sections into a 6-column grid.</summary>
    public const int ColumnCount = DefaultColumns;

    /// <summary>Whether <paramref name="key"/> is a <see cref="DashboardSectionSize.Wide"/> section —
    /// exposed so callers building a layout's thumbnail diagram (Ajustes › Dashboard › Organización) can
    /// shade wide/compact slots differently without duplicating this table.</summary>
    public static bool IsWideSection(string key) => SectionSizes.GetValueOrDefault(key) == DashboardSectionSize.Wide;

    private static readonly Dictionary<string, DashboardSectionSize> SectionSizes = new()
    {
        ["QuickAccess"] = DashboardSectionSize.Wide,
        ["BoardTasks"] = DashboardSectionSize.Wide,
        ["RecentNotes"] = DashboardSectionSize.Wide,
        ["Today"] = DashboardSectionSize.Compact,
        ["Vault"] = DashboardSectionSize.Compact,
        ["Activity"] = DashboardSectionSize.Compact,
        ["Sessions"] = DashboardSectionSize.Compact,

        // Propuesta 13 (docs/propuesta-nuevas-funcionalidades.md): añadida después de las 7 secciones
        // originales que las plantillas de abajo ya reparten exactas (3 Wide + 4 Compact) — no tiene hueco
        // propio en ninguna, así que cae en el "leftover" que Compute() ya documenta: una fila a todo lo
        // ancho debajo de la plantilla en vez de desaparecer o forzar un rediseño de las 4 plantillas.
        ["Habits"] = DashboardSectionSize.Compact,

        // FC-01 y FC-02: listas cortas de una columna, igual que Hábitos. Tampoco tienen hueco en las
        // plantillas, así que se colocan en las filas sobrantes de debajo.
        ["Pinned"] = DashboardSectionSize.Compact,
        ["Rediscover"] = DashboardSectionSize.Compact,

        // Widgets complementarios: todos compactos (una lista corta, una tira de barras o una rejilla de
        // pocas fichas que se lee bien en un tercio del ancho). Como Hábitos, no tienen tramo propio en las
        // plantillas y caen en las filas sobrantes de tres en tres.
        ["QuickCreate"] = DashboardSectionSize.Compact,
        ["Modules"] = DashboardSectionSize.Compact,
        ["Week"] = DashboardSectionSize.Compact,
        ["Upcoming"] = DashboardSectionSize.Compact,
        ["VaultTags"] = DashboardSectionSize.Compact,
        ["VaultComposition"] = DashboardSectionSize.Compact,
        ["Alerts"] = DashboardSectionSize.Compact,
        ["Polar"] = DashboardSectionSize.Compact,
        ["GraphHubs"] = DashboardSectionSize.Compact,
        ["GraphOrphans"] = DashboardSectionSize.Compact,
        ["Boards"] = DashboardSectionSize.Compact,
        ["Throughput"] = DashboardSectionSize.Compact,
        ["DailyNote"] = DashboardSectionSize.Compact,
        ["Writing"] = DashboardSectionSize.Compact,
        ["HabitStreaks"] = DashboardSectionSize.Compact,
        ["HabitWeek"] = DashboardSectionSize.Compact,
        ["SavedSearches"] = DashboardSectionSize.Compact,
        ["SavedViews"] = DashboardSectionSize.Compact,
        ["Forgotten"] = DashboardSectionSize.Compact,
        ["Drafts"] = DashboardSectionSize.Compact
    };

    /// <summary>Secciones compactas sobrantes que comparten una fila bajo una plantilla.</summary>
    private const int LeftoverCompactsPerRow = 3;

    private readonly record struct TemplateSlot(int Row, int Column, int RowSpan, int ColumnSpan, DashboardSectionSize Size);

    private static readonly Dictionary<string, TemplateSlot[]> Templates = new()
    {
        // Pirámide invertida: un titular a todo lo ancho, un par a media anchura, un trío a un tercio,
        // y una fila de cierre a todo lo ancho — el mismo "grande → mediano → pequeño → cierre" de la
        // pirámide invertida periodística.
        [InvertedPyramid] =
        [
            new TemplateSlot(0, 0, 1, 6, DashboardSectionSize.Wide),
            new TemplateSlot(1, 0, 1, 3, DashboardSectionSize.Wide),
            new TemplateSlot(1, 3, 1, 3, DashboardSectionSize.Wide),
            new TemplateSlot(2, 0, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(2, 2, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(2, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(3, 0, 1, 6, DashboardSectionSize.Compact)
        ],

        // Patrón lateral: un titular a todo lo ancho, luego una columna principal (dos secciones anchas
        // apiladas) junto a una barra lateral angosta de dos secciones compactas apiladas a la derecha —
        // como el cuerpo de un artículo con una barra lateral de widgets — y una fila de cierre a todo lo
        // ancho con el par de compactas restante. Antes la barra lateral apilaba las 4 compactas mientras
        // la columna principal solo llegaba a 2 filas: la rejilla (todas sus filas son Auto) terminaba
        // esas 2 filas de más a la altura corta de una tarjeta compacta sola, dejando un hueco muerto de
        // 4 columnas de ancho bajo la columna principal. Repartir las compactas 2+2 (barra lateral +
        // cierre) hace que cada fila tenga contenido en las 6 columnas, sin huecos.
        [Lateral] =
        [
            new TemplateSlot(0, 0, 1, 6, DashboardSectionSize.Wide),
            new TemplateSlot(1, 0, 1, 4, DashboardSectionSize.Wide),
            new TemplateSlot(1, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(2, 0, 1, 4, DashboardSectionSize.Wide),
            new TemplateSlot(2, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(3, 0, 1, 3, DashboardSectionSize.Compact),
            new TemplateSlot(3, 3, 1, 3, DashboardSectionSize.Compact)
        ],

        // Rejilla modular: fichas de tamaño mixto tipo "bento" — ancha+compacta, tres compactas, dos
        // medianas — sin la progresión monótona de la pirámide ni la columna lateral persistente.
        [ModularGrid] =
        [
            new TemplateSlot(0, 0, 1, 4, DashboardSectionSize.Wide),
            new TemplateSlot(0, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(1, 0, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(1, 2, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(1, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(2, 0, 1, 3, DashboardSectionSize.Wide),
            new TemplateSlot(2, 3, 1, 3, DashboardSectionSize.Wide)
        ],

        // Mosaico: una ficha "destacada" alta junto a un par compacto vertical, luego un par compacto y
        // un par ancho — un ritmo asimétrico distinto a los otros tres.
        [Mosaic] =
        [
            new TemplateSlot(0, 0, 2, 4, DashboardSectionSize.Wide),
            new TemplateSlot(0, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(1, 4, 1, 2, DashboardSectionSize.Compact),
            new TemplateSlot(2, 0, 1, 3, DashboardSectionSize.Compact),
            new TemplateSlot(2, 3, 1, 3, DashboardSectionSize.Compact),
            new TemplateSlot(3, 0, 1, 3, DashboardSectionSize.Wide),
            new TemplateSlot(3, 3, 1, 3, DashboardSectionSize.Wide)
        ]
    };

    /// <summary>Computes each visible section's grid placement. <paramref name="orderedKeys"/> must
    /// already be filtered to visible sections, in the priority order Ajustes › Dashboard's section list
    /// gives them — that order decides which wide section gets the most prominent wide slot, and
    /// likewise among compact sections, independently of each other.</summary>
    /// <param name="customLayout">Optional per-section [Row, Column, RowSpan, ColumnSpan] positions —
    /// used only when <paramref name="style"/> is <see cref="Custom"/>.</param>
    /// <param name="gridRows">Number of rows when <paramref name="style"/> is <see cref="Custom"/>.</param>
    /// <param name="gridColumns">Number of columns when <paramref name="style"/> is <see cref="Custom"/>.</param>
    public static Dictionary<string, DashboardGridSlot> Compute(
        IReadOnlyList<string> orderedKeys,
        string style,
        IReadOnlyDictionary<string, int[]>? customLayout = null,
        int gridRows = DefaultRows,
        int gridColumns = DefaultColumns)
    {
        var result = new Dictionary<string, DashboardGridSlot>();
        var rows = ClampDimension(gridRows);
        var cols = ClampDimension(gridColumns);

        // Personalizado: la geometría no sale de una tabla de tramos sino de lo que el usuario colocó a
        // mano en Ajustes › Dashboard, así que hay que sanearla (recortes, solapes, secciones sin
        // posición guardada) antes de dársela a la vista — ver NormalizeCustom.
        if (style == Custom)
            return NormalizeCustom(orderedKeys, customLayout, rows, cols);

        if (style != Classic && Templates.TryGetValue(style, out var slots))
        {
            var wideQueue = new Queue<string>(orderedKeys.Where(k => SectionSizes.GetValueOrDefault(k) == DashboardSectionSize.Wide));
            var compactQueue = new Queue<string>(orderedKeys.Where(k => SectionSizes.GetValueOrDefault(k) == DashboardSectionSize.Compact));

            foreach (var slot in slots)
            {
                var queue = slot.Size == DashboardSectionSize.Wide ? wideQueue : compactQueue;
                if (queue.Count == 0) continue;
                result[queue.Dequeue()] = new DashboardGridSlot(slot.Row, slot.Column, slot.RowSpan, slot.ColumnSpan);
            }

            // Secciones sin tramo propio en la plantilla (Hábitos, Fijados, Redescubrir): debajo, nunca
            // desaparecen. Cada ancha ocupa su fila; las compactas comparten filas de hasta tres, repartiendo
            // las 6 columnas a partes iguales (tres de 2, dos de 3 o una a todo lo ancho), así que una sola
            // sobrante se ve igual que antes de existir las demás.
            if (wideQueue.Count > 0 || compactQueue.Count > 0)
            {
                var nextRow = slots.Max(s => s.Row + s.RowSpan);
                foreach (var leftover in wideQueue)
                    result[leftover] = new DashboardGridSlot(nextRow++, 0, 1, ColumnCount);
                var compacts = compactQueue.ToList();
                for (var first = 0; first < compacts.Count; first += LeftoverCompactsPerRow)
                {
                    var row = compacts.Skip(first).Take(LeftoverCompactsPerRow).ToList();
                    var span = ColumnCount / row.Count;
                    for (var i = 0; i < row.Count; i++)
                        result[row[i]] = new DashboardGridSlot(nextRow, i * span, 1, span);
                    nextRow++;
                }
            }

            return result;
        }

        // Classic (and the fallback for any unrecognized style key): one full-width row per section, in
        // order — the Dashboard's original behaviour before Organización existed.
        for (var i = 0; i < orderedKeys.Count; i++)
            result[orderedKeys[i]] = new DashboardGridSlot(i, 0, 1, cols);

        return result;
    }

    /// <summary>Recorta cualquier dimensión de rejilla al rango que el resto del sistema da por válido
    /// (1..<see cref="MaxGridDimension"/>). Un único sitio para la regla, en vez de repetir el mismo
    /// <c>Math.Clamp</c> en el motor, el ViewModel de Ajustes y el del Dashboard.</summary>
    public static int ClampDimension(int value) => Math.Clamp(value, 1, MaxGridDimension);

    /// <summary>Convierte la geometría guardada por el usuario
    /// (<see cref="Models.VaultSettings.DashboardCustomLayout"/>) en una colocación garantizada sin
    /// solapes y dentro de la rejilla, que es lo único que la vista sabe pintar bien.
    ///
    /// Hace falta porque esa geometría es la única del sistema que no la genera el propio motor: la
    /// escribe el editor de Ajustes, sobrevive a cambios de tamaño de la rejilla (reducir columnas deja
    /// fichas fuera de rango), a secciones añadidas en versiones nuevas (Habits no existía cuando se
    /// guardó el layout) y a un <c>settings.json</c> editado a mano. Las reglas, en orden:
    ///
    /// 1. Cada ficha con posición guardada se recorta a la rejilla y se queda donde está <i>si el hueco
    ///    sigue libre</i>. El orden de <paramref name="orderedKeys"/> (el de la lista de Ajustes) decide
    ///    quién gana un hueco disputado, igual que ya decide qué sección coge el tramo más prominente en
    ///    las plantillas.
    /// 2. Las que pierden el hueco, y las que nunca tuvieron posición, se recolocan por primer ajuste
    ///    conservando su tamaño (o el tamaño por defecto de su clase, <see cref="DefaultSpanFor"/>).
    /// 3. Si no cabe ninguna en las filas configuradas, se añaden filas por debajo — nunca se descarta ni
    ///    se solapa una sección: el Dashboard deriva su número de filas del contenido, así que una fila
    ///    extra se ve como tal y no como un layout roto.</summary>
    public static Dictionary<string, DashboardGridSlot> NormalizeCustom(
        IReadOnlyList<string> orderedKeys,
        IReadOnlyDictionary<string, int[]>? customLayout,
        int gridRows = DefaultRows,
        int gridColumns = DefaultColumns)
    {
        var rows = ClampDimension(gridRows);
        var cols = ClampDimension(gridColumns);
        var result = new Dictionary<string, DashboardGridSlot>();

        // Alto de trabajo con margen para el desbordamiento de la regla 3: en el peor caso cada sección
        // se lleva una fila propia por debajo de la rejilla configurada.
        var maxRows = rows + orderedKeys.Count;
        var occupied = new bool[maxRows, cols];
        var pending = new List<(string Key, int RowSpan, int ColumnSpan)>();

        foreach (var key in orderedKeys)
        {
            if (customLayout is not null && customLayout.TryGetValue(key, out var pos) && pos is { Length: >= 4 })
            {
                var r = Math.Clamp(pos[0], 0, rows - 1);
                var c = Math.Clamp(pos[1], 0, cols - 1);
                var rs = Math.Clamp(pos[2], 1, rows - r);
                var cs = Math.Clamp(pos[3], 1, cols - c);

                if (IsAreaFree(occupied, r, c, rs, cs))
                {
                    Occupy(occupied, r, c, rs, cs);
                    result[key] = new DashboardGridSlot(r, c, rs, cs);
                }
                else
                    pending.Add((key, rs, cs));
            }
            else
                pending.Add((key, 1, DefaultSpanFor(key, cols)));
        }

        foreach (var (key, rowSpan, colSpan) in pending)
        {
            var cs = Math.Clamp(colSpan, 1, cols);
            var rs = Math.Clamp(rowSpan, 1, rows);
            var slot = FirstFit(occupied, maxRows, cols, rs, cs);
            Occupy(occupied, slot.Row, slot.Column, slot.RowSpan, slot.ColumnSpan);
            result[key] = slot;
        }

        return result;
    }

    /// <summary>Primer hueco libre (arriba-izquierda, por filas) donde cabe un rectángulo de
    /// <paramref name="rowSpan"/>×<paramref name="colSpan"/>. El barrido llega hasta
    /// <paramref name="maxRows"/>, dimensionado por el llamante para que siempre haya filas vacías de
    /// sobra, así que siempre encuentra sitio.</summary>
    private static DashboardGridSlot FirstFit(bool[,] occupied, int maxRows, int cols, int rowSpan, int colSpan)
    {
        var rs = Math.Min(rowSpan, maxRows);
        var cs = Math.Min(colSpan, cols);

        for (var r = 0; r + rs <= maxRows; r++)
        {
            for (var c = 0; c + cs <= cols; c++)
            {
                if (IsAreaFree(occupied, r, c, rs, cs))
                    return new DashboardGridSlot(r, c, rs, cs);
            }
        }

        // Inalcanzable con un maxRows dimensionado como arriba; una fila propia al final antes que
        // devolver un solape si algún llamante futuro lo aprieta más.
        return new DashboardGridSlot(Math.Max(0, maxRows - rs), 0, rs, cs);
    }

    private static bool IsAreaFree(bool[,] occupied, int row, int column, int rowSpan, int columnSpan)
    {
        for (var r = row; r < row + rowSpan; r++)
        {
            for (var c = column; c < column + columnSpan; c++)
            {
                if (r < 0 || c < 0 || r >= occupied.GetLength(0) || c >= occupied.GetLength(1)) return false;
                if (occupied[r, c]) return false;
            }
        }
        return true;
    }

    private static void Occupy(bool[,] occupied, int row, int column, int rowSpan, int columnSpan)
    {
        for (var r = row; r < row + rowSpan; r++)
            for (var c = column; c < column + columnSpan; c++)
                if (r >= 0 && c >= 0 && r < occupied.GetLength(0) && c < occupied.GetLength(1))
                    occupied[r, c] = true;
    }

    /// <summary>Si dos colocaciones comparten alguna celda. Lo usa el editor de Ajustes para decidir en
    /// vivo (mientras se arrastra) si el hueco bajo el puntero es válido, con la misma definición de
    /// "solape" que aplica <see cref="NormalizeCustom"/> al guardar.</summary>
    public static bool Overlaps(DashboardGridSlot a, DashboardGridSlot b)
        => a.Column < b.Column + b.ColumnSpan && b.Column < a.Column + a.ColumnSpan
        && a.Row < b.Row + b.RowSpan && b.Row < a.Row + a.RowSpan;

    /// <summary>Si <paramref name="candidate"/> cabe en la rejilla y no pisa a ninguna otra ficha
    /// (ignorando la que se está moviendo, <paramref name="ignoreKey"/>).</summary>
    public static bool CanPlace(
        IReadOnlyDictionary<string, DashboardGridSlot> placed,
        string? ignoreKey,
        DashboardGridSlot candidate,
        int gridRows,
        int gridColumns)
    {
        var rows = ClampDimension(gridRows);
        var cols = ClampDimension(gridColumns);

        if (candidate.Row < 0 || candidate.Column < 0 || candidate.RowSpan < 1 || candidate.ColumnSpan < 1) return false;
        if (candidate.Row + candidate.RowSpan > rows || candidate.Column + candidate.ColumnSpan > cols) return false;

        foreach (var (key, slot) in placed)
        {
            if (key == ignoreKey) continue;
            if (Overlaps(candidate, slot)) return false;
        }

        return true;
    }

    /// <summary>Tamaño natural (filas × columnas) de una plantilla — lo que ocupa su propia tabla de
    /// tramos. Al pasar de una plantilla a Personalizado, la rejilla del editor adopta este tamaño para
    /// que la conversión sea idéntica en pantalla en vez de recortar la plantilla a la rejilla que
    /// hubiera configurada antes.</summary>
    public static (int Rows, int Columns) NaturalSizeOf(string style)
        => Templates.TryGetValue(style, out var slots)
            ? (ClampDimension(slots.Max(s => s.Row + s.RowSpan)), DefaultColumns)
            : (ClampDimension(DefaultRows), DefaultColumns);

    /// <summary>Semilla de <see cref="Models.VaultSettings.DashboardCustomLayout"/> a partir de otra
    /// organización: convierte la geometría que <paramref name="fromStyle"/> daría a estas secciones en
    /// posiciones editables una a una. Es lo que hace que "personalizar" no empiece nunca de un lienzo en
    /// blanco — el usuario elige la plantilla que más se le parece y a partir de ahí mueve fichas.</summary>
    public static Dictionary<string, int[]> BuildCustomLayoutFrom(
        IReadOnlyList<string> orderedKeys,
        string fromStyle,
        int gridRows,
        int gridColumns)
    {
        var rows = ClampDimension(gridRows);
        var cols = ClampDimension(gridColumns);

        // Classic vertido en una rejilla de N columnas sería una única columna de filas a todo lo ancho:
        // correcto, pero deja al usuario sin nada que reorganizar. Se siembra igualmente tal cual — es
        // exactamente lo que la plantilla dice — y el botón "auto-organizar" del editor ofrece la
        // alternativa compacta.
        var slots = Compute(orderedKeys, fromStyle, null, rows, cols);
        var normalized = NormalizeCustom(
            orderedKeys,
            slots.ToDictionary(kv => kv.Key, kv => new[] { kv.Value.Row, kv.Value.Column, kv.Value.RowSpan, kv.Value.ColumnSpan }),
            rows,
            cols);

        return normalized.ToDictionary(kv => kv.Key, kv => new[] { kv.Value.Row, kv.Value.Column, kv.Value.RowSpan, kv.Value.ColumnSpan });
    }

    /// <summary>Recoloca todas las secciones visibles por primer ajuste conservando su tamaño actual —
    /// el "auto-organizar" del editor, que compacta la rejilla hacia arriba-izquierda después de un rato
    /// moviendo fichas a mano.</summary>
    public static Dictionary<string, int[]> AutoArrange(
        IReadOnlyList<string> orderedKeys,
        IReadOnlyDictionary<string, int[]>? currentLayout,
        int gridRows,
        int gridColumns)
    {
        var rows = ClampDimension(gridRows);
        var cols = ClampDimension(gridColumns);
        var maxRows = rows + orderedKeys.Count;
        var occupied = new bool[maxRows, cols];
        var result = new Dictionary<string, int[]>();

        foreach (var key in orderedKeys)
        {
            var rs = 1;
            var cs = DefaultSpanFor(key, cols);
            if (currentLayout is not null && currentLayout.TryGetValue(key, out var pos) && pos is { Length: >= 4 })
            {
                rs = Math.Clamp(pos[2], 1, rows);
                cs = Math.Clamp(pos[3], 1, cols);
            }

            var slot = FirstFit(occupied, maxRows, cols, rs, cs);
            Occupy(occupied, slot.Row, slot.Column, slot.RowSpan, slot.ColumnSpan);
            result[key] = [slot.Row, slot.Column, slot.RowSpan, slot.ColumnSpan];
        }

        return result;
    }
}
