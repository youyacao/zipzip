// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
namespace ZipZip.Core;

public static class ArchiveNames
{
    public static string SuggestZipPath(IReadOnlyList<string> sources)
    {
        if (sources.Count == 0)
        {
            throw new ZipZipException("没有选择要压缩的文件。");
        }

        var fulls = sources
            .Select(source => Path.GetFullPath(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
            .ToList();
        var first = fulls[0];
        var parent = Path.GetDirectoryName(first);
        if (string.IsNullOrEmpty(parent))
        {
            parent = Path.GetPathRoot(first) ?? Environment.CurrentDirectory;
        }

        if (fulls.Count > 1 && SameDirectory(fulls))
        {
            var common = parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var outside = Path.GetDirectoryName(common);
            var folderName = Path.GetFileName(common);
            if (!string.IsNullOrEmpty(outside) && !string.IsNullOrWhiteSpace(folderName))
            {
                return NextAvailableFile(Path.Combine(outside, folderName + ".zip"));
            }
        }

        var baseName = fulls.Count == 1
            ? Path.GetFileName(first)
            : Path.GetFileName(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "压缩包";
        }

        return NextAvailableFile(Path.Combine(parent, baseName + ".zip"));
    }

    private static bool SameDirectory(IReadOnlyList<string> fulls)
    {
        var firstParent = Path.GetDirectoryName(fulls[0]);
        return fulls.All(path => string.Equals(Path.GetDirectoryName(path), firstParent, StringComparison.OrdinalIgnoreCase));
    }

    public static string SuggestExtractDirectory(string archivePath)
    {
        var full = Path.GetFullPath(archivePath);
        var parent = Path.GetDirectoryName(full) ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(full);
        if (name.EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
        {
            name = Path.GetFileNameWithoutExtension(name);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            name = "解压";
        }

        return NextAvailableDirectory(Path.Combine(parent, name));
    }

    public static string NextAvailableFile(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(directory, $"{name} ({i}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new ZipZipException("同名文件太多，请换一个名字。");
    }

    public static string AllocateDirectory(string desired, ISet<string> reserved)
    {
        var parent = Path.GetDirectoryName(desired) ?? Environment.CurrentDirectory;
        var name = Path.GetFileName(desired);
        var candidate = desired;
        for (var index = 2; index < 1000; index++)
        {
            var taken = Directory.Exists(candidate) || File.Exists(candidate) || reserved.Contains(candidate);
            if (!taken)
            {
                reserved.Add(candidate);
                return candidate;
            }

            candidate = Path.Combine(parent, $"{name} ({index})");
        }

        throw new ZipZipException("同名文件夹太多，请换一个解压位置。");
    }

    public static string NextAvailableDirectory(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            return path;
        }

        var parent = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory;
        var name = Path.GetFileName(path);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(parent, $"{name} ({i})");
            if (!Directory.Exists(candidate) && !File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new ZipZipException("同名文件夹太多，请换一个解压位置。");
    }
}
