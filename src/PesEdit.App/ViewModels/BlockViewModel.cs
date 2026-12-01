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

    /// <summary>The Brother thread number shown on the machine, e.g. "800", or empty if unconfirmed.</summary>
    public string ThreadNumber => Thread.BrotherCode ?? "";

    /// <summary>Small note under the name: appliqué steps aren't threads; otherwise flags a missing number.</summary>
    public string Note =>
        Thread.IsApplique ? "appliqué step, not a thread colour"
        : Thread.BrotherCode is null ? "thread number not confirmed"
        : "";
    public int StitchCount { get; } = block.SewnStitchCount;
    public Brush Swatch { get; } = ThreadBrushes.For(block.PecColorIndex);
}

/// <summary>One button in the thread palette.</summary>
public sealed class PaletteThreadViewModel(PecThread thread)
{
    public PecThread Thread { get; } = thread;
    public int Index => Thread.Index;

    /// <summary>Number printed on the swatch: the Brother thread number, if known.</summary>
    public string Label => Thread.BrotherCode ?? "";

    public string Tooltip => Thread.BrotherCode is null
        ? $"{Thread.Name} (thread number not confirmed)"
        : $"{Thread.BrotherCode}  {Thread.Name}";

    /// <summary>Matches a search by thread number (start of the number) or by name.</summary>
    public bool Matches(string search)
    {
        search = search.Trim();
        if (search.Length == 0) return true;
        if (search.All(char.IsAsciiDigit))
        {
            if (Thread.BrotherCode is not { } code) return false;
            // "800", "80" and "8" match 800. Leading zeros are optional: "7", "07" and "007" all find 007.
            if (code.StartsWith(search)) return true;
            if (search.StartsWith('0'))
                return search.Length < 3 && code == search.PadLeft(3, '0'); // "07" also means 007
            return code.TrimStart('0').StartsWith(search);
        }
        return Thread.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase);
    }
    public Brush Swatch { get; } = ThreadBrushes.For(thread.Index);
}

public static class ThreadBrushes
{
    // Thread-safe: brushes are frozen, so they can be shared across threads.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, SolidColorBrush> Cache = new();

    public static SolidColorBrush For(int pecIndex) => Cache.GetOrAdd(pecIndex, static index =>
    {
        var t = PecPalette.Get(index);
        var brush = new SolidColorBrush(Color.FromRgb(t.R, t.G, t.B));
        brush.Freeze();
        return brush;
    });
}
