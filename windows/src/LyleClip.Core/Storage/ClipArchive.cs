namespace LyleClip.Core.Storage;

/// <summary>
/// LyleClip 备份:一个自包含的 SQLite 文件,装着历史、列表(规则与排列)、标题、图片里识别出的文字,以及图片本身。
/// 一个文件就能经网盘或 U 盘带到另一台电脑(Windows 与 macOS 互通),在那里并入已有的历史。
/// </summary>
/// <param name="store">要导出或并入的历史。</param>
/// <param name="yield">每处理一批图片就让出一次界面线程,界面保持响应;测试里可以直接返回已完成的任务。</param>
public sealed class ClipArchive(ClipStore store, Func<Task> yield)
{
    public const string FileExtension = "lyleclip";

    /// <summary>文件头里的标识("CLIP"),用来认出这是 LyleClip 的备份,而不是随便哪个 SQLite 文件。</summary>
    public const long ApplicationId = 0x434C_4950;

    /// <summary>每处理这么多张图片就让出一次界面线程。</summary>
    private const int ImageChunkSize = 20;

    // MARK: - 导出

    /// <summary>
    /// 把当前历史连同图片写成备份,返回导出的条目数。
    /// 先写到目标旁边的临时文件,成功后才替换目标:中途失败既不会留下半截备份,也不会毁掉原有的备份。
    /// </summary>
    public async Task<int> ExportAsync(string destination, IProgress<ArchiveProgress>? progress = null)
    {
        var partial = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination))!, $".{Guid.NewGuid():N}.partial");
        try
        {
            store.Db.Execute("VACUUM INTO ?", SqlValue.Text(partial));
            var count = await EmbedImagesAsync(partial, progress);
            File.Move(partial, destination, overwrite: true);
            return count;
        }
        finally
        {
            FileCleanup.TryDeleteFile(partial);
        }
    }

    private async Task<int> EmbedImagesAsync(string path, IProgress<ArchiveProgress>? progress)
    {
        // 连接必须在文件被移动之前关闭:Windows 不允许移动仍被打开的文件
        using var snapshot = new SqlDatabase(path);
        snapshot.Execute($"PRAGMA application_id = {ApplicationId}");
        if (store.HasTrash)
        {
            // 回收区是刚删除、还能撤销的内容,不属于备份。VACUUM 让被删内容不残留在文件的空闲页里
            snapshot.Execute("DELETE FROM trashed_clips");
            snapshot.Execute("DELETE FROM trashed_list_items");
            snapshot.Execute("VACUUM");
        }
        snapshot.Execute("CREATE TABLE backup_images(file TEXT PRIMARY KEY, data BLOB NOT NULL) WITHOUT ROWID");
        var files = snapshot.Query("SELECT DISTINCT image_file FROM clips WHERE image_file IS NOT NULL", row => row.Text(0)).OfType<string>().ToList();
        for (var start = 0; start < files.Count; start += ImageChunkSize)
        {
            var end = Math.Min(start + ImageChunkSize, files.Count);
            snapshot.Transaction(() =>
            {
                foreach (var file in files.Skip(start).Take(end - start)) EmbedImage(snapshot, file);
                return 0;
            });
            progress?.Report(new ArchiveProgress(end, files.Count));
            await yield();
        }
        return (int)snapshot.ScalarInt("SELECT COUNT(*) FROM clips");
    }

    /// <summary>图片文件缺失(或名字不合规)的条目照常导出,界面本来就会显示"图片不可用"。</summary>
    private void EmbedImage(SqlDatabase snapshot, string file)
    {
        if (!PlainFileName.IsValid(file)) return;
        byte[] data;
        try
        {
            data = File.ReadAllBytes(Path.Combine(store.ImagesDirectory, file));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return;
        }
        snapshot.Execute("INSERT INTO backup_images(file, data) VALUES (?, ?)", SqlValue.Text(file), SqlValue.Blob(data));
    }

    // MARK: - 导入

    /// <summary>
    /// 把备份并入当前历史。沿用当前的历史保留设置:超出数量上限或保留期限的旧内容不会导入,
    /// 而不是导入之后在下一次复制时被悄悄清掉。备份文件本身不会被改动。
    /// </summary>
    public async Task<ImportSummary> ImportBackupAsync(string source, int maxItems, int retentionDays, IProgress<ArchiveProgress>? progress = null)
    {
        var workDirectory = Path.Combine(Path.GetTempPath(), $"lyleclip-backup-{Guid.NewGuid():N}");
        try
        {
            var copy = UpgradedCopy(source, workDirectory);
            store.Db.Execute("ATTACH DATABASE ? AS backup", SqlValue.Text(copy));
            try
            {
                return await MergeAttachedBackupAsync(maxItems, retentionDays, progress);
            }
            finally
            {
                Detach();
            }
        }
        finally
        {
            FileCleanup.TryDeleteDirectory(workDirectory);
        }
    }

    private async Task<ImportSummary> MergeAttachedBackupAsync(int maxItems, int retentionDays, IProgress<ArchiveProgress>? progress)
    {
        var total = store.BackupClipCount();
        var writtenImages = await ExtractImagesAsync(progress);
        var lastId = store.NewestClipId();
        var merged = 0;
        try
        {
            store.Batch(() =>
            {
                store.MergeBackup();
                merged = store.ClipCount(lastId);
                store.Trim(maxItems, retentionDays);
            });
        }
        catch
        {
            store.RemoveUnreferencedImageFiles(writtenImages);
            throw;
        }
        // 裁剪掉的不算,"已导入"才是真正留下的数量
        var imported = store.ClipCount(lastId);
        return new ImportSummary(imported, total - imported, merged - imported);
    }

    /// <summary>
    /// 先于写库把需要的图片写进图片目录(已有的不动):中途失败只会留下几个无人引用的图片(随后清理),
    /// 不会出现指向缺失图片的条目。返回新写入的文件名。
    /// </summary>
    private async Task<List<string>> ExtractImagesAsync(IProgress<ArchiveProgress>? progress)
    {
        var directory = store.ImagesDirectory;
        Directory.CreateDirectory(directory);
        var files = store.BackupImageFilesToImport()
            .Where(file => PlainFileName.IsValid(file) && !File.Exists(Path.Combine(directory, file)))
            .ToList();
        var written = new List<string>();
        try
        {
            for (var start = 0; start < files.Count; start += ImageChunkSize)
            {
                var end = Math.Min(start + ImageChunkSize, files.Count);
                foreach (var file in files.Skip(start).Take(end - start))
                {
                    if (store.BackupImage(file) is not { } data) continue;
                    AtomicFile.WriteAllBytes(Path.Combine(directory, file), data);
                    written.Add(file);
                }
                progress?.Report(new ArchiveProgress(end, files.Count));
                await yield();
            }
        }
        catch
        {
            store.RemoveUnreferencedImageFiles(written);
            throw;
        }
        return written;
    }

    /// <summary>
    /// 把备份复制到临时目录并升级到当前结构:升级会写文件,而用户的备份不该被改动;
    /// 结构比当前旧的备份因此也能导入。
    /// </summary>
    private static string UpgradedCopy(string source, string directory)
    {
        var copy = Path.Combine(directory, "backup.sqlite");
        try
        {
            Directory.CreateDirectory(directory);
            File.Copy(source, copy);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new DataTransferException(DataTransferFailure.Unreadable);
        }
        Validate(copy);
        // 打开即升级;连接要在随后 ATTACH 之前关闭,否则临时目录里的文件之后删不掉
        using var upgraded = new ClipStore(copy, Path.Combine(directory, "Images"));
        return copy;
    }

    private static void Validate(string file)
    {
        try
        {
            using var probe = new SqlDatabase(file);
            if (probe.ScalarInt("PRAGMA application_id") != ApplicationId
                || probe.ScalarInt("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'backup_images'") != 1)
            {
                throw new DataTransferException(DataTransferFailure.WrongFormat);
            }
            if (probe.ScalarInt("PRAGMA user_version") > ClipStore.SchemaVersion) throw new DataTransferException(DataTransferFailure.NewerVersion);
            if (probe.Query("PRAGMA quick_check(1)", row => row.Text(0)).FirstOrDefault() != "ok") throw new DataTransferException(DataTransferFailure.Unreadable);
        }
        catch (SqlException)
        {
            // 不是 SQLite 文件时,第一条语句就会失败
            throw new DataTransferException(DataTransferFailure.WrongFormat);
        }
    }

    private void Detach()
    {
        try
        {
            store.Db.Execute("DETACH DATABASE backup");
        }
        catch (SqlException error)
        {
            Log.Error("Detaching the backup failed", error);
        }
    }
}
