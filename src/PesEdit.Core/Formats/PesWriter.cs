using System.Text;
using PesEdit.Core.Model;

namespace PesEdit.Core.Formats;

/// <summary>
/// Writes .pes files for Brother machines.
///
/// The file is a "PES version 1" header pointing straight at a PEC section. The PEC section
/// holds everything the machine uses: stitches, thread colours (Brother palette indices),
/// design size and the thumbnails shown on the machine's screen. The PES object data used
/// only by PE-Design for re-editing is not written.
/// </summary>
public static class PesWriter
{
    private const int MaxDelta = 2047;   // 12-bit signed long form
    private const int ShortMin = -64, ShortMax = 63; // 7-bit signed short form

    public static void Write(EmbPattern pattern, string path)
    {
        // Write to a temporary file first so a failure never leaves a half-written design.
        var temp = path + ".tmp";
        using (var stream = File.Create(temp))
            Write(pattern, stream);
        File.Move(temp, path, overwrite: true);
    }

    public static void Write(EmbPattern pattern, Stream stream)
    {
        if (pattern.TotalSewnStitches == 0)
            throw new InvalidOperationException("The design has no stitches to save.");
        if (pattern.Blocks.Count > 255)
            throw new InvalidOperationException("A PES file can hold at most 255 colour changes.");

        var toWrite = pattern.Clone();
        toWrite.Blocks.RemoveAll(block => block.SewnStitchCount == 0);

        using var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);

        // PES header: signature, PEC offset (0x16), padding.
        w.Write(Encoding.ASCII.GetBytes("#PES0001"));
        w.Write(0x16u);
        w.Write(new byte[10]);

