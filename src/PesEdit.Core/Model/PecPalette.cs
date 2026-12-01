namespace PesEdit.Core.Model;

public sealed record PecThread(int Index, string Name, byte R, byte G, byte B);

/// <summary>
/// The fixed 64-colour Brother thread chart used in the PEC section of .pes files.
/// The machine stores only the index and shows its own name for it, so the names here
/// match what appears on the machine's screen. RGB values are for on-screen preview.
/// </summary>
public static class PecPalette
{
    public static readonly IReadOnlyList<PecThread> Threads =
    [
        new(1, "Prussian Blue", 14, 31, 124),
        new(2, "Blue", 10, 85, 163),
        new(3, "Teal Green", 0, 135, 119),
        new(4, "Cornflower Blue", 75, 107, 175),
        new(5, "Red", 237, 23, 31),
        new(6, "Reddish Brown", 209, 92, 0),
        new(7, "Magenta", 145, 54, 151),
        new(8, "Light Lilac", 228, 154, 203),
        new(9, "Lilac", 145, 95, 172),
        new(10, "Mint Green", 158, 214, 125),
        new(11, "Deep Gold", 232, 169, 0),
        new(12, "Orange", 254, 186, 53),
        new(13, "Yellow", 255, 255, 0),
        new(14, "Lime Green", 112, 188, 31),
        new(15, "Brass", 186, 152, 0),
        new(16, "Silver", 168, 168, 168),
        new(17, "Russet Brown", 125, 111, 0),
        new(18, "Cream Brown", 255, 255, 179),
        new(19, "Pewter", 79, 85, 86),
        new(20, "Black", 0, 0, 0),
        new(21, "Ultramarine", 11, 61, 145),
        new(22, "Royal Purple", 119, 1, 118),
        new(23, "Dark Gray", 41, 49, 51),
        new(24, "Dark Brown", 42, 19, 1),
        new(25, "Deep Rose", 246, 74, 138),
        new(26, "Light Brown", 178, 118, 36),
        new(27, "Salmon Pink", 252, 187, 197),
        new(28, "Vermilion", 254, 55, 15),
        new(29, "White", 240, 240, 240),
        new(30, "Violet", 106, 28, 138),
        new(31, "Seacrest", 168, 221, 196),
        new(32, "Sky Blue", 37, 132, 187),
        new(33, "Pumpkin", 254, 179, 67),
        new(34, "Cream Yellow", 255, 243, 107),
        new(35, "Khaki", 208, 166, 96),
        new(36, "Clay Brown", 209, 84, 0),
        new(37, "Leaf Green", 102, 186, 73),
        new(38, "Peacock Blue", 19, 74, 70),
        new(39, "Gray", 135, 135, 135),
        new(40, "Warm Gray", 216, 204, 198),
        new(41, "Dark Olive", 67, 86, 7),
        new(42, "Flesh Pink", 253, 217, 222),
        new(43, "Pink", 249, 147, 188),
        new(44, "Deep Green", 0, 56, 34),
        new(45, "Lavender", 178, 175, 212),
        new(46, "Wisteria Violet", 104, 106, 176),
        new(47, "Beige", 239, 227, 185),
        new(48, "Carmine", 247, 56, 102),
        new(49, "Amber Red", 181, 75, 100),
        new(50, "Olive Green", 19, 43, 26),
        new(51, "Dark Fuchsia", 199, 1, 86),
        new(52, "Tangerine", 254, 158, 50),
        new(53, "Light Blue", 168, 222, 235),
        new(54, "Emerald Green", 0, 103, 62),
        new(55, "Purple", 78, 41, 144),
        new(56, "Moss Green", 47, 126, 32),
        new(57, "Flesh Pink", 255, 204, 204),
        new(58, "Harvest Gold", 255, 217, 17),
        new(59, "Electric Blue", 9, 91, 166),
        new(60, "Lemon Yellow", 240, 249, 112),
        new(61, "Fresh Green", 227, 243, 91),
        new(62, "Applique Material", 255, 153, 0),
        new(63, "Applique Position", 255, 240, 141),
        new(64, "Applique", 255, 200, 200),
    ];

    public const int MinIndex = 1;
    public const int MaxIndex = 64;

    private static readonly PecThread Unknown = new(0, "Unknown", 0, 0, 0);

    public static PecThread Get(int index) =>
        index is >= MinIndex and <= MaxIndex ? Threads[index - 1] : Unknown;

    /// <summary>Nearest palette entry to an RGB colour (for importing colours from other sources).</summary>
    public static PecThread Nearest(byte r, byte g, byte b) =>
        Threads.Where(t => t.Index <= 61) // skip the applique pseudo-colours
            .MinBy(t => Sq(t.R - r) + Sq(t.G - g) + Sq(t.B - b))!;

    private static int Sq(int v) => v * v;
}
