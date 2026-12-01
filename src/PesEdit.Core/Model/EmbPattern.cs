namespace PesEdit.Core.Model;

[Flags]
public enum StitchFlags
{
    /// <summary>A normal sewn stitch.</summary>
    None = 0,

    /// <summary>The needle moves here without sewing.</summary>
    Jump = 1,

    /// <summary>The thread is trimmed before moving here (always with Jump).</summary>
    Trim = 2,
}

/// <summary>
/// One needle position in absolute coordinates, in units of 0.1 mm.
/// Y increases downwards, as on screen and in PEC files.
/// Doubles are used so repeated transforms don't accumulate rounding errors.
/// </summary>
public readonly record struct StitchPoint(double X, double Y, StitchFlags Flags = StitchFlags.None)
{
    public bool IsJump => (Flags & StitchFlags.Jump) != 0;
    public bool IsTrim => (Flags & StitchFlags.Trim) != 0;
}

/// <summary>All the stitches sewn with one thread, between two colour changes.</summary>
public sealed class ColorBlock
{
    public ColorBlock(int pecColorIndex, IEnumerable<StitchPoint>? stitches = null)
    {
        PecColorIndex = pecColorIndex;
        Stitches = stitches?.ToList() ?? [];
    }

    /// <summary>Index into <see cref="PecPalette"/> (1-64). This is what the machine uses.</summary>
    public int PecColorIndex { get; set; }

    public List<StitchPoint> Stitches { get; }

    public PecThread Thread => PecPalette.Get(PecColorIndex);

    public int SewnStitchCount => Stitches.Count(s => !s.IsJump);

    /// <summary>
    /// Size relative to this block's original design (1 = as opened), per axis. Tracked per block
    /// because a combined design can contain parts resized by different amounts. Not stored in the file.
    /// </summary>
    public double ScaleFromOriginalX { get; set; } = 1;

    /// <inheritdoc cref="ScaleFromOriginalX"/>
    public double ScaleFromOriginalY { get; set; } = 1;

    /// <summary>
    /// Stitch density relative to the original (1 = original; 2 = rows twice as close,
    /// e.g. after shrinking to 50% without thinning). Not stored in the file.
    /// </summary>
    public double DensityFromOriginal { get; set; } = 1;

    public ColorBlock Clone() => new(PecColorIndex, Stitches)
    {
        ScaleFromOriginalX = ScaleFromOriginalX,
        ScaleFromOriginalY = ScaleFromOriginalY,
        DensityFromOriginal = DensityFromOriginal,
    };
}

public readonly record struct Bounds(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
    public double CenterX => (Left + Right) / 2;
    public double CenterY => (Top + Bottom) / 2;

    public static readonly Bounds Empty = new(0, 0, 0, 0);
}

/// <summary>An embroidery design: an ordered list of colour blocks.</summary>
public sealed class EmbPattern
{
    public string Name { get; set; } = "Untitled";

    public List<ColorBlock> Blocks { get; } = [];

    /// <summary>
    /// The two size fields from the PEC stitch block header, as read from the original file.
    /// PE-Design writes the hoop size here (e.g. 1300 x 1800); other tools write the design size.
    /// Kept so re-saved files match what the machine has always been given.
    /// </summary>
    public (short Width, short Height)? PecSizeFields { get; set; }

    /// <summary>
    /// Size relative to the original, per axis: the smallest of any part (1 = original).
    /// Used to warn about shrinking too far in total, across several resizes.
    /// </summary>
    public double ScaleFromOriginalX => Blocks.Count == 0 ? 1 : Blocks.Min(b => b.ScaleFromOriginalX);

    /// <inheritdoc cref="ScaleFromOriginalX"/>
    public double ScaleFromOriginalY => Blocks.Count == 0 ? 1 : Blocks.Min(b => b.ScaleFromOriginalY);

    /// <summary>Largest size relative to the original of any part, per axis. Used to warn about enlarging too far.</summary>
    public (double X, double Y) LargestScaleFromOriginal => Blocks.Count == 0
        ? (1, 1)
        : (Blocks.Max(b => b.ScaleFromOriginalX), Blocks.Max(b => b.ScaleFromOriginalY));

    /// <summary>Stitch density relative to the original: the densest part (1 = original).</summary>
    public double DensityFromOriginal => Blocks.Count == 0 ? 1 : Blocks.Max(b => b.DensityFromOriginal);

    public int TotalSewnStitches => Blocks.Sum(b => b.SewnStitchCount);

    /// <summary>Extent of the sewn stitches (jumps excluded), in 0.1 mm.</summary>
    public Bounds GetBounds()
    {
        double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
        var any = false;
        foreach (var block in Blocks)
        foreach (var s in block.Stitches)
        {
            if (s.IsJump) continue;
            any = true;
            if (s.X < l) l = s.X;
            if (s.X > r) r = s.X;
            if (s.Y < t) t = s.Y;
            if (s.Y > b) b = s.Y;
        }
        return any ? new Bounds(l, t, r, b) : Bounds.Empty;
    }

    public EmbPattern Clone()
    {
        var copy = new EmbPattern
        {
            Name = Name,
            PecSizeFields = PecSizeFields,
        };
        copy.Blocks.AddRange(Blocks.Select(b => b.Clone()));
        return copy;
    }
}
