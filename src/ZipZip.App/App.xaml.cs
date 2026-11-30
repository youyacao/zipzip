// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.Windows;
using System.Windows.Threading;
using ZipZip.App.Services;
using ZipZip.App.Views;
using ZipZip.Core;

namespace ZipZip.App;

public partial class App : Application
{
    public static AppSettings Settings { get; set; } = new();

    public static string ExePath { get; } = Environment.ProcessPath
        ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
        ?? "";

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnUnhandled;

        Settings = SettingsStore.Load();
        var request = LaunchRequest.Parse(e.Args);
        if (request.Verb == AppVerb.Associate)
        {
            Settings.AssociatedExtensions = request.Paths.ToList();
        }

        var associationFailed = false;
        try
        {
            if (!string.IsNullOrEmpty(ExePath))
            {
                ShellIntegration.Apply(Settings, ExePath);
            }
        }
        catch (Exception ex)
        {
            associationFailed = true;
            AppLog.Error("右键菜单注册失败", ex);
        }

        if (request.Verb == AppVerb.Associate)
        {
            Shutdown(associationFailed ? 1 : 0);
            return;
        }
        if (request.Verb is AppVerb.Compress or AppVerb.Add or AppVerb.QuickCompress or AppVerb.QuickStore or AppVerb.QuickSmallest or AppVerb.ExtractHere or AppVerb.ExtractTo)
        {
            var collected = await ShellBatch.CollectAsync(request.Verb.ToString(), request.Paths);
            if (collected is null)
            {
                Shutdown();
                return;
            }

            request = new LaunchRequest(request.Verb, collected);
        }

        switch (request.Verb)
        {
            case AppVerb.Help:
                new AboutWindow().Show();
                break;
            case AppVerb.QuickCompress when request.Paths.Count > 0:
                TaskWindow.RunCompress(request.Paths, Settings.DefaultPreset, password: null);
                break;
            case AppVerb.QuickStore when request.Paths.Count > 0:
                TaskWindow.RunCompress(request.Paths, CompressionPreset.Store, password: null);
                break;
            case AppVerb.QuickSmallest when request.Paths.Count > 0:
                TaskWindow.RunCompress(request.Paths, CompressionPreset.Smallest, password: null);
                break;
            case AppVerb.Add when request.Paths.Count > 0:
                var adding = new MainWindow();
                adding.Show();
                adding.Stage(request.Paths, openDialog: true, focusPassword: false);
                break;
            case AppVerb.ExtractHere when request.Paths.Count > 0:
                TaskWindow.RunExtract(request.Paths, namedFolder: false);
                break;
            case AppVerb.ExtractTo when request.Paths.Count > 0:
                TaskWindow.RunExtract(request.Paths, namedFolder: true);
                break;
            case AppVerb.Compress when request.Paths.Count > 0:
                var encrypting = new MainWindow();
                encrypting.Show();
                encrypting.Stage(request.Paths, openDialog: true, focusPassword: true);
                break;
            case AppVerb.Open when request.Paths.Count == 1 && ArchiveService.LooksLikeArchive(request.Paths[0]):
                var browser = new MainWindow();
                browser.Show();
                browser.OpenArchive(request.Paths[0]);
                break;
            case AppVerb.Open when request.Paths.Count > 0:
                var staged = new MainWindow();
                staged.Show();
                staged.Stage(request.Paths, openDialog: false, focusPassword: false);
                break;
            default:
                new MainWindow().Show();
                break;
        }

        ShutdownMode = ShutdownMode.OnLastWindowClose;
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("界面发生错误", e.Exception);
        MessageBox.Show(e.Exception.Message, "ZipZip", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
