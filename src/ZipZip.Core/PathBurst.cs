// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
namespace ZipZip.Core;

public static class PathBurst
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan LeaderFreshness = TimeSpan.FromSeconds(8);

    public static async Task<IReadOnlyList<string>?> SubmitAsync(
        string verb,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default)
    {
        var mine = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.GetFullPath(path.Trim().Trim('"')))
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (mine.Count == 0)
        {
            return null;
        }

        var mutexName = @"Local\YouYaCao.ZipZip." + verb;
        var queue = Path.Combine(Path.GetTempPath(), "youyacao-zipzip-" + verb + ".queue");
        var leader = queue + ".leader";
        var token = Guid.NewGuid().ToString("N");
        using var mutex = new Mutex(false, mutexName);
        var deadline = DateTime.UtcNow.AddSeconds(30);

        Wait(mutex);
        var iAmLeader = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(queue)!);
            File.AppendAllLines(queue, mine.Select(path => token + "\t" + path));
            if (!IsFresh(leader))
            {
                Claim(leader, token);
                iAmLeader = true;
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }

        if (!iAmLeader)
        {
            while (DateTime.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(100, cancellationToken);
                Wait(mutex);
                try
                {
                    if (!ContainsToken(queue, token))
                    {
                        return null;
                    }

                    if (!IsFresh(leader))
                    {
                        Claim(leader, token);
                        iAmLeader = true;
                        break;
                    }
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }

            if (!iAmLeader)
            {
                return null;
            }
        }

        var lastCount = -1;
        var stableSince = DateTime.UtcNow;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(100, cancellationToken);
            Wait(mutex);
            try
            {
                Claim(leader, token);
                var all = ReadPaths(queue);
                if (all.Count != lastCount)
                {
                    lastCount = all.Count;
                    stableSince = DateTime.UtcNow;
                    continue;
                }

                if (DateTime.UtcNow - stableSince < QuietPeriod)
                {
                    continue;
                }

                TryDelete(queue);
                TryDelete(leader);
                return all;
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }

        Wait(mutex);
        try
        {
            var rest = ReadPaths(queue);
            TryDelete(queue);
            TryDelete(leader);
            return rest.Count > 0 ? rest : mine;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static void Claim(string leader, string token) => File.WriteAllText(leader, token);

    private static bool IsFresh(string leader) =>
        File.Exists(leader) && DateTime.UtcNow - File.GetLastWriteTimeUtc(leader) < LeaderFreshness;

    private static bool ContainsToken(string queue, string token)
    {
        if (!File.Exists(queue))
        {
            return false;
        }

        foreach (var line in File.ReadAllLines(queue))
        {
            if (line.StartsWith(token + "\t", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> ReadPaths(string queue)
    {
        if (!File.Exists(queue))
        {
            return [];
        }

        return File.ReadAllLines(queue)
            .Select(line =>
            {
                var split = line.IndexOf('\t');
                return split < 0 ? "" : line[(split + 1)..];
            })
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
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
