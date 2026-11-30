// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using System.IO;

namespace ZipZip.App.Services;

public enum AppVerb
{
    None,
    Help,
    Open,
    Compress,
    Add,
    QuickCompress,
    QuickStore,
    QuickSmallest,
    ExtractHere,
    ExtractTo,
    Associate
}

public sealed record LaunchRequest(AppVerb Verb, IReadOnlyList<string> Paths)
{
    public static LaunchRequest Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return new LaunchRequest(AppVerb.None, []);
        }

        var verb = args[0].Trim().ToLowerInvariant() switch
        {
            "--help" or "-h" or "/?" => AppVerb.Help,
            "--open" => AppVerb.Open,
            "--compress" => AppVerb.Compress,
            "--add" => AppVerb.Add,
            "--quick-compress" => AppVerb.QuickCompress,
            "--quick-store" => AppVerb.QuickStore,
            "--quick-smallest" => AppVerb.QuickSmallest,
            "--extract-here" => AppVerb.ExtractHere,
            "--extract-to" => AppVerb.ExtractTo,
            "--associate" => AppVerb.Associate,
            _ => AppVerb.None
        };

        if (verb == AppVerb.Associate)
        {
            var extensions = args.Skip(1)
                .Select(item => item.Trim().Trim('"').ToLowerInvariant())
                .Where(item => item.Length > 0)
                .Select(item => item.StartsWith('.') ? item : "." + item)
                .Distinct()
                .ToList();
            return new LaunchRequest(AppVerb.Associate, extensions);
        }

        if (verb == AppVerb.None && args.Length == 1 && (File.Exists(args[0]) || Directory.Exists(args[0])))
        {
            return new LaunchRequest(AppVerb.Open, [Path.GetFullPath(args[0])]);
        }

        var paths = args.Skip(1)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.GetFullPath(path.Trim('"')))
            .Where(path => File.Exists(path) || Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new LaunchRequest(verb, paths);
    }
}
