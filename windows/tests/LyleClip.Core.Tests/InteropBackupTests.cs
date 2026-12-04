using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Archives;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

/// <summary>
/// 两端的备份互通:macOS 版真实导出的 macos-backup.lyleclip 必须能被这里完整导入,
/// 这里导出的 windows-backup.lyleclip 则由 macOS 版的测试导入,两边的测试对同一份数据给出同样的预期。
/// </summary>
public sealed class InteropBackupTests : IDisposable
{
    /// <summary>1×1 的红色 PNG,与生成 macOS 备份时用的是同一张。</summary>
    private static readonly byte[] TinyPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>图片的身份是原始字节的 SHA-256 前 16 字节;macOS 版算出的值,两端必须一致才能互相去重。</summary>
    private const string TinyPngHash = "c414cd0e204de974f73753c7e28d7638";

    private const string RegenerateVariable = "LYLECLIP_REGENERATE_FIXTURES";

    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    private sealed record SourceApp(string AppId, string Name);

    /// <summary>数据集里随平台而异的部分:各条内容的来源应用,以及文件条目的路径写法。</summary>
    private sealed record Dataset(SourceApp Notes, SourceApp Browser, SourceApp Editor, SourceApp Preview, SourceApp Files, string FilePaths);

    private static readonly Dataset MacOs = new(
        new("com.apple.Notes", "Notes"), new("com.apple.Safari", "Safari"), new("com.apple.dt.Xcode", "Xcode"),
        new("com.apple.Preview", "Preview"), new("com.apple.finder", "Finder"),
        "/Users/demo/report.pdf\n/Users/demo/notes.txt");

    private static readonly Dataset Windows = new(
        new("notepad.exe", "Notepad"), new("chrome.exe", "Google Chrome"), new("code.exe", "Visual Studio Code"),
        new("mspaint.exe", "Paint"), new("explorer.exe", "File Explorer"),
        "C:\\Users\\demo\\report.pdf\nC:\\Users\\demo\\notes.txt");

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Interop", name);

    [Fact]
    public async Task ABackupExportedByTheMacOsAppImportsCompletely()
    {
        var store = _space.Store("windows");

        var summary = await ImportAsync(store, Fixture("macos-backup.lyleclip"));

        Assert.Equal(new ImportSummary(6, 0), summary);
        AssertDataset(store, MacOs);
    }

    [Fact]
    public async Task TheBackupExportedByThisAppImportsCompletely()
    {
        var store = _space.Store("mac");

        var summary = await ImportAsync(store, Fixture("windows-backup.lyleclip"));

        Assert.Equal(new ImportSummary(6, 0), summary);
        AssertDataset(store, Windows);
    }

    /// <summary>夹具带着结构版本号:结构升级后旧夹具会被拒绝或需要升级,逼着在这里重新生成,而不是让互通悄悄失效。</summary>
    [Theory]
    [InlineData("macos-backup.lyleclip")]
    [InlineData("windows-backup.lyleclip")]
    public void FixturesAreWrittenWithTheCurrentSchemaVersion(string name)
    {
        using var backup = new SqlDatabase(Fixture(name));

        Assert.Equal(ClipStore.SchemaVersion, backup.ScalarInt("PRAGMA user_version"));
        Assert.Equal(ClipArchive.ApplicationId, backup.ScalarInt("PRAGMA application_id"));
    }

    /// <summary>
    /// 重新生成 windows-backup.lyleclip:<c>LYLECLIP_REGENERATE_FIXTURES=&lt;interop 目录&gt; dotnet test --project … --filter-method "*Regenerate*"</c>。
    /// 平时跳过,只在备份格式变化(结构版本号升级)后手动运行一次,再提交新文件。
    /// </summary>
    [Fact]
    public async Task RegenerateTheWindowsBackupFixture()
    {
        var directory = Environment.GetEnvironmentVariable(RegenerateVariable);
        Assert.SkipUnless(!string.IsNullOrEmpty(directory), $"设置 {RegenerateVariable}=<interop 目录> 才会重新生成夹具");
        var store = _space.Store("source");
        Populate(store, Windows);

        Assert.Equal(6, await ExportAsync(store, Path.Combine(directory!, "windows-backup.lyleclip")));
    }

