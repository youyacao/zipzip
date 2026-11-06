// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
namespace ZipZip.Core;

public static class PathSafety
{
    public static string NormalizeEntry(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ZipZipException("压缩包里有一条空路径，已停止解压。");
        }

        var name = key.Replace('\\', '/').Trim();
        while (name.StartsWith("./", StringComparison.Ordinal))
        {
            name = name[2..];
        }

        name = name.TrimStart('/');
        if (name.Length == 0)
        {
            throw new ZipZipException("压缩包路径无效，已停止解压。");
        }

        if (name.Length >= 2 && name[1] == ':')
        {
            throw new ZipZipException("压缩包包含盘符路径，已拒绝解压。");
        }

        foreach (var part in name.Split('/'))
        {
            if (part is "..")
            {
                throw new ZipZipException("压缩包包含不安全路径，已拒绝解压。");
            }
        }

        return name;
    }

    public static void EnsureInside(string root, string candidate)
    {
        var rootFull = Path.GetFullPath(root);
        var rootPrefix = rootFull.EndsWith(Path.DirectorySeparatorChar)
            ? rootFull
            : rootFull + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(candidate);
        if (!target.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(target.TrimEnd(Path.DirectorySeparatorChar), rootFull, StringComparison.OrdinalIgnoreCase))
        {
            throw new ZipZipException("压缩包包含不安全路径，已拒绝解压。");
        }
    }
}
