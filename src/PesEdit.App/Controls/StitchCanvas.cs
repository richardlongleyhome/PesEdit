using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PesEdit.App.ViewModels;
using PesEdit.Core.Model;

namespace PesEdit.App.Controls;

/// <summary>
/// Draws a design in thread colours, centred in the selected hoop, with a 10 mm grid.
/// Mouse wheel zooms, dragging pans, double-click fits the hoop to the window.
/// The selected colour is drawn normally and the rest are faded.
/// </summary>
public sealed class StitchCanvas : FrameworkElement
{
    public static readonly DependencyProperty PatternProperty = Register(nameof(Pattern), typeof(EmbPattern), null, rebuild: true);
    public static readonly DependencyProperty VersionProperty = Register(nameof(Version), typeof(int), 0, rebuild: true);
    public static readonly DependencyProperty SelectedIndexProperty = Register(nameof(SelectedIndex), typeof(int), -1, rebuild: false);
    public static readonly DependencyProperty ShowJumpsProperty = Register(nameof(ShowJumps), typeof(bool), false, rebuild: false);
    public static readonly DependencyProperty HoopWidthMmProperty = Register(nameof(HoopWidthMm), typeof(double), 100.0, rebuild: false, refit: true);
    public static readonly DependencyProperty HoopHeightMmProperty = Register(nameof(HoopHeightMm), typeof(double), 100.0, rebuild: false, refit: true);
    public static readonly DependencyProperty FabricColorProperty = Register(nameof(FabricColor), typeof(Color), Color.FromRgb(0xF7, 0xF4, 0xEE), rebuild: false);

