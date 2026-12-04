using System.Windows;
using PesEdit.App.Services;
using PesEdit.App.ViewModels;

namespace PesEdit.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = Settings.Load();
        var viewModel = new MainViewModel(new WpfDialogs(), settings);
        var window = new MainWindow(viewModel, settings);
        MainWindow = window;
        window.Show();

        // Opening a .pes by double-click or "Open with" passes its path as an argument.
        if (e.Args.Length > 0 && File.Exists(e.Args[0]))
            viewModel.Load(e.Args[0]);
    }
}
