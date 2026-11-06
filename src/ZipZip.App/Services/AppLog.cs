// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;

namespace ZipZip.App.Services;

public static class AppLog
{
    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            var path = SettingsStore.LogPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}";
            if (exception is not null)
            {
                line += Environment.NewLine + exception;
            }

            File.AppendAllText(path, line + Environment.NewLine);
        }
        catch
        {
            // 日志写不进去时不影响压缩本身。
        }
    }
}