    private static void Populate(ClipStore store, Dataset data)
    {
        long Text(string content, SourceApp source, double seconds) =>
            store.Save(ClipBuilder.Draft(content, now: At(seconds))! with { SourceAppId = source.AppId, SourceName = source.Name });

        var note = Text("alpha note", data.Notes, 0);
        Text("https://example.com/page", data.Browser, 10);
        Text("def f():\n    return 1", data.Editor, 20);
        Text("#5F2EEA", data.Notes, 30);
        var image = store.Save(ClipBuilder.Draft(
            new ClipboardSnapshot { ImageData = TinyPng, ImageExtension = "png", SourceAppId = data.Preview.AppId, SourceName = data.Preview.Name },
            new ExclusionPolicy(new ExclusionRules()), now: At(40))!);
        var files = store.Save(ClipBuilder.Draft(
            new ClipboardSnapshot { FilePaths = data.FilePaths.Split('\n'), SourceAppId = data.Files.AppId, SourceName = data.Files.Name },
            new ExclusionPolicy(new ExclusionRules()), now: At(50))!);
        store.SetTitle("Greeting", note);
        store.SetRecognizedText("invoice total 42", image);

        var work = store.CreateList("Work", ListColor.Blue);
        foreach (var id in new[] { note, image, files }) store.SetMembership(id, work.Id, true);
        store.MoveListItem(note, files, work.Id);
        store.CreateList("Images", ListColor.Green, new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Image)] });
        store.CreateList("Notes this week", ListColor.Orange, NotesThisWeek(data));
    }

    private static SmartListRules NotesThisWeek(Dataset data) => new()
    {
        Match = SmartMatch.Any,
        Conditions =
        [
            new SmartCondition.CreationDate(DatePeriod.Last7Days),
            new SmartCondition.SourceApp(data.Notes.AppId),
            new SmartCondition.TextContains("note / \"x\""),
            new SmartCondition.FileExtension("pdf"),
        ],
    };

    private static void AssertDataset(ClipStore store, Dataset data)
    {
        var items = All(store);
        Assert.Equal([ClipKind.File, ClipKind.Image, ClipKind.Color, ClipKind.Code, ClipKind.Link, ClipKind.Text], items.Select(item => item.Kind));
        Assert.Equal([At(50), At(40), At(30), At(20), At(10), At(0)], items.Select(item => item.Date));
        Assert.Equal(
            [data.Files, data.Preview, data.Notes, data.Editor, data.Browser, data.Notes],
            items.Select(item => new SourceApp(item.SourceAppId ?? "", item.SourceName ?? "")));
        Assert.Equal(
            [data.FilePaths, "", "#5F2EEA", "def f():\n    return 1", "https://example.com/page", "alpha note"],
            items.Select(item => item.Preview));
        Assert.Equal([null, null, null, null, null, "Greeting"], items.Select(item => item.Title));

        var image = items[1];
        Assert.Equal($"{TinyPngHash}.png", Path.GetFileName(store.ImagePath(image)));
        Assert.Equal(TinyPng, File.ReadAllBytes(store.ImagePath(image)!));
        Assert.Equal([image.Id], Search(store, "invoice"));

        var lists = store.Lists();
        Assert.Equal(["Work", "Images", "Notes this week"], lists.Select(list => list.Name));
        Assert.Equal([ListColor.Blue, ListColor.Green, ListColor.Orange], lists.Select(list => list.Color));
        Assert.Null(lists[0].Rules);
        Assert.Equal(new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Image)] }, lists[1].Rules);
        Assert.Equal(NotesThisWeek(data), lists[2].Rules);
        Assert.Equal([ClipKind.Text, ClipKind.File, ClipKind.Image], InList(store, lists[0]).Select(item => item.Kind));

        AssertSameContentDeduplicates(store, items, image);
    }

    /// <summary>
    /// 备份里的哈希是另一端算的:这一端对同样的内容必须算出同样的哈希,
    /// 否则导入之后再复制一遍同样的文字或图片,就会出现重复条目。
    /// </summary>
    private static void AssertSameContentDeduplicates(ClipStore store, IReadOnlyList<ClipItem> items, ClipItem image)
    {
        foreach (var item in items.Where(item => item.Kind is ClipKind.Text or ClipKind.Link or ClipKind.Code or ClipKind.Color or ClipKind.File))
        {
            Assert.Equal(item.Id, store.ClipId(ClipBuilder.Hash(item.Kind, item.Preview)));
        }
        var recopiedImage = ClipBuilder.Draft(new ClipboardSnapshot { ImageData = TinyPng }, new ExclusionPolicy(new ExclusionRules()))!;
        Assert.Equal(TinyPngHash, recopiedImage.Hash);
        Assert.Equal(image.Id, store.Save(recopiedImage));
        Assert.Equal(items.Count, store.Count(new ItemQuery()));
    }
}