        WritePec(w, toWrite);
    }

    private static void WritePec(BinaryWriter w, EmbPattern pattern)
    {
        var bounds = pattern.GetBounds();

        // ---- PEC header (512 bytes) ----
        var label = new string(pattern.Name.Where(c => c is >= ' ' and <= '~').Take(16).ToArray());
        w.Write(Encoding.ASCII.GetBytes("LA:" + label.PadRight(16) + "\r"));
        w.Write(Repeat(0x20, 12));
        w.Write(new byte[] { 0xFF, 0x00 });
        w.Write((byte)PecThumbnails.ByteStride);
        w.Write((byte)PecThumbnails.Height);
        w.Write(Repeat(0x20, 12)); // as PE-Design writes
        w.Write((byte)(pattern.Blocks.Count - 1));
        foreach (var block in pattern.Blocks)
            w.Write((byte)Math.Clamp(block.PecColorIndex, PecPalette.MinIndex, PecPalette.MaxIndex));
        w.Write(Repeat(0x20, 463 - pattern.Blocks.Count));

        // ---- Stitch block ----
        var blockStart = w.BaseStream.Position;
        w.Write(new byte[] { 0x00, 0x00 });
        WriteUInt24(w, 0); // length, filled in below
        w.Write(new byte[] { 0x31, 0xFF, 0xF0 });
        // Always the design size. PE-Design writes the hoop size here (e.g. 1300 x 1800), but the machine
        // reads these fields to check the design fits its hoop, so a hoop-sized value gets a shrunk design
        // rejected as too big.
        w.Write((short)Math.Round(bounds.Width));
        w.Write((short)Math.Round(bounds.Height));
        w.Write((short)0x1E0);
        w.Write((short)0x1B0);

        EncodeStitches(w, pattern, bounds);

        var blockEnd = w.BaseStream.Position;
        w.BaseStream.Position = blockStart + 2;
        WriteUInt24(w, (int)(blockEnd - blockStart));
        w.BaseStream.Position = blockEnd;

        // ---- Thumbnails (whole design, then one per colour) ----
        foreach (var icon in PecThumbnails.Build(pattern, bounds))
            w.Write(icon);
    }

    private static void EncodeStitches(BinaryWriter w, EmbPattern pattern, Bounds bounds)
    {
        // The design is shifted so its top-left corner is at the origin, where the stitch data starts.
        // Files the machine accepts are all laid out this way: it measures and places the design from
        // the origin, so a design resized about its centre (left away from the origin) was rejected
        // as too big and shown cut off. Files already laid out this way keep identical stitch data.
        var originX = (int)Math.Round(bounds.Left);
        var originY = (int)Math.Round(bounds.Top);

        // Positions are tracked as rounded integers so rounding never drifts.
        int cx = 0, cy = 0;
        var colorToggle = true;

        for (var i = 0; i < pattern.Blocks.Count; i++)
        {
            var block = pattern.Blocks[i];
            if (i > 0)
            {
                w.Write(new byte[] { 0xFE, 0xB0, (byte)(colorToggle ? 2 : 1) });
                colorToggle = !colorToggle;
            }

            for (var s = 0; s < block.Stitches.Count; s++)
            {
                var p = block.Stitches[s];
                var tx = (int)Math.Round(p.X) - originX;
                var ty = (int)Math.Round(p.Y) - originY;

                // A block must start with a jump, so that deleting or reordering blocks can never
                // create a long sewn stitch across the design. Blocks from PE-Design already do
                // (a zero-length jump after the colour change); otherwise add a trimmed one.
                var flags = s == 0 && !p.IsJump ? StitchFlags.Jump | StitchFlags.Trim : p.Flags;

                if ((flags & StitchFlags.Jump) != 0)
                {
                    var trim = (flags & StitchFlags.Trim) != 0;
                    foreach (var (dx, dy) in Split(tx - cx, ty - cy))
                    {
                        WriteLong(w, dx, dy, trim ? 0x20 : 0x10);
                        trim = false; // trim once, then plain jumps
                    }

                    // If the block originally started with a sewn stitch, keep it: a zero-length
                    // stitch puts the needle down where the jump landed.
                    if (s == 0 && !p.IsJump)
                        w.Write(new byte[] { 0x00, 0x00 });
                }
                else
                {
                    // Each axis is written independently: one byte if short enough, otherwise two
                    // (this matches how PE-Design encodes stitches).
                    foreach (var (dx, dy) in Split(tx - cx, ty - cy))
                    {
                        WriteAxis(w, dx);
                        WriteAxis(w, dy);
                    }
                }

                cx = tx;
                cy = ty;
            }
        }

        w.Write((byte)0xFF);
    }

    /// <summary>One axis of a sewn stitch: 7-bit short form, or 12-bit long form.</summary>
    private static void WriteAxis(BinaryWriter w, int d)
    {
        if (d is >= ShortMin and <= ShortMax)
        {
            w.Write((byte)(d & 0x7F));
        }
        else
        {
            var v = 0x8000 | (d & 0x0FFF);
            w.Write((byte)(v >> 8));
            w.Write((byte)v);
        }
    }

    /// <summary>Writes one move in 12-bit long form for both axes, with optional jump/trim flag bits.</summary>
    private static void WriteLong(BinaryWriter w, int dx, int dy, int flagBits)
    {
        var x = 0x8000 | (flagBits << 8) | (dx & 0x0FFF);
        var y = 0x8000 | (flagBits << 8) | (dy & 0x0FFF);
        w.Write((byte)(x >> 8));
        w.Write((byte)x);
        w.Write((byte)(y >> 8));
        w.Write((byte)y);
    }

    /// <summary>Splits a move that's too long for one record into equal steps.</summary>
    private static IEnumerable<(int dx, int dy)> Split(int dx, int dy)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / (double)MaxDelta));
        int doneX = 0, doneY = 0;
        for (var i = 1; i <= steps; i++)
        {
            var nx = (int)Math.Round(dx * (double)i / steps);
            var ny = (int)Math.Round(dy * (double)i / steps);
            yield return (nx - doneX, ny - doneY);
            doneX = nx;
            doneY = ny;
        }
    }

    private static byte[] Repeat(byte value, int count) => Enumerable.Repeat(value, Math.Max(0, count)).ToArray();

    private static void WriteUInt24(BinaryWriter w, int value)
    {
        w.Write((byte)value);
        w.Write((byte)(value >> 8));
        w.Write((byte)(value >> 16));
    }
}
