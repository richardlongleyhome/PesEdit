using System.Text.Json;

namespace PesEdit.App.Services;

public sealed record Hoop(string Name, double WidthMm, double HeightMm)
{
    public override string ToString() => Name;

    public static readonly IReadOnlyList<Hoop> All =
    [
        new("100 × 100 mm (4″ × 4″)", 100, 100),
        new("130 × 180 mm (5″ × 7″)", 130, 180),
        new("160 × 260 mm (6″ × 10″)", 160, 260),
        new("200 × 200 mm (8″ × 8″)", 200, 200),
        new("200 × 300 mm (8″ × 12″)", 200, 300),
    ];
}

public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool Maximized);

/// <summary>Small user preferences, saved in %AppData%\PesEdit\settings.json.</summary>
public sealed class Settings
{
    public string HoopName { get; set; } = Hoop.All[0].Name;
    public bool ShowJumps { get; set; }
    public string FabricName { get; set; } = Fabric.All[0].Name;
    public string? LastFolder { get; set; }

    /// <summary>The window's position and size when it was last closed (its normal size, if it was maximised).</summary>
    public WindowPlacement? Window { get; set; }

    /// <summary>Tests point this elsewhere so they never touch the real settings file.</summary>
    internal static string? FilePathOverride { get; set; }

    private static string FilePath => FilePathOverride ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PesEdit", "settings.json");

    public static Settings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings()
                : new Settings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Settings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Preferences are a convenience; never fail because of them.
        }
    }
}
