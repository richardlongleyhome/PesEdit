using PesEdit.App.ViewModels;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

public class PaletteTests
{
    [Theory]
    [InlineData(1, "007", "Prussian Blue")]
    [InlineData(5, "800", "Red")]
    [InlineData(20, "900", "Black")]
    [InlineData(29, "001", "White")]
    [InlineData(32, "019", "Sky Blue")]
    [InlineData(61, "027", "Fresh Green")]
    public void Known_brother_numbers(int index, string code, string name)
    {
        var t = PecPalette.Get(index);
        Assert.Equal(code, t.BrotherCode);
        Assert.Equal(name, t.Name);
        Assert.Equal($"{code} {name}", t.DisplayName);
    }

    [Fact]
    public void Numbers_are_unique_and_three_digits()
    {
        var codes = PecPalette.Threads.Select(t => t.BrotherCode).OfType<string>().ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[0-9]{3}$", c));
    }

    [Fact]
    public void Unconfirmed_and_applique_entries_have_no_number()
    {
        foreach (var index in new[] { 34, 57, 62, 63, 64 })
            Assert.Null(PecPalette.Get(index).BrotherCode);
        Assert.Equal(59, PecPalette.Threads.Count(t => t.BrotherCode is not null));
    }

    [Theory]
    [InlineData("800", 5)]
    [InlineData("7", 1)]
    [InlineData("007", 1)]
    [InlineData("1", 29)]
    public void Find_by_code(string code, int expectedIndex) =>
        Assert.Equal(expectedIndex, PecPalette.FindByCode(code)!.Index);

    [Fact]
    public void Find_by_unknown_code_returns_null() => Assert.Null(PecPalette.FindByCode("999"));

    [Theory]
    [InlineData("800", new[] { 5 })]
    [InlineData("80", new[] { 5, 44, 45, 48 })]   // 800, 808, 804, 807
    [InlineData("7", new[] { 1, 4, 19, 23, 27 })] // 007, 070, 079 (leading zeros optional), 704, 707
    [InlineData("07", new[] { 1, 4, 27 })]       // 007, 070, 079
    [InlineData("blue", new[] { 1, 2, 4, 32, 38, 53, 59 })]
    public void Palette_search(string search, int[] expected)
    {
        var matches = PecPalette.Threads.Select(t => new PaletteThreadViewModel(t)).Where(t => t.Matches(search)).Select(t => t.Index);
        Assert.Equal(expected.Order(), matches.Order());
    }
}
