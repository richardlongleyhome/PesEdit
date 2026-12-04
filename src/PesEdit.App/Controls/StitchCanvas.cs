using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PesEdit.App.ViewModels;
using PesEdit.Core.Model;

namespace PesEdit.App.Controls;

/// <summary>
/// Draws a design in thread colours, centred in the selected hoop, with a 10 mm grid.
/// Mouse wheel zooms, dragging pans, double-click away from the stitches fits the hoop to the window.
/// Clicking picks the colour under the mouse. The selected colour is drawn normally and the rest are faded.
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
    public static readonly DependencyProperty OverlayProperty = Register(nameof(Overlay), typeof(EmbPattern), null, rebuild: true);
    public static readonly DependencyProperty OverlayVersionProperty = Register(nameof(OverlayVersion), typeof(int), 0, rebuild: true);

    /// <summary>A design being added: drawn in full colour over the faded design, and draggable.</summary>
    public EmbPattern? Overlay { get => (EmbPattern?)GetValue(OverlayProperty); set => SetValue(OverlayProperty, value); }
    public int OverlayVersion { get => (int)GetValue(OverlayVersionProperty); set => SetValue(OverlayVersionProperty, value); }

    /// <summary>Raised when the user finishes dragging the overlay, with the move in design units (0.1 mm).</summary>
    public event Action<Vector>? OverlayDragged;

    /// <summary>Raised when the user clicks without dragging, with the index of the colour clicked, or -1 for none.</summary>
    public event Action<int>? BlockClicked;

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

    private static readonly Pen OverlayFramePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x1E, 0x6F, 0xD9)), 1.5)
    {
        DashStyle = new DashStyle([4, 3], 0),
    });

    private List<(int ColorIndex, Geometry Sewn, Geometry Jumps)> _blocks = [];
    private List<(int ColorIndex, Geometry Sewn, Geometry Jumps)> _overlayBlocks = [];

    /// <summary>The overlay's extent, relative to the drawing centre.</summary>
    private Rect _overlayRect = Rect.Empty;

    // View: screen = (design - centre) * _zoom + viewport centre + _pan
    private double _zoom = 1;
    private Vector _pan;
    private Point? _dragStart;
    private Vector _panAtDragStart;
    private bool _needsFit = true;

    // Dragging the overlay: how far it has moved (design units) since the mouse went down.
    private bool _draggingOverlay;
    private Vector _overlayDrag;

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

        // Thread is roughly 0.4 mm wide; never thinner than one screen pixel.
        var threadWidth = Math.Max(4, 1.2 / _zoom);
        var jumpPen = new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0x80, 0x80, 0x80)), 1 / _zoom)
        {
            DashStyle = new DashStyle([4, 4], 0),
        };
        var placing = _overlayBlocks.Count > 0;

        for (var i = 0; i < _blocks.Count; i++)
        {
            var (colorIndex, sewn, jumps) = _blocks[i];
            // While a design is being added, the existing design is faded so the new one stands out.
            var faded = placing || (SelectedIndex >= 0 && SelectedIndex != i);
            DrawBlock(colorIndex, sewn, jumps, faded);
        }

        if (placing)
        {
            dc.PushTransform(new TranslateTransform(_overlayDrag.X, _overlayDrag.Y));
            foreach (var (colorIndex, sewn, jumps) in _overlayBlocks)
                DrawBlock(colorIndex, sewn, jumps, faded: false);
            var frame = _overlayRect;
            frame.Inflate(15, 15);
            dc.DrawRectangle(null, new Pen(OverlayFramePen.Brush, OverlayFramePen.Thickness / _zoom)
            {
                DashStyle = OverlayFramePen.DashStyle,
            }, frame);
            dc.Pop();
        }

        dc.Pop();

        void DrawBlock(int colorIndex, Geometry sewn, Geometry jumps, bool faded)
        {
            var brush = faded ? FadedBrush(colorIndex) : ThreadBrushes.For(colorIndex);
            var pen = new Pen(brush, threadWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, sewn);
            if (ShowJumps) dc.DrawGeometry(null, jumpPen, jumps);
        }
    }

    /// <summary>
    /// Builds one geometry per colour, centred on the origin (the hoop centre). With an overlay,
    /// the centre is the middle of both designs, as the machine centres the combined design.
    /// </summary>
    private void Rebuild()
    {
        _blocks = [];
        _overlayBlocks = [];
        _overlayRect = Rect.Empty;
        _overlayDrag = default;
        if (Pattern is not { } pattern)
        {
            InvalidateVisual();
            return;
        }

        var b = pattern.GetBounds();
        var overlay = Overlay;
        if (overlay is not null)
        {
            var o = overlay.GetBounds();
            b = new Bounds(Math.Min(b.Left, o.Left), Math.Min(b.Top, o.Top), Math.Max(b.Right, o.Right), Math.Max(b.Bottom, o.Bottom));
        }
        // Always centred in the hoop, as the machine does, so the hoop check on screen is true.
        // (Moving an added design shifts both designs by half the move to stay centred.)
        var centre = new Point(b.CenterX, b.CenterY);

        _blocks = BuildGeometry(pattern, centre);
        if (overlay is not null)
        {
            _overlayBlocks = BuildGeometry(overlay, centre);
            var o = overlay.GetBounds();
            _overlayRect = new Rect(o.Left - centre.X, o.Top - centre.Y, o.Width, o.Height);
        }

        InvalidateVisual();
    }

    private static List<(int ColorIndex, Geometry Sewn, Geometry Jumps)> BuildGeometry(EmbPattern pattern, Point centre)
    {
        var result = new List<(int, Geometry, Geometry)>();
        var cx = centre.X;
        var cy = centre.Y;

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
            result.Add((block.PecColorIndex, sewn, jumps));
        }
        return result;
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
        var position = e.GetPosition(this);
        if (e.ClickCount == 2)
        {
            // Double-clicking stitches counts as one click (the first already picked the colour);
            // double-clicking anywhere else fits the hoop to the window.
            if (_overlayBlocks.Count > 0 || BlockAt(position) < 0) FitToHoop();
            return;
        }
        _dragStart = position;
        _panAtDragStart = _pan;
        // Grabbing the design being added moves it; anywhere else moves the view.
        _draggingOverlay = IsOverOverlay(position);
        _overlayDrag = default;
        CaptureMouse();
        Cursor = _draggingOverlay ? Cursors.Hand : Cursors.SizeAll;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var position = e.GetPosition(this);
        if (_dragStart is not { } start || !IsMouseCaptured)
        {
            Cursor = IsOverOverlay(position) ? Cursors.Hand : null;
            return;
        }
        if (_draggingOverlay)
            _overlayDrag = (position - start) / _zoom;
        else
            _pan = _panAtDragStart + (position - start);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var moved = _overlayDrag;
        var wasDraggingOverlay = _draggingOverlay;
        var position = e.GetPosition(this);
        // A click (no drag) outside the design being added picks the colour under the mouse.
        var clicked = _dragStart is { } start && !wasDraggingOverlay && _overlayBlocks.Count == 0
                      && (position - start).Length < 4;
        _dragStart = null;
        _draggingOverlay = false;
        ReleaseMouseCapture();
        Cursor = null;
        if (wasDraggingOverlay && moved.Length >= 0.5)
            OverlayDragged?.Invoke(moved); // the view model moves the design, which rebuilds and clears the drag offset
        else
        {
            _overlayDrag = default;
            InvalidateVisual();
        }
        if (clicked) BlockClicked?.Invoke(BlockAt(position));
    }

    /// <summary>
    /// The index of the colour whose stitches are under a screen point, or -1 if none.
    /// Later colours are sewn on top, so they are checked first.
    /// </summary>
    private int BlockAt(Point screen)
    {
        var centre = new Point(ActualWidth / 2 + _pan.X, ActualHeight / 2 + _pan.Y);
        var design = new Point((screen.X - centre.X) / _zoom, (screen.Y - centre.Y) / _zoom);
        // The thread width, but at least 6 screen pixels so thin lines are easy to hit.
        var pen = new Pen(Brushes.Black, Math.Max(Math.Max(4, 1.2 / _zoom), 6 / _zoom));
        for (var i = _blocks.Count - 1; i >= 0; i--)
            if (_blocks[i].Sewn.StrokeContains(pen, design))
                return i;
        return -1;
    }

    /// <summary>Whether a screen point is on the design being added (within its frame).</summary>
    private bool IsOverOverlay(Point screen)
    {
        if (_overlayRect.IsEmpty) return false;
        var centre = new Point(ActualWidth / 2 + _pan.X, ActualHeight / 2 + _pan.Y);
        var design = new Point((screen.X - centre.X) / _zoom, (screen.Y - centre.Y) / _zoom);
        var frame = _overlayRect;
        frame.Inflate(30, 30); // 3 mm grace, so thin designs are easy to grab
        return frame.Contains(design);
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
            // Refit when a design is first shown, and when a design to add appears (it may be outside the view).
            if (refit || (name is nameof(Pattern) or nameof(Overlay) && e.OldValue is null && e.NewValue is not null))
                canvas.FitToHoop();
            canvas.InvalidateVisual();
        }));
}
