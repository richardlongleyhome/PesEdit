using System.Text;
using PesEdit.Core.Model;

namespace PesEdit.Core.Formats;

public sealed class PesFormatException(string message) : Exception(message);

/// <summary>
/// Reads .pes files (any version) by going straight to the PEC section, which every PES
/// version contains and which is what Brother machines themselves read.
///
/// PES layout:  "#PES" + 4-digit version, uint32 offset of the PEC section, [PES data].
/// PEC layout (offsets from the start of the PEC section):
///   0    "LA:" + 16-char label + '\r'
///   34   thumbnail byte stride, 35 thumbnail height
///   48   colour count - 1, then one palette index per colour block
///   512  stitch block: 2 bytes, uint24 block length, 9 bytes of size info, then encoded stitches
///   512 + block length: thumbnails
/// </summary>
public static class PesReader
{
    public static EmbPattern Read(string path)
    {
        using var stream = File.OpenRead(path);
        var pattern = Read(stream);
        if (pattern.Name is "" or "Untitled")
            pattern.Name = Path.GetFileNameWithoutExtension(path);
        return pattern;
    }

    public static EmbPattern Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);

        var signature = Encoding.ASCII.GetString(reader.ReadBytes(4));
        if (signature != "#PES")
            throw new PesFormatException("This isn't a PES embroidery file (missing #PES signature).");

        reader.ReadBytes(4); // version, e.g. "0001", "0060"
        var pecStart = reader.ReadUInt32();
        if (pecStart < 12 || pecStart >= stream.Length)
            throw new PesFormatException("The PES file is damaged (invalid PEC section offset).");

        return ReadPec(reader, pecStart);
    }

    private static EmbPattern ReadPec(BinaryReader reader, long pecStart)
    {
        var stream = reader.BaseStream;
        stream.Position = pecStart;

        if (Encoding.ASCII.GetString(reader.ReadBytes(3)) != "LA:")
            throw new PesFormatException("The PES file is damaged (PEC label not found).");
        var label = Encoding.ASCII.GetString(reader.ReadBytes(16)).Trim();

        stream.Position = pecStart + 48;
        var colorCount = reader.ReadByte() + 1;
        var colorIndices = reader.ReadBytes(colorCount);

        stream.Position = pecStart + 512 + 2;
        var blockLength = ReadUInt24(reader);
        stream.Position = pecStart + 512 + 8;
        var sizeFields = (reader.ReadInt16(), reader.ReadInt16());
        stream.Position = pecStart + 512 + 16; // first stitch

        var pattern = new EmbPattern { Name = label.Length > 0 ? label : "Untitled", PecSizeFields = sizeFields };
        ReadStitches(reader, pattern, colorIndices, pecStart + 512 + blockLength);
        return pattern;
    }

    private static void ReadStitches(BinaryReader reader, EmbPattern pattern, byte[] colorIndices, long blockEnd)
    {
        var stream = reader.BaseStream;
        double x = 0, y = 0;
        var colorNumber = 0;
        var block = new ColorBlock(ColorAt(colorIndices, 0));
        pattern.Blocks.Add(block);

        while (stream.Position < stream.Length)
        {
            var b1 = reader.ReadByte();
            if (b1 == 0xFF) break; // end of stitches

            if (stream.Position >= stream.Length) break;
            var b2 = reader.ReadByte();

            if (b1 == 0xFE && b2 == 0xB0)
            {
                reader.ReadByte(); // alternating 1/2 marker, no meaning
                colorNumber++;
                block = new ColorBlock(ColorAt(colorIndices, colorNumber));
                pattern.Blocks.Add(block);
                continue;
            }

            var flags = StitchFlags.None;
            int dx, dy;

            if ((b1 & 0x80) != 0)
            {
                flags |= LongFormFlags(b1);
                dx = Signed12((b1 << 8) | b2);
                b2 = reader.ReadByte();
            }
            else
            {
                dx = Signed7(b1);
            }

            if ((b2 & 0x80) != 0)
            {
                flags |= LongFormFlags(b2);
                var b3 = reader.ReadByte();
                dy = Signed12((b2 << 8) | b3);
            }
            else
            {
                dy = Signed7(b2);
            }

            x += dx;
            y += dy;
            if ((flags & StitchFlags.Trim) != 0) flags |= StitchFlags.Jump;
            block.Stitches.Add(new StitchPoint(x, y, flags));

            if (blockEnd > 0 && stream.Position > blockEnd + 1)
                throw new PesFormatException("The PES file is damaged (stitch data runs past its block).");
        }

        // Colour blocks with no sewn stitches (e.g. a trailing colour change) carry nothing useful.
        pattern.Blocks.RemoveAll(b => b.SewnStitchCount == 0);
    }

    private static StitchFlags LongFormFlags(byte b)
    {
        var flags = StitchFlags.None;
        if ((b & 0x20) != 0) flags |= StitchFlags.Trim;
        if ((b & 0x10) != 0) flags |= StitchFlags.Jump;
        return flags;
    }

    private static int ColorAt(byte[] indices, int i) =>
        indices.Length == 0 ? 20 : indices[Math.Min(i, indices.Length - 1)];

    private static int Signed12(int code)
    {
        code &= 0xFFF;
        return code > 0x7FF ? code - 0x1000 : code;
    }

    private static int Signed7(int b) => b > 0x3F ? b - 0x80 : b;

    private static int ReadUInt24(BinaryReader r) => r.ReadByte() | (r.ReadByte() << 8) | (r.ReadByte() << 16);
}
