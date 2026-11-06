// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Windows;

namespace ZipZip.App.Views;

public partial class PasswordWindow : Window
{
    public string Password { get; private set; } = "";

    public PasswordWindow(bool rejected)
    {
        InitializeComponent();
        if (rejected)
        {
            ErrorText.Text = "密码不正确，请再试一次。";
        }

        Loaded += (_, _) => SecretBox.Focus();
    }

    public static string? Ask(Window owner, bool rejected)
    {
        var window = new PasswordWindow(rejected) { Owner = owner };
        return window.ShowDialog() == true ? window.Password : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Password = RevealBox.IsChecked == true ? PlainBox.Text : SecretBox.Password;
        if (string.IsNullOrEmpty(Password))
        {
            ErrorText.Text = "请输入密码。";
            return;
        }

        DialogResult = true;
    }

    private void Reveal_Changed(object sender, RoutedEventArgs e)
    {
        if (RevealBox.IsChecked == true)
        {
            PlainBox.Text = SecretBox.Password;
            SecretBox.Visibility = Visibility.Collapsed;
            PlainBox.Visibility = Visibility.Visible;
            PlainBox.Focus();
        }
        else
        {
            SecretBox.Password = PlainBox.Text;
            PlainBox.Visibility = Visibility.Collapsed;
            SecretBox.Visibility = Visibility.Visible;
            SecretBox.Focus();
        }
    }
}
