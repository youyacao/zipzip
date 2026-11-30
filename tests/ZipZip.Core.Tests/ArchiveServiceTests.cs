// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using Ionic.Zip;

namespace ZipZip.Core.Tests;

public sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zipzip-tests", Guid.NewGuid().ToString("N"));

    public TempFolder() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, true);
        }
        catch (IOException)
        {
        }
    }
}

public class PathSafetyTests
{
    [Theory]
    [InlineData("readme.txt", "readme.txt")]
    [InlineData("目录/说明.txt", "目录/说明.txt")]
    [InlineData("/docs/a.txt", "docs/a.txt")]
    [InlineData("./docs/a.txt", "docs/a.txt")]
    public void Normalize_keeps_safe_relative_paths(string raw, string expected)
    {
        Assert.Equal(expected, PathSafety.NormalizeEntry(raw));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("docs/../../outside.txt")]
    [InlineData("C:/Windows/notepad.exe")]
    public void Normalize_rejects_escape_paths(string raw)
    {
        Assert.Throws<ZipZipException>(() => PathSafety.NormalizeEntry(raw));
    }
}

public class ArchiveServiceTests
{
    private readonly ArchiveService _service = new();

    [Fact]
    public void Zip_roundtrip_keeps_unicode_folders_and_empty_directory()
    {
        using var temp = new TempFolder();
        var nested = Path.Combine(temp.Path, "资料", "子目录");
        Directory.CreateDirectory(nested);
        Directory.CreateDirectory(Path.Combine(temp.Path, "空文件夹"));
        File.WriteAllText(Path.Combine(nested, "说明.txt"), "你好，ZipZip");
        var zip = Path.Combine(temp.Path, "out", "打包.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(zip)!);

        _service.CompressZip(new CompressRequest
        {
            Sources = [Path.Combine(temp.Path, "资料"), Path.Combine(temp.Path, "空文件夹")],
            DestinationPath = zip,
            Preset = CompressionPreset.Balanced
        }, null, CancellationToken.None);

        var entries = _service.List(zip, null);
        Assert.Contains(entries, entry => entry.Key.Replace('\\', '/').EndsWith("说明.txt", StringComparison.Ordinal));

        var output = Path.Combine(temp.Path, "extracted");
        _service.Extract(new ExtractRequest { ArchivePath = zip, DestinationDirectory = output }, null, CancellationToken.None);
        Assert.Equal("你好，ZipZip", File.ReadAllText(Path.Combine(output, "资料", "子目录", "说明.txt")));
        Assert.True(Directory.Exists(Path.Combine(output, "空文件夹")));
    }

    [Fact]
    public void Aes_password_roundtrip_and_wrong_password()
    {
        using var temp = new TempFolder();
        var source = Path.Combine(temp.Path, "合同.txt");
        File.WriteAllText(source, "机密");
        var zip = Path.Combine(temp.Path, "合同.zip");

        _service.CompressZip(new CompressRequest
        {
            Sources = [source],
            DestinationPath = zip,
            Password = "correct-horse"
        }, null, CancellationToken.None);

        var entries = _service.List(zip, null);
        Assert.Contains(entries, entry => entry.IsEncrypted);

        var output = Path.Combine(temp.Path, "ok");
        _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = output,
            Password = "correct-horse"
        }, null, CancellationToken.None);
        Assert.Equal("机密", File.ReadAllText(Path.Combine(output, "合同.txt")));

