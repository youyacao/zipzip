// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;

namespace ZipZip.App.Services;

internal static class ShellBatch
{
    public static async Task<IReadOnlyList<string>?> CollectAsync(string verb, IReadOnlyList<string> paths)
    {
        var mutexName = @"Local\YouYaCao.ZipZip." + verb;
        var queue = Path.Combine(Path.GetTempPath(), "youyacao-zipzip-" + verb + ".queue");
        var leader = queue + ".leader";
        using var mutex = new Mutex(false, mutexName);
        Wait(mutex);
        bool iAmLeader;
        try
        {
            File.AppendAllLines(queue, paths);
            var fresh = File.Exists(leader) && DateTime.UtcNow - File.GetLastWriteTimeUtc(leader) < TimeSpan.FromSeconds(3);
            iAmLeader = !fresh;
            if (iAmLeader)
            {
                File.WriteAllText(leader, Environment.ProcessId.ToString());
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }

        if (!iAmLeader)
        {
            return null;
        }

        await Task.Delay(300);
        Wait(mutex);
        try
        {
            var all = File.Exists(queue)
                ? File.ReadAllLines(queue)
                    .Where(path => File.Exists(path) || Directory.Exists(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : paths.ToList();
            TryDelete(queue);
            TryDelete(leader);
            return all;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static void Wait(Mutex mutex)
    {
        try
        {
            mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
