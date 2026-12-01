using PesEdit.Core;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

public class StitchOptimizerTests
{
    /// <summary>Tie-in: three tiny back-and-forth stitches, as digitisers put at the start of a run.</summary>
    private static IEnumerable<StitchPoint> TieAt(double x, double y) =>
        [new(x, y), new(x + 3, y), new(x, y)];

    /// <summary>A satin column: zig-zag between x=0 and x=width, rows 'spacing' apart, with tie-in/off.</summary>
    private static EmbPattern Satin(int passes = 100, double width = 30, double spacing = 4)
    {
        var block = new ColorBlock(5);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        block.Stitches.AddRange(TieAt(0, 0));
        for (var i = 1; i <= passes; i++)
            block.Stitches.Add(new StitchPoint(i % 2 == 1 ? width : 0, i * spacing));
        var end = block.Stitches[^1];
        block.Stitches.AddRange(TieAt(end.X, end.Y));
        var p = new EmbPattern();
        p.Blocks.Add(block);
        return p;
    }

    /// <summary>A fill: rows of several 3 mm stitches, alternating direction, rows 'spacing' apart.</summary>
    private static EmbPattern Fill(int rows = 60, double spacing = 4)
    {
        var block = new ColorBlock(2);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        block.Stitches.AddRange(TieAt(0, 0));
        for (var r = 0; r < rows; r++)
        {
            var y = r * spacing;
            var xs = r % 2 == 0 ? new[] { 30.0, 60, 90, 120 } : [90.0, 60, 30, 0];
            foreach (var x in xs) block.Stitches.Add(new StitchPoint(x, y));
        }
        var end = block.Stitches[^1];
        block.Stitches.AddRange(TieAt(end.X, end.Y));
        var p = new EmbPattern();
        p.Blocks.Add(block);
        return p;
    }

    [Fact]
    public void Scale_tracking_accumulates_across_resizes()
    {
        var p = Satin();
        Transforms.Scale(p, 0.85, 0.85);
        var (x, y) = Transforms.ScaleAfter(p, 0.85, 0.85); // what a second 85% resize would give
        Assert.Equal(0.7225, x, 6);
        Assert.Equal(0.7225, y, 6);

        Transforms.Scale(p, 0.85, 0.85);
        Assert.Equal(0.7225, p.ScaleFromOriginalX, 6);
        Assert.Equal(1 / 0.7225, p.DensityFromOriginal, 6);
    }

    [Fact]
    public void Quarter_turn_swaps_scale_tracking()
    {
        var p = Satin();
        Transforms.Scale(p, 0.5, 1);
        Transforms.Rotate(p, 90);
        Assert.Equal(1, p.ScaleFromOriginalX, 6);
        Assert.Equal(0.5, p.ScaleFromOriginalY, 6);
    }

    [Fact]
    public void Clone_keeps_scale_tracking_so_undo_restores_it()
    {
        var p = Satin();
        Transforms.Scale(p, 0.5, 0.5);
        var copy = p.Clone();
        Assert.Equal(0.5, copy.ScaleFromOriginalX);
        Assert.Equal(2, copy.DensityFromOriginal, 6);
    }

    [Fact]
    public void Remove_short_stitches_keeps_tie_stitches_and_jumps()
    {
        var p = Satin();
        Transforms.Scale(p, 0.08, 0.08); // satin 2.4 units wide: every cross stitch is now "short"
        var stitches = p.Blocks[0].Stitches;
        var firstFour = stitches.Take(4).ToList();
        var lastThree = stitches.TakeLast(3).ToList();

        var removed = StitchOptimizer.RemoveShortStitches(p);

        var after = p.Blocks[0].Stitches;
        Assert.True(removed > 50);
        Assert.Equal(firstFour, after.Take(4));   // jump + tie-in untouched
        Assert.Equal(lastThree, after.TakeLast(3)); // tie-off untouched
    }

    [Fact]
    public void Remove_short_stitches_leaves_normal_stitches_alone()
    {
        var p = Satin();
        Assert.Equal(0, StitchOptimizer.RemoveShortStitches(p));
    }

