using System.Windows.Media;

namespace PesEdit.App.Services;

/// <summary>A background colour for the design preview, to see how thread will look on the fabric.</summary>
public sealed record Fabric(string Name, Color Color)
{
    public SolidColorBrush Brush { get; } = Frozen(new SolidColorBrush(Color));

    public override string ToString() => Name;

    public static readonly IReadOnlyList<Fabric> All =
    [
        new("Cream", Color.FromRgb(0xF7, 0xF4, 0xEE)),
        new("White", Color.FromRgb(0xFF, 0xFF, 0xFF)),
        new("Light grey", Color.FromRgb(0xD6, 0xD6, 0xD6)),
        new("Pale pink", Color.FromRgb(0xF6, 0xD5, 0xDC)),
        new("Pale blue", Color.FromRgb(0xCF, 0xE0, 0xEE)),
        new("Denim", Color.FromRgb(0x4A, 0x6A, 0x8A)),
        new("Navy", Color.FromRgb(0x1F, 0x2A, 0x44)),
        new("Red", Color.FromRgb(0xA3, 0x24, 0x2B)),
        new("Dark green", Color.FromRgb(0x24, 0x45, 0x2F)),
        new("Black", Color.FromRgb(0x1A, 0x1A, 0x1A)),
    ];

    private static SolidColorBrush Frozen(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}
