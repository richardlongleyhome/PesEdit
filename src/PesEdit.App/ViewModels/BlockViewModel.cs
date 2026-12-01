using System.Windows.Media;
using PesEdit.Core.Model;

namespace PesEdit.App.ViewModels;

/// <summary>One row in the colour list.</summary>
public sealed class BlockViewModel(int index, ColorBlock block)
{
    public int Index { get; } = index;
    public int Number => Index + 1;
    public PecThread Thread { get; } = block.Thread;
    public string ThreadName => Thread.Name;
    public string ThreadNumber => $"#{Thread.Index}";
    public int StitchCount { get; } = block.SewnStitchCount;
    public Brush Swatch { get; } = ThreadBrushes.For(block.PecColorIndex);
}

/// <summary>One button in the thread palette.</summary>
public sealed class PaletteThreadViewModel(PecThread thread)
{
    public PecThread Thread { get; } = thread;
    public int Index => Thread.Index;
    public string Tooltip => $"{Thread.Index}  {Thread.Name}";
    public Brush Swatch { get; } = ThreadBrushes.For(thread.Index);
}

public static class ThreadBrushes
{
    private static readonly Dictionary<int, SolidColorBrush> Cache = [];

    public static SolidColorBrush For(int pecIndex)
    {
        if (Cache.TryGetValue(pecIndex, out var brush)) return brush;
        var t = PecPalette.Get(pecIndex);
        brush = new SolidColorBrush(Color.FromRgb(t.R, t.G, t.B));
        brush.Freeze();
        return Cache[pecIndex] = brush;
    }
}
