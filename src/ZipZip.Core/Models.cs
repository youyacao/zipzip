// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
namespace ZipZip.Core;

public enum CompressionPreset
{
    Store,
    Fast,
    Balanced,
    Smallest
}

public enum OverwriteDecision
{
    Overwrite,
    OverwriteAll,
    Skip,
    SkipAll,
    Cancel
}

public sealed record ArchiveEntryRecord(
    string Key,
    bool IsDirectory,
    long Size,
    long CompressedSize,
    DateTime? Modified,
    bool IsEncrypted);

public sealed record ProgressInfo(
    string Title,
    string Detail,
    double Fraction,
    long BytesDone,
    long BytesTotal,
    double BytesPerSecond,
    TimeSpan? Remaining);

public sealed class CompressRequest
{
    public required IReadOnlyList<string> Sources { get; init; }
    public required string DestinationPath { get; init; }
    public CompressionPreset Preset { get; init; } = CompressionPreset.Balanced;
    public string? Password { get; init; }
}

public sealed class ExtractRequest
{
    public required string ArchivePath { get; init; }
    public required string DestinationDirectory { get; init; }
    public string? Password { get; init; }
    public IReadOnlyCollection<string>? EntryKeys { get; init; }
    public Func<string, OverwriteDecision>? OnConflict { get; init; }
    public Action<long>? OnBytes { get; init; }
}

public sealed class ExtractJob
{
    public required string ArchivePath { get; init; }
    public required string DestinationDirectory { get; init; }
    public string? Password { get; init; }
}

public class ZipZipException : Exception
{
    public ZipZipException(string message) : base(message)
    {
    }

    public ZipZipException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public sealed class ArchivePasswordException : ZipZipException
{
    public bool WasRejected { get; }

    public ArchivePasswordException(bool wasRejected)
        : base(wasRejected ? "密码不正确。" : "这个压缩包有密码保护。")
    {
        WasRejected = wasRejected;
    }

    public ArchivePasswordException(bool wasRejected, Exception innerException)
        : base(wasRejected ? "密码不正确。" : "这个压缩包有密码保护。", innerException)
    {
        WasRejected = wasRejected;
    }
}
