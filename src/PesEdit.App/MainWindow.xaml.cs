using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PesEdit.App.Services;
using PesEdit.App.ViewModels;

namespace PesEdit.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    private readonly Settings _settings;

    public MainWindow(MainViewModel viewModel, Settings settings)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _settings = settings;
        Canvas.OverlayDragged += OnOverlayDragged;
        Canvas.BlockClicked += _viewModel.ToggleBlock;
        // Open where it was last closed; the first time (or if that place is off screen), fit the toolbar.
        if (!RestorePlacement())
            Loaded += (_, _) => WidenToFitToolbar();
    }

    /// <summary>Puts the window back where it was last closed. False if there is nothing saved or it would be off screen.</summary>
    private bool RestorePlacement()
    {
        if (_settings.Window is not { } w || w.Width < MinWidth || w.Height < MinHeight) return false;
        // Its title bar must be on the screens as they are now (a second monitor may have been unplugged).
        var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                               SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(w.Left + 50, w.Top, Math.Max(1, w.Width - 100), 30);
        if (!screens.IntersectsWith(titleBar)) return false;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = w.Left;
        Top = w.Top;
        Width = w.Width;
        Height = w.Height;
        if (w.Maximized) WindowState = WindowState.Maximized;
        return true;
    }

    private void SavePlacement()
    {
        // RestoreBounds is the normal size even when maximised, so un-maximising next time goes back to it.
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (r.IsEmpty) return;
        _settings.Window = new WindowPlacement(r.Left, r.Top, r.Width, r.Height, WindowState == WindowState.Maximized);
        _settings.Save();
    }

    /// <summary>
    /// Widens the window, if it fits on the screen, so the toolbar is on one line. How wide that is
    /// depends on the Windows display scaling and fonts, so it is measured rather than fixed.
    /// </summary>
    private void WidenToFitToolbar()
    {
        if (WindowState != WindowState.Normal) return;
        Toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var border = (FrameworkElement)Toolbar.Parent;
        var chrome = ActualWidth - border.ActualWidth; // window frame
        var wanted = Toolbar.DesiredSize.Width + ((Border)border).Padding.Left + ((Border)border).Padding.Right + chrome + 2;
        Toolbar.InvalidateMeasure(); // let the normal layout measure it again at the real width
        var screen = SystemParameters.WorkArea;
        var width = Math.Min(wanted, screen.Width);
        if (width <= ActualWidth) return;
        Width = width;
        Left = screen.Left + (screen.Width - width) / 2; // stay centred
    }

    /// <summary>Scrolls the colours list so the selected colour (perhaps picked on the design) can be seen.</summary>
    private void OnColourListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: { } item } list) list.ScrollIntoView(item);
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
        else SavePlacement();
    }
}
