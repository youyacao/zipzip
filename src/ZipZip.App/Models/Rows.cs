// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.ComponentModel;
using System.IO;
using ZipZip.App.Services;
using ZipZip.Core;

namespace ZipZip.App.Models;

public sealed record RecentItem(string Path, string? Icon)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

public sealed class StageItem
{
    public required string FullPath { get; init; }
    public required string Name { get; init; }
    public required string Kind { get; init; }
    public required string LengthText { get; init; }
    public required string Location { get; init; }
    public string? Icon { get; init; }

    public static StageItem From(string path)
    {
        var full = Path.GetFullPath(path);
        var isDirectory = Directory.Exists(full);
        return new StageItem
        {
            FullPath = full,
            Name = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            Kind = isDirectory ? "文件夹" : "文件",
            LengthText = isDirectory ? "—" : SizeText.Format(new FileInfo(full).Length),
            Location = Path.GetDirectoryName(full) ?? "",
            Icon = FormatIcons.PackFor(full)
        };
    }
}

public sealed class EntryItem : INotifyPropertyChanged
{
    private bool _isChecked;

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value)
            {
                return;
            }

            _isChecked = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        }
    }

    public required string Name { get; init; }
    public required string Key { get; init; }
    public required string LengthText { get; init; }
    public required string PackedText { get; init; }
    public required string ModifiedText { get; init; }
    public required string Flags { get; init; }
    public bool IsDirectory { get; init; }

    public event PropertyChangedEventHandler? PropertyChanged;
}
