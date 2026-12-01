using PesEdit.Core.Model;

namespace PesEdit.Core.Formats;

/// <summary>
/// The small monochrome pictures (48 x 38 pixels, 1 bit per pixel, leftmost pixel in the
/// lowest bit) that the machine shows when choosing a design: one for the whole design,
/// then one per colour block. Each has a rounded frame.
/// </summary>
internal static class PecThumbnails
{
    public const int Width = 48;
    public const int Height = 38;
    public const int ByteStride = Width / 8;

    // Drawing area inside the frame.
    private const int InnerLeft = 4, InnerRight = 43, InnerTop = 4, InnerBottom = 33;

    public static IEnumerable<byte[]> Build(EmbPattern pattern, Bounds bounds)
    {
        var all = Blank();
        foreach (var block in pattern.Blocks)
            Draw(all, block, bounds);
        yield return all;

        foreach (var block in pattern.Blocks)
        {
            var icon = Blank();
            Draw(icon, block, bounds);
            yield return icon;
        }
    }

    private static void Draw(byte[] icon, ColorBlock block, Bounds bounds)
    {
        var scale = Math.Min(
            (InnerRight - InnerLeft) / Math.Max(bounds.Width, 1),
            (InnerBottom - InnerTop) / Math.Max(bounds.Height, 1));

        // Centre the scaled design in the drawing area.
        var offsetX = InnerLeft + ((InnerRight - InnerLeft) - bounds.Width * scale) / 2;
        var offsetY = InnerTop + ((InnerBottom - InnerTop) - bounds.Height * scale) / 2;

        foreach (var s in block.Stitches)
        {
            if (s.IsJump) continue;
            var x = (int)Math.Round(offsetX + (s.X - bounds.Left) * scale);
            var y = (int)Math.Round(offsetY + (s.Y - bounds.Top) * scale);
            SetPixel(icon, x, y);
        }
    }

    private static void SetPixel(byte[] icon, int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height) return;
        icon[y * ByteStride + x / 8] |= (byte)(1 << (x % 8));
    }

    private static byte[] Blank()
    {
        var icon = new byte[ByteStride * Height];
        void Row(int y, params byte[] bytes) => bytes.CopyTo(icon, y * ByteStride);

        Row(1, 0xF0, 0xFF, 0xFF, 0xFF, 0xFF, 0x0F);
        Row(2, 0x08, 0x00, 0x00, 0x00, 0x00, 0x10);
        Row(3, 0x04, 0x00, 0x00, 0x00, 0x00, 0x20);
        for (var y = 4; y <= 33; y++) Row(y, 0x02, 0x00, 0x00, 0x00, 0x00, 0x40);
        Row(34, 0x04, 0x00, 0x00, 0x00, 0x00, 0x20);
        Row(35, 0x08, 0x00, 0x00, 0x00, 0x00, 0x10);
        Row(36, 0xF0, 0xFF, 0xFF, 0xFF, 0xFF, 0x0F);
        return icon;
    }
}
