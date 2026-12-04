using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Archives;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

/// <summary>备份是外部输入:不能泄露刚删除的内容,也不能被一份精心构造的文件带出图片目录或污染历史。</summary>
public sealed class ClipArchiveSecurityTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    [Fact]
    public async Task RecentlyDeletedItemsNeverReachTheBackup()
    {
        var source = _space.Store("source");
        var secret = $"SECRET-{Guid.NewGuid():N}";
        source.Save(Make.Draft("kept"));
        var secretId = source.Save(Make.Draft(secret));
        source.MoveToTrash([secretId]);

        await ExportAsync(source, _space.BackupFile);

        // 搜索列存的是小写形式,两种写法都不能出现在文件里,连同数据库的空闲页
        var bytes = await File.ReadAllBytesAsync(_space.BackupFile, TestContext.Current.CancellationToken);
        Assert.Equal(-1, bytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(secret)));
        Assert.Equal(-1, bytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(secret.ToLowerInvariant())));
        Assert.Equal([secretId], source.RestoreFromTrash());
    }

    [Fact]
    public async Task ImagesAndKindsThatPointOutsideTheLibraryAreNeverImported()
    {
        var source = _space.Store("source");
        source.Save(Make.ImageDraft("photo", Base));
        source.Save(Make.Draft("odd kind", date: At(1)));
        source.Save(Make.Draft("fine", date: At(2)));
        await ExportAsync(source, _space.BackupFile);
        WithBackup(_space.BackupFile, tampered =>
        {
            tampered.Execute("UPDATE clips SET image_file = '../escape.png' WHERE image_file IS NOT NULL");
            tampered.Execute("UPDATE backup_images SET file = '../escape.png'");
            tampered.Execute("UPDATE clips SET kind = 'unknown' WHERE content = 'odd kind'");
        });

        var target = _space.Store("target");
        var summary = await ImportAsync(target, _space.BackupFile);

        Assert.Equal(new ImportSummary(1, 2), summary);
        Assert.Equal(["fine"], All(target).Select(item => item.Preview));
        Assert.False(File.Exists(Path.Combine(_space.Directory, "escape.png")));
    }

    /// <summary>Windows 的路径写法比 macOS 多:反斜杠、盘符、保留设备名都不能让一个"图片文件名"逃出图片目录。</summary>
    [Theory]
    [InlineData("..\\escape.png")]
    [InlineData("sub/dir.png")]
    [InlineData("sub\\dir.png")]
    [InlineData("C:escape.png")]
    [InlineData("C:\\escape.png")]
    [InlineData("\\\\server\\share\\escape.png")]
    public async Task PathLikeImageNamesAreRejectedBeforeAnythingIsWritten(string hostileName)
    {
        var target = await ImportImageNamedAsync(hostileName);

        Assert.Empty(All(target));
        // 图片目录里既没有文件也没有被借路径名建出的子目录,工作区里别处也没有同名文件
        Assert.Empty(Directory.GetFileSystemEntries(target.ImagesDirectory));
        Assert.DoesNotContain(Directory.GetFiles(_space.Directory, "*", SearchOption.AllDirectories), file => file.EndsWith("escape.png", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("aux.png")]
    [InlineData("NUL.txt")]
    [InlineData("LPT1.png")]
    [InlineData("a b.png")]
    [InlineData("e\u0301.png")]
    [InlineData("name.")]
    [InlineData("..")]
    public async Task UnsafeButPathFreeImageNamesAreNeverWrittenAndNeverResolved(string unsafeName)
    {
        var target = await ImportImageNamedAsync(unsafeName);

        // 条目本身可以导入(界面会显示"图片不可用"),但不会创建任何文件,也不会解析出路径
        Assert.Empty(Directory.GetFileSystemEntries(target.ImagesDirectory));
        foreach (var item in All(target)) Assert.Null(target.ImagePath(item));
    }

    [Fact]
    public async Task TheBackupFileItselfIsNeverModifiedByImporting()
    {
        var source = _space.Store("source");
        source.Save(Make.Draft("kept", date: Base));
        source.Save(Make.ImageDraft("photo", At(1)));
        await ExportAsync(source, _space.BackupFile);
        var before = await File.ReadAllBytesAsync(_space.BackupFile, TestContext.Current.CancellationToken);

        await ImportAsync(_space.Store("target"), _space.BackupFile);

        Assert.Equal(before, await File.ReadAllBytesAsync(_space.BackupFile, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AMissingImageFileStillExportsAndImportsTheClip()
    {
        var source = _space.Store("source");
        source.Save(Make.ImageDraft("vanished", Base));
        source.Save(Make.Draft("kept", date: At(1)));
        File.Delete(Directory.GetFiles(source.ImagesDirectory).Single());

        Assert.Equal(2, await ExportAsync(source, _space.BackupFile));

        var target = _space.Store("target");
        Assert.Equal(new ImportSummary(2, 0), await ImportAsync(target, _space.BackupFile));
        Assert.Empty(Directory.GetFiles(target.ImagesDirectory));
    }

    /// <summary>导出一份只含一张图片的备份,把图片文件名与随附的数据改成 <paramref name="name"/>,再导入到全新的库。</summary>
    private async Task<ClipStore> ImportImageNamedAsync(string name)
    {
        var source = _space.Store("source");
        source.Save(Make.ImageDraft("payload", Base));
        await ExportAsync(source, _space.BackupFile);
        WithBackup(_space.BackupFile, tampered =>
        {
            tampered.Execute("UPDATE clips SET image_file = ?", SqlValue.Text(name));
            tampered.Execute("UPDATE backup_images SET file = ?", SqlValue.Text(name));
        });

        var target = _space.Store("target");
        await ImportAsync(target, _space.BackupFile);
        return target;
    }
}
