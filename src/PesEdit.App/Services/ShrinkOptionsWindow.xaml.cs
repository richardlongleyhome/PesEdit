using System.Globalization;
using System.Windows;

namespace PesEdit.App.Services;

public partial class ShrinkOptionsWindow : Window
{
    public ShrinkOptionsWindow(double percentOfOriginal)
    {
        InitializeComponent();
        Heading.Text = $"This makes the design {percentOfOriginal.ToString("0", CultureInfo.CurrentCulture)}% of its original size.";
    }

    public ShrinkOption Choice { get; private set; }

    private void OnRemoveShort(object sender, RoutedEventArgs e) => Close(ShrinkOption.RemoveShortStitches);
    private void OnThinOut(object sender, RoutedEventArgs e) => Close(ShrinkOption.ThinOut);
    private void OnResizeOnly(object sender, RoutedEventArgs e) => Close(ShrinkOption.ResizeOnly);

    private void Close(ShrinkOption choice)
    {
        Choice = choice;
        DialogResult = true;
    }
}
