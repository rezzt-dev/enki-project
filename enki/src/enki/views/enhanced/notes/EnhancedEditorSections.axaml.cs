using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using enki.ViewModels;
using Material.Icons.Avalonia;

namespace enki.Views;

/// <summary>Panel lateral del editor mejorado. Los adjuntos se leen del documento y el historial del disco,
/// así que solo se cargan con su sección abierta. Qué secciones están abiertas vale para esta sesión.</summary>
public partial class EnhancedEditorSections : UserControl
{
    private readonly DispatcherTimer _attachmentsDebounce = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private TextDocument? _document;

    public EnhancedEditorSections()
    {
        InitializeComponent();
        _attachmentsDebounce.Tick += (_, _) =>
        {
            _attachmentsDebounce.Stop();
            RefreshAttachments();
        };
        AttachmentsSection.PropertyChanged += (_, e) => { if (e.Property == Expander.IsExpandedProperty) RefreshAttachments(); };
        HistorySection.PropertyChanged += (_, e) => { if (e.Property == Expander.IsExpandedProperty) ReloadHistory(); };
        DataContextChanged += (_, _) => Watch(Vm?.Document);
        AttachedToVisualTree += (_, _) => Watch(Vm?.Document);
        DetachedFromVisualTree += (_, _) => Watch(null);
    }

    private EditorViewModel? Vm => DataContext as EditorViewModel;

    /// <summary>Ocupa el sitio de las pestañas de <paramref name="panel"/> y se queda con su contenido.</summary>
    public void Adopt(Border panel)
    {
        var grid = (Grid)panel.Child!;
        var scroll = (ScrollViewer)grid.Children[1];
        var host = (StackPanel)scroll.Content!;
        var pages = host.Children.OfType<StackPanel>().ToArray();
        host.Children.Clear();
        foreach (var page in pages)
        {
            // Cada página la enseñaba su pestaña.
            BindingOperations.GetBindingExpressionBase(page, IsVisibleProperty)?.Dispose();
            page.IsVisible = true;
        }

        var (outline, links, stats, history) = (pages[0], pages[1], pages[2], pages[3]);
        var related = (StackPanel)links.Children[2];
        var mentions = (StackPanel)links.Children[3];
        links.Children.Remove(related);
        links.Children.Remove(mentions);
        // Su rótulo pasa a ser el de la sección.
        related.Children.RemoveAt(0);
        mentions.Children.RemoveAt(0);

        foreach (var empty in new[] { outline.Children[1], links.Children[1], history.Children[1] }) Flatten((Border)empty);
        foreach (var card in stats.Children.OfType<Border>())
        {
            card.Classes.Remove("card");
            card.Padding = default;
            var caption = (StackPanel)((StackPanel)card.Child!).Children[0];
            caption.Children.RemoveAll(caption.Children.OfType<MaterialIcon>().ToArray());
        }

        OutlineSection.Content = outline;
        LinksSection.Content = links;
        RelatedSection.Content = related;
        MentionsSection.Content = mentions;
        StatsSection.Content = stats;
        HistorySection.Content = history;

        grid.Children.RemoveAt(0);
        scroll.Content = this;
    }

    // El estado vacío, sin recuadro ni icono y alineado con las filas.
    private static void Flatten(Border empty)
    {
        empty.Classes.Remove("card");
        empty.Padding = new Thickness(0, 4);
        var content = (StackPanel)empty.Child!;
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        content.Children.RemoveAll(content.Children.OfType<MaterialIcon>().ToArray());
        foreach (var text in content.Children.OfType<TextBlock>())
        {
            text.HorizontalAlignment = HorizontalAlignment.Left;
            text.TextAlignment = TextAlignment.Left;
            text.TextWrapping = TextWrapping.Wrap;
        }
    }

    private void Watch(TextDocument? document)
    {
        if (_document is not null) _document.TextChanged -= OnTextChanged;
        _document = document;
        _attachmentsDebounce.Stop();
        if (document is null) return;
        document.TextChanged += OnTextChanged;
        RefreshAttachments();
        ReloadHistory();
    }

    private void OnTextChanged(object? sender, EventArgs e)
    {
        if (!AttachmentsSection.IsExpanded) return;
        _attachmentsDebounce.Stop();
        _attachmentsDebounce.Start();
    }

    // Con los visores abiertos la lista es suya: rehacerla perdería la selección.
    private void RefreshAttachments()
    {
        if (AttachmentsSection.IsExpanded && Vm is { IsAttachmentsOpen: false } vm) vm.RefreshAttachments();
    }

    private void ReloadHistory()
    {
        if (HistorySection.IsExpanded) Vm?.History.Reload();
    }

    private void OnAttachmentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: NoteAttachmentItemViewModel item } || Vm is not { } vm) return;
        vm.PreviewAttachmentCommand.Execute(item);
        vm.IsAttachmentsOpen = true;
    }
}