        var rejected = Assert.Throws<ArchivePasswordException>(() => _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = Path.Combine(temp.Path, "bad"),
            Password = "nope"
        }, null, CancellationToken.None));
        Assert.True(rejected.WasRejected);

        var required = Assert.Throws<ArchivePasswordException>(() => _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = Path.Combine(temp.Path, "missing")
        }, null, CancellationToken.None));
        Assert.False(required.WasRejected);
    }

    [Fact]
    public void Selective_extract_writes_only_the_chosen_file()
    {
        using var temp = new TempFolder();
        File.WriteAllText(Path.Combine(temp.Path, "a.txt"), "A");
        File.WriteAllText(Path.Combine(temp.Path, "b.txt"), "B");
        var zip = Path.Combine(temp.Path, "both.zip");
        _service.CompressZip(new CompressRequest
        {
            Sources = [Path.Combine(temp.Path, "a.txt"), Path.Combine(temp.Path, "b.txt")],
            DestinationPath = zip,
            Preset = CompressionPreset.Store
        }, null, CancellationToken.None);

        var output = Path.Combine(temp.Path, "only");
        _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = output,
            EntryKeys = ["a.txt"]
        }, null, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(output, "a.txt")));
        Assert.False(File.Exists(Path.Combine(output, "b.txt")));
    }

    [Fact]
    public void Skip_conflict_keeps_the_existing_file()
    {
        using var temp = new TempFolder();
        var source = Path.Combine(temp.Path, "a.txt");
        File.WriteAllText(source, "new");
        var zip = Path.Combine(temp.Path, "a.zip");
        _service.CompressZip(new CompressRequest { Sources = [source], DestinationPath = zip }, null, CancellationToken.None);

        var output = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "a.txt"), "old");
        _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = output,
            OnConflict = _ => OverwriteDecision.Skip
        }, null, CancellationToken.None);

        Assert.Equal("old", File.ReadAllText(Path.Combine(output, "a.txt")));
    }

    [Fact]
    public void Add_and_remove_entries_in_an_existing_zip()
    {
        using var temp = new TempFolder();
        var first = Path.Combine(temp.Path, "a.txt");
        var second = Path.Combine(temp.Path, "b.txt");
        File.WriteAllText(first, "A");
        File.WriteAllText(second, "B");
        var zip = Path.Combine(temp.Path, "edit.zip");
        _service.CompressZip(new CompressRequest { Sources = [first], DestinationPath = zip }, null, CancellationToken.None);
        _service.AddToZip(zip, [second], CompressionPreset.Fast, null, null, CancellationToken.None);
        Assert.Contains(_service.List(zip, null), entry => entry.Key == "b.txt");

        _service.RemoveFromZip(zip, ["a.txt"], null, CancellationToken.None);
        var names = _service.List(zip, null).Select(entry => entry.Key).ToArray();
        Assert.DoesNotContain("a.txt", names);
        Assert.Contains("b.txt", names);
    }

    [Fact]
    public void Traversal_entry_is_rejected_and_does_not_escape()
    {
        using var temp = new TempFolder();
        var zip = Path.Combine(temp.Path, "evil.zip");
        using (var archive = new ZipFile())
        {
            archive.AddEntry("docs/../../outside.txt", "owned");
            archive.Save(zip);
        }

        var outside = Path.Combine(temp.Path, "outside.txt");
        var ex = Assert.ThrowsAny<ZipZipException>(() => _service.Extract(new ExtractRequest
        {
            ArchivePath = zip,
            DestinationDirectory = Path.Combine(temp.Path, "safe")
        }, null, CancellationToken.None));
        Assert.Contains("不安全", ex.Message);
        Assert.False(File.Exists(outside));
    }

    [Fact]
    public void Cancel_stops_a_large_compress()
    {
        using var temp = new TempFolder();
        var source = Path.Combine(temp.Path, "big.bin");
        var data = new byte[8 * 1024 * 1024];
        Random.Shared.NextBytes(data);
        File.WriteAllBytes(source, data);
        var zip = Path.Combine(temp.Path, "big.zip");
        using var cts = new CancellationTokenSource();
        var progress = new Progress<ProgressInfo>(_ => cts.Cancel());

        Assert.Throws<OperationCanceledException>(() => _service.CompressZip(new CompressRequest
        {
            Sources = [source],
            DestinationPath = zip,
            Preset = CompressionPreset.Fast
        }, progress, cts.Token));
        Assert.False(File.Exists(zip));
    }

    [Fact]
    public void Gzip_single_file_can_be_listed_and_extracted()
    {
        using var temp = new TempFolder();
        var gz = Path.Combine(temp.Path, "note.txt.gz");
        using (var input = new MemoryStream("gzip-ok"u8.ToArray()))
        using (var output = File.Create(gz))
        using (var gzip = new System.IO.Compression.GZipStream(output, System.IO.Compression.CompressionLevel.Fastest))
        {
            input.CopyTo(gzip);
        }

        var entries = _service.List(gz, null);
        Assert.NotEmpty(entries);
        var outputDir = Path.Combine(temp.Path, "gz");
        _service.Extract(new ExtractRequest { ArchivePath = gz, DestinationDirectory = outputDir }, null, CancellationToken.None);
        var extracted = Directory.GetFiles(outputDir, "*", SearchOption.AllDirectories);
        Assert.NotEmpty(extracted);
        Assert.Equal("gzip-ok", File.ReadAllText(extracted[0]));
    }

    [Fact]
    public void Suggest_names_avoid_collisions()
    {
        using var temp = new TempFolder();
        var folder = Path.Combine(temp.Path, "照片");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(temp.Path, "照片.zip"), "x");
        var suggested = ArchiveNames.SuggestZipPath([folder]);
        Assert.Equal(Path.Combine(temp.Path, "照片 (2).zip"), suggested);

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var first = ArchiveNames.AllocateDirectory(Path.Combine(temp.Path, "照片"), reserved);
        var second = ArchiveNames.AllocateDirectory(Path.Combine(temp.Path, "照片"), reserved);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Compress_folder_keeps_structure_and_does_not_drop_a_zip_inside()
    {
        using var temp = new TempFolder();
        var folder = Path.Combine(temp.Path, "public");
        Directory.CreateDirectory(Path.Combine(folder, "_nuxt"));
        Directory.CreateDirectory(Path.Combine(folder, "account"));
        Directory.CreateDirectory(Path.Combine(folder, "promotion-orders"));
        File.WriteAllText(Path.Combine(folder, "_nuxt", "app.js"), "js");
        File.WriteAllText(Path.Combine(folder, "account", "index.html"), "a");
        File.WriteAllText(Path.Combine(folder, "promotion-orders", "index.html"), "p");
        File.WriteAllText(Path.Combine(folder, "index.html"), "home");
        File.WriteAllText(Path.Combine(folder, "robots.txt"), "ok");

        var destination = ArchiveNames.SuggestZipPath([folder]);
        Assert.Equal(Path.Combine(temp.Path, "public.zip"), destination);
        _service.CompressZip(new CompressRequest
        {
            Sources = [folder],
            DestinationPath = destination,
            Preset = CompressionPreset.Fast
        }, null, CancellationToken.None);

        Assert.False(File.Exists(Path.Combine(folder, "public.zip")));
        var keys = Keys(destination);
        Assert.Contains("public/_nuxt/app.js", keys);
        Assert.Contains("public/account/index.html", keys);
        Assert.Contains("public/promotion-orders/index.html", keys);
        Assert.Contains("public/index.html", keys);
        Assert.Contains("public/robots.txt", keys);
        Assert.DoesNotContain(keys, key => key.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Compress_folder_contents_makes_one_zip_beside_the_folder()
    {
        using var temp = new TempFolder();
        var folder = Path.Combine(temp.Path, "public");
        foreach (var name in new[] { "account", "_nuxt", "promotion-orders", "sdk", "songs", "tasks", "music" })
        {
            Directory.CreateDirectory(Path.Combine(folder, name));
            File.WriteAllText(Path.Combine(folder, name, "index.html"), name);
        }

        File.WriteAllText(Path.Combine(folder, "robots.txt"), "ok");
        var children = Directory.GetFileSystemEntries(folder);
        var destination = ArchiveNames.SuggestZipPath(children);
        Assert.Equal(Path.Combine(temp.Path, "public.zip"), destination);
        Assert.False(destination.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

        _service.CompressZip(new CompressRequest
        {
            Sources = children,
            DestinationPath = destination,
            Preset = CompressionPreset.Fast
        }, null, CancellationToken.None);

        Assert.Empty(Directory.GetFiles(folder, "*.zip"));
        var keys = Keys(destination);
        Assert.Contains("_nuxt/index.html", keys);
        Assert.Contains("account/index.html", keys);
        Assert.Contains("promotion-orders/index.html", keys);
        Assert.Contains("sdk/index.html", keys);
        Assert.Contains("songs/index.html", keys);
        Assert.Contains("tasks/index.html", keys);
        Assert.Contains("music/index.html", keys);
        Assert.Contains("robots.txt", keys);
        Assert.DoesNotContain(keys, key => key.Contains("public.zip", StringComparison.OrdinalIgnoreCase));
    }

    private List<string> Keys(string zip) =>
        _service.List(zip, null).Select(entry => entry.Key.Replace('\\', '/')).ToList();
}

public class PathBurstTests
{
    [Fact]
    public async Task Late_paths_join_the_same_archive_batch()
    {
        using var temp = new TempFolder();
        var files = new[] { "a.txt", "b.txt", "c.txt", "_nuxt.txt" }
            .Select(name => Path.Combine(temp.Path, name))
            .ToList();
        foreach (var file in files)
        {
            File.WriteAllText(file, "x");
        }

        var verb = "burst-" + Guid.NewGuid().ToString("N");
        var first = PathBurst.SubmitAsync(verb, [files[0]]);
        var second = Task.Run(async () =>
        {
            await Task.Delay(250);
            return await PathBurst.SubmitAsync(verb, [files[1], files[2]]);
        });
        var third = Task.Run(async () =>
        {
            await Task.Delay(800);
            return await PathBurst.SubmitAsync(verb, [files[3]]);
        });

        var results = await Task.WhenAll(first, second, third);
        var batches = results.Where(batch => batch is not null).ToList();
        Assert.Single(batches);
        Assert.Equal(4, batches[0]!.Count);
        Assert.Contains(files[3], batches[0]!);
    }
}
