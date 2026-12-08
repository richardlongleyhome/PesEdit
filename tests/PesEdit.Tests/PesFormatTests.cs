using System.Text;
using PesEdit.Core;
using PesEdit.Core.Formats;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

public class PesFormatTests
{
    /// <summary>A small two-colour test design: a filled square (zig-zag) and a line, with a jump between.</summary>
    internal static EmbPattern SampleDesign()
    {
        var p = new EmbPattern { Name = "Sample" };

        var square = new ColorBlock(5); // Red
        square.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        for (var row = 0; row <= 200; row += 20)
        {
            square.Stitches.Add(new StitchPoint(0, row));
            square.Stitches.Add(new StitchPoint(200, row));
        }
        p.Blocks.Add(square);

        var line = new ColorBlock(2); // Blue
        line.Stitches.Add(new StitchPoint(300, 0, StitchFlags.Jump | StitchFlags.Trim));
        for (var y = 0; y <= 200; y += 25)
            line.Stitches.Add(new StitchPoint(300, y));
        p.Blocks.Add(line);

        return p;
    }

    private static (EmbPattern Pattern, byte[] Bytes) RoundTrip(EmbPattern pattern)
    {
        using var ms = new MemoryStream();
        PesWriter.Write(pattern, ms);
        var bytes = ms.ToArray();
        ms.Position = 0;
        return (PesReader.Read(ms), bytes);
    }

    [Fact]
    public void Header_has_expected_layout()
    {
        var (_, bytes) = RoundTrip(SampleDesign());

        Assert.Equal("#PES0001", Encoding.ASCII.GetString(bytes, 0, 8));
        var pec = BitConverter.ToInt32(bytes, 8);
        Assert.Equal(0x16, pec);
        Assert.Equal("LA:Sample          \r", Encoding.ASCII.GetString(bytes, pec, 20));
        Assert.Equal(6, bytes[pec + 34]);   // thumbnail stride
        Assert.Equal(38, bytes[pec + 35]);  // thumbnail height
        Assert.Equal(1, bytes[pec + 48]);   // colours - 1
        Assert.Equal(5, bytes[pec + 49]);   // Red
        Assert.Equal(2, bytes[pec + 50]);   // Blue
        Assert.Equal(0x20, bytes[pec + 511]); // padding up to the stitch block
        Assert.Equal(0x31, bytes[pec + 517]);
    }

    [Fact]
    public void Stitch_block_length_points_at_thumbnails()
    {
        var (_, bytes) = RoundTrip(SampleDesign());
        var pec = 0x16;
        var length = bytes[pec + 514] | (bytes[pec + 515] << 8) | (bytes[pec + 516] << 16);
        var thumbnailsStart = pec + 512 + length;

        Assert.Equal(0xFF, bytes[thumbnailsStart - 1]); // end-of-stitches marker
        Assert.Equal(bytes.Length, thumbnailsStart + 3 * 228); // whole design + 2 colours
        Assert.Equal(0xF0, bytes[thumbnailsStart + 6]); // frame top-left on row 1
    }

    [Fact]
    public void Round_trip_preserves_colours_and_shape()
    {
        var original = SampleDesign();
        var (read, _) = RoundTrip(original);

        Assert.Equal(new[] { 5, 2 }, read.Blocks.Select(b => b.PecColorIndex));
        Assert.Equal(original.TotalSewnStitches, read.TotalSewnStitches);
        Assert.Equal("Sample", read.Name);

        // The writer centres the design, so compare relative to each design's bounds.
        var ob = original.GetBounds();
        var rb = read.GetBounds();
        Assert.Equal(ob.Width, rb.Width);
        Assert.Equal(ob.Height, rb.Height);

        var originalSewn = original.Blocks.SelectMany(b => b.Stitches).Where(s => !s.IsJump).Select(s => (s.X - ob.Left, s.Y - ob.Top));
        var readSewn = read.Blocks.SelectMany(b => b.Stitches).Where(s => !s.IsJump).Select(s => (s.X - rb.Left, s.Y - rb.Top));
        Assert.Equal(originalSewn, readSewn);
    }

    [Fact]
    public void A_design_starting_at_the_origin_keeps_its_coordinates()
    {
        var original = SampleDesign();
        Assert.Equal((0.0, 0.0), (original.GetBounds().Left, original.GetBounds().Top));
        var (read, _) = RoundTrip(original);
        Assert.Equal(original.GetBounds(), read.GetBounds());
    }

