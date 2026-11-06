// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;
using System.Windows;
using Microsoft.Win32;
using ZipZip.App.Services;
using ZipZip.Core;

namespace ZipZip.App.Views;

public sealed class PresetOption
{
    public required CompressionPreset Preset { get; init; }
    public required string Label { get; init; }
}

public sealed class CompressDecision
{
    public required string Destination { get; init; }
    public CompressionPreset Preset { get; init; }
    public string? Password { get; init; }
}

public partial class CompressWindow : Window
{
    private readonly IReadOnlyList<string> _sources;

    public CompressDecision? Decision { get; private set; }

    public CompressWindow(IReadOnlyList<string> sources, CompressionPreset preset, bool focusPassword)
    {
        InitializeComponent();
        _sources = sources;
        SummaryText.Text = sources.Count == 1
            ? Path.GetFileName(sources[0])
            : $"已选择 {sources.Count} 项";
        DestinationBox.Text = ArchiveNames.SuggestZipPath(sources);
        PresetBox.ItemsSource = new[]
        {
            new PresetOption { Preset = CompressionPreset.Store, Label = ArchiveService.DescribePreset(CompressionPreset.Store) },
            new PresetOption { Preset = CompressionPreset.Fast, Label = ArchiveService.DescribePreset(CompressionPreset.Fast) },
            new PresetOption { Preset = CompressionPreset.Balanced, Label = ArchiveService.DescribePreset(CompressionPreset.Balanced) },
            new PresetOption { Preset = CompressionPreset.Smallest, Label = ArchiveService.DescribePreset(CompressionPreset.Smallest) }
        };
        PresetBox.SelectedItem = PresetBox.Items.OfType<PresetOption>().First(item => item.Preset == preset);
        if (focusPassword)
        {
            EncryptBox.IsChecked = true;
            Loaded += (_, _) => SecretBox.Focus();
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var current = DestinationBox.Text.Trim();
        var dialog = new SaveFileDialog
        {
            Title = "保存 ZIP",
            Filter = "ZIP 压缩包 (*.zip)|*.zip",
            FileName = Path.GetFileName(string.IsNullOrWhiteSpace(current) ? "压缩包.zip" : current),
            AddExtension = true,
            DefaultExt = ".zip",
            OverwritePrompt = false
        };
        var directory = Path.GetDirectoryName(current);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            dialog.InitialDirectory = directory;
        }

        if (dialog.ShowDialog(this) == true)
        {
            DestinationBox.Text = dialog.FileName;
        }
    }

    private void Encrypt_Changed(object sender, RoutedEventArgs e)
    {
        PasswordPanel.Visibility = EncryptBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Reveal_Changed(object sender, RoutedEventArgs e)
    {
        if (RevealBox.IsChecked == true)
        {
            PlainBox.Text = SecretBox.Password;
            ConfirmPlain.Text = ConfirmSecret.Password;
            SecretBox.Visibility = Visibility.Collapsed;
            ConfirmSecret.Visibility = Visibility.Collapsed;
            PlainBox.Visibility = Visibility.Visible;
            ConfirmPlain.Visibility = Visibility.Visible;
        }
        else
        {
            SecretBox.Password = PlainBox.Text;
            ConfirmSecret.Password = ConfirmPlain.Text;
            PlainBox.Visibility = Visibility.Collapsed;
            ConfirmPlain.Visibility = Visibility.Collapsed;
            SecretBox.Visibility = Visibility.Visible;
            ConfirmSecret.Visibility = Visibility.Visible;
        }
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        var destination = DestinationBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(destination))
        {
            ErrorText.Text = "请选择保存位置。";
            return;
        }

        if (!destination.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            destination += ".zip";
        }

        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
        {
            ErrorText.Text = "保存位置的文件夹不存在。";
            return;
        }

        string? password = null;
        if (EncryptBox.IsChecked == true)
        {
            var first = RevealBox.IsChecked == true ? PlainBox.Text : SecretBox.Password;
            var second = RevealBox.IsChecked == true ? ConfirmPlain.Text : ConfirmSecret.Password;
            if (string.IsNullOrEmpty(first))
            {
                ErrorText.Text = "请输入密码，或取消加密。";
                return;
            }

            if (!string.Equals(first, second, StringComparison.Ordinal))
            {
                ErrorText.Text = "两次输入的密码不一致。";
                return;
            }

            password = first;
        }

        if (File.Exists(destination) && !Dialogs.Confirm(this, "已经有同名压缩包，要替换它吗？\n" + destination))
        {
            return;
        }

        Decision = new CompressDecision
        {
            Destination = destination,
            Preset = (PresetBox.SelectedItem as PresetOption)?.Preset ?? CompressionPreset.Balanced,
            Password = password
        };
        DialogResult = true;
    }
}
