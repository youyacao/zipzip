using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZipZip.App.Services;

internal static class ShellIntegration
{
    private static readonly string[] ArchiveExtensions = [".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz"];

    private static readonly (string ClassPath, string Verb)[] Verbs =
    [
        (@"*", "ZipZip.Compress"),
        (@"*", "ZipZip.Encrypt"),
        ("Directory", "ZipZip.Compress"),
        ("Directory", "ZipZip.Encrypt"),
        ..ArchiveExtensions.SelectMany(extension => new[]
        {
            ($@"SystemFileAssociations\{extension}", "ZipZip.Open"),
            ($@"SystemFileAssociations\{extension}", "ZipZip.ExtractHere"),
            ($@"SystemFileAssociations\{extension}", "ZipZip.ExtractTo")
        })
    ];

    public static void Apply(AppSettings settings, string exePath)
    {
        if (settings.ShellMenuEnabled)
        {
            if (!string.Equals(settings.RegisteredExe, exePath, StringComparison.OrdinalIgnoreCase))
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

        if (settings.AssociateArchives != settings.AssociationApplied
            || (settings.AssociateArchives && !string.Equals(settings.RegisteredExe, exePath, StringComparison.OrdinalIgnoreCase)))
        {
            SetAssociation(exePath, settings.AssociateArchives);
            settings.AssociationApplied = settings.AssociateArchives;
        }

        SettingsStore.Save(settings);
    }

    public static void InstallMenu(string exePath)
    {
        UninstallMenu();
        WriteVerb("*", "ZipZip.Compress", "ZipZip 压缩为 ZIP", exePath, "--quick-compress \"%1\"");
        WriteVerb("*", "ZipZip.Encrypt", "ZipZip 压缩并加密…", exePath, "--compress \"%1\"");
        WriteVerb("Directory", "ZipZip.Compress", "ZipZip 压缩为 ZIP", exePath, "--quick-compress \"%1\"");
        WriteVerb("Directory", "ZipZip.Encrypt", "ZipZip 压缩并加密…", exePath, "--compress \"%1\"");
        foreach (var extension in ArchiveExtensions)
        {
            var root = $@"SystemFileAssociations\{extension}";
            WriteVerb(root, "ZipZip.Open", "用 ZipZip 打开", exePath, "--open \"%1\"");
            WriteVerb(root, "ZipZip.ExtractHere", "用 ZipZip 解压到当前文件夹", exePath, "--extract-here \"%1\"");
            WriteVerb(root, "ZipZip.ExtractTo", "用 ZipZip 解压到同名文件夹", exePath, "--extract-to \"%1\"");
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
        using (var program = Registry.CurrentUser.CreateSubKey(@"Software\Classes\ZipZip.Archive"))
        {
            program.SetValue("", "压缩包");
            using var icon = program.CreateSubKey("DefaultIcon");
            icon.SetValue("", $"\"{exePath}\",0");
            using var command = program.CreateSubKey(@"shell\open\command");
            command.SetValue("", $"\"{exePath}\" --open \"%1\"");
        }

        foreach (var extension in new[] { ".zip", ".rar", ".7z" })
        {
            using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{extension}");
            if (enable)
            {
                var current = key.GetValue("") as string;
                if (!string.IsNullOrEmpty(current) && !string.Equals(current, "ZipZip.Archive", StringComparison.OrdinalIgnoreCase))
                {
                    key.SetValue("ZipZip.Previous", current);
                }

                key.SetValue("", "ZipZip.Archive");
            }
            else if (string.Equals(key.GetValue("") as string, "ZipZip.Archive", StringComparison.OrdinalIgnoreCase))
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

    private static void WriteVerb(string classPath, string verb, string label, string exePath, string arguments)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{classPath}\shell\{verb}");
        key.SetValue("", label);
        key.SetValue("Icon", $"\"{exePath}\",0");
        key.SetValue("MultiSelectModel", "Player");
        using var command = key.CreateSubKey("command");
        command.SetValue("", $"\"{exePath}\" {arguments}");
    }

    private static void NotifyShell() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
