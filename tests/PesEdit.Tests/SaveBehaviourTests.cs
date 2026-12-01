using PesEdit.App.Services;
using PesEdit.App.ViewModels;
using PesEdit.Core.Formats;

namespace PesEdit.Tests;

/// <summary>Save / Save as behaviour, including when a backup of the original is kept.</summary>
[Collection(ViewModelTests.Name)]
public sealed class SaveBehaviourTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "PesEditTests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;

    public SaveBehaviourTests()
    {
        Directory.CreateDirectory(_folder);
        Settings.FilePathOverride = Path.Combine(_folder, "settings.json");
        PesWriter.Write(PesFormatTests.SampleDesign(), Path.Combine(_folder, "angel.pes"));
        _vm = new MainViewModel(_dialogs, new Settings());
        _vm.Load(Path.Combine(_folder, "angel.pes"));
    }

    public void Dispose()
    {
        Settings.FilePathOverride = null;
        Directory.Delete(_folder, recursive: true);
    }

    private string[] Files() => Directory.GetFiles(_folder, "*.pes").Select(Path.GetFileName).Order().ToArray()!;

    [Fact]
    public void Save_keeps_a_backup_of_the_original_once()
    {
        _vm.RotateRightCommand.Execute(null);
        _vm.SaveCommand.Execute(null);
        _vm.RotateRightCommand.Execute(null);
        _vm.SaveCommand.Execute(null);

        Assert.Equal(["angel (original).pes", "angel.pes"], Files());
    }

    [Fact]
    public void Save_as_suggests_edited_name_in_the_same_folder_and_leaves_original_untouched()
    {
        var originalBytes = File.ReadAllBytes(Path.Combine(_folder, "angel.pes"));

        _vm.RotateRightCommand.Execute(null);
        _vm.SaveAsCommand.Execute(null);

        Assert.Equal(Path.Combine(_folder, "angel (edited).pes"), _dialogs.LastSuggestedPath);
        Assert.Equal(["angel (edited).pes", "angel.pes"], Files());
        Assert.Equal(originalBytes, File.ReadAllBytes(Path.Combine(_folder, "angel.pes")));
    }

    [Fact]
    public void Save_after_save_as_makes_no_extra_backup()
    {
        _vm.RotateRightCommand.Execute(null);
        _vm.SaveAsCommand.Execute(null);   // creates "angel (edited).pes"
        _vm.RotateRightCommand.Execute(null);
        _vm.SaveCommand.Execute(null);     // overwrites it: no backup needed

        Assert.Equal(["angel (edited).pes", "angel.pes"], Files());
    }

    private sealed class FakeDialogs : IDialogs
    {
        public string? LastSuggestedPath { get; private set; }

        public string? OpenPes() => null;

        /// <summary>Accepts whatever the app suggests, as if the user just clicked Save.</summary>
        public string? SavePes(string suggestedPath) => LastSuggestedPath = suggestedPath;

        public bool Confirm(string message, string title) => true;
        public bool? YesNoCancel(string message, string title) => false;
        public void Error(string message) => throw new InvalidOperationException(message);
        public ShrinkOption? AskShrinkOption(double percentOfOriginal) => ShrinkOption.ResizeOnly;
    }
}