    public EmbPattern? Pattern { get => (EmbPattern?)GetValue(PatternProperty); set => SetValue(PatternProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }
    public int SelectedIndex { get => (int)GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    public bool ShowJumps { get => (bool)GetValue(ShowJumpsProperty); set => SetValue(ShowJumpsProperty, value); }
    public double HoopWidthMm { get => (double)GetValue(HoopWidthMmProperty); set => SetValue(HoopWidthMmProperty, value); }
    public double HoopHeightMm { get => (double)GetValue(HoopHeightMmProperty); set => SetValue(HoopHeightMmProperty, value); }

    /// <summary>Colour of the fabric inside the hoop.</summary>
    public Color FabricColor { get => (Color)GetValue(FabricColorProperty); set => SetValue(FabricColorProperty, value); }

    private static readonly Brush Backdrop = Frozen(new SolidColorBrush(Color.FromRgb(0xD9, 0xD6, 0xD0)));
    private static readonly Pen HoopPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x5A, 0x6E, 0x8C)), 1.5));
    private static readonly Brush GridOnLight = Frozen(new SolidColorBrush(Color.FromArgb(0x30, 0x5A, 0x6E, 0x8C)));
    private static readonly Brush GridOnDark = Frozen(new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)));

    private List<(int ColorIndex, Geometry Sewn, Geometry Jumps)> _blocks = [];

    // View: screen = (design - centre) * _zoom + viewport centre + _pan
    private double _zoom = 1;
    private Vector _pan;
    private Point? _dragStart;
    private Vector _panAtDragStart;
    private bool _needsFit = true;

    public StitchCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        SizeChanged += (_, _) => { if (_needsFit) FitToHoop(); InvalidateVisual(); };
    }

    public void FitToHoop()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var (w, h) = HoopUnits();
        const double margin = 24;
        _zoom = Math.Max(0.01, Math.Min((ActualWidth - margin * 2) / w, (ActualHeight - margin * 2) / h));
        _pan = default;
        _needsFit = false;
        InvalidateVisual();
    }

    public void Zoom(double factor) => ZoomAt(new Point(ActualWidth / 2, ActualHeight / 2), factor);

    private (double W, double H) HoopUnits() => (HoopWidthMm * 10, HoopHeightMm * 10);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Backdrop, null, new Rect(RenderSize));

        var centre = new Point(ActualWidth / 2 + _pan.X, ActualHeight / 2 + _pan.Y);
        var (hw, hh) = HoopUnits();

        // Everything below is drawn in design units (0.1 mm), centred on the hoop centre.
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, centre.X, centre.Y));

        var hoop = new Rect(-hw / 2, -hh / 2, hw, hh);
        var fabric = FabricColor;
        dc.DrawRoundedRectangle(new SolidColorBrush(fabric), null, hoop, 40, 40);

        // Grid lines: faint dark lines on light fabric, faint light lines on dark fabric.
        var isDark = 0.299 * fabric.R + 0.587 * fabric.G + 0.114 * fabric.B < 128;
        var gridPen = new Pen(isDark ? GridOnDark : GridOnLight, 1 / _zoom);
        for (var x = 0.0; x <= hw / 2; x += 100)
        {
            dc.DrawLine(gridPen, new Point(x, hoop.Top), new Point(x, hoop.Bottom));
            dc.DrawLine(gridPen, new Point(-x, hoop.Top), new Point(-x, hoop.Bottom));
        }
        for (var y = 0.0; y <= hh / 2; y += 100)
        {
            dc.DrawLine(gridPen, new Point(hoop.Left, y), new Point(hoop.Right, y));
            dc.DrawLine(gridPen, new Point(hoop.Left, -y), new Point(hoop.Right, -y));
        }
        dc.DrawRoundedRectangle(null, new Pen(HoopPen.Brush, HoopPen.Thickness / _zoom), hoop, 40, 40);

        if (_blocks.Count > 0)
        {
            // Thread is roughly 0.4 mm wide; never thinner than one screen pixel.
            var threadWidth = Math.Max(4, 1.2 / _zoom);
            var jumpPen = new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0x80, 0x80, 0x80)), 1 / _zoom)
            {
                DashStyle = new DashStyle([4, 4], 0),
            };

            for (var i = 0; i < _blocks.Count; i++)
            {
                var (colorIndex, sewn, jumps) = _blocks[i];
                var faded = SelectedIndex >= 0 && SelectedIndex != i;
                var brush = faded ? FadedBrush(colorIndex) : ThreadBrushes.For(colorIndex);
                var pen = new Pen(brush, threadWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                dc.DrawGeometry(null, pen, sewn);
                if (ShowJumps) dc.DrawGeometry(null, jumpPen, jumps);
            }
        }

        dc.Pop();
    }

    /// <summary>Builds one geometry per colour, already centred on the origin (the hoop centre).</summary>
    private void Rebuild()
    {
        _blocks = [];
        if (Pattern is not { } pattern) { InvalidateVisual(); return; }

        var b = pattern.GetBounds();
        var cx = b.CenterX;
        var cy = b.CenterY;

        foreach (var block in pattern.Blocks)
        {
            var sewn = new StreamGeometry();
            var jumps = new StreamGeometry();
            using (var s = sewn.Open())
            using (var j = jumps.Open())
            {
                Point? last = null;
                var drawing = false;
                foreach (var st in block.Stitches)
                {
                    var p = new Point(st.X - cx, st.Y - cy);
                    if (st.IsJump)
                    {
                        if (last is { } from) { j.BeginFigure(from, false, false); j.LineTo(p, true, false); }
                        drawing = false;
                    }
                    else
                    {
                        if (!drawing)
                        {
                            s.BeginFigure(last ?? p, false, false);
                            drawing = true;
                        }
                        s.LineTo(p, true, true);
                    }
                    last = p;
                }
            }
            sewn.Freeze();
            jumps.Freeze();
            _blocks.Add((block.PecColorIndex, sewn, jumps));
        }

        InvalidateVisual();
    }

    // ---------------------------------------------------------------- Mouse

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ZoomAt(e.GetPosition(this), e.Delta > 0 ? 1.2 : 1 / 1.2);
        e.Handled = true;
    }

    private void ZoomAt(Point screen, double factor)
    {
        var newZoom = Math.Clamp(_zoom * factor, 0.01, 50);
        factor = newZoom / _zoom;
        // Keep the point under the mouse fixed.
        var centre = new Point(ActualWidth / 2 + _pan.X, ActualHeight / 2 + _pan.Y);
        var offset = centre - screen;
        _pan += offset * (factor - 1);
        _zoom = newZoom;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (e.ClickCount == 2) { FitToHoop(); return; }
        _dragStart = e.GetPosition(this);
        _panAtDragStart = _pan;
        CaptureMouse();
        Cursor = Cursors.SizeAll;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragStart is not { } start || !IsMouseCaptured) return;
        _pan = _panAtDragStart + (e.GetPosition(this) - start);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _dragStart = null;
        ReleaseMouseCapture();
        Cursor = null;
    }

    // ---------------------------------------------------------------- Helpers

    private static readonly Dictionary<int, Brush> FadedCache = [];

    private static Brush FadedBrush(int colorIndex)
    {
        if (FadedCache.TryGetValue(colorIndex, out var b)) return b;
        var c = ThreadBrushes.For(colorIndex).Color;
        return FadedCache[colorIndex] = Frozen(new SolidColorBrush(Color.FromArgb(0x38, c.R, c.G, c.B)));
    }

    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    private static DependencyProperty Register(string name, Type type, object? defaultValue, bool rebuild, bool refit = false) =>
        DependencyProperty.Register(name, type, typeof(StitchCanvas), new FrameworkPropertyMetadata(defaultValue, (d, e) =>
        {
            var canvas = (StitchCanvas)d;
            if (rebuild) canvas.Rebuild();
            if (refit || (name == nameof(Pattern) && e.OldValue is null)) canvas.FitToHoop();
            canvas.InvalidateVisual();
        }));
}
