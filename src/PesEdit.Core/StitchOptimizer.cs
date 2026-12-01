using PesEdit.Core.Model;

namespace PesEdit.Core;

/// <summary>
/// Reduces stitches after shrinking a design.
///
/// A .pes file holds only stitches, not the shapes they fill, so this works from stitch
/// patterns alone. It can't re-digitise a design, but it can fix the two main problems
/// caused by shrinking: stitches too short to sew, and rows packed too densely.
/// </summary>
public static class StitchOptimizer
{
    /// <summary>Stitches shorter than this (0.4 mm) tend to break thread or bunch up.</summary>
    public const double DefaultMinStitchLength = 4;

    /// <summary>
    /// Stitches at the start and end of every run that are never removed: they are usually the
    /// tie-in / tie-off locking stitches that stop the thread unravelling.
    /// </summary>
    public const int ProtectedEndStitches = 3;

    /// <summary>Rows closer than this (1 mm) count as a dense, back-and-forth area (fill or satin).</summary>
    public const double DenseRowSpacing = 10;

    /// <summary>A back-and-forth area needs at least this many passes before it's thinned.</summary>
    private const int MinPassesToThin = 6;

    /// <summary>
    /// Removes sewn stitches shorter than <paramref name="minLength"/> (0.1 mm units), except the
    /// protected tie-in/tie-off stitches at each end of a run. Jumps and trims are never touched.
    /// Returns the number of stitches removed.
    /// </summary>
    public static int RemoveShortStitches(EmbPattern pattern, double minLength = DefaultMinStitchLength)
    {
        var removed = 0;
        foreach (var block in pattern.Blocks)
        {
            var src = block.Stitches;
            var result = new List<StitchPoint>(src.Count);

            // Runs cover every stitch in order (jumps are runs of one, copied unchanged).
            foreach (var (start, end) in Runs(src))
                removed += FilterRun(src, start, end, result, minLength);

            block.Stitches.Clear();
            block.Stitches.AddRange(result);
        }
        return removed;
    }

    /// <summary>
    /// Thins dense back-and-forth areas (fill rows, satin zig-zags), keeping roughly
    /// <paramref name="keepRatio"/> of the rows. Rows are removed in pairs so the needle always
    /// continues from the correct side. Running stitches and outlines aren't affected.
    /// Returns the number of stitches removed.
    /// </summary>
    public static int ThinDenseAreas(EmbPattern pattern, double keepRatio)
    {
        var removed = 0;
        foreach (var block in pattern.Blocks)
            removed += ThinBlock(block, keepRatio);
        return removed;
    }

    /// <summary>
    /// Thins each colour back to its own original density. Parts of a combined design may have
    /// been resized by different amounts, so each block uses its own ratio.
    /// Returns the number of stitches removed.
    /// </summary>
    public static int RestoreOriginalDensity(EmbPattern pattern)
    {
        var removed = 0;
        foreach (var block in pattern.Blocks)
            removed += ThinBlock(block, block.DensityFromOriginal <= 1 ? 1 : 1 / block.DensityFromOriginal);
        return removed;
    }

    private static int ThinBlock(ColorBlock block, double keepRatio)
    {
        if (keepRatio >= 0.999) return 0;
        keepRatio = Math.Clamp(keepRatio, 0.25, 1);

        var src = block.Stitches;
        var drop = new bool[src.Count];

        foreach (var (start, end) in Runs(src))
        {
            if (src[start].IsJump) continue;
            MarkThinning(src, start, end, keepRatio, drop);
        }

        var removed = 0;
        var kept = new List<StitchPoint>(src.Count);
        for (var i = 0; i < src.Count; i++)
        {
            if (drop[i]) removed++;
            else kept.Add(src[i]);
        }
        block.Stitches.Clear();
        block.Stitches.AddRange(kept);
        block.DensityFromOriginal *= keepRatio;
        return removed;
    }

    /// <summary>How much of each dense area to keep to bring density back to the original's.</summary>
    public static double KeepRatioToRestoreDensity(EmbPattern pattern) =>
        pattern.DensityFromOriginal <= 1 ? 1 : 1 / pattern.DensityFromOriginal;

    // ------------------------------------------------------------------ internals

    /// <summary>
    /// Splits a block into runs: each jump is its own run, and each unbroken sequence of sewn
    /// stitches is a run. Returned as [start, end) index ranges covering the whole list in order.
    /// </summary>
    private static IEnumerable<(int Start, int End)> Runs(List<StitchPoint> s)
    {
        var i = 0;
        while (i < s.Count)
        {
            if (s[i].IsJump)
            {
                yield return (i, i + 1);
                i++;
                continue;
            }
            var start = i;
            while (i < s.Count && !s[i].IsJump) i++;
            yield return (start, i);
        }
    }

