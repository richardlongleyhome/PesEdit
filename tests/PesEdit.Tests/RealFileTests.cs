using PesEdit.Core.Formats;

namespace PesEdit.Tests;

/// <summary>
/// Checks real designs (e.g. saved by PE-Design) without putting them in the repository.
/// Set the environment variable PESEDIT_SAMPLES to a folder of .pes files; otherwise these tests do nothing.
///
///   $env:PESEDIT_SAMPLES = "C:\path\to\designs"; dotnet test
/// </summary>
public class RealFileTests
{
    public static TheoryData<string> SampleFiles()
    {
        var data = new TheoryData<string>();
        var folder = Environment.GetEnvironmentVariable("PESEDIT_SAMPLES");
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            data.Add(""); // placeholder so the theory runs and passes
            return data;
        }
        foreach (var file in Directory.EnumerateFiles(folder, "*.pes"))
            data.Add(file);
        return data;
    }

    /// <summary>
    /// Re-saving an unedited design must reproduce the original PEC header and stitch data byte for byte,
    /// that is, everything the machine sews from. (The preview pictures are redrawn, so they may differ.)
    /// </summary>
    [Theory]
    [MemberData(nameof(SampleFiles))]
    public void Unedited_resave_matches_original_stitch_data(string path)
    {
        if (path == "") return;

        var original = File.ReadAllBytes(path);
        var pattern = PesReader.Read(path);

        using var ms = new MemoryStream();
        PesWriter.Write(pattern, ms);
        var resaved = ms.ToArray();

        var (origPec, origLength) = PecSpan(original);
        var (newPec, newLength) = PecSpan(resaved);

        // The label holds the design name; compare everything after it, except:
        // - the two size fields, always written as the design size (PE-Design may put the hoop size there);
        // - if the design didn't start at the origin, the first stitch record (the jump from the origin),
        //   because the design is moved so its top-left corner is at the origin. Every later record is
        //   relative to the one before, so it's unchanged.
        const int labelLength = 20;
        const int sizeFields = 512 + 8, sizeFieldsLength = 4;
        const int firstRecord = 512 + 16, firstRecordLength = 4;
        var bounds = pattern.GetBounds();
        var moved = Math.Round(bounds.Left) != 0 || Math.Round(bounds.Top) != 0;

        Assert.Equal(origLength, newLength);
        byte[] Comparable(byte[] file, int pec)
        {
            var span = file.AsSpan(pec + labelLength, 512 - labelLength + origLength).ToArray();
            Array.Clear(span, sizeFields - labelLength, sizeFieldsLength);
            if (moved) Array.Clear(span, firstRecord - labelLength, firstRecordLength);
            return span;
        }
        Assert.Equal(Comparable(original, origPec), Comparable(resaved, newPec));

        Assert.Equal((short)Math.Round(bounds.Width), BitConverter.ToInt16(resaved, newPec + sizeFields));
        Assert.Equal((short)Math.Round(bounds.Height), BitConverter.ToInt16(resaved, newPec + sizeFields + 2));

        var resavedBounds = PesReader.Read(new MemoryStream(resaved)).GetBounds();
        Assert.Equal((0.0, 0.0), (resavedBounds.Left, resavedBounds.Top));
    }

    private static (int PecStart, int StitchBlockLength) PecSpan(byte[] file)
    {
        var pec = BitConverter.ToInt32(file, 8);
        var length = file[pec + 514] | (file[pec + 515] << 8) | (file[pec + 516] << 16);
        return (pec, length);
    }
}
