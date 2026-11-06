using System.Windows;

namespace ZipZip.App.Views;

public partial class ChoiceWindow : Window
{
    public int Result { get; private set; }

    public ChoiceWindow(string title, string message, string primary, string secondary)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButton.Content = primary;
        SecondaryButton.Content = secondary;
    }

    public static int Ask(Window owner, string title, string message, string primary, string secondary)
    {
        var window = new ChoiceWindow(title, message, primary, secondary) { Owner = owner };
        window.ShowDialog();
        return window.Result;
    }

    private void Primary_Click(object sender, RoutedEventArgs e)
    {
        Result = 1;
        DialogResult = true;
    }

    private void Secondary_Click(object sender, RoutedEventArgs e)
    {
        Result = 2;
        DialogResult = true;
    }
}
