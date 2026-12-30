using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace enki.Views;

/// <summary>Posiciones de desplazamiento de un árbol de vistas, para devolverlas a otro construido sobre los
/// mismos ViewModels: al cambiar de diseño las vistas se crean de nuevo.</summary>
public sealed class ScrollMemory
{
    // Por nombre, control propietario y tipo de datos, y no por instancia: un refresco de textos puede volver a
    // crear los ViewModels de cada fila, que conservan el orden.
    private readonly record struct Key(string? Name, string? Owner, Type? Data, int Index);

    private readonly Dictionary<Key, Vector> _offsets = [];

    public bool IsEmpty => _offsets.Count == 0;

    public static ScrollMemory Capture(Control root)
    {
        var memory = new ScrollMemory();
        foreach (var (key, viewer) in Walk(root))
            if (viewer.Offset != default) memory._offsets[key] = viewer.Offset;
        return memory;
    }

    public void Restore(Control root)
    {
        // De fuera hacia dentro, con la medida al día: un desplazamiento sin contenido medido se recorta a cero.
        foreach (var (key, viewer) in Walk(root))
        {
            if (!_offsets.TryGetValue(key, out var offset)) continue;
            viewer.UpdateLayout();
            viewer.Offset = offset;
        }
    }

    // Las secciones tienen su propia memoria: la del marco no entra en ellas.
    private static IEnumerable<(Key, ScrollViewer)> Walk(Control root)
    {
        var seen = new Dictionary<Key, int>();
        foreach (var viewer in root.GetVisualDescendants().OfType<ScrollViewer>().ToList())
        {
            if (viewer.GetVisualAncestors().TakeWhile(a => !ReferenceEquals(a, root)).Any(a => a is SectionHost))
                continue;
            var owner = viewer.TemplatedParent as Control;
            var id = new Key(viewer.Name, owner?.Name ?? owner?.GetType().Name, viewer.DataContext?.GetType(), 0);
            seen.TryGetValue(id, out var index);
            seen[id] = index + 1;
            yield return (id with { Index = index }, viewer);
        }
    }
}

/// <summary>Desplazamiento de una shell: el de su marco y el de cada sección, por tipo de ViewModel.</summary>
public sealed record ShellScroll(ScrollMemory Frame, IReadOnlyDictionary<Type, ScrollMemory> Pages);
