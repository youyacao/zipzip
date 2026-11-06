// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using Microsoft.Win32;
using ZipZip.App.Models;
using ZipZip.App.Services;
using ZipZip.App.Views;
using ZipZip.Core;

namespace ZipZip.App;

public partial class MainWindow : Window
{
    private readonly ArchiveService _archives = new();
    private readonly ObservableCollection<StageItem> _stage = [];
    private readonly ObservableCollection<EntryItem> _entries = [];
    private ICollectionView? _entryView;
    private string? _archivePath;
    private string? _archivePassword;
    private CancellationTokenSource? _workCancellation;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        StageGrid.ItemsSource = _stage;
        _entryView = CollectionViewSource.GetDefaultView(_entries);
        _entryView.Filter = FilterEntry;
        EntryGrid.ItemsSource = _entryView;
        RefreshRecent();
        ShowIdle();
    }

    public void Stage(IReadOnlyList<string> paths, bool openDialog, bool focusPassword)
    {
        AddStage(paths);
        if (openDialog && _stage.Count > 0)
        {
            Dispatcher.BeginInvoke(new Action(() => _ = BeginCompressAsync(focusPassword)));
        }
    }

    public void OpenArchive(string path) => _ = OpenArchiveAsync(path, null);

    private void AddStage(IEnumerable<string> paths)
    {
        foreach (var raw in paths)
        {
            if (!File.Exists(raw) && !Directory.Exists(raw))
            {
                continue;
            }

            var full = Path.GetFullPath(raw);
            if (_stage.Any(item => string.Equals(item.FullPath, full, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            _stage.Add(StageItem.From(full));
        }

        ShowStage();
    }

    private async Task OpenArchiveAsync(string path, string? password)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path))
        {
            Dialogs.Error(this, "找不到这个文件。");
            return;
        }

        try
        {
            IReadOnlyList<ArchiveEntryRecord> entries;
            while (true)
            {
                try
                {
                    entries = await Task.Run(() => _archives.List(path, password));
                    break;
                }
                catch (ArchivePasswordException ex)
                {
                    var entered = PasswordWindow.Ask(this, ex.WasRejected);
                    if (entered is null)
                    {
                        return;
                    }

                    password = entered;
                }
            }

            _archivePath = path;
            _archivePassword = password;
            _entries.Clear();
            foreach (var entry in entries.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
            {
                var name = entry.Key.Replace('\\', '/').TrimEnd('/');
                var slash = name.LastIndexOf('/');
                _entries.Add(new EntryItem
                {
                    Key = entry.Key,
                    Name = slash >= 0 ? name[(slash + 1)..] : name,
                    IsDirectory = entry.IsDirectory,
                    LengthText = entry.IsDirectory ? "" : SizeText.Format(entry.Size),
                    PackedText = entry.IsDirectory ? "" : SizeText.Format(entry.CompressedSize),
                    ModifiedText = entry.Modified?.ToString("yyyy-MM-dd HH:mm") ?? "",
                    Flags = (entry.IsEncrypted ? "加密 " : "") + (entry.IsDirectory ? "文件夹" : "")
                });
            }

            SettingsStore.Remember(App.Settings, path);
            RefreshRecent();
            ShowEntries();
            SetStatus($"已打开 {Path.GetFileName(path)}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Error("打开压缩包失败", ex);
            Dialogs.Error(this, ex.Message);
        }
    }

    private async Task BeginCompressAsync(bool focusPassword)
    {
        if (_stage.Count == 0)
        {
            Dialogs.Info(this, "先添加要压缩的文件或文件夹。");
            return;
        }

        var sources = _stage.Select(item => item.FullPath).ToList();
        var dialog = new CompressWindow(sources, App.Settings.DefaultPreset, focusPassword) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Decision is null)
        {
            return;
        }

        var decision = dialog.Decision;
        var ok = await RunAsync("正在压缩", (progress, token) => Task.Run(() =>
            _archives.CompressZip(new CompressRequest
            {
                Sources = sources,
                DestinationPath = decision.Destination,
                Preset = decision.Preset,
                Password = decision.Password
            }, progress, token), token));
        if (!ok)
        {
            return;
        }

        SetStatus("已生成 " + Path.GetFileName(decision.Destination));
        _stage.Clear();
        await OpenArchiveAsync(decision.Destination, decision.Password);
    }

    private async Task ExtractCurrentAsync(IReadOnlyCollection<string>? keys)
    {
        if (_archivePath is null)
        {
            return;
        }

        var summary = keys is null ? "解压全部文件" : $"解压勾选的 {keys.Count} 项";
        var dialog = new ExtractWindow(summary, ArchiveNames.SuggestExtractDirectory(_archivePath), _archivePassword) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Decision is null)
        {
            return;
        }

        var decision = dialog.Decision;
        var ok = await RunArchiveWorkAsync("正在解压", (password, progress, token) => Task.Run(() =>
        {
            _archives.Extract(new ExtractRequest
            {
                ArchivePath = _archivePath,
                DestinationDirectory = decision.Destination,
                Password = password ?? decision.Password,
                EntryKeys = keys,
                OnConflict = BuildConflict(decision)
            }, progress, token);
        }, token));
        if (ok)
        {
            SetStatus("已解压到 " + decision.Destination);
        }
    }

    private Func<string, OverwriteDecision>? BuildConflict(ExtractDecision decision)
    {
        if (!decision.AskOnConflict)
        {
            return decision.WhenConflict == OverwriteDecision.Skip
                ? _ => OverwriteDecision.SkipAll
                : null;
        }

        OverwriteDecision? remembered = null;
        return path =>
        {
            if (remembered is OverwriteDecision.OverwriteAll or OverwriteDecision.SkipAll)
            {
                return remembered.Value;
            }

            var answer = Dispatcher.Invoke(() => OverwriteWindow.Ask(this, path));
            if (answer is OverwriteDecision.OverwriteAll or OverwriteDecision.SkipAll)
            {
                remembered = answer;
            }

            return answer;
        };
    }

    private async Task AddIntoArchiveAsync(IReadOnlyList<string> paths)
    {
        if (_archivePath is null || !ArchiveService.CanEdit(_archivePath))
        {
            return;
        }

        var archive = _archivePath;
        var ok = await RunArchiveWorkAsync("正在添加", (password, progress, token) => Task.Run(() =>
            _archives.AddToZip(archive, paths, App.Settings.DefaultPreset, password, progress, token), token));
        if (ok)
        {
            await OpenArchiveAsync(archive, _archivePassword);
        }
    }

    private async Task BatchExtractAsync(IReadOnlyList<string> archives)
    {
        var choice = ChoiceWindow.Ask(this, "批量解压", $"共 {archives.Count} 个压缩包。", "各自解压到同名文件夹", "解压到我选择的文件夹");
        if (choice == 0)
        {
            return;
        }

        string? root = null;
        if (choice == 2)
        {
            var dialog = new OpenFolderDialog { Title = "选择文件夹" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            root = dialog.FolderName;
        }

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var jobs = archives.Select(archive =>
        {
            var desired = root is null
                ? ArchiveNames.SuggestExtractDirectory(archive)
                : Path.Combine(root, Path.GetFileNameWithoutExtension(archive));
            return new ExtractJob
            {
                ArchivePath = archive,
                DestinationDirectory = ArchiveNames.AllocateDirectory(desired, reserved)
            };
        }).ToList();

        var ok = await RunArchiveWorkAsync("正在解压", (password, progress, token) => Task.Run(() =>
        {
            var withPassword = jobs.Select(job => new ExtractJob
            {
                ArchivePath = job.ArchivePath,
                DestinationDirectory = job.DestinationDirectory,
                Password = password
            }).ToList();
            _archives.ExtractMany(withPassword, progress, token);
        }, token));
        if (ok)
        {
            SetStatus("批量解压完成");
        }
    }

    private async Task<bool> RunArchiveWorkAsync(string title, Func<string?, IProgress<ProgressInfo>, CancellationToken, Task> work)
    {
        return await RunAsync(title, (progress, token) => Task.Run(async () =>
        {
            var password = _archivePassword;
            while (true)
            {
                try
                {
                    await work(password, progress, token);
                    var saved = password;
                    Dispatcher.Invoke(() => _archivePassword = saved);
                    return;
                }
                catch (ArchivePasswordException ex)
                {
                    var entered = Dispatcher.Invoke(() => PasswordWindow.Ask(this, ex.WasRejected));
                    if (entered is null)
                    {
                        throw new OperationCanceledException();
                    }

                    password = entered;
                }
            }
        }, token));
    }

    private async Task<bool> RunAsync(string title, Func<IProgress<ProgressInfo>, CancellationToken, Task> work)
    {
        if (_busy)
        {
            return false;
        }

        _busy = true;
        _workCancellation = new CancellationTokenSource();
        ProgressCard.Visibility = Visibility.Visible;
        ProgressTitle.Text = title;
        ProgressDetail.Text = "正在准备…";
        WorkBar.Value = 0;
        CommandBar.IsEnabled = false;
        SideBar.IsEnabled = false;
        var progress = new Progress<ProgressInfo>(ApplyProgress);
        try
        {
            await work(progress, _workCancellation.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
            return false;
        }
        catch (Exception ex)
        {
            AppLog.Error(title + "失败", ex);
            SetStatus(ex.Message);
            Dialogs.Error(this, ex.Message);
            return false;
        }
        finally
        {
            _busy = false;
            _workCancellation.Dispose();
            _workCancellation = null;
            ProgressCard.Visibility = Visibility.Collapsed;
            CommandBar.IsEnabled = true;
            SideBar.IsEnabled = true;
            UpdateButtons();
        }
    }

    private void ApplyProgress(ProgressInfo info)
    {
        ProgressTitle.Text = info.Title;
        ProgressDetail.Text = string.IsNullOrWhiteSpace(info.Detail) ? "正在处理…" : info.Detail;
        if (double.IsNaN(info.Fraction))
        {
            WorkBar.IsIndeterminate = true;
        }
        else
        {
            WorkBar.IsIndeterminate = false;
            WorkBar.Value = info.Fraction;
        }

        var percent = double.IsNaN(info.Fraction) ? "" : $"{info.Fraction:P0}  ";
        ProgressMeta.Text = percent + ProgressText.Speed(info.BytesPerSecond) + "    " + ProgressText.Remaining(info.Remaining);
    }

    private void ShowIdle()
    {
        _archivePath = null;
        EmptyState.Visibility = Visibility.Visible;
        StageView.Visibility = Visibility.Collapsed;
        EntryView.Visibility = Visibility.Collapsed;
        UpdateButtons();
        SetStatus("就绪");
    }

    private void ShowStage()
    {
        _archivePath = null;
        var hasItems = _stage.Count > 0;
        EmptyState.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        StageView.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        EntryView.Visibility = Visibility.Collapsed;
        StageCountText.Text = $"{_stage.Count} 项待压缩";
        UpdateButtons();
        SetStatus(hasItems ? "可以开始压缩" : "就绪");
    }

    private void ShowEntries()
    {
        EmptyState.Visibility = Visibility.Collapsed;
        StageView.Visibility = Visibility.Collapsed;
        EntryView.Visibility = Visibility.Visible;
        EntryCountText.Text = _archivePath is null ? "压缩包" : Path.GetFileName(_archivePath);
        FormatHint.Text = _archivePath is null
            ? ""
            : $"{ArchiveService.Describe(_archivePath)} · {_entries.Count} 项 · " + (ArchiveService.CanEdit(_archivePath) ? "可以追加和删除" : "只能查看和解压");
        var icon = _archivePath is null ? FormatIcons.LogoPack : FormatIcons.PackFor(_archivePath) ?? FormatIcons.LogoPack;
        FormatIcon.Source = new BitmapImage(new Uri(icon, UriKind.Absolute));
        _entryView?.Refresh();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        CompressButton.IsEnabled = _stage.Count > 0 && !_busy;
        var browsing = _archivePath is not null;
        ExtractSelectedButton.IsEnabled = browsing && !_busy;
        ExtractAllButton.IsEnabled = browsing && !_busy;
        var editable = browsing && ArchiveService.CanEdit(_archivePath!);
        AddIntoButton.IsEnabled = editable && !_busy;
        RemoveFromButton.IsEnabled = editable && !_busy;
    }

    private void RefreshRecent()
    {
        RecentList.ItemsSource = App.Settings.Recent
            .Where(File.Exists)
            .Select(path => new RecentItem(path, FormatIcons.PackFor(path)))
            .ToList();
    }

    private bool FilterEntry(object item)
    {
        if (item is not EntryItem entry || SearchBox is null)
        {
            return true;
        }

        var query = SearchBox.Text.Trim();
        return query.Length == 0
            || entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || entry.Key.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void SetStatus(string text) => StatusText.Text = text;

    private void HandleIncoming(IReadOnlyList<string> paths)
    {
        if (_busy || paths.Count == 0)
        {
            return;
        }

        var existing = paths
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (existing.Count == 0)
        {
            return;
        }

        if (_archivePath is null && _stage.Count == 0 && existing.Count == 1 && ArchiveService.LooksLikeArchive(existing[0]))
        {
            _ = OpenArchiveAsync(existing[0], null);
            return;
        }

        if (_archivePath is null && _stage.Count == 0 && existing.All(ArchiveService.LooksLikeArchive))
        {
            var choice = ChoiceWindow.Ask(this, "这些是压缩包", "可以批量解压，也可以再打包成一个新的 ZIP。", "批量解压", "打包成一个 ZIP");
            if (choice == 1)
            {
                _ = BatchExtractAsync(existing);
            }
            else if (choice == 2)
            {
                Stage(existing, openDialog: true, focusPassword: false);
            }

            return;
        }

        if (_archivePath is not null && ArchiveService.CanEdit(_archivePath))
        {
            if (Dialogs.Confirm(this, "把这些文件加入当前 ZIP？"))
            {
                _ = AddIntoArchiveAsync(existing);
            }

            return;
        }

        if (_archivePath is not null)
        {
            return;
        }

        AddStage(existing);
    }

    private List<string> CheckedKeys() => _entries.Where(item => item.IsChecked).Select(item => item.Key).ToList();

    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要压缩的文件",
            Filter = "所有文件|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            HandleIncoming(dialog.FileNames);
        }
    }

    private void OpenArchive_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "打开压缩包",
            Filter = "压缩包|*.zip;*.rar;*.7z;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.tbz;*.tbz2;*.txz|所有文件|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
        {
            _ = OpenArchiveAsync(dialog.FileName, null);
        }
    }

    private void Compress_Click(object sender, RoutedEventArgs e) => _ = BeginCompressAsync(false);

    private void NewCompress_Click(object sender, RoutedEventArgs e)
    {
        _stage.Clear();
        _entries.Clear();
        ShowIdle();
        AddFiles_Click(sender, e);
    }

    private void BatchExtract_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择要解压的压缩包",
            Filter = "压缩包|*.zip;*.rar;*.7z;*.tar;*.gz;*.tgz;*.bz2;*.xz|所有文件|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            _ = BatchExtractAsync(dialog.FileNames);
        }
    }

    private void RemoveStage_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in StageGrid.SelectedItems.Cast<StageItem>().ToList())
        {
            _stage.Remove(item);
        }

        ShowStage();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (EntryItem item in _entryView!)
        {
            item.IsChecked = true;
        }
    }

    private void SelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _entries)
        {
            item.IsChecked = false;
        }
    }

    private void ExtractSelected_Click(object sender, RoutedEventArgs e)
    {
        var keys = CheckedKeys();
        if (keys.Count == 0)
        {
            Dialogs.Info(this, "先勾选要解压的文件。文件夹被勾选时，里面的内容会一起解压。");
            return;
        }

        _ = ExtractCurrentAsync(keys);
    }

    private void ExtractAll_Click(object sender, RoutedEventArgs e) => _ = ExtractCurrentAsync(null);

    private void AddInto_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "加入压缩包", Filter = "所有文件|*.*", Multiselect = true };
        if (dialog.ShowDialog(this) == true)
        {
            _ = AddIntoArchiveAsync(dialog.FileNames);
        }
    }

    private async void RemoveFrom_Click(object sender, RoutedEventArgs e)
    {
        if (_archivePath is null)
        {
            return;
        }

        var keys = CheckedKeys();
        if (keys.Count == 0)
        {
            Dialogs.Info(this, "先勾选要删除的文件。");
            return;
        }

        if (!Dialogs.Confirm(this, "从压缩包里删除勾选的文件？这个操作会改写 ZIP。"))
        {
            return;
        }

        var archive = _archivePath;
        var ok = await RunArchiveWorkAsync("正在删除", (password, _, token) => Task.Run(() =>
            _archives.RemoveFromZip(archive, keys, password, token), token));
        if (ok)
        {
            await OpenArchiveAsync(archive, _archivePassword);
        }
    }

    private async void Entry_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_archivePath is null || EntryGrid.SelectedItem is not EntryItem item || item.IsDirectory)
        {
            return;
        }

        var archive = _archivePath;
        var temp = Path.Combine(Path.GetTempPath(), "ZipZip", Guid.NewGuid().ToString("N"));
        var ok = await RunArchiveWorkAsync("正在打开", (password, progress, token) => Task.Run(() =>
        {
            _archives.Extract(new ExtractRequest
            {
                ArchivePath = archive,
                DestinationDirectory = temp,
                Password = password,
                EntryKeys = [item.Key]
            }, progress, token);
        }, token));
        if (!ok)
        {
            return;
        }

        var file = Directory.Exists(temp)
            ? Directory.GetFiles(temp, "*", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (file is not null)
        {
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            SetStatus(App.Settings.ShellMenuEnabled ? "右键菜单已集成" : "右键菜单未开启");
        }
    }

    private void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void OpenSite(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void Search_Changed(object sender, System.Windows.Controls.TextChangedEventArgs e) => _entryView?.Refresh();

    private void CancelWork_Click(object sender, RoutedEventArgs e) => _workCancellation?.Cancel();

    private void Recent_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (RecentList.SelectedItem is RecentItem recent && File.Exists(recent.Path))
        {
            _ = OpenArchiveAsync(recent.Path, null);
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && !_busy)
        {
            e.Effects = DragDropEffects.Copy;
            DropOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            HandleIncoming(files);
        }

        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        var position = e.GetPosition(this);
        if (position.X <= 0 || position.Y <= 0 || position.X >= ActualWidth || position.Y >= ActualHeight)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O)
        {
            OpenArchive_Click(sender, e);
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N)
        {
            NewCompress_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && StageView.Visibility == Visibility.Visible)
        {
            RemoveStage_Click(sender, e);
            e.Handled = true;
        }
    }
}
