using System.IO;

namespace ZipZip.App.Services;

public enum AppVerb
{
    None,
    Help,
    Open,
    Compress,
    QuickCompress,
    ExtractHere,
    ExtractTo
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
            "--quick-compress" => AppVerb.QuickCompress,
            "--extract-here" => AppVerb.ExtractHere,
            "--extract-to" => AppVerb.ExtractTo,
            _ => AppVerb.None
        };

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
