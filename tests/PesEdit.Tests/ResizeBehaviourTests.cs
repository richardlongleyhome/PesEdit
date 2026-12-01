using PesEdit.App.Services;
using PesEdit.App.ViewModels;
using PesEdit.Core.Formats;
using PesEdit.Core.Model;

namespace PesEdit.Tests;

/// <summary>When the shrink options are offered, and what each choice does.</summary>
[Collection(ViewModelTests.Name)]
public sealed class ResizeBehaviourTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "PesEditTests", Guid.NewGuid().ToString("N"));
    private readonly RecordingDialogs _dialogs = new();
    private readonly MainViewModel _vm;

    public ResizeBehaviourTests()
    {
        Directory.CreateDirectory(_folder);
        Settings.FilePathOverride = Path.Combine(_folder, "settings.json");

        // A dense satin column (rows 0.4 mm apart), so thinning has something to do.
        var block = new ColorBlock(5);
        block.Stitches.Add(new StitchPoint(0, 0, StitchFlags.Jump));
        block.Stitches.AddRange([new(0, 0), new(3, 0), new(0, 0)]);
        for (var i = 1; i <= 200; i++) block.Stitches.Add(new StitchPoint(i % 2 == 1 ? 40 : 0, i * 4));
        block.Stitches.AddRange([new(0, 800), new(3, 800), new(0, 800)]);
        var pattern = new EmbPattern { Name = "satin" };
        pattern.Blocks.Add(block);

        var path = Path.Combine(_folder, "satin.pes");
        PesWriter.Write(pattern, path);
        _vm = new MainViewModel(_dialogs, new Settings());
        _vm.Load(path);
    }

    public void Dispose()
    {
        Settings.FilePathOverride = null;
        Directory.Delete(_folder, recursive: true);
    }

    private void Resize(double percent)
    {
        _vm.ScaleX = percent; // proportions locked, so ScaleY follows
        _vm.ApplyScaleCommand.Execute(null);
    }

    [Fact]
    public void Small_shrink_does_not_ask()
    {
        Resize(85);
        Assert.Empty(_dialogs.Asked);
    }

    [Fact]
    public void Two_small_shrinks_ask_on_the_second_based_on_the_original_size()
    {
        Resize(85);
        Assert.Empty(_dialogs.Asked);

        Resize(85);
        var asked = Assert.Single(_dialogs.Asked);
        Assert.Equal(72.25, asked, 2); // 85% of 85% of the original
    }

    [Fact]
    public void Undo_restores_the_size_tracking()
    {
        Resize(85);
        _vm.UndoCommand.Execute(null);
        Resize(85); // back at the original, so 85% is fine again
        Assert.Empty(_dialogs.Asked);
    }

    [Fact]
    public void Cancel_leaves_the_design_unchanged()
    {
        _dialogs.Answer = null;
        var before = _vm.SizeText;
        Resize(50);
        Assert.Equal(before, _vm.SizeText);
        Assert.False(_vm.CanUndo);
    }

    [Fact]
    public void Resize_only_keeps_every_stitch()
    {
        _dialogs.Answer = ShrinkOption.ResizeOnly;
        var before = _vm.Pattern!.TotalSewnStitches;
        Resize(50);
        Assert.Equal(before, _vm.Pattern!.TotalSewnStitches);
    }

    [Fact]
    public void Option_1_removes_only_too_short_stitches()
    {
        _dialogs.Answer = ShrinkOption.RemoveShortStitches;
        var before = _vm.Pattern!.TotalSewnStitches;
        Resize(50); // satin stitches are 2 mm across: none too short
        Assert.Equal(before, _vm.Pattern!.TotalSewnStitches);
        Assert.Contains("Resized", _vm.Status);
    }

    [Fact]
    public void Option_2_thins_the_dense_satin()
    {
        _dialogs.Answer = ShrinkOption.ThinOut;
        var before = _vm.Pattern!.TotalSewnStitches;
        Resize(50);
        var after = _vm.Pattern!.TotalSewnStitches;
        Assert.InRange(after, before * 0.45, before * 0.65);
        Assert.Contains("removed", _vm.Status);
    }

    [Fact]
    public void Large_enlargement_asks_yes_or_no_instead()
    {
        Resize(130);
        Assert.Empty(_dialogs.Asked);
        Assert.Single(_dialogs.Confirmations);
    }

    private sealed class RecordingDialogs : IDialogs
    {
        public List<double> Asked { get; } = [];
        public List<string> Confirmations { get; } = [];
        public ShrinkOption? Answer { get; set; } = ShrinkOption.ResizeOnly;

        public ShrinkOption? AskShrinkOption(double percentOfOriginal)
        {
            Asked.Add(percentOfOriginal);
            return Answer;
        }

        public bool Confirm(string message, string title)
        {
            Confirmations.Add(message);
            return true;
        }

        public string? OpenPes() => null;
        public string? SavePes(string suggestedPath) => null;
        public bool? YesNoCancel(string message, string title) => false;
        public void Error(string message) => throw new InvalidOperationException(message);
    }
}
