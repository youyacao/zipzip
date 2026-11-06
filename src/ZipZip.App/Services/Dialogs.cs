// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Windows;

namespace ZipZip.App.Services;

internal static class Dialogs
{
    public static void Info(Window? owner, string message) =>
        MessageBox.Show(owner, message, "ZipZip", MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(Window? owner, string message) =>
        MessageBox.Show(owner, message, "ZipZip", MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirm(Window? owner, string message) =>
        MessageBox.Show(owner, message, "ZipZip", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
}

internal static class ProgressText
{
    public static string Speed(double bytesPerSecond) =>
        bytesPerSecond <= 1 ? "正在计算速度" : SizeText(bytesPerSecond) + "/秒";

    public static string Remaining(TimeSpan? remaining)
    {
        if (remaining is null)
        {
            return "正在计算剩余时间";
        }

        var value = remaining.Value;
        if (value.TotalHours >= 1)
        {
            return $"还要约 {(int)value.TotalHours} 小时 {value.Minutes} 分";
        }

        if (value.TotalMinutes >= 1)
        {
            return $"还要约 {(int)value.TotalMinutes} 分 {value.Seconds} 秒";
        }

        return $"还要约 {Math.Max(1, value.Seconds)} 秒";
    }

    private static string SizeText(double bytes) => ZipZip.Core.SizeText.Format((long)bytes);
}
