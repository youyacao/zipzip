// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZipZip.App.Services;

internal static class ShellIntegration
{
    private const int IconRevision = 2;

    private static readonly (string Extension, string Ico)[] Formats =
    [
        (".zip", "zip.ico"),
        (".bz2", "zip.ico"),
        (".xz", "zip.ico"),
        (".rar", "rar.ico"),
        (".7z", "7z.ico"),
        (".tar", "tar.ico"),
        (".tgz", "tar.ico"),
        (".tbz", "tar.ico"),
        (".tbz2", "tar.ico"),
        (".txz", "tar.ico"),
        (".gz", "gz.ico")
    ];

    private static readonly (string ClassPath, string Verb)[] Verbs =
    [
        (@"*", "ZipZip.Compress"),
        (@"*", "ZipZip.Encrypt"),
        ("Directory", "ZipZip.Compress"),
        ("Directory", "ZipZip.Encrypt"),
        ..Formats.SelectMany(format => new[]
        {
            ($@"SystemFileAssociations\{format.Extension}", "ZipZip.Open"),
            ($@"SystemFileAssociations\{format.Extension}", "ZipZip.ExtractHere"),
            ($@"SystemFileAssociations\{format.Extension}", "ZipZip.ExtractTo")
        })
    ];

    public static void Apply(AppSettings settings, string exePath)
    {
        var refresh = settings.ShellRevision < IconRevision
            || !string.Equals(settings.RegisteredExe, exePath, StringComparison.OrdinalIgnoreCase);

        if (settings.ShellMenuEnabled)
        {
            if (refresh || string.IsNullOrEmpty(settings.RegisteredExe))
            {
                InstallMenu(exePath);
                settings.RegisteredExe = exePath;
            }
        }
        else if (!string.IsNullOrEmpty(settings.RegisteredExe))
        {
            UninstallMenu();
            settings.RegisteredExe = null;
        }

        if (settings.AssociateArchives != settings.AssociationApplied || (settings.AssociateArchives && refresh))
        {
            SetAssociation(exePath, settings.AssociateArchives);
            settings.AssociationApplied = settings.AssociateArchives;
        }

        settings.ShellRevision = IconRevision;
        SettingsStore.Save(settings);
    }

    public static void InstallMenu(string exePath)
    {
        UninstallMenu();
        var logo = FormatIcons.IcoPath(exePath, "logo.ico");
        WriteVerb("*", "ZipZip.Compress", "ZipZip 压缩为 ZIP", exePath, "--quick-compress \"%1\"", logo);
        WriteVerb("*", "ZipZip.Encrypt", "ZipZip 压缩并加密…", exePath, "--compress \"%1\"", logo);
        WriteVerb("Directory", "ZipZip.Compress", "ZipZip 压缩为 ZIP", exePath, "--quick-compress \"%1\"", logo);
        WriteVerb("Directory", "ZipZip.Encrypt", "ZipZip 压缩并加密…", exePath, "--compress \"%1\"", logo);
        foreach (var format in Formats)
        {
            var root = $@"SystemFileAssociations\{format.Extension}";
            var icon = FormatIcons.IcoPath(exePath, format.Ico);
            WriteVerb(root, "ZipZip.Open", "用 ZipZip 打开", exePath, "--open \"%1\"", icon);
            WriteVerb(root, "ZipZip.ExtractHere", "用 ZipZip 解压到当前文件夹", exePath, "--extract-here \"%1\"", icon);
            WriteVerb(root, "ZipZip.ExtractTo", "用 ZipZip 解压到同名文件夹", exePath, "--extract-to \"%1\"", icon);
            WriteFormatIcon(format.Extension, icon);
        }

        NotifyShell();
    }

    public static void UninstallMenu()
    {
        foreach (var group in Verbs.GroupBy(item => item.ClassPath))
        {
            using var shell = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{group.Key}\shell", writable: true);
            if (shell is null)
            {
                continue;
            }

            foreach (var verb in group)
            {
                shell.DeleteSubKeyTree(verb.Verb, throwOnMissingSubKey: false);
            }
        }

        NotifyShell();
    }

    public static void SetAssociation(string exePath, bool enable)
    {
        foreach (var format in Formats)
        {
            var progId = "ZipZip.Format" + format.Extension;
            var icon = FormatIcons.IcoPath(exePath, format.Ico);
            using (var program = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{progId}"))
            {
                program.SetValue("", format.Extension.TrimStart('.').ToUpperInvariant() + " 压缩包");
                using var iconKey = program.CreateSubKey("DefaultIcon");
                iconKey.SetValue("", icon);
                using var command = program.CreateSubKey(@"shell\open\command");
                command.SetValue("", $"\"{exePath}\" --open \"%1\"");
            }

            using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{format.Extension}");
            if (enable)
            {
                var current = key.GetValue("") as string;
                if (!string.IsNullOrEmpty(current) && !IsOurProgId(current))
                {
                    key.SetValue("ZipZip.Previous", current);
                }

                key.SetValue("", progId);
            }
            else if (IsOurProgId(key.GetValue("") as string))
            {
                var previous = key.GetValue("ZipZip.Previous") as string;
                if (string.IsNullOrEmpty(previous))
                {
                    key.DeleteValue("", throwOnMissingValue: false);
                }
                else
                {
                    key.SetValue("", previous);
                }
            }
        }

        NotifyShell();
    }

    private static void WriteFormatIcon(string extension, string icon)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\SystemFileAssociations\{extension}\DefaultIcon");
        key.SetValue("", icon);
    }

    private static bool IsOurProgId(string? progId) =>
        string.Equals(progId, "ZipZip.Archive", StringComparison.OrdinalIgnoreCase)
        || (progId?.StartsWith("ZipZip.Format", StringComparison.OrdinalIgnoreCase) ?? false);

    private static void WriteVerb(string classPath, string verb, string label, string exePath, string arguments, string icon)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{classPath}\shell\{verb}");
        key.SetValue("", label);
        key.SetValue("Icon", icon);
        key.SetValue("MultiSelectModel", "Player");
        using var command = key.CreateSubKey("command");
        command.SetValue("", $"\"{exePath}\" {arguments}");
    }

    private static void NotifyShell() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
