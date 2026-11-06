// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Diagnostics;
using System.IO;
using System.Windows;
using ZipZip.App.Services;
using ZipZip.Core;

namespace ZipZip.App.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        PresetBox.ItemsSource = new[]
        {
            new PresetOption { Preset = CompressionPreset.Store, Label = ArchiveService.DescribePreset(CompressionPreset.Store) },
            new PresetOption { Preset = CompressionPreset.Fast, Label = ArchiveService.DescribePreset(CompressionPreset.Fast) },
            new PresetOption { Preset = CompressionPreset.Balanced, Label = ArchiveService.DescribePreset(CompressionPreset.Balanced) },
            new PresetOption { Preset = CompressionPreset.Smallest, Label = ArchiveService.DescribePreset(CompressionPreset.Smallest) }
        };
        PresetBox.SelectedItem = PresetBox.Items.OfType<PresetOption>().FirstOrDefault(item => item.Preset == App.Settings.DefaultPreset)
            ?? PresetBox.Items[2];
        ShellBox.IsChecked = App.Settings.ShellMenuEnabled;
        AssociateBox.IsChecked = App.Settings.AssociateArchives;
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsStore.LogPath)!);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetDirectoryName(SettingsStore.LogPath)}\"") { UseShellExecute = true });
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.DefaultPreset = (PresetBox.SelectedItem as PresetOption)?.Preset ?? CompressionPreset.Balanced;
        App.Settings.ShellMenuEnabled = ShellBox.IsChecked == true;
        App.Settings.AssociateArchives = AssociateBox.IsChecked == true;
        try
        {
            ShellIntegration.Apply(App.Settings, App.ExePath);
        }
        catch (Exception ex)
        {
            AppLog.Error("保存设置时注册右键菜单失败", ex);
            Dialogs.Error(this, "设置已记下，但右键菜单没有写成功：" + ex.Message);
        }

        DialogResult = true;
    }
}
