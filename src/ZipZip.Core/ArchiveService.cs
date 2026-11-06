// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Text;
using Ionic.Zip;
using Ionic.Zlib;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace ZipZip.Core;

public sealed class ArchiveService
{
    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".tbz", ".tbz2", ".txz"
    };

    static ArchiveService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static bool LooksLikeArchive(string path)
    {
        var name = Path.GetFileName(path);
        if (name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return ArchiveExtensions.Contains(Path.GetExtension(name));
    }

    public static bool CanEdit(string path) =>
        string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase);

    public static string Describe(string path)
    {
        var name = Path.GetFileName(path);
        if (name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
        {
            return "TAR.GZ";
        }

        if (name.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tbz2", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tbz", StringComparison.OrdinalIgnoreCase))
        {
            return "TAR.BZ2";
        }

        if (name.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".txz", StringComparison.OrdinalIgnoreCase))
        {
            return "TAR.XZ";
        }

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".zip" => "ZIP",
            ".rar" => "RAR",
            ".7z" => "7Z",
            ".tar" => "TAR",
            ".gz" => "GZIP",
            ".bz2" => "BZIP2",
            ".xz" => "XZ",
            _ => "压缩包"
        };
    }

    public static string DescribePreset(CompressionPreset preset) => preset switch
    {
        CompressionPreset.Store => "存储（不压缩，最快）",
        CompressionPreset.Fast => "快速",
        CompressionPreset.Smallest => "较小",
        _ => "标准（推荐）"
    };

    public IReadOnlyList<ArchiveEntryRecord> List(string archivePath, string? password)
    {
        try
        {
            return ListCore(archivePath, password);
        }
        catch (Exception ex) when (ex is not ZipZipException and not OperationCanceledException)
        {
            throw Translate(ex, password, "压缩包无法读取，可能已损坏或格式不受支持。");
        }
    }

    public void CompressZip(CompressRequest request, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
    {
        if (request.Sources.Count == 0)
        {
            throw new ZipZipException("没有选择要压缩的文件。");
        }

        var destination = Path.GetFullPath(request.DestinationPath);
        if (!destination.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            destination += ".zip";
        }

        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
        {
            throw new ZipZipException("保存位置不存在，请换一个文件夹。");
        }

        foreach (var source in request.Sources)
        {
            var full = Path.GetFullPath(source);
            if (!File.Exists(full) && !Directory.Exists(full))
            {
                throw new ZipZipException($"找不到要压缩的路径：{source}");
            }
        }

        var temporary = destination + ".part";
        var pump = new ProgressPump();
        long totalBytes = MeasureSources(request.Sources, destination);
        long completed = 0;
        long reportedAt = 0;

        try
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }

            using var zip = new ZipFile
            {
                AlternateEncoding = Encoding.UTF8,
                AlternateEncodingUsage = ZipOption.Always,
                UseZip64WhenSaving = Zip64Option.AsNecessary,
                CompressionLevel = ToLevel(request.Preset),
                ParallelDeflateThreshold = request.Preset == CompressionPreset.Store ? -1 : 64 * 1024,
                Comment = "优雅草 ZipZip"
            };

            if (!string.IsNullOrEmpty(request.Password))
            {
                zip.Password = request.Password;
                zip.Encryption = EncryptionAlgorithm.WinZipAes256;
            }

            foreach (var source in request.Sources)
            {
                AddSource(zip, Path.GetFullPath(source), destination);
            }

            if (!zip.Entries.Any())
            {
                throw new ZipZipException("没有可以压缩的文件。");
            }

            zip.SaveProgress += (_, args) =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    args.Cancel = true;
                    return;
                }

                if (args.EventType == ZipProgressEventType.Saving_AfterWriteEntry && args.CurrentEntry is not null)
                {
                    completed += Math.Max(0, args.CurrentEntry.UncompressedSize);
                }

                if (args.EventType is ZipProgressEventType.Saving_BeforeWriteEntry or ZipProgressEventType.Saving_EntryBytesRead)
                {
                    var current = args.EventType == ZipProgressEventType.Saving_EntryBytesRead
                        ? Math.Max(0, args.BytesTransferred)
                        : 0;
                    var done = completed + current;
                    var now = Environment.TickCount64;
                    if (args.EventType == ZipProgressEventType.Saving_EntryBytesRead && now - reportedAt < 80 && done < totalBytes)
                    {
                        return;
                    }

                    reportedAt = now;
                    var detail = args.CurrentEntry?.FileName ?? Path.GetFileName(destination);
                    progress?.Report(pump.Make("正在压缩", detail, done, totalBytes));
                }
            };

            progress?.Report(pump.Make("正在压缩", "准备写入压缩包", 0, totalBytes));
            zip.Save(temporary);
            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            File.Move(temporary, destination);
            progress?.Report(pump.Make("正在压缩", "完成", Math.Max(totalBytes, 1), Math.Max(totalBytes, 1)));
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested || ex is OperationCanceledException)
        {
            throw new OperationCanceledException("已取消。", ex, cancellationToken);
        }
        catch (Exception ex) when (ex is not ZipZipException)
        {
            throw Translate(ex, request.Password, "压缩没有完成。");
        }
        finally
        {
            if (File.Exists(temporary))
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    public void AddToZip(
        string archivePath,
        IReadOnlyList<string> sources,
        CompressionPreset preset,
        string? password,
        IProgress<ProgressInfo>? progress,
        CancellationToken cancellationToken)
    {
        if (!CanEdit(archivePath))
        {
            throw new ZipZipException("只有 ZIP 可以追加文件。RAR 和其他格式请解压后重新打包。");
        }

        if (sources.Count == 0)
        {
            throw new ZipZipException("没有要添加的文件。");
        }

        try
        {
            var encrypted = List(archivePath, password).Any(entry => entry.IsEncrypted);
            if (encrypted && string.IsNullOrEmpty(password))
            {
                throw new ArchivePasswordException(false);
            }

            using var zip = ZipFile.Read(archivePath);
            zip.AlternateEncoding = Encoding.UTF8;
            zip.AlternateEncodingUsage = ZipOption.Always;
            zip.UseZip64WhenSaving = Zip64Option.AsNecessary;
            zip.CompressionLevel = ToLevel(preset);
            zip.ParallelDeflateThreshold = preset == CompressionPreset.Store ? -1 : 64 * 1024;
            if (!string.IsNullOrEmpty(password))
            {
                zip.Password = password;
                zip.Encryption = EncryptionAlgorithm.WinZipAes256;
            }

            var fullArchive = Path.GetFullPath(archivePath);
            foreach (var source in sources)
            {
                AddSource(zip, Path.GetFullPath(source), fullArchive);
            }

            var pump = new ProgressPump();
            zip.SaveProgress += (_, args) =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    args.Cancel = true;
                }
                else if (args.EventType == ZipProgressEventType.Saving_EntryBytesRead)
                {
                    var total = Math.Max(1, args.TotalBytesToTransfer);
                    progress?.Report(pump.Make("正在添加", args.CurrentEntry?.FileName ?? "", args.BytesTransferred, total));
                }
            };

            zip.Save();
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (ArchivePasswordException)
        {
            throw;
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("已取消。", ex, cancellationToken);
        }
        catch (Exception ex) when (ex is not ZipZipException)
        {
            throw Translate(ex, password, "没能把文件加进压缩包。");
        }
    }

    public void RemoveFromZip(
        string archivePath,
        IReadOnlyList<string> keys,
        string? password,
        CancellationToken cancellationToken)
    {
        if (!CanEdit(archivePath))
        {
            throw new ZipZipException("只有 ZIP 可以删除包内文件。");
        }

        if (keys.Count == 0)
        {
            throw new ZipZipException("没有选择要删除的文件。");
        }

        try
        {
            var encrypted = List(archivePath, password).Any(entry => entry.IsEncrypted);
            if (encrypted && string.IsNullOrEmpty(password))
            {
                throw new ArchivePasswordException(false);
            }

            using var zip = ZipFile.Read(archivePath);
            if (!string.IsNullOrEmpty(password))
            {
                zip.Password = password;
            }

            var removing = zip.Entries.Where(entry => KeySelected(entry.FileName, keys)).ToList();
            if (removing.Count == 0)
            {
                throw new ZipZipException("压缩包里没有这些文件。");
            }

            foreach (var entry in removing)
            {
                zip.RemoveEntry(entry);
            }

            zip.SaveProgress += (_, args) =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    args.Cancel = true;
                }
            };
            zip.Save();
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (ArchivePasswordException)
        {
            throw;
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("已取消。", ex, cancellationToken);
        }
        catch (Exception ex) when (ex is not ZipZipException)
        {
            throw Translate(ex, password, "没能从压缩包里删除文件。");
        }
    }

    public void Extract(ExtractRequest request, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
    {
        try
        {
            ExtractCore(request, progress, cancellationToken);
        }
        catch (Exception ex) when (ex is not ZipZipException and not OperationCanceledException)
        {
            throw Translate(ex, request.Password, "解压没有完成。");
        }
    }

    public void ExtractMany(IReadOnlyList<ExtractJob> jobs, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
    {
        if (jobs.Count == 0)
        {
            throw new ZipZipException("没有要解压的压缩包。");
        }

        long total = 0;
        foreach (var job in jobs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                total += List(job.ArchivePath, job.Password).Where(entry => !entry.IsDirectory).Sum(entry => Math.Max(0, entry.Size));
            }
            catch (ArchivePasswordException)
            {
                throw;
            }
            catch (ZipZipException)
            {
            }
        }

        long done = 0;
        var pump = new ProgressPump();
        long reportedAt = 0;
        var gate = new object();

        void OnBytes(string name, long delta)
        {
            var current = Interlocked.Add(ref done, delta);
            var now = Environment.TickCount64;
            lock (gate)
            {
                if (now - reportedAt < 80 && current < total)
                {
                    return;
                }

                reportedAt = now;
            }

            progress?.Report(pump.Make("正在解压", name, current, total));
        }

        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount))
        };

        try
        {
            Parallel.ForEach(jobs, options, job =>
            {
                Extract(new ExtractRequest
                {
                    ArchivePath = job.ArchivePath,
                    DestinationDirectory = job.DestinationDirectory,
                    Password = job.Password,
                    OnBytes = delta => OnBytes(Path.GetFileName(job.ArchivePath), delta)
                }, progress: null, cancellationToken);
            });
        }
        catch (AggregateException exception)
        {
            var inner = exception.Flatten().InnerExceptions.FirstOrDefault() ?? exception;
            if (inner is OperationCanceledException canceled)
            {
                throw canceled;
            }

            throw inner;
        }

        progress?.Report(pump.Make("正在解压", "完成", Math.Max(total, done), Math.Max(total, 1)));
    }

    private static IReadOnlyList<ArchiveEntryRecord> ListCore(string archivePath, string? password)
    {
        if (!File.Exists(archivePath))
        {
            throw new ZipZipException("找不到这个压缩包。");
        }

        try
        {
            using var archive = ArchiveFactory.OpenArchive(archivePath, CreateOptions(password));
            var list = new List<ArchiveEntryRecord>();
            var index = 0;
            foreach (var entry in archive.Entries)
            {
                list.Add(ToRecord(entry, archivePath, index++));
            }

            return list;
        }
        catch (Exception ex) when (IsUnknownContainer(ex))
        {
            return ListWithReader(archivePath, password);
        }
    }

    private static List<ArchiveEntryRecord> ListWithReader(string archivePath, string? password)
    {
        using var stream = File.OpenRead(archivePath);
        using var reader = ReaderFactory.OpenReader(stream, CreateOptions(password));
        var list = new List<ArchiveEntryRecord>();
        var index = 0;
        while (reader.MoveToNextEntry())
        {
            list.Add(ToRecord(reader.Entry, archivePath, index++));
            reader.WriteEntryTo(Stream.Null);
        }

        return list;
    }

    private void ExtractCore(ExtractRequest request, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.ArchivePath))
        {
            throw new ZipZipException("找不到这个压缩包。");
        }

        Directory.CreateDirectory(request.DestinationDirectory);
        try
        {
            using var archive = ArchiveFactory.OpenArchive(request.ArchivePath, CreateOptions(request.Password));
            var entries = archive.Entries
                .Select((entry, index) => (Record: ToRecord(entry, request.ArchivePath, index), Entry: entry))
                .Where(item => KeySelected(item.Record.Key, request.EntryKeys))
                .ToList();
            CopyEntries(request, entries.Select(item => item.Record), key =>
            {
                var match = entries.First(item => item.Record.Key == key).Entry;
                return match.OpenEntryStream();
            }, progress, cancellationToken);
        }
        catch (Exception ex) when (IsUnknownContainer(ex))
        {
            ExtractWithReader(request, progress, cancellationToken);
        }
    }

    private static void ExtractWithReader(ExtractRequest request, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
    {
        using var stream = File.OpenRead(request.ArchivePath);
        using var reader = ReaderFactory.OpenReader(stream, CreateOptions(request.Password));
        var index = 0;
        var pump = new ProgressPump();
        while (reader.MoveToNextEntry())
        {
            var record = ToRecord(reader.Entry, request.ArchivePath, index++);
            if (!KeySelected(record.Key, request.EntryKeys))
            {
                reader.WriteEntryTo(Stream.Null);
                continue;
            }

            if (record.IsDirectory)
            {
                if (TryTarget(request.DestinationDirectory, record.Key, out var directory))
                {
                    Directory.CreateDirectory(directory);
                }

                continue;
            }

            WriteReaderFile(request, record, () => reader.OpenEntryStream(), progress, pump, cancellationToken);
        }
    }

    private static void CopyEntries(
        ExtractRequest request,
        IEnumerable<ArchiveEntryRecord> records,
        Func<string, Stream> open,
        IProgress<ProgressInfo>? progress,
        CancellationToken cancellationToken)
    {
        var list = records.ToList();
        if (list.Count == 0)
        {
            throw new ZipZipException("没有可解压的文件。");
        }

        long total = list.Where(entry => !entry.IsDirectory).Sum(entry => Math.Max(0, entry.Size));
        long done = 0;
        var pump = new ProgressPump();
        long reportedAt = 0;
        var overwriteAll = request.OnConflict is null;
        var skipAll = false;

        foreach (var record in list)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryTarget(request.DestinationDirectory, record.Key, out var target))
            {
                continue;
            }

            if (record.IsDirectory)
            {
                Directory.CreateDirectory(target);
                continue;
            }

            var directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (File.Exists(target))
            {
                if (skipAll)
                {
                    continue;
                }

                if (!overwriteAll)
                {
                    var decision = request.OnConflict!(target);
                    switch (decision)
                    {
                        case OverwriteDecision.Cancel:
                            throw new OperationCanceledException();
                        case OverwriteDecision.Skip:
                            continue;
                        case OverwriteDecision.SkipAll:
                            skipAll = true;
                            continue;
                        case OverwriteDecision.OverwriteAll:
                            overwriteAll = true;
                            break;
                    }
                }
            }

            try
            {
                using var input = open(record.Key);
                using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[256 * 1024];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    done += read;
                    request.OnBytes?.Invoke(read);
                    var now = Environment.TickCount64;
                    if (now - reportedAt >= 80 || done >= total)
                    {
                        reportedAt = now;
                        progress?.Report(pump.Make("正在解压", record.Key, done, total));
                    }
                }
            }
            catch
            {
                TryDelete(target);
                throw;
            }

            if (record.Modified is DateTime modified)
            {
                try
                {
                    File.SetLastWriteTime(target, modified);
                }
                catch (IOException)
                {
                }
            }
        }

        progress?.Report(pump.Make("正在解压", "完成", Math.Max(total, done), Math.Max(total, 1)));
    }

    private static void WriteReaderFile(
        ExtractRequest request,
        ArchiveEntryRecord record,
        Func<Stream> open,
        IProgress<ProgressInfo>? progress,
        ProgressPump pump,
        CancellationToken cancellationToken)
    {
        if (!TryTarget(request.DestinationDirectory, record.Key, out var target))
        {
            return;
        }

        var directory = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (File.Exists(target) && request.OnConflict is not null)
        {
            var decision = request.OnConflict(target);
            if (decision is OverwriteDecision.Skip or OverwriteDecision.SkipAll)
            {
                using var discard = open();
                discard.CopyTo(Stream.Null);
                return;
            }

            if (decision == OverwriteDecision.Cancel)
            {
                throw new OperationCanceledException();
            }
        }

        try
        {
            using var input = open();
            using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
            var buffer = new byte[256 * 1024];
            long done = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                output.Write(buffer, 0, read);
                done += read;
                request.OnBytes?.Invoke(read);
                progress?.Report(pump.Make("正在解压", record.Key, done, Math.Max(record.Size, done)));
            }
        }
        catch
        {
            TryDelete(target);
            throw;
        }
    }

    private static void AddSource(ZipFile zip, string source, string destination)
    {
        if (Directory.Exists(source))
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }

            var name = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            AddDirectory(zip, source, name, destination);
            return;
        }

        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        zip.AddFile(source, "");
    }

    private static void AddDirectory(ZipFile zip, string directory, string archiveDirectory, string destination)
    {
        zip.AddDirectoryByName(archiveDirectory.Replace('\\', '/'));
        foreach (var file in Directory.EnumerateFiles(directory))
        {
            var full = Path.GetFullPath(file);
            if (string.Equals(full, destination, StringComparison.OrdinalIgnoreCase)
                || full.EndsWith(".part", StringComparison.OrdinalIgnoreCase) && string.Equals(full, destination + ".part", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            zip.AddFile(full, archiveDirectory.Replace('\\', '/'));
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            var name = Path.GetFileName(child);
            var next = string.IsNullOrEmpty(archiveDirectory) ? name : archiveDirectory + "/" + name;
            AddDirectory(zip, child, next, destination);
        }
    }

    private static long MeasureSources(IReadOnlyList<string> sources, string destination)
    {
        long total = 0;
        foreach (var source in sources)
        {
            var full = Path.GetFullPath(source);
            if (File.Exists(full))
            {
                if (!string.Equals(full, destination, StringComparison.OrdinalIgnoreCase))
                {
                    total += new FileInfo(full).Length;
                }
            }
            else if (Directory.Exists(full))
            {
                total += MeasureDirectory(full, destination);
            }
        }

        return total;
    }

    private static long MeasureDirectory(string directory, string destination)
    {
        long total = 0;
        foreach (var file in Directory.EnumerateFiles(directory))
        {
            var full = Path.GetFullPath(file);
            if (!string.Equals(full, destination, StringComparison.OrdinalIgnoreCase))
            {
                total += new FileInfo(full).Length;
            }
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            total += MeasureDirectory(child, destination);
        }

        return total;
    }

    private static ArchiveEntryRecord ToRecord(IEntry entry, string archivePath, int index)
    {
        var key = entry.Key;
        if (string.IsNullOrWhiteSpace(key))
        {
            key = FallbackName(archivePath, index);
        }

        return new ArchiveEntryRecord(
            key.Replace('\\', '/'),
            entry.IsDirectory,
            entry.Size,
            entry.CompressedSize,
            entry.LastModifiedTime,
            entry.IsEncrypted);
    }

    private static string FallbackName(string archivePath, int index)
    {
        var name = Path.GetFileName(archivePath);
        if (name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) && name.Length > 3)
        {
            name = name[..^3];
        }

        return string.IsNullOrWhiteSpace(name) ? $"file{index}" : name;
    }

    private static bool KeySelected(string key, IReadOnlyCollection<string>? keys)
    {
        if (keys is null)
        {
            return true;
        }

        var normalized = key.Replace('\\', '/');
        foreach (var raw in keys)
        {
            var candidate = raw.Replace('\\', '/').TrimEnd('/');
            if (string.Equals(normalized.TrimEnd('/'), candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (normalized.StartsWith(candidate + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryTarget(string root, string key, out string target)
    {
        target = "";
        if (string.IsNullOrWhiteSpace(key) || key is "/" or "\\")
        {
            return false;
        }

        var relative = PathSafety.NormalizeEntry(key);
        target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        PathSafety.EnsureInside(root, target);
        return true;
    }

    private static ReaderOptions CreateOptions(string? password) => new()
    {
        Password = string.IsNullOrEmpty(password) ? null : password,
        LookForHeader = true
    };

    private static CompressionLevel ToLevel(CompressionPreset preset) => preset switch
    {
        CompressionPreset.Store => CompressionLevel.None,
        CompressionPreset.Fast => CompressionLevel.BestSpeed,
        CompressionPreset.Smallest => CompressionLevel.BestCompression,
        _ => CompressionLevel.Default
    };

    private static Exception Translate(Exception exception, string? password, string fallback)
    {
        if (exception is OperationCanceledException canceled)
        {
            return canceled;
        }

        if (exception is ZipZipException zipZip)
        {
            return zipZip;
        }

        if (IsDiskFull(exception))
        {
            return new ZipZipException("磁盘空间不足，无法完成操作。", exception);
        }

        if (IsIncomplete(exception))
        {
            return new ZipZipException("压缩包不完整，可能文件没有下完。", exception);
        }

        if (IsPassword(exception) || (!string.IsNullOrEmpty(password) && IsFormatDetectionFailure(exception)))
        {
            return new ArchivePasswordException(!string.IsNullOrEmpty(password), exception);
        }

        return new ZipZipException(fallback, exception);
    }

    private static bool IsPassword(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var name = current.GetType().Name;
            if (name.Contains("Cryptographic", StringComparison.OrdinalIgnoreCase)
                || name.Contains("BadPassword", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var message = current.Message ?? "";
            if (message.Contains("password", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Authentication failed", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Cannot decrypt", StringComparison.OrdinalIgnoreCase)
                || message.Contains("bad password", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsIncomplete(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current.GetType().Name.Contains("Incomplete", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFormatDetectionFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message ?? "";
            if (message.Contains("Cannot determine", StringComparison.OrdinalIgnoreCase)
                || current.GetType().Name.Contains("InvalidFormat", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUnknownContainer(Exception exception)
    {
        if (IsPassword(exception))
        {
            return false;
        }

        var message = exception.Message ?? "";
        return message.Contains("Cannot determine", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not a supported", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Could not find", StringComparison.OrdinalIgnoreCase)
            || exception.GetType().Name.Contains("InvalidFormat", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDiskFull(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is IOException && (current.HResult & 0xFFFF) is 0x70 or 0x27)
            {
                return true;
            }

            var message = current.Message ?? "";
            if (message.Contains("空间不足", StringComparison.OrdinalIgnoreCase)
                || message.Contains("disk full", StringComparison.OrdinalIgnoreCase)
                || message.Contains("no space", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }

    private sealed class ProgressPump
    {
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private long _lastBytes;
        private long _lastMilliseconds;
        private double _speed;

        public ProgressInfo Make(string title, string detail, long done, long total)
        {
            var elapsed = _clock.ElapsedMilliseconds;
            if (elapsed - _lastMilliseconds >= 200)
            {
                var deltaBytes = done - _lastBytes;
                var deltaSeconds = (elapsed - _lastMilliseconds) / 1000d;
                if (deltaSeconds > 0 && deltaBytes >= 0)
                {
                    _speed = deltaBytes / deltaSeconds;
                }

                _lastBytes = done;
                _lastMilliseconds = elapsed;
            }

            var fraction = total > 0 ? Math.Clamp(done / (double)total, 0, 1) : double.NaN;
            TimeSpan? remaining = total > done && _speed > 1
                ? TimeSpan.FromSeconds((total - done) / _speed)
                : null;
            return new ProgressInfo(title, detail, fraction, done, total, _speed, remaining);
        }
    }
}