    [Fact]
    public void A_shrunk_design_is_saved_with_its_top_left_corner_at_the_origin()
    {
        // Resizing works about the centre, which leaves the design away from the origin. The machine
        // measures from the origin, so a 60% copy of a 56.9 x 158.4 mm design was rejected as too big.
        var p = SampleDesign();
        Transforms.Scale(p, 0.6, 0.6);
        var shrunk = p.GetBounds();
        Assert.NotEqual(0, Math.Round(shrunk.Left));

        var (read, _) = RoundTrip(p);

        var bounds = read.GetBounds();
        Assert.Equal((0.0, 0.0), (bounds.Left, bounds.Top));
        Assert.Equal(Math.Round(shrunk.Width), bounds.Width, 0);
        Assert.Equal(Math.Round(shrunk.Height), bounds.Height, 0);
    }

    [Fact]
    public void Size_fields_hold_the_design_size_even_if_the_original_had_the_hoop_size()
    {
        // As PE-Design writes for the 130 x 180 mm hoop. The machine reads these fields, so a shrunk
        // design that kept them was rejected as too big for a 100 x 100 mm hoop.
        var (_, original) = RoundTrip(SampleDesign());
        BitConverter.GetBytes((short)1300).CopyTo(original, 0x16 + 520);
        BitConverter.GetBytes((short)1800).CopyTo(original, 0x16 + 522);
        var p = PesReader.Read(new MemoryStream(original));

        Transforms.Scale(p, 0.5, 0.5);
        var (_, bytes) = RoundTrip(p);

        var bounds = p.GetBounds();
        Assert.Equal((short)Math.Round(bounds.Width), BitConverter.ToInt16(bytes, 0x16 + 520));
        Assert.Equal((short)Math.Round(bounds.Height), BitConverter.ToInt16(bytes, 0x16 + 522));
    }

    [Fact]
    public void Each_block_starts_with_a_jump()
    {
        var p = SampleDesign();
        // Make the second block start with a sewn stitch, as can happen after edits.
        p.Blocks[1].Stitches[0] = p.Blocks[1].Stitches[0] with { Flags = StitchFlags.None };

        var (read, _) = RoundTrip(p);
        Assert.All(read.Blocks, b => Assert.True(b.Stitches[0].IsJump));
        Assert.True(read.Blocks[1].Stitches[0].IsTrim);          // jump added, with a trim
        Assert.False(read.Blocks[1].Stitches[1].IsJump);         // the sewn stitch is kept
        Assert.Equal(p.TotalSewnStitches, read.TotalSewnStitches);
    }

    [Fact]
    public void Long_stitches_and_jumps_are_split_and_survive()
    {
        var p = new EmbPattern { Name = "Long" };
        var block = new ColorBlock(20);
        block.Stitches.Add(new StitchPoint(0, 0));
        block.Stitches.Add(new StitchPoint(100, -90));       // long form, negative
        block.Stitches.Add(new StitchPoint(-5000, 3000, StitchFlags.Jump)); // longer than one record
        block.Stitches.Add(new StitchPoint(-4990, 3010));    // short form
        p.Blocks.Add(block);

        var (read, _) = RoundTrip(p);
        var sewn = read.Blocks.SelectMany(b => b.Stitches).Where(s => !s.IsJump).ToList();
        var b0 = p.GetBounds();
        var b1 = read.GetBounds();

        Assert.Equal(3, sewn.Count);
        Assert.Equal(b0.Width, b1.Width);
        Assert.Equal(b0.Height, b1.Height);
        Assert.Equal(-4990 - b0.Left, sewn[2].X - b1.Left);
        Assert.Equal(3010 - b0.Top, sewn[2].Y - b1.Top);
    }

    [Fact]
    public void Rejects_non_pes_files()
    {
        using var ms = new MemoryStream(Encoding.ASCII.GetBytes("not an embroidery file at all"));
        Assert.Throws<PesFormatException>(() => PesReader.Read(ms));
    }

    [Fact]
    public void Refuses_to_write_empty_design()
    {
        using var ms = new MemoryStream();
        Assert.Throws<InvalidOperationException>(() => PesWriter.Write(new EmbPattern(), ms));
    }

    /// <summary>
    /// Writes a sample file to the test output folder, for opening in the app or trying on a machine.
    /// </summary>
    [Fact]
    public void Writes_sample_file()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "sample.pes");
        PesWriter.Write(SampleDesign(), path);
        Assert.True(File.Exists(path));
        Assert.Equal(2, PesReader.Read(path).Blocks.Count);
    }
}
