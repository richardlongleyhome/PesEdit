using PesEdit.App.ViewModels;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

[Collection(ViewModelTests.Name)]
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
    public void Numbers_are_three_digits_and_unique_apart_from_flesh_pink()
    {
        var codes = PecPalette.Threads.Select(t => t.BrotherCode).OfType<string>().ToList();
        Assert.All(codes, c => Assert.Matches("^[0-9]{3}$", c));

        // Both Flesh Pinks (positions 42 and 57) are 124 on the machine; every other number is unique.
        var duplicates = codes.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.Equal(["124"], duplicates);
    }

    [Theory]
    [InlineData(34, "812", "Cream Yellow")]
    [InlineData(57, "124", "Flesh Pink")]
    public void Numbers_confirmed_on_the_machine(int index, string code, string name)
    {
        Assert.Equal(code, PecPalette.Get(index).BrotherCode);
        Assert.Equal(name, PecPalette.Get(index).Name);
    }

    [Fact]
    public void Every_thread_has_a_number_and_only_applique_markers_do_not()
    {
        Assert.All(PecPalette.Threads.Where(t => !t.IsApplique), t => Assert.NotNull(t.BrotherCode));
        Assert.Equal([62, 63, 64], PecPalette.Threads.Where(t => t.IsApplique).Select(t => t.Index));
        Assert.All(PecPalette.Threads.Where(t => t.IsApplique), t => Assert.Null(t.BrotherCode));
    }

    [Fact]
    public void Applique_markers_are_not_offered_in_the_palette()
    {
        var vm = new MainViewModel(new NoDialogs(), new App.Services.Settings());
        Assert.Equal(61, vm.Palette.Count);
        Assert.DoesNotContain(vm.Palette, t => t.Thread.IsApplique);
    }

    [Fact]
    public void Applique_block_in_a_design_is_labelled_not_hidden()
    {
        var block = new BlockViewModel(0, new ColorBlock(63, [new(0, 0), new(10, 0)]));
        Assert.Equal("appliqué step, not a thread colour", block.Note);
        Assert.Equal("", new BlockViewModel(0, new ColorBlock(5, [new(0, 0), new(10, 0)])).Note);
    }

    private sealed class NoDialogs : App.Services.IDialogs
    {
        public string? OpenPes() => null;
        public string? SavePes(string suggestedPath) => null;
        public bool Confirm(string message, string title) => false;
        public bool? YesNoCancel(string message, string title) => null;
        public void Error(string message) { }
        public App.Services.ShrinkOption? AskShrinkOption(double percentOfOriginal) => null;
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
    [InlineData("124", new[] { 42, 57 })]        // both Flesh Pinks
    [InlineData("812", new[] { 34 })]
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
