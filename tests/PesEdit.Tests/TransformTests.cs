using PesEdit.Core;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

public class TransformTests
{
    private static EmbPattern Design() => PesFormatTests.SampleDesign(); // 300 x 200, two colours

    [Fact]
    public void Scale_changes_size_about_centre()
    {
        var p = Design();
        var before = p.GetBounds();
        Transforms.Scale(p, 1.1, 0.9);
        var after = p.GetBounds();

        Assert.Equal(before.Width * 1.1, after.Width, 6);
        Assert.Equal(before.Height * 0.9, after.Height, 6);
        Assert.Equal(before.CenterX, after.CenterX, 6);
        Assert.Equal(before.CenterY, after.CenterY, 6);
    }

    [Fact]
    public void Rotate_90_swaps_width_and_height()
    {
        var p = Design();
        var before = p.GetBounds();
        Transforms.Rotate(p, 90);
        var after = p.GetBounds();

        Assert.Equal(before.Width, after.Height, 6);
        Assert.Equal(before.Height, after.Width, 6);
    }

    [Fact]
    public void Rotate_90_is_clockwise_on_screen()
    {
        // A point to the right of centre should end up below it (Y down).
        var p = new EmbPattern();
        p.Blocks.Add(new ColorBlock(1, [new(-10, 0), new(10, 0), new(0, -1), new(0, 1)]));
        Transforms.Rotate(p, 90);
        var s = p.Blocks[0].Stitches;
        Assert.Equal(0, s[1].X, 6);
        Assert.Equal(10, s[1].Y, 6);
    }

    [Fact]
    public void Four_quarter_turns_restore_the_design()
    {
        var p = Design();
        var original = p.Blocks.SelectMany(b => b.Stitches).ToList();
        for (var i = 0; i < 4; i++) Transforms.Rotate(p, 90);
        Assert.Equal(original, p.Blocks.SelectMany(b => b.Stitches));
    }

    [Fact]
    public void Mirror_twice_restores_the_design()
    {
        var p = Design();
        var original = p.Blocks.SelectMany(b => b.Stitches).ToList();
        Transforms.MirrorHorizontal(p);
        Assert.NotEqual(original, p.Blocks.SelectMany(b => b.Stitches));
        Transforms.MirrorHorizontal(p);
        Assert.Equal(original, p.Blocks.SelectMany(b => b.Stitches));
    }

    [Fact]
    public void Move_and_delete_blocks()
    {
        var p = Design();
        Assert.True(Transforms.MoveBlock(p, 0, +1));
        Assert.Equal(new[] { 2, 5 }, p.Blocks.Select(b => b.PecColorIndex));
        Assert.False(Transforms.MoveBlock(p, 1, +1)); // already last

        Transforms.DeleteBlock(p, 0);
        Assert.Single(p.Blocks);
        Assert.Throws<InvalidOperationException>(() => Transforms.DeleteBlock(p, 0));
    }

    [Fact]
    public void Merge_joins_neighbouring_blocks_of_the_same_colour()
    {
        var p = Design();
        Transforms.SetColor(p, 1, 5);
        var stitches = p.TotalSewnStitches;

        Assert.Equal(1, Transforms.MergeAdjacentSameColors(p));
        Assert.Single(p.Blocks);
        Assert.Equal(stitches, p.TotalSewnStitches);
    }

    [Fact]
    public void Rejects_invalid_colour()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Transforms.SetColor(Design(), 0, 65));
    }
}
