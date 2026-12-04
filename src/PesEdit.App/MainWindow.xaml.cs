using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PesEdit.App.ViewModels;

namespace PesEdit.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        Canvas.OverlayDragged += OnOverlayDragged;
        Canvas.BlockClicked += _viewModel.ToggleBlock;
    }

    /// <summary>Clicking the selected colour in the list again deselects it, showing all colours.</summary>
    private void OnColourListMouseDown(object sender, MouseButtonEventArgs e)
    {
        var item = ItemsControl.ContainerFromElement((ListBox)sender, (DependencyObject)e.OriginalSource) as ListBoxItem;
        if (item is { IsSelected: true, DataContext: BlockViewModel block })
        {
            _viewModel.ToggleBlock(block.Index);
            e.Handled = true;
        }
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => Canvas.Zoom(1.25);
    private void OnZoomOut(object sender, RoutedEventArgs e) => Canvas.Zoom(1 / 1.25);
    private void OnFit(object sender, RoutedEventArgs e) => Canvas.FitToHoop();

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = GetDroppedPes(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (GetDroppedPes(e) is { } path && _viewModel.ConfirmDiscard())
            _viewModel.Load(path);
    }

    private static string? GetDroppedPes(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files &&
        string.Equals(Path.GetExtension(files[0]), ".pes", StringComparison.OrdinalIgnoreCase)
            ? files[0]
            : null;

    private void OnOverlayDragged(Vector moved) => _viewModel.MovePlacing(moved.X, moved.Y);

    /// <summary>Arrow keys move a design being added: 1 mm, or 0.1 mm with Shift. Not while typing in a box.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_viewModel.IsPlacing || Keyboard.FocusedElement is TextBox or ComboBox) return;
        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 1 : 10;
        (double X, double Y)? move = e.Key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => null,
        };
        if (move is not { } m) return;
        _viewModel.MovePlacing(m.X, m.Y);
        e.Handled = true;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_viewModel.ConfirmDiscard()) e.Cancel = true;
    }
}