    [Fact]
    public void Thinning_a_shrunk_satin_halves_the_rows_and_keeps_alternating_sides()
    {
        var p = Satin(passes: 100);
        Transforms.Scale(p, 0.5, 0.5);
        var before = p.TotalSewnStitches;
        var bounds = p.GetBounds();

        var removed = StitchOptimizer.ThinDenseAreas(p, StitchOptimizer.KeepRatioToRestoreDensity(p));

        Assert.InRange(removed, 40, 52);                     // about half of 100 passes
        Assert.Equal(before - removed, p.TotalSewnStitches);
        Assert.Equal(1, p.DensityFromOriginal, 6);           // back to original density
        Assert.Equal(bounds, p.GetBounds());                 // same outline: first/last rows kept

        // Every satin stitch still crosses the column: x alternates between the two edges.
        var cross = p.Blocks[0].Stitches.Skip(4).SkipLast(3).Select(s => s.X > 7.5).ToList();
        for (var i = 1; i < cross.Count; i++)
            Assert.NotEqual(cross[i - 1], cross[i]);
    }

    [Fact]
    public void Thinning_a_shrunk_fill_removes_whole_rows()
    {
        var p = Fill(rows: 60);
        Transforms.Scale(p, 0.5, 0.5);
        var bounds = p.GetBounds();

        var removed = StitchOptimizer.ThinDenseAreas(p, 0.5);

        // Each dropped pair of rows (2 x 4 stitches) keeps one point, where the next row starts.
        Assert.Equal(0, removed % 7);
        Assert.InRange(removed / 7 * 2, 24, 30);              // about half of 60 rows
        Assert.Equal(bounds, p.GetBounds());
    }

    [Fact]
    public void Thinning_a_comb_edge_keeps_every_spike_straight()
    {
        // Blanket/comb edge: out to a spike tip, straight back, then a small step along the edge.
        var block = new ColorBlock(6);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        block.Stitches.AddRange(TieAt(0, 0));
        for (var x = 0; x < 240; x += 4)
        {
            block.Stitches.Add(new StitchPoint(x, 20));     // out
            block.Stitches.Add(new StitchPoint(x, 0));      // back
            block.Stitches.Add(new StitchPoint(x + 4, 0));  // step
        }
        block.Stitches.AddRange(TieAt(240, 0));
        var p = new EmbPattern();
        p.Blocks.Add(block);
        var spikesBefore = block.Stitches.Count(s => s.Y == 20);

        var removed = StitchOptimizer.ThinDenseAreas(p, 0.5);

        var s = p.Blocks[0].Stitches;
        var spikes = Enumerable.Range(1, s.Count - 1).Where(i => s[i].Y == 20).ToList();
        Assert.True(removed > 0);
        Assert.InRange(spikes.Count, spikesBefore * 0.45, spikesBefore * 0.6);
        // Every remaining spike goes straight up from the edge and straight back down.
        Assert.All(spikes, i =>
        {
            Assert.Equal(s[i].X, s[i - 1].X);
            Assert.Equal(s[i].X, s[i + 1].X);
        });
    }

    [Fact]
    public void Thinning_leaves_running_stitch_outlines_alone()
    {
        var block = new ColorBlock(20);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        for (var i = 1; i <= 50; i++) block.Stitches.Add(new StitchPoint(i * 10, Math.Sin(i) * 5));
        var p = new EmbPattern();
        p.Blocks.Add(block);

        Assert.Equal(0, StitchOptimizer.ThinDenseAreas(p, 0.5));
    }

    [Fact]
    public void Sparse_zigzag_is_not_thinned()
    {
        var p = Satin(passes: 40, spacing: 30); // rows 3 mm apart: decorative, not dense
        Assert.Equal(0, StitchOptimizer.ThinDenseAreas(p, 0.5));
    }

    [Fact]
    public void Keep_ratio_restores_original_density()
    {
        var p = Satin();
        Assert.Equal(1, StitchOptimizer.KeepRatioToRestoreDensity(p));
        Transforms.Scale(p, 0.6, 0.6);
        Assert.Equal(0.6, StitchOptimizer.KeepRatioToRestoreDensity(p), 6);
    }
}
