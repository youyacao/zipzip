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

public partial class TaskWindow : Window
{
    private readonly Func<string?, IProgress<ProgressInfo>, CancellationToken, Task<string>> _work;
    private readonly CancellationTokenSource _cts = new();
    private bool _busy = true;
    private bool _closeAfterCancel;
    private string? _resultPath;

    private TaskWindow(string title, Func<string?, IProgress<ProgressInfo>, CancellationToken, Task<string>> work)
    {
        InitializeComponent();
        TitleText.Text = title;
        DetailText.Text = "正在准备…";
        _work = work;
        Loaded += OnLoaded;
    }

    public static void RunCompress(IReadOnlyList<string> sources, CompressionPreset preset, string? password)
    {
        var destination = ArchiveNames.SuggestZipPath(sources);
        var window = new TaskWindow(password is null ? "正在压缩" : "正在加密压缩", (givenPassword, progress, token) =>
            Task.Run(() =>
            {
                new ArchiveService().CompressZip(new CompressRequest
                {
                    Sources = sources,
                    DestinationPath = destination,
                    Preset = preset,
                    Password = givenPassword ?? password
                }, progress, token);
                return destination;
            }, token));
        window.Show();
    }

    public static void RunExtract(IReadOnlyList<string> archives, bool namedFolder)
    {
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var planned = archives.Select(archive =>
        {
            var destination = namedFolder
                ? ArchiveNames.AllocateDirectory(ArchiveNames.SuggestExtractDirectory(archive), reserved)
                : Path.GetDirectoryName(Path.GetFullPath(archive))!;
            return (archive, destination);
        }).ToList();

        var window = new TaskWindow(namedFolder ? "正在解压到同名文件夹" : "正在解压到当前文件夹", (password, progress, token) =>
            Task.Run(() =>
            {
                var jobs = planned.Select(item => new ExtractJob
                {
                    ArchivePath = item.archive,
                    DestinationDirectory = item.destination,
                    Password = password
                }).ToList();
                new ArchiveService().ExtractMany(jobs, progress, token);
                return jobs[0].DestinationDirectory;
            }, token));
        if (!namedFolder)
        {
            window.DetailText.Text = "同名文件会被覆盖。";
        }

        window.Show();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var progress = new Progress<ProgressInfo>(ApplyProgress);
        string? password = null;
        try
        {
            while (true)
            {
                try
                {
                    _resultPath = await _work(password, progress, _cts.Token);
                    ShowDone("完成");
                    return;
                }
                catch (ArchivePasswordException ex)
                {
                    var entered = PasswordWindow.Ask(this, ex.WasRejected);
                    if (entered is null)
                    {
                        ShowDone("已取消");
                        return;
                    }

                    password = entered;
                }
            }
        }
        catch (OperationCanceledException)
        {
            ShowDone("已取消");
        }
        catch (Exception ex)
        {
            AppLog.Error("任务失败", ex);
            ShowDone(ex.Message);
        }
    }

    private void ApplyProgress(ProgressInfo info)
    {
        TitleText.Text = info.Title;
        DetailText.Text = string.IsNullOrWhiteSpace(info.Detail) ? "正在处理…" : info.Detail;
        if (double.IsNaN(info.Fraction))
        {
            Bar.IsIndeterminate = true;
        }
        else
        {
            Bar.IsIndeterminate = false;
            Bar.Value = info.Fraction;
        }

        var percent = double.IsNaN(info.Fraction) ? "" : $"{info.Fraction:P0}  ";
        MetaText.Text = percent + ProgressText.Speed(info.BytesPerSecond) + "   " + ProgressText.Remaining(info.Remaining);
    }

    private void ShowDone(string message)
    {
        _busy = false;
        Bar.IsIndeterminate = false;
        Bar.Value = message == "完成" ? 1 : Bar.Value;
        ResultText.Text = message;
        ResultText.Visibility = Visibility.Visible;
        CancelButton.Visibility = Visibility.Collapsed;
        CloseButton.Visibility = Visibility.Visible;
        RevealButton.Visibility = _resultPath is not null && (File.Exists(_resultPath) || Directory.Exists(_resultPath))
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (_closeAfterCancel)
        {
            Close();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _cts.Cancel();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_resultPath))
        {
            return;
        }

        if (File.Exists(_resultPath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_resultPath}\"") { UseShellExecute = true });
        }
        else if (Directory.Exists(_resultPath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_resultPath}\"") { UseShellExecute = true });
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_busy)
        {
            _closeAfterCancel = true;
            _cts.Cancel();
            DetailText.Text = "正在取消…";
            e.Cancel = true;
        }
    }
}