    private static int FilterRun(List<StitchPoint> src, int start, int end, List<StitchPoint> result, double minLength)
    {
        var n = end - start;
        if (src[start].IsJump || n <= 2 * ProtectedEndStitches + 1)
        {
            for (var i = start; i < end; i++) result.Add(src[i]);
            return 0;
        }

        var removed = 0;
        for (var i = start; i < end; i++)
        {
            var protectedStitch = i < start + ProtectedEndStitches || i >= end - ProtectedEndStitches;
            if (!protectedStitch && result.Count > 0 && Distance(result[^1], src[i]) < minLength)
            {
                removed++;
                continue;
            }
            result.Add(src[i]);
        }
        return removed;
    }

    /// <summary>
    /// Finds passes (stretches of stitching in one direction, ending where the direction reverses),
    /// then, in areas where passes are densely packed, marks every other pair of passes for removal
    /// according to the keep ratio.
    /// </summary>
    private static void MarkThinning(List<StitchPoint> s, int start, int end, double keepRatio, bool[] drop)
    {
        // Leave the tie-in/tie-off stitches alone.
        var first = start + ProtectedEndStitches;
        var last = end - ProtectedEndStitches - 1;
        if (last - first < MinPassesToThin) return;

        // 1. Split into passes [from, to] (stitch indices). A pass ends when the next stitch
        //    heads back against the pass's overall direction (more than ~120 degrees).
        var passes = new List<(int From, int To)>();
        var passStart = first;
        double dirX = 0, dirY = 0;
        for (var k = first; k <= last; k++)
        {
            var vx = s[k].X - s[k - 1].X;
            var vy = s[k].Y - s[k - 1].Y;
            var len = Math.Sqrt(vx * vx + vy * vy);
            if (len == 0) continue;

            var dirLen = Math.Sqrt(dirX * dirX + dirY * dirY);
            if (dirLen > 0 && (vx * dirX + vy * dirY) / (len * dirLen) < -0.5)
            {
                passes.Add((passStart, k - 1));
                passStart = k;
                dirX = vx;
                dirY = vy;
            }
            else
            {
                dirX += vx;
                dirY += vy;
            }
        }
        passes.Add((passStart, last));
        if (passes.Count < MinPassesToThin) return;

        // 2. A pass is "dense" if it ends close to where the pass two before it ended (same side).
        var dense = new bool[passes.Count];
        for (var j = 2; j < passes.Count; j++)
            dense[j] = Distance(s[passes[j].To], s[passes[j - 2].To]) <= 2 * DenseRowSpacing;

        // 3. For each run of consecutive dense passes, keep the first and last two (the edges) and
        //    drop pairs in between so that about keepRatio of them remain.
        var j0 = 0;
        while (j0 < passes.Count)
        {
            if (!dense[j0]) { j0++; continue; }
            var j1 = j0;
            while (j1 + 1 < passes.Count && dense[j1 + 1]) j1++;

            // Dense passes j0..j1; the two passes before j0 belong to the same area.
            var areaStart = Math.Max(0, j0 - 2);
            if (j1 - areaStart + 1 >= MinPassesToThin)
            {
                int Size(int j) => passes[j].To - passes[j].From + 1;

                // Line pairs up so the second pass of each pair is the one with several stitches where
                // possible: e.g. comb/blanket edges go out (1 stitch), back and step along (2 stitches).
                var first0 = areaStart + 2;
                int Score(int offset)
                {
                    var n = 0;
                    for (var j = first0 + offset; j + 1 <= j1 - 2; j += 2) if (Size(j + 1) > 1) n++;
                    return n;
                }
                var startJ = first0 + (Score(1) > Score(0) ? 1 : 0);

                var acc = 0.0;
                for (var j = startJ; j + 1 <= j1 - 2; j += 2)
                {
                    acc += keepRatio;
                    if (acc >= 1)
                    {
                        acc -= 1;
                        continue; // keep this pair
                    }

                    // Drop both passes. If the second one has several stitches, keep its final point:
                    // the next pass starts there, so keeping it stops the next stitch leaning over.
                    var lastDropped = Size(j + 1) > 1 ? passes[j + 1].To - 1 : passes[j + 1].To;
                    for (var k = passes[j].From; k <= lastDropped; k++) drop[k] = true;
                }
            }
            j0 = j1 + 1;
        }
    }

    private static double Distance(StitchPoint a, StitchPoint b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
