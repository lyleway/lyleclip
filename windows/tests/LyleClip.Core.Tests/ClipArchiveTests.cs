using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Archives;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipArchiveTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    // MARK: - 往返

    [Fact]
    public async Task ABackupRestoresHistoryTitlesRecognizedTextImagesAndLists()
    {
        var source = _space.Store("source");
        var text = source.Save(Make.Draft("alpha note", date: Base));
        source.Save(Make.Draft("https://example.com/page", date: At(10)));
        var image = source.Save(Make.ImageDraft("photo", At(20)));
        var file = source.Save(Make.Draft("/tmp/report.pdf", ClipKind.File, date: At(30)));
        source.SetTitle("Greeting", text);
        source.SetRecognizedText("invoice total 42", image);
        var work = source.CreateList("Work", ListColor.Blue);
        foreach (var id in new[] { text, image, file }) source.SetMembership(id, work.Id, true);
        source.MoveListItem(text, file, work.Id);
        var smartRules = new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Image)] };
        source.CreateList("Images", ListColor.Green, smartRules);

        Assert.Equal(4, await ExportAsync(source, _space.BackupFile));

        var fresh = _space.Store("fresh");
        var summary = await ImportAsync(fresh, _space.BackupFile);

        Assert.Equal(new ImportSummary(4, 0), summary);
        var items = All(fresh);
        Assert.Equal([ClipKind.File, ClipKind.Image, ClipKind.Link, ClipKind.Text], items.Select(item => item.Kind));
        Assert.Equal([At(30), At(20), At(10), Base], items.Select(item => item.Date));
        Assert.Equal("Greeting", items[^1].Title);

        var restoredImage = items.Single(item => item.Kind == ClipKind.Image);
        Assert.Equal("photo"u8.ToArray(), await File.ReadAllBytesAsync(fresh.ImagePath(restoredImage)!, TestContext.Current.CancellationToken));
        Assert.Equal([restoredImage.Id], Search(fresh, "invoice"));

        var lists = fresh.Lists();
        Assert.Equal(["Work", "Images"], lists.Select(list => list.Name));
        Assert.Equal([ListColor.Blue, ListColor.Green], lists.Select(list => list.Color));
        Assert.Equal(smartRules, lists[1].Rules);
        Assert.Equal([ClipKind.Text, ClipKind.File, ClipKind.Image], InList(fresh, lists[0]).Select(item => item.Kind));
    }

    [Fact]
    public async Task ImportingTheSameBackupAgainChangesNothing()
    {
        var source = _space.Store("source");
        var id = source.Save(Make.Draft("kept", date: Base));
        var list = source.CreateList("Work", ListColor.Blue);
        source.SetMembership(id, list.Id, true);
        await ExportAsync(source, _space.BackupFile);

        var target = _space.Store("target");
        await ImportAsync(target, _space.BackupFile);
        var second = await ImportAsync(target, _space.BackupFile);

        Assert.Equal(new ImportSummary(0, 1), second);
        Assert.Equal(1, target.Count(new ItemQuery()));
        var lists = target.Lists();
        Assert.Single(lists);
        Assert.Single(target.ListOrder(lists[0].Id));
    }

    // MARK: - 合并

    [Fact]
    public async Task ImportingIntoAnExistingHistoryAddsOnlyWhatIsNew()
    {
        var source = _space.Store("source");
        var shared = source.Save(Make.Draft("shared snippet", date: Base));
        source.Save(Make.Draft("only in the backup", date: At(5)));
        var backupList = source.CreateList("Work", ListColor.Blue);
        source.SetMembership(shared, backupList.Id, true);
        await ExportAsync(source, _space.BackupFile);

        var local = _space.Store("local");
        var localShared = local.Save(Make.Draft("shared snippet", date: At(100)));
        local.Save(Make.Draft("only here", date: At(50)));
        var localList = local.CreateList("Work", ListColor.Red);
        var notifications = 0;
        local.Changed += () => notifications++;

        var summary = await ImportAsync(local, _space.BackupFile);

        Assert.Equal(new ImportSummary(1, 1), summary);
        Assert.Equal(3, local.Count(new ItemQuery()));
        Assert.Equal(At(100), local.Item(localShared)!.Date);
        Assert.Equal([localList], local.Lists());
        Assert.Equal($"{localShared}:[{localList.Id}]", Describe(local.Memberships([localShared])));
        Assert.Equal(1, notifications);
    }

    [Fact]
    public async Task ListsWithTheSameNameButDifferentRulesStayApart()
    {
        var source = _space.Store("source");
        source.CreateList("Recent", ListColor.Blue, new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Image)] });
        await ExportAsync(source, _space.BackupFile);

        var local = _space.Store("local");
        local.CreateList("Recent", ListColor.Blue, new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Link)] });
        await ImportAsync(local, _space.BackupFile);

        var lists = local.Lists();
        Assert.Equal(["Recent", "Recent"], lists.Select(list => list.Name));
        Assert.Equal(2, lists.Select(list => list.Rules).Distinct().Count());
    }

    [Fact]
    public async Task ImportHonoursTheHistoryLimitsAndReportsWhatActuallyStayed()
    {
        var source = _space.Store("source");
        for (var index = 0; index < 5; index++) source.Save(Make.Draft($"clip {index}", date: At(index)));
        await ExportAsync(source, _space.BackupFile);

        var target = _space.Store("target");
        var summary = await ImportAsync(target, _space.BackupFile, maxItems: 2);

        Assert.Equal(new ImportSummary(2, 3, 3), summary);
        Assert.Equal(["clip 4", "clip 3"], All(target).Select(item => item.Preview));
    }

    // MARK: - 文件格式

    [Fact]
    public async Task FilesThatAreNotUsableBackupsAreRejectedWithAReason()
    {
        var notDatabase = Path.Combine(_space.Directory, "notes.lyleclip");
        await File.WriteAllTextAsync(notDatabase, "just some text", TestContext.Current.CancellationToken);
        var foreign = Path.Combine(_space.Directory, "foreign.lyleclip");
        WithBackup(foreign, database => database.Execute("CREATE TABLE unrelated(x)"));
        var missing = Path.Combine(_space.Directory, "missing.lyleclip");
        var source = _space.Store("source");
        source.Save(Make.Draft("kept"));
        await ExportAsync(source, _space.BackupFile);
        WithBackup(_space.BackupFile, database => database.Execute("PRAGMA user_version = 99"));

        var target = _space.Store("target");
        await AssertFailsAsync(DataTransferFailure.WrongFormat, ImportAsync(target, notDatabase));
        await AssertFailsAsync(DataTransferFailure.WrongFormat, ImportAsync(target, foreign));
        await AssertFailsAsync(DataTransferFailure.Unreadable, ImportAsync(target, missing));
        await AssertFailsAsync(DataTransferFailure.NewerVersion, ImportAsync(target, _space.BackupFile));
        Assert.Equal(0, target.Count(new ItemQuery()));
    }

    /// <summary>版本 1 的备份文件:结构与哈希都是旧版本的样子(哈希是占位值)。条目按给定顺序、每条晚一分钟。</summary>
    private void WriteVersionOneBackup(params string[] contents) => WithBackup(_space.BackupFile, legacy =>
    {
        LegacySchema.Create(legacy);
        for (var index = 0; index < contents.Length; index++)
        {
            legacy.Execute(
                "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', ?, ?, ?, ?, ?)",
                SqlValue.Text(contents[index]), SqlValue.Text(contents[index]), SqlValue.Text($"h{index}"),
                SqlValue.Real(1_700_000_000 + index * 60), SqlValue.Integer(System.Text.Encoding.UTF8.GetByteCount(contents[index])));
        }
        legacy.Execute("CREATE TABLE backup_images(file TEXT PRIMARY KEY, data BLOB NOT NULL) WITHOUT ROWID");
        legacy.Execute($"PRAGMA application_id = {ClipArchive.ApplicationId}");
        legacy.Execute("PRAGMA user_version = 1");
    });

    [Fact]
    public async Task ABackupMadeByAnOlderVersionIsUpgradedOnImport()
    {
        WriteVersionOneBackup("older", "newer");
        WithBackup(_space.BackupFile, legacy =>
        {
            legacy.Execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1)");
            legacy.Execute("INSERT INTO list_items(list_id, clip_id) VALUES (1, 1), (1, 2)");
        });

        var target = _space.Store("target");
        var summary = await ImportAsync(target, _space.BackupFile);

        Assert.Equal(new ImportSummary(2, 0), summary);
        var list = target.Lists()[0];
        Assert.Equal(["newer", "older"], InList(target, list).Select(item => item.Preview));
        WithBackup(_space.BackupFile, backup => Assert.Equal(1, backup.ScalarInt("PRAGMA user_version")));
    }

    /// <summary>旧版本把"report\n"与"report"当成两条;导入时它们先在备份里合并,再与当前库比对,不会带进重复。</summary>
    [Fact]
    public async Task AnOlderBackupsWhitespaceVariantsDoNotDuplicateExistingOrEachOther()
    {
        WriteVersionOneBackup("report\n", "fresh", "fresh\n");
        var target = _space.Store("target");
        var existing = target.Save(Make.Draft("report", date: At(500)));

        var summary = await ImportAsync(target, _space.BackupFile);

        Assert.Equal(new ImportSummary(1, 1), summary);
        Assert.Equal(["report", "fresh\n"], All(target).Select(item => item.Preview));
        Assert.Equal("report", target.FullContent(existing));
    }

    // MARK: - 导出文件与进度

    [Fact]
    public async Task ExportingOverAnExistingFileReplacesItAndLeavesNoTemporaryFiles()
    {
        await File.WriteAllTextAsync(_space.BackupFile, "stale", TestContext.Current.CancellationToken);
        var source = _space.Store("source");
        source.Save(Make.Draft("fresh"));

        await ExportAsync(source, _space.BackupFile);

        Assert.Equal(["test.lyleclip"], Directory.GetFileSystemEntries(_space.Directory).Select(Path.GetFileName));
        Assert.Equal(1, (await ImportAsync(_space.Store("target"), _space.BackupFile)).Imported);
    }

    [Fact]
    public async Task AFailedExportLeavesNothingBehindAndSurfacesTheRealError()
    {
        var source = _space.Store("source");
        source.Save(Make.Draft("kept"));
        var impossible = Path.Combine(_space.Directory, "missing-folder", "backup.lyleclip");

        // 善后删除临时文件时目录并不存在,这不能盖掉最初的数据库错误
        await Assert.ThrowsAsync<SqlException>(() => ExportAsync(source, impossible));

        Assert.Empty(Directory.GetFileSystemEntries(_space.Directory));
    }

    [Fact]
    public async Task ProgressIsReportedPerChunkOfImagesInBothDirections()
    {
        var source = _space.Store("source");
        for (var index = 0; index < 45; index++) source.Save(Make.ImageDraft($"image {index}", At(index)));

        var exported = new RecordingProgress();
        await ExportAsync(source, _space.BackupFile, exported);
        var imported = new RecordingProgress();
        var summary = await ImportAsync(_space.Store("target"), _space.BackupFile, progress: imported);

        Assert.Equal([new ArchiveProgress(20, 45), new ArchiveProgress(40, 45), new ArchiveProgress(45, 45)], exported.Reports);
        Assert.Equal(exported.Reports, imported.Reports);
        Assert.Equal(45, summary.Imported);
    }

    private static async Task AssertFailsAsync(DataTransferFailure expected, Task<ImportSummary> import)
    {
        var failure = await Assert.ThrowsAsync<DataTransferException>(() => import);
        Assert.Equal(expected, failure.Failure);
    }
}
