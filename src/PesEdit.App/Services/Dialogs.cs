using System.Windows;
using Microsoft.Win32;

namespace PesEdit.App.Services;

/// <summary>What to do about stitches when shrinking a design a long way.</summary>
public enum ShrinkOption
{
    /// <summary>Just resize.</summary>
    ResizeOnly,

    /// <summary>Option 1: remove stitches too short to sew well.</summary>
    RemoveShortStitches,

    /// <summary>Option 2 (experimental): thin dense areas back to the original density, then remove short stitches.</summary>
    ThinOut,
}

/// <summary>File and message dialogs, behind an interface so view models don't touch UI types.</summary>
public interface IDialogs
{
    string? OpenPes();
    string? SavePes(string suggestedPath);
    bool Confirm(string message, string title);
    /// <returns>true = Yes, false = No, null = Cancel.</returns>
    bool? YesNoCancel(string message, string title);
    void Error(string message);

    /// <summary>Asks how to handle stitches when a resize takes the design below the safe size.</summary>
    /// <param name="percentOfOriginal">The resulting size as a percentage of the original design.</param>
    /// <returns>The choice, or null to cancel the resize.</returns>
    ShrinkOption? AskShrinkOption(double percentOfOriginal);
}

public sealed class WpfDialogs : IDialogs
{
    private const string Filter = "Brother embroidery (*.pes)|*.pes|All files (*.*)|*.*";

    public string? OpenPes()
    {
        var dialog = new OpenFileDialog { Filter = Filter, Title = "Open embroidery design" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SavePes(string suggestedPath)
    {
        var dialog = new SaveFileDialog
        {
            Filter = Filter,
            Title = "Save embroidery design",
            DefaultExt = ".pes",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = Path.GetFileName(suggestedPath),
            InitialDirectory = Path.GetDirectoryName(suggestedPath) is { Length: > 0 } dir && Directory.Exists(dir) ? dir : null,
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public bool Confirm(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;

    public bool? YesNoCancel(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => true,
            MessageBoxResult.No => false,
            _ => null,
        };

    public void Error(string message) =>
        MessageBox.Show(message, "PesEdit", MessageBoxButton.OK, MessageBoxImage.Warning);

    public ShrinkOption? AskShrinkOption(double percentOfOriginal)
    {
        var dialog = new ShrinkOptionsWindow(percentOfOriginal) { Owner = Application.Current.MainWindow };
        return dialog.ShowDialog() == true ? dialog.Choice : null;
    }
}
