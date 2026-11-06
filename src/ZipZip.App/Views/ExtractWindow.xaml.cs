// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;
using System.Windows;
using Microsoft.Win32;
using ZipZip.Core;

namespace ZipZip.App.Views;

public sealed class ExtractDecision
{
    public required string Destination { get; init; }
    public string? Password { get; init; }
    public bool AskOnConflict { get; init; }
    public OverwriteDecision WhenConflict { get; init; } = OverwriteDecision.Overwrite;
}

public partial class ExtractWindow : Window
{
    public ExtractDecision? Decision { get; private set; }

    public ExtractWindow(string summary, string suggestedDirectory, string? password)
    {
        InitializeComponent();
        SummaryText.Text = summary;
        DestinationBox.Text = suggestedDirectory;
        ConflictBox.ItemsSource = new[] { "询问我", "覆盖", "跳过" };
        ConflictBox.SelectedIndex = 0;
        if (!string.IsNullOrEmpty(password))
        {
            SecretBox.Password = password;
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择解压位置" };
        var current = DestinationBox.Text.Trim();
        if (Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }

        if (dialog.ShowDialog(this) == true)
        {
            DestinationBox.Text = dialog.FolderName;
        }
    }

    private void Reveal_Changed(object sender, RoutedEventArgs e)
    {
        if (RevealBox.IsChecked == true)
        {
            PlainBox.Text = SecretBox.Password;
            SecretBox.Visibility = Visibility.Collapsed;
            PlainBox.Visibility = Visibility.Visible;
        }
        else
        {
            SecretBox.Password = PlainBox.Text;
            PlainBox.Visibility = Visibility.Collapsed;
            SecretBox.Visibility = Visibility.Visible;
        }
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        var destination = DestinationBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(destination))
        {
            ErrorText.Text = "请选择解压位置。";
            return;
        }

        var parent = Path.GetDirectoryName(destination);
        if (!Directory.Exists(destination) && (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)))
        {
            ErrorText.Text = "解压位置不存在。";
            return;
        }

        var password = RevealBox.IsChecked == true ? PlainBox.Text : SecretBox.Password;
        Decision = new ExtractDecision
        {
            Destination = destination,
            Password = string.IsNullOrEmpty(password) ? null : password,
            AskOnConflict = ConflictBox.SelectedIndex == 0,
            WhenConflict = ConflictBox.SelectedIndex == 2 ? OverwriteDecision.Skip : OverwriteDecision.Overwrite
        };
        DialogResult = true;
    }
}
