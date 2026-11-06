// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;
using System.Text.Json;
using ZipZip.Core;

namespace ZipZip.App.Services;

public sealed class AppSettings
{
    public CompressionPreset DefaultPreset { get; set; } = CompressionPreset.Balanced;
    public bool ShellMenuEnabled { get; set; } = true;
    public bool AssociateArchives { get; set; }
    public string? RegisteredExe { get; set; }
    public bool AssociationApplied { get; set; }
    public List<string>? AssociatedExtensions { get; set; }
    public List<string>? AppliedExtensions { get; set; }
    public int ShellRevision { get; set; }
    public List<string> Recent { get; set; } = [];
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YouYaCao",
        "ZipZip");

    public static string SettingsPath => Path.Combine(Root, "settings.json");

    public static string LogPath => Path.Combine(Root, "logs", "zipzip.log");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), Json) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            AppLog.Error("读取设置失败", ex);
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, Json));
    }

    public static void Remember(AppSettings settings, string path)
    {
        var full = Path.GetFullPath(path);
        settings.Recent.RemoveAll(item => string.Equals(item, full, StringComparison.OrdinalIgnoreCase));
        settings.Recent.Insert(0, full);
        if (settings.Recent.Count > 10)
        {
            settings.Recent.RemoveRange(10, settings.Recent.Count - 10);
        }

        settings.Recent.RemoveAll(item => !File.Exists(item));
        Save(settings);
    }
}
