using PesEdit.App.Services;
using PesEdit.App.ViewModels;
using PesEdit.Core;
using PesEdit.Core.Formats;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

/// <summary>Combining designs: placement, size tracking per part, and the Add design / Keep / Cancel flow.</summary>
public class CombineTests
{
    private static EmbPattern Square(double left, double top, double size, int color = 5)
    {
        var block = new ColorBlock(color);
        block.Stitches.Add(new StitchPoint(left, top, StitchFlags.Jump));
        block.Stitches.AddRange([new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size), new(left, top)]);
        var p = new EmbPattern();
        p.Blocks.Add(block);
        return p;
    }

    [Fact]
    public void Added_design_goes_beside_a_tall_design_in_a_wide_hoop()
    {
        var existing = Square(-200, -300, 400);
        existing.Blocks[0].Stitches.Add(new StitchPoint(-200, 500)); // now 40 x 80 mm
        var added = Square(0, 0, 300);

        var (dx, dy) = Transforms.SuggestPlacement(existing, added, hoopWidth: 2000, hoopHeight: 1000);

        var a = existing.GetBounds();
        Assert.Equal(a.Right + Transforms.CombineGap, 0 + dx);      // left edge just right of the existing design
        Assert.Equal(a.CenterY, 150 + dy, 0);                         // centred vertically
    }

    [Fact]
    public void Added_design_goes_below_in_a_tall_hoop()
    {
        var existing = Square(0, 0, 400);
        var added = Square(0, 0, 400);

        var (dx, dy) = Transforms.SuggestPlacement(existing, added, hoopWidth: 1300, hoopHeight: 1800);

        Assert.Equal(0, dx);
        Assert.Equal(400 + Transforms.CombineGap, dy);
    }

    [Fact]
    public void Append_adds_colours_at_the_end_keeping_positions()
    {
        var existing = Square(0, 0, 100, color: 3);
        var added = Square(500, 0, 100, color: 9);

        Assert.Equal(1, Transforms.Append(existing, added));

        Assert.Equal([3, 9], existing.Blocks.Select(b => b.PecColorIndex));
        Assert.Equal(added.Blocks[0].Stitches, existing.Blocks[1].Stitches);
        Assert.NotSame(added.Blocks[0], existing.Blocks[1]); // a copy, so later edits don't leak back
    }

    [Fact]
    public void Size_tracking_is_kept_per_part_after_combining()
    {
        var existing = Square(0, 0, 100);
        var added = Square(500, 0, 100);
        Transforms.Scale(added, 0.85, 0.85);
        Transforms.Append(existing, added);

        // The shrunk part is the limit: another 90% takes it to 76.5%, below the safe size.
        var (x, _) = Transforms.ScaleAfter(existing, 0.9, 0.9);
        Assert.Equal(0.765, x, 6);
        // The full-size part is the limit for enlarging.
        var (lx, _) = Transforms.LargestScaleAfter(existing, 1.1, 1.1);
        Assert.Equal(1.1, lx, 6);
    }

    [Fact]
    public void Thinning_restores_each_part_to_its_own_density()
    {
        var existing = Square(0, 0, 100);
        var added = Square(500, 0, 100);
        Transforms.Scale(added, 0.5, 0.5);
        Transforms.Append(existing, added);

        StitchOptimizer.RestoreOriginalDensity(existing);

        Assert.Equal(1, existing.Blocks[0].DensityFromOriginal, 6); // untouched part left alone
        Assert.Equal(1, existing.Blocks[1].DensityFromOriginal, 6); // shrunk part thinned back
    }

    [Fact]
    public void Size_fields_too_small_for_a_combined_design_are_replaced_by_the_design_size()
    {
        var p = Square(0, 0, 300);
        p.PecSizeFields = (300, 300);
        Transforms.Append(p, Square(400, 0, 300));
        var path = Path.Combine(Path.GetTempPath(), $"combine-{Guid.NewGuid():N}.pes");
        try
        {
            PesWriter.Write(p, path);
            var bytes = File.ReadAllBytes(path);
            var pec = BitConverter.ToInt32(bytes, 8);
            Assert.Equal(700, BitConverter.ToInt16(bytes, pec + 512 + 8));
            Assert.Equal(300, BitConverter.ToInt16(bytes, pec + 512 + 10));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Hoop_sized_fields_are_kept_when_the_combined_design_still_fits()
    {
        var p = Square(0, 0, 300);
        p.PecSizeFields = (1300, 1800);
        Transforms.Append(p, Square(400, 0, 300));
        var path = Path.Combine(Path.GetTempPath(), $"combine-{Guid.NewGuid():N}.pes");
        try
        {
            PesWriter.Write(p, path);
            var bytes = File.ReadAllBytes(path);
            var pec = BitConverter.ToInt32(bytes, 8);
            Assert.Equal(1300, BitConverter.ToInt16(bytes, pec + 512 + 8));
            Assert.Equal(1800, BitConverter.ToInt16(bytes, pec + 512 + 10));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

[Collection(ViewModelTests.Name)]
public sealed class AddDesignBehaviourTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "PesEditTests", Guid.NewGuid().ToString("N"));
    private readonly Dialogs _dialogs = new();
    private readonly MainViewModel _vm;
    private readonly string _mainPath;
    private readonly string _addedPath;

    public AddDesignBehaviourTests()
    {
        Directory.CreateDirectory(_folder);
        Settings.FilePathOverride = Path.Combine(_folder, "settings.json");

        _mainPath = Write("main.pes", color: 3, size: 300);
        _addedPath = Write("flower.pes", color: 9, size: 200);
        _vm = new MainViewModel(_dialogs, new Settings());
        _vm.SelectedHoop = Hoop.All.First(h => h.WidthMm == 130); // 130 x 180 mm
        _vm.Load(_mainPath);
    }

    private string Write(string name, int color, double size)
    {
        var block = new ColorBlock(color);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        block.Stitches.AddRange([new(0, 0), new(size, 0), new(size, size), new(0, size), new(0, 0)]);
        var p = new EmbPattern();
        p.Blocks.Add(block);
        var path = Path.Combine(_folder, name);
        PesWriter.Write(p, path);
        return path;
    }

    public void Dispose()
    {
        Settings.FilePathOverride = null;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Adding_places_the_design_without_changing_anything_yet()
    {
        _vm.AddDesign(_addedPath);

        Assert.True(_vm.IsPlacing);
        Assert.Single(_vm.Pattern!.Blocks);
        Assert.False(_vm.IsDirty);
        Assert.False(_vm.SaveCommand.CanExecute(null));
        Assert.False(_vm.UndoCommand.CanExecute(null));
        // The size shown is what will be sewn: 30 mm square above a 20 mm square, 5 mm apart (tall hoop).
        Assert.Equal($"{30.0:0.0} × {55.0:0.0} mm", _vm.SizeText);
    }

    [Fact]
    public void Keep_adds_the_colours_at_the_end_and_can_be_undone()
    {
        _vm.AddDesign(_addedPath);
        _vm.NudgeCommand.Execute("10,0"); // 1 mm right
        _vm.KeepPlacementCommand.Execute(null);

        Assert.False(_vm.IsPlacing);
        Assert.True(_vm.IsDirty);
        Assert.Equal([3, 9], _vm.Pattern!.Blocks.Select(b => b.PecColorIndex));
        var added = _vm.Pattern.Blocks[1].Stitches.Where(s => !s.IsJump).ToList();
        Assert.Equal(60, added.Min(s => s.X)); // centred under the 30 mm square (50), then moved 1 mm right
        Assert.Equal(300 + Transforms.CombineGap, added.Min(s => s.Y));

        _vm.UndoCommand.Execute(null);
        Assert.Single(_vm.Pattern!.Blocks);
    }

    [Fact]
    public void Cancel_leaves_the_design_as_it_was()
    {
        _vm.AddDesign(_addedPath);
        _vm.CancelPlacementCommand.Execute(null);

        Assert.False(_vm.IsPlacing);
        Assert.False(_vm.IsDirty);
        Assert.Single(_vm.Pattern!.Blocks);
        Assert.True(_vm.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Tools_change_only_the_added_design_while_placing()
    {
        var before = _vm.Pattern!.Blocks[0].Stitches.ToList();
        _vm.AddDesign(_addedPath);

        _vm.ScaleX = 50;
        _vm.ApplyScaleCommand.Execute(null); // below 80%: asks, answer "just resize"
        _vm.RotateRightCommand.Execute(null);

        Assert.Single(_dialogs.Asked);
        Assert.Equal(before, _vm.Pattern!.Blocks[0].Stitches);
        var placed = _vm.Placing!.GetBounds();
        Assert.Equal(100, placed.Width, 6);

        _vm.KeepPlacementCommand.Execute(null);
        // The existing design is still full size, so a small shrink of everything is fine for it,
        // but the added part (now 50%) makes any further shrink ask.
        _vm.ScaleX = 95;
        _vm.ApplyScaleCommand.Execute(null);
        Assert.Equal(2, _dialogs.Asked.Count);
        Assert.Equal(47.5, _dialogs.Asked[1], 3);
    }

    [Fact]
    public void Colour_tools_are_off_while_placing()
    {
        _vm.SelectedBlock = _vm.Blocks[0];
        _vm.AddDesign(_addedPath);

        Assert.False(_vm.HasSelection);
        Assert.False(_vm.MergeColorsCommand.CanExecute(null));
        Assert.False(_vm.AddDesignCommand.CanExecute(null));
    }

    [Fact]
    public void Closing_while_placing_asks_and_can_keep_and_save()
    {
        _vm.AddDesign(_addedPath);
        _dialogs.YesNoAnswer = true;

        Assert.True(_vm.ConfirmDiscard());

        Assert.Equal(2, PesReader.Read(_mainPath).Blocks.Count);
    }

    private sealed class Dialogs : IDialogs
    {
        public List<double> Asked { get; } = [];
        public bool? YesNoAnswer { get; set; } = false;

        public ShrinkOption? AskShrinkOption(double percentOfOriginal)
        {
            Asked.Add(percentOfOriginal);
            return ShrinkOption.ResizeOnly;
        }

        public bool Confirm(string message, string title) => true;
        public string? OpenPes() => null;
        public string? SavePes(string suggestedPath) => null;
        public bool? YesNoCancel(string message, string title) => YesNoAnswer;
        public void Error(string message) => throw new InvalidOperationException(message);
    }
}
