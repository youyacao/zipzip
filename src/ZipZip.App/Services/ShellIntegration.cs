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
    private const int IconRevision = 3;

    private readonly record struct ShellFormat(string Extension, string Label, string Ico);

    private static readonly ShellFormat[] Formats =
    [
        new(".zip", "ZIP（.zip）", "zip.ico"),
        new(".rar", "RAR（.rar）", "rar.ico"),
        new(".7z", "7z（.7z）", "7z.ico"),
        new(".tar", "TAR（.tar）", "tar.ico"),
        new(".gz", "GZ（.gz）", "gz.ico"),
        new(".bz2", "BZ2（.bz2）", "zip.ico"),
        new(".xz", "XZ（.xz）", "zip.ico"),
        new(".tgz", "TGZ（.tgz）", "tar.ico"),
        new(".tbz", "TBZ（.tbz）", "tar.ico"),
        new(".tbz2", "TBZ2（.tbz2）", "tar.ico"),
        new(".txz", "TXZ（.txz）", "tar.ico")
    ];

    public static IReadOnlyList<(string Extension, string Label)> AssociationChoices { get; } =
        Formats.Select(format => (format.Extension, format.Label)).ToArray();

    private static readonly (string ClassPath, string Verb)[] Verbs =
    [
        (@"*", "ZipZip"),
        (@"*", "ZipZip.Compress"),
        (@"*", "ZipZip.Encrypt"),
        ("Directory", "ZipZip"),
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

        var desired = DesiredExtensions(settings);
        var remembered = RememberedExtensions(settings);
        if (!desired.SetEquals(remembered) || (desired.Count > 0 && refresh))
        {
            SetAssociations(exePath, desired);
            var chosen = desired.ToList();
            settings.AssociatedExtensions = chosen;
            settings.AppliedExtensions = chosen.ToList();
            settings.AssociateArchives = desired.Count == Formats.Length;
            settings.AssociationApplied = settings.AssociateArchives;
        }

        settings.ShellRevision = IconRevision;
        SettingsStore.Save(settings);
    }

    public static void InstallMenu(string exePath)
    {
        UninstallMenu();
        var logo = FormatIcons.IcoPath(exePath, "logo.ico");
        WriteCompressMenu("*", exePath, logo);
        WriteCompressMenu("Directory", exePath, logo);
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

    public static void SetAssociations(string exePath, IReadOnlySet<string> enabled)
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
            if (enabled.Contains(format.Extension))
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

    private static HashSet<string> DesiredExtensions(AppSettings settings)
    {
        if (settings.AssociatedExtensions is not null)
        {
            return Normalize(settings.AssociatedExtensions);
        }

        return settings.AssociateArchives ? Normalize(Formats.Select(format => format.Extension)) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> RememberedExtensions(AppSettings settings)
    {
        if (settings.AppliedExtensions is not null)
        {
            return Normalize(settings.AppliedExtensions);
        }

        return settings.AssociationApplied ? Normalize(Formats.Select(format => format.Extension)) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> Normalize(IEnumerable<string> values)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values)
        {
            var extension = value.Trim().ToLowerInvariant();
            if (!extension.StartsWith('.'))
            {
                extension = "." + extension;
            }

            var known = Formats.FirstOrDefault(format => format.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase));
            if (known.Extension is not null)
            {
                set.Add(known.Extension);
            }
        }

        return set;
    }

    private static void WriteFormatIcon(string extension, string icon)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\SystemFileAssociations\{extension}\DefaultIcon");
        key.SetValue("", icon);
    }

    private static bool IsOurProgId(string? progId) =>
        string.Equals(progId, "ZipZip.Archive", StringComparison.OrdinalIgnoreCase)
        || (progId?.StartsWith("ZipZip.Format", StringComparison.OrdinalIgnoreCase) ?? false);

    private static readonly (string Key, string Label, string Arguments, bool SeparatorBefore)[] CompressCommands =
    [
        ("01.Here", "压缩到当前文件夹", "--quick-compress \"%1\"", false),
        ("02.Add", "添加到压缩文件…", "--add \"%1\"", false),
        ("03.Encrypt", "压缩并加密…", "--compress \"%1\"", false),
        ("04.Store", "仅打包（不压缩）", "--quick-store \"%1\"", true),
        ("05.Smallest", "压缩为较小体积", "--quick-smallest \"%1\"", false)
    ];

    private static void WriteCompressMenu(string classPath, string exePath, string icon)
    {
        using var menu = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{classPath}\shell\ZipZip");
        menu.SetValue("MUIVerb", "ZipZip");
        menu.SetValue("Icon", icon);
        menu.SetValue("SubCommands", "");
        menu.SetValue("MultiSelectModel", "Player");
        foreach (var item in CompressCommands)
        {
            using var key = menu.CreateSubKey($@"shell\{item.Key}");
            key.SetValue("MUIVerb", item.Label);
            key.SetValue("", item.Label);
            key.SetValue("Icon", icon);
            key.SetValue("MultiSelectModel", "Player");
            if (item.SeparatorBefore)
            {
                key.SetValue("CommandFlags", 0x20, RegistryValueKind.DWord);
            }

            using var command = key.CreateSubKey("command");
            command.SetValue("", $"\"{exePath}\" {item.Arguments}");
        }
    }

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
