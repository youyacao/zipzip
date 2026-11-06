using System.Windows;
using ZipZip.Core;

namespace ZipZip.App.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var version = typeof(ArchiveService).Assembly.GetName().Version;
        VersionText.Text = "版本 " + (version?.ToString(3) ?? "1.0.0");
    }
}
