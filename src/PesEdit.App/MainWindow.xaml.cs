using System.ComponentModel;
using System.Windows;
using PesEdit.App.ViewModels;

namespace PesEdit.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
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

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_viewModel.ConfirmDiscard()) e.Cancel = true;
    }
}
