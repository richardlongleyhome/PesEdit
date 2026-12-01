#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:property PublishTrimmed=false
// Generates the app icon (a small sewing machine) as a multi-size .ico plus a PNG preview.
// Usage (from the repo root):  dotnet run tools/make-icon.cs -- src/PesEdit.App/Assets/PesEdit.ico
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

var output = args.Length > 0 ? args[0] : "PesEdit.ico";
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

var images = sizes.Select(s => (Size: s, Png: Render(s))).ToList();
WriteIco(output, images);
File.WriteAllBytes(Path.ChangeExtension(output, ".png"), images.Last().Png);
Console.WriteLine($"Wrote {output} ({string.Join(", ", sizes)} px)");

// Drawn on a 256 x 256 grid and scaled. Small sizes get thicker outlines and fewer details.
static byte[] Render(int size)
{
    var small = size <= 24;
    var scale = size / 256.0;
    var outlineWidth = Math.Max(8, 1.1 / scale);   // never thinner than ~1 pixel

    var body = Brush("#3A9BA8");
    var bodyDark = Brush("#2A7883");
    var outline = new Pen(Brush("#17414A"), outlineWidth) { LineJoin = PenLineJoin.Round };
    var spool = Brush("#E0484A");
    var metal = Brush("#C9D3D6");

    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen())
    {
        dc.PushTransform(new ScaleTransform(scale, scale));

        // Base plate
        dc.DrawRoundedRectangle(bodyDark, outline, new Rect(18, 188, 220, 40), 12, 12);

        // Machine body: pillar on the right, arm across the top, head on the left (one outline).
        var shape = Geometry.Parse("M 196,192 L 196,92 Q 196,62 166,62 L 66,62 Q 36,62 36,92 L 36,148 L 92,148 L 92,118 L 152,118 L 152,192 Z");
        dc.DrawGeometry(body, outline, shape);

        if (!small)
        {
            // Highlight along the top of the arm
            dc.DrawRoundedRectangle(Brush("#7CC6CF"), null, new Rect(58, 74, 110, 12), 6, 6);

            // Needle bar and needle
            dc.DrawRectangle(metal, new Pen(outline.Brush, outlineWidth * 0.6), new Rect(56, 148, 16, 22));
            dc.DrawLine(new Pen(outline.Brush, Math.Max(6, 1 / scale)), new Point(64, 170), new Point(64, 188));
        }

        // Hand wheel on the right: the clearest "sewing machine" cue, so kept at every size.
        dc.DrawEllipse(metal, outline, new Point(206, 104), small ? 26 : 20, small ? 32 : 26);

        // Thread spool on top
        dc.DrawRectangle(spool, outline, new Rect(110, 26, 36, 36));
        if (!small)
        {
            dc.DrawRectangle(Brush("#F4D9A6"), new Pen(outline.Brush, outlineWidth * 0.6), new Rect(104, 20, 48, 10));
            // Thread from the spool down to the needle
            var thread = new Pen(spool, Math.Max(5, 0.9 / scale)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, thread, Geometry.Parse("M 110,44 C 80,40 66,52 64,62"));
        }
    }

    var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
    bitmap.Render(visual);
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bitmap));
    using var ms = new MemoryStream();
    encoder.Save(ms);
    return ms.ToArray();
}

static SolidColorBrush Brush(string hex)
{
    var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    b.Freeze();
    return b;
}

// ICO container with PNG-compressed images (supported since Windows Vista).
static void WriteIco(string path, List<(int Size, byte[] Png)> images)
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    using var w = new BinaryWriter(File.Create(path));
    w.Write((short)0);              // reserved
    w.Write((short)1);              // type: icon
    w.Write((short)images.Count);
    var offset = 6 + 16 * images.Count;
    foreach (var (size, png) in images)
    {
        w.Write((byte)(size >= 256 ? 0 : size)); // 0 means 256
        w.Write((byte)(size >= 256 ? 0 : size));
        w.Write((byte)0);           // palette
        w.Write((byte)0);           // reserved
        w.Write((short)1);          // colour planes
        w.Write((short)32);         // bits per pixel
        w.Write(png.Length);
        w.Write(offset);
        offset += png.Length;
    }
    foreach (var (_, png) in images) w.Write(png);
}
