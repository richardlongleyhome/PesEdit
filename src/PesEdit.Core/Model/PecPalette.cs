namespace PesEdit.Core.Model;

/// <param name="Index">Position in the PEC chart (1-64). This is what the .pes file stores.</param>
/// <param name="BrotherCode">
/// Brother embroidery thread number the machine shows for this colour (e.g. "800" for Red),
/// or null where it hasn't been confirmed.
/// </param>
public sealed record PecThread(int Index, string Name, byte R, byte G, byte B, string? BrotherCode = null)
{
    /// <summary>e.g. "800 Red", or just the name when the number isn't known.</summary>
    public string DisplayName => BrotherCode is null ? Name : $"{BrotherCode} {Name}";

    /// <summary>
    /// Positions 62-64 aren't threads: they mark appliqué steps (the machine stops so fabric can be
    /// placed or tacked down). They're kept so such designs open and save intact, but aren't offered as colours.
    /// </summary>
    public bool IsApplique => Index >= 62;
}

/// <summary>
/// The fixed 64-colour Brother thread chart used in the PEC section of .pes files.
/// A .pes file stores only the chart position (1-64); the machine shows the matching
/// Brother thread number and name. RGB values are for on-screen preview only.
///
/// Sources: positions, names and RGB follow pyembroidery's EmbThreadPec table. Brother thread
/// numbers come from the EZ Stitch Digitizing "Brother Country" thread chart, matched by
/// name and RGB. Two were ambiguous in that chart and were confirmed on the user's machine (Dec 2026):
///   34 "Cream Yellow" = 812.
///   57 = 307 "Linen" (pyembroidery names it "Flesh Pink", a duplicate of position 42 = 124).
/// Positions 62-64 are appliqué markers, not threads, so they have no number.
/// </summary>
public static class PecPalette
{
    public static readonly IReadOnlyList<PecThread> Threads =
    [
        new(1, "Prussian Blue", 14, 31, 124, "007"),
        new(2, "Blue", 10, 85, 163, "405"),
        new(3, "Teal Green", 0, 135, 119, "534"),
        new(4, "Cornflower Blue", 75, 107, 175, "070"),
        new(5, "Red", 237, 23, 31, "800"),
        new(6, "Reddish Brown", 209, 92, 0, "337"),
        new(7, "Magenta", 145, 54, 151, "620"),
        new(8, "Light Lilac", 228, 154, 203, "810"),
        new(9, "Lilac", 145, 95, 172, "612"),
        new(10, "Mint Green", 158, 214, 125, "502"),
        new(11, "Deep Gold", 232, 169, 0, "214"),
        new(12, "Orange", 254, 186, 53, "208"),
        new(13, "Yellow", 255, 255, 0, "205"),
        new(14, "Lime Green", 112, 188, 31, "513"),
        new(15, "Brass", 186, 152, 0, "328"),
        new(16, "Silver", 168, 168, 168, "005"),
        new(17, "Russet Brown", 125, 111, 0, "330"),
        new(18, "Cream Brown", 255, 255, 179, "010"),
        new(19, "Pewter", 79, 85, 86, "704"),
        new(20, "Black", 0, 0, 0, "900"),
        new(21, "Ultramarine", 11, 61, 145, "406"),
        new(22, "Royal Purple", 119, 1, 118, "869"),
        new(23, "Dark Gray", 41, 49, 51, "707"),
        new(24, "Dark Brown", 42, 19, 1, "058"),
        new(25, "Deep Rose", 246, 74, 138, "086"),
        new(26, "Light Brown", 178, 118, 36, "323"),
        new(27, "Salmon Pink", 252, 187, 197, "079"),
        new(28, "Vermilion", 254, 55, 15, "030"),
        new(29, "White", 240, 240, 240, "001"),
        new(30, "Violet", 106, 28, 138, "613"),
        new(31, "Seacrest", 168, 221, 196, "542"),
        new(32, "Sky Blue", 37, 132, 187, "019"),
        new(33, "Pumpkin", 254, 179, 67, "126"),
        new(34, "Cream Yellow", 255, 243, 107, "812"),   // confirmed on the machine
        new(35, "Khaki", 208, 166, 96, "348"),
        new(36, "Clay Brown", 209, 84, 0, "339"),
        new(37, "Leaf Green", 102, 186, 73, "509"),
        new(38, "Peacock Blue", 19, 74, 70, "415"),
        new(39, "Gray", 135, 135, 135, "817"),
        new(40, "Warm Gray", 216, 204, 198, "399"),
        new(41, "Dark Olive", 67, 86, 7, "517"),
        new(42, "Flesh Pink", 253, 217, 222, "124"),
        new(43, "Pink", 249, 147, 188, "085"),
        new(44, "Deep Green", 0, 56, 34, "808"),
        new(45, "Lavender", 178, 175, 212, "804"),
        new(46, "Wisteria Violet", 104, 106, 176, "607"),
        new(47, "Beige", 239, 227, 185, "843"),
        new(48, "Carmine", 247, 56, 102, "807"),
        new(49, "Amber Red", 181, 75, 100, "333"),
        new(50, "Olive Green", 19, 43, 26, "519"),
        new(51, "Dark Fuchsia", 199, 1, 86, "107"),
        new(52, "Tangerine", 254, 158, 50, "209"),
        new(53, "Light Blue", 168, 222, 235, "017"),
        new(54, "Emerald Green", 0, 103, 62, "507"),
        new(55, "Purple", 78, 41, 144, "614"),
        new(56, "Moss Green", 47, 126, 32, "515"),
        new(57, "Linen", 255, 204, 204, "307"),          // confirmed on the machine (pyembroidery calls it Flesh Pink)
        new(58, "Harvest Gold", 255, 217, 17, "206"),
        new(59, "Electric Blue", 9, 91, 166, "420"),
        new(60, "Lemon Yellow", 240, 249, 112, "202"),
        new(61, "Fresh Green", 227, 243, 91, "027"),
        new(62, "Applique Material", 255, 153, 0),
        new(63, "Applique Position", 255, 240, 141),
        new(64, "Applique", 255, 200, 200),
    ];

    public const int MinIndex = 1;
    public const int MaxIndex = 64;

    private static readonly PecThread Unknown = new(0, "Unknown", 0, 0, 0);

    public static PecThread Get(int index) =>
        index is >= MinIndex and <= MaxIndex ? Threads[index - 1] : Unknown;

    /// <summary>Finds a thread by its Brother number, e.g. "800" or "7" (leading zeros optional).</summary>
    public static PecThread? FindByCode(string code)
    {
        code = code.Trim();
        if (code.Length == 0 || !code.All(char.IsAsciiDigit)) return null;
        var padded = code.TrimStart('0').PadLeft(3, '0');
        return Threads.FirstOrDefault(t => t.BrotherCode == padded);
    }

    /// <summary>Nearest palette entry to an RGB colour (for importing colours from other sources).</summary>
    public static PecThread Nearest(byte r, byte g, byte b) =>
        Threads.Where(t => t.Index <= 61) // skip the applique pseudo-colours
            .MinBy(t => Sq(t.R - r) + Sq(t.G - g) + Sq(t.B - b))!;

    private static int Sq(int v) => v * v;
}
