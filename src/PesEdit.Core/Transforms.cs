using PesEdit.Core.Model;

namespace PesEdit.Core;

/// <summary>Edits applied to a whole design. All geometric edits work about the design's centre.</summary>
public static class Transforms
{
    /// <summary>Beyond this change in size, stitch density noticeably suffers (a common embroidery rule of thumb).</summary>
    public const double SafeScaleMin = 0.8, SafeScaleMax = 1.2;

    public static void Translate(EmbPattern pattern, double dx, double dy) =>
        Apply(pattern, (x, y) => (x + dx, y + dy));

    /// <summary>Scales about the centre. 1.0 = unchanged.</summary>
    public static void Scale(EmbPattern pattern, double scaleX, double scaleY)
    {
        if (scaleX <= 0 || scaleY <= 0) throw new ArgumentOutOfRangeException(nameof(scaleX), "Scale must be positive.");
        var c = pattern.GetBounds();
        Apply(pattern, (x, y) => (c.CenterX + (x - c.CenterX) * scaleX, c.CenterY + (y - c.CenterY) * scaleY));

        // Track the total change since the design was opened. Rows get closer (denser) as the design shrinks.
        pattern.ScaleFromOriginalX *= scaleX;
        pattern.ScaleFromOriginalY *= scaleY;
        pattern.DensityFromOriginal /= Math.Sqrt(scaleX * scaleY);
    }

    /// <summary>
    /// The size relative to the original that a resize would produce, per axis.
    /// Used to decide whether to warn, based on the total change rather than this step alone.
    /// </summary>
    public static (double X, double Y) ScaleAfter(EmbPattern pattern, double scaleX, double scaleY) =>
        (pattern.ScaleFromOriginalX * scaleX, pattern.ScaleFromOriginalY * scaleY);

    /// <summary>Rotates clockwise (as seen on screen) by the given angle in degrees.</summary>
    public static void Rotate(EmbPattern pattern, double degrees)
    {
        var c = pattern.GetBounds();
        var rad = degrees * Math.PI / 180;
        var (sin, cos) = Math.SinCos(rad);

        // Exact values for right angles avoid tiny floating-point drift.
        if (degrees % 90 == 0)
        {
            sin = Math.Round(sin);
            cos = Math.Round(cos);
        }

        Apply(pattern, (x, y) =>
        {
            var px = x - c.CenterX;
            var py = y - c.CenterY;
            // Y points down, so this matrix turns clockwise on screen.
            return (c.CenterX + px * cos - py * sin, c.CenterY + px * sin + py * cos);
        });

        // Keep the size-from-original tracking pointing the right way: a quarter turn swaps width and
        // height; at other angles, uneven scaling can't be separated, so use the average.
        var quarterTurns = Math.Abs(degrees % 180);
        if (quarterTurns == 90)
        {
            (pattern.ScaleFromOriginalX, pattern.ScaleFromOriginalY) = (pattern.ScaleFromOriginalY, pattern.ScaleFromOriginalX);
        }
        else if (quarterTurns != 0)
        {
            var mean = Math.Sqrt(pattern.ScaleFromOriginalX * pattern.ScaleFromOriginalY);
            pattern.ScaleFromOriginalX = pattern.ScaleFromOriginalY = mean;
        }
    }

    public static void MirrorHorizontal(EmbPattern pattern)
    {
        var c = pattern.GetBounds();
        Apply(pattern, (x, y) => (2 * c.CenterX - x, y));
    }

    public static void MirrorVertical(EmbPattern pattern)
    {
        var c = pattern.GetBounds();
        Apply(pattern, (x, y) => (x, 2 * c.CenterY - y));
    }

    public static void SetColor(EmbPattern pattern, int blockIndex, int pecColorIndex)
    {
        if (pecColorIndex is < PecPalette.MinIndex or > PecPalette.MaxIndex)
            throw new ArgumentOutOfRangeException(nameof(pecColorIndex));
        pattern.Blocks[blockIndex].PecColorIndex = pecColorIndex;
    }

    /// <summary>Moves a colour block earlier (-1) or later (+1) in the sewing order.</summary>
    public static bool MoveBlock(EmbPattern pattern, int blockIndex, int direction)
    {
        var target = blockIndex + Math.Sign(direction);
        if (target < 0 || target >= pattern.Blocks.Count || blockIndex < 0 || blockIndex >= pattern.Blocks.Count)
            return false;
        (pattern.Blocks[blockIndex], pattern.Blocks[target]) = (pattern.Blocks[target], pattern.Blocks[blockIndex]);
        return true;
    }

    public static void DeleteBlock(EmbPattern pattern, int blockIndex)
    {
        if (pattern.Blocks.Count <= 1)
            throw new InvalidOperationException("A design must keep at least one colour.");
        pattern.Blocks.RemoveAt(blockIndex);
    }

    /// <summary>
    /// Joins neighbouring blocks that use the same thread, so the machine doesn't stop
    /// for a pointless colour change. Returns the number of colour changes removed.
    /// </summary>
    public static int MergeAdjacentSameColors(EmbPattern pattern)
    {
        var removed = 0;
        for (var i = pattern.Blocks.Count - 1; i > 0; i--)
        {
            if (pattern.Blocks[i].PecColorIndex != pattern.Blocks[i - 1].PecColorIndex) continue;

            var next = pattern.Blocks[i];
            // The first stitch of the later block becomes a trimmed jump, so the needle travels rather than sews.
            if (next.Stitches.Count > 0)
                next.Stitches[0] = next.Stitches[0] with { Flags = StitchFlags.Jump | StitchFlags.Trim };
            pattern.Blocks[i - 1].Stitches.AddRange(next.Stitches);
            pattern.Blocks.RemoveAt(i);
            removed++;
        }
        return removed;
    }

    private static void Apply(EmbPattern pattern, Func<double, double, (double X, double Y)> map)
    {
        foreach (var block in pattern.Blocks)
        {
            var s = block.Stitches;
            for (var i = 0; i < s.Count; i++)
            {
                var (x, y) = map(s[i].X, s[i].Y);
                s[i] = s[i] with { X = x, Y = y };
            }
        }
    }
}
