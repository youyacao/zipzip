// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;

namespace ZipZip.App.Services;

internal static class FormatIcons
{
    public const string LogoPack = "pack://application:,,,/Assets/formats/logo.png";

    public static string? PackFor(string path)
    {
        var name = Path.GetFileName(path);
        if (IsTar(name))
        {
            return "pack://application:,,,/Assets/formats/tar.png";
        }

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".rar" => "pack://application:,,,/Assets/formats/rar.png",
            ".zip" or ".bz2" or ".xz" => "pack://application:,,,/Assets/formats/zip.png",
            ".7z" => "pack://application:,,,/Assets/formats/7z.png",
            ".gz" => "pack://application:,,,/Assets/formats/gz.png",
            _ => null
        };
    }

    public static string IcoFileName(string path)
    {
        var name = Path.GetFileName(path);
        if (IsTar(name))
        {
            return "tar.ico";
        }

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".rar" => "rar.ico",
            ".7z" => "7z.ico",
            ".gz" => "gz.ico",
            ".zip" or ".bz2" or ".xz" => "zip.ico",
            _ => "logo.ico"
        };
    }

    public static string IcoPath(string exePath, string icoFileName)
    {
        var path = Path.Combine(Path.GetDirectoryName(exePath) ?? "", "Assets", "icons", icoFileName);
        return File.Exists(path) ? $"\"{path}\"" : $"\"{exePath}\",0";
    }

    private static bool IsTar(string name)
    {
        return name.EndsWith(".tar", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tbz", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tbz2", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".txz", StringComparison.OrdinalIgnoreCase);
    }
}
