using System.Windows;
using Microsoft.Win32;

namespace PesEdit.App.Services;

/// <summary>File and message dialogs, behind an interface so view models don't touch UI types.</summary>
public interface IDialogs
{
    string? OpenPes();
    string? SavePes(string suggestedPath);
    bool Confirm(string message, string title);
    /// <returns>true = Yes, false = No, null = Cancel.</returns>
    bool? YesNoCancel(string message, string title);
    void Error(string message);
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
}
