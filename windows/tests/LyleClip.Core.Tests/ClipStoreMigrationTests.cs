using System.Globalization;
using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreMigrationTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    private string DatabasePath => Path.Combine(_space.Directory, "clips.sqlite");

    private string Images => Path.Combine(_space.Directory, "Images");

    public void Dispose() => _space.Dispose();

    private static string Seconds(double value) => value.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public void UpgradesAVersionOneDatabaseKeepingEveryRowAndList()
    {
        using (var legacy = new SqlDatabase(DatabasePath))
        {
            LegacySchema.Create(legacy);
            // 三条内容按时间递增,列表成员以乱序写入:旧版本列表里"最近复制的在前"
            string[] words = ["older", "hello", "newer"];
            for (var index = 0; index < words.Length; index++)
            {
                legacy.Execute(
                    $"INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', '{words[index]}', '{words[index]}\n', 'h{index}', {1_700_000_000 + index * 60}, 5)");
            }
            legacy.Execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1)");
            foreach (var clipId in new[] { 2, 3, 1 }) legacy.Execute($"INSERT INTO list_items(list_id, clip_id) VALUES (1, {clipId})");
            legacy.Execute("PRAGMA user_version = 1");
        }

        using var store = new ClipStore(DatabasePath, Images);
        Assert.Equal(ClipStore.SchemaVersion, store.Db.ScalarInt("PRAGMA user_version"));
        Assert.Equal("hello", store.FullContent(2));
        var list = store.Lists()[0];
        Assert.Equal("Pinned", list.Name);
        Assert.Equal("2:[1]", Describe(store.Memberships([2])));
        Assert.Equal([3, 2, 1], Ids(InList(store, list)));

        // 升级后新增的能力可用:回收区、识别文字、列表内排序
        store.MoveToTrash([2]);
        Assert.Equal([2], store.RestoreFromTrash());
        store.MoveListItem(1, 3, list.Id);
        Assert.Equal([1, 3, 2], Ids(InList(store, list)));
    }

    /// <summary>版本 1~3 的哈希把首尾空白也算进内容:"report""report\n"" report " 当时是三条互不相干的记录。</summary>
    [Fact]
    public void UpgradingMergesEntriesThatDifferOnlyInSurroundingWhitespace()
    {
        const double BaseSeconds = 1_700_000_000.0;
        Directory.CreateDirectory(Images);
        foreach (var file in new[] { "same.png", "same.jpg" }) File.WriteAllBytes(Path.Combine(Images, file), [1]);

        using (var legacy = new SqlDatabase(DatabasePath))
        {
            LegacySchema.Create(legacy);
            // id 1~3 是同一段文字的三份(3 最近复制),5 只有一份但带换行,6 是图片
            (string Kind, string Content, string? Title, double Offset)[] rows =
            [
                ("text", "report", "Weekly", 0), ("text", "report\n", null, 60), ("text", " report ", null, 120),
                ("text", "other", null, 90), ("text", "standalone\n", null, 180), ("image", "", null, 30),
            ];
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                legacy.Execute(
                    "INSERT INTO clips(kind, content, search_text, title, hash, date, byte_size) VALUES (?, ?, ?, ?, ?, ?, 1)",
                    SqlValue.Text(row.Kind), SqlValue.Text(row.Content), SqlValue.Text(row.Content), SqlValue.From(row.Title),
                    SqlValue.Text($"legacy-{index + 1}"), SqlValue.Real(BaseSeconds + row.Offset));
            }
            // id 7、8:哈希相同、文件名不同的两张图。升级也要把它们并成一条,否则唯一索引建不起来
            foreach (var (file, offset) in new[] { ("same.png", 40.0), ("same.jpg", 50.0) })
            {
                legacy.Execute(
                    "INSERT INTO clips(kind, content, search_text, hash, date, image_file, byte_size) VALUES ('image', '', '', 'same-image', ?, ?, 1)",
                    SqlValue.Real(BaseSeconds + offset), SqlValue.Text(file));
            }
            legacy.Execute("INSERT INTO lists(name, color, position) VALUES ('Pinned', 'blue', 1), ('Later', 'green', 2)");
            foreach (var (listId, clipId) in new[] { (1, 1), (2, 2), (2, 5) }) legacy.Execute($"INSERT INTO list_items(list_id, clip_id) VALUES ({listId}, {clipId})");
            legacy.Execute("PRAGMA user_version = 1");
        }

        using (var store = new ClipStore(DatabasePath, Images))
        {
            Assert.Equal(ClipStore.SchemaVersion, store.Db.ScalarInt("PRAGMA user_version"));
            Assert.Equal([5, 3, 4, 8, 6], Ids(All(store)));
            Assert.True(File.Exists(Path.Combine(Images, "same.jpg")));
            Assert.False(File.Exists(Path.Combine(Images, "same.png")));
            Assert.Equal(" report ", store.FullContent(3));
            Assert.Equal("Weekly", store.Item(3)?.Title);
            Assert.Equal([3], Search(store, "weekly"));
            var lists = store.Lists();
            Assert.Equal($"3:[{lists[0].Id},{lists[1].Id}];5:[{lists[1].Id}]", Describe(store.Memberships([3, 5])));
            Assert.Equal([5, 3], Ids(InList(store, lists[1])));
            Assert.Equal(3, store.ClipId(ClipBuilder.Hash(ClipKind.Text, "report")));
            Assert.Equal(5, store.ClipId(ClipBuilder.Hash(ClipKind.Text, "standalone")));
            Assert.Equal(6, store.ClipId("legacy-6"));
            Assert.Throws<SqlException>(() => store.Db.Execute(
                "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', 'x', 'x', 'legacy-6', 0, 1)"));
        }

        using var reopened = new ClipStore(DatabasePath, Images);
        Assert.Equal([5, 3, 4, 8, 6], Ids(All(reopened)));
    }

    [Fact]
    public void ADatabaseFromANewerVersionIsOpenedAsIs()
    {
        using (var store = new ClipStore(DatabasePath, Images))
        {
            store.Save(Make.Draft("written by this version"));
            store.Db.Execute("PRAGMA user_version = 99");
        }

        using var reopened = new ClipStore(DatabasePath, Images);
        Assert.Equal(99, reopened.Db.ScalarInt("PRAGMA user_version"));
        Assert.Equal(1, reopened.Count(new ItemQuery()));
    }

    [Fact]
    public void AFreshDatabaseIsCreatedAtTheLatestVersion() =>
        Assert.Equal(ClipStore.SchemaVersion, _space.Store().Db.ScalarInt("PRAGMA user_version"));

    /// <summary>条目级固定(版本 5)已经取消:升级去掉固定列与它的索引,条目、列表与回收区原样可用。</summary>
    [Fact]
    public void UpgradingAVersionFiveDatabaseDropsTheItemPinColumnAndKeepsEverythingElse()
    {
        var saved = new List<long>();
        using (var store = new ClipStore(DatabasePath, Images))
        {
            string[] words = ["first", "second", "third"];
            for (var index = 0; index < words.Length; index++) saved.Add(store.Save(Make.Draft(words[index], date: At(index * 10))));
            store.SetMembership(saved[0], store.CreateList("Saved", ListColor.Blue).Id, isMember: true);
            // 还原成版本 5 的结构,并让最早的一条带着固定时刻
            string[] statements =
            [
                "ALTER TABLE clips ADD COLUMN pinned_at REAL",
                "ALTER TABLE trashed_clips ADD COLUMN pinned_at REAL",
                "CREATE INDEX clips_listing ON clips(pinned_at DESC, date DESC, id DESC)",
                $"UPDATE clips SET pinned_at = {Seconds(Base.ToUnixTimeSeconds() + 100)} WHERE id = {saved[0]}",
                "PRAGMA user_version = 5",
            ];
            foreach (var statement in statements) store.Db.Execute(statement);
        }

        using var upgraded = new ClipStore(DatabasePath, Images);

        List<string> ColumnsOf(string table) => upgraded.Db.Query($"PRAGMA table_info({table})", row => row.Text(1) ?? "");
        Assert.Equal(ClipStore.SchemaVersion, upgraded.Db.ScalarInt("PRAGMA user_version"));
        Assert.Equal(ClipStore.ClipColumns, ColumnsOf("clips"));
        Assert.Equal(ClipStore.ClipColumns, ColumnsOf("trashed_clips"));
        Assert.Equal(0, upgraded.Db.ScalarInt("SELECT COUNT(*) FROM sqlite_master WHERE name = 'clips_listing'"));
        Assert.Equal(Enumerable.Reverse(saved), Ids(All(upgraded)));
        Assert.Equal("second", upgraded.FullContent(saved[1]));
        Assert.Single(upgraded.Memberships([saved[0]]));

        upgraded.MoveToTrash([saved[0]]);
        Assert.Equal([saved[0]], upgraded.RestoreFromTrash());
        Assert.Equal(["ok"], upgraded.Db.Query("PRAGMA integrity_check", row => row.Text(0)));
    }
}
