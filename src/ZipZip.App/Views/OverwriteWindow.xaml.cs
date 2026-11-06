// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Windows;
using ZipZip.Core;

namespace ZipZip.App.Views;

public partial class OverwriteWindow : Window
{
    public OverwriteDecision Decision { get; private set; } = OverwriteDecision.Cancel;

    public OverwriteWindow(string path)
    {
        InitializeComponent();
        PathText.Text = path;
    }

    public static OverwriteDecision Ask(Window owner, string path)
    {
        var window = new OverwriteWindow(path) { Owner = owner };
        window.ShowDialog();
        return window.Decision;
    }

    private void Overwrite_Click(object sender, RoutedEventArgs e) => CloseWith(OverwriteDecision.Overwrite);
    private void OverwriteAll_Click(object sender, RoutedEventArgs e) => CloseWith(OverwriteDecision.OverwriteAll);
    private void Skip_Click(object sender, RoutedEventArgs e) => CloseWith(OverwriteDecision.Skip);
    private void SkipAll_Click(object sender, RoutedEventArgs e) => CloseWith(OverwriteDecision.SkipAll);

    private void CloseWith(OverwriteDecision decision)
    {
        Decision = decision;
        DialogResult = true;
    }
}
