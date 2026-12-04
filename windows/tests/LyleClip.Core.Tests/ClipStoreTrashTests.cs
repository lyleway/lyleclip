using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreTrashTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    private static bool ImageFileExists(ClipStore store, long id) => File.Exists(store.ImagePath(store.Item(id)!)!);

    [Fact]
    public void MovedItemsLeaveHistoryAndReturnWithOriginalDatesAndLists()
    {
        var store = _space.Store();
        var keep = store.Save(Make.Draft("keep", date: Base));
        var first = store.Save(Make.Draft("first", date: At(10)));
        var second = store.Save(Make.Draft("second", date: At(20)));
        var list = store.CreateList("Work", ListColor.Blue);
        store.SetMembership(first, list.Id, isMember: true);

        store.MoveToTrash([first, second]);
        Assert.Equal([keep], Ids(All(store)));
        Assert.True(store.HasTrash);

        var restored = store.RestoreFromTrash();
        Assert.Equal([second, first], restored);
        Assert.False(store.HasTrash);
        Assert.Equal([second, first, keep], Ids(All(store)));
        Assert.Equal(At(10), store.Item(first)?.Date);
        Assert.Equal($"{first}:[{list.Id}]", Describe(store.Memberships([first, second])));
    }

    [Fact]
    public void ALaterDeletionReplacesTheEarlierTrash()
    {
        var store = _space.Store();
        var first = store.Save(Make.Draft("first"));
        var second = store.Save(Make.Draft("second"));

        store.MoveToTrash([first]);
        store.MoveToTrash([second]);
        Assert.Equal([second], store.RestoreFromTrash());
        Assert.Null(store.Item(first));
    }

    [Fact]
    public void TrashIsEmptiedWhenTheStoreIsReopened()
    {
        var images = _space.ImagesOf("reopen");
        var databasePath = Path.Combine(_space.Directory, "reopen.sqlite");

        using (var store = new ClipStore(databasePath, images))
        {
            var id = store.Save(Make.ImageDraft("deleted-image"));
            store.MoveToTrash([id]);
            Assert.True(store.HasTrash);
        }

        using var reopened = new ClipStore(databasePath, images);
        Assert.False(reopened.HasTrash);
        Assert.Empty(reopened.RestoreFromTrash());
        Assert.Empty(Directory.GetFiles(images));
    }

    [Fact]
    public void ImageFilesStayWhileTrashedAndGoWhenTheTrashIsEmptied()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("photo"));
        var path = store.ImagePath(store.Item(id)!)!;

        store.MoveToTrash([id]);
        Assert.True(File.Exists(path));

        store.EmptyTrash();
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ATrashedImageKeepsItsFileWhenTheSameImageIsCopiedAndPrunedAgain()
    {
        var store = _space.Store();
        var original = store.Save(Make.ImageDraft("same-image"));
        store.MoveToTrash([original]);

        var recopied = store.Save(Make.ImageDraft("same-image"));
        store.Delete(recopied);

        var restored = store.RestoreFromTrash();
        Assert.Equal([original], restored);
        Assert.True(ImageFileExists(store, original));
    }

    [Fact]
    public void RestoringMergesWithAnItemCopiedAgainMeanwhile()
    {
        var store = _space.Store();
        var list = store.CreateList("Snippets", ListColor.Green);
        var original = store.Save(Make.Draft("duplicate"));
        store.SetMembership(original, list.Id, isMember: true);
        store.MoveToTrash([original]);

        var recopied = store.Save(Make.Draft("duplicate"));
        var restored = store.RestoreFromTrash();

        Assert.Equal([recopied], restored);
        Assert.Equal(1, store.Count(new ItemQuery()));
        Assert.Equal($"{recopied}:[{list.Id}]", Describe(store.Memberships([recopied])));
    }

    [Fact]
    public void ListsDeletedWhileTrashedAreNotRecreated()
    {
        var store = _space.Store();
        var list = store.CreateList("Temp", ListColor.Red);
        var id = store.Save(Make.Draft("member"));
        store.SetMembership(id, list.Id, isMember: true);
        store.MoveToTrash([id]);
        store.DeleteList(list.Id);

        Assert.Equal([id], store.RestoreFromTrash());
        Assert.Empty(store.Memberships([id]));
    }

    [Fact]
    public void ClearingHistoryAlsoDiscardsTheTrash()
    {
        var store = _space.Store();
        var id = store.Save(Make.Draft("secret"));
        store.MoveToTrash([id]);

        store.ClearHistory();
        Assert.False(store.HasTrash);
        Assert.Empty(store.RestoreFromTrash());
    }

    /// <summary>备份文件来自外部,库里的图片文件名不可信:只能清理图片目录里的文件,不能借 <c>..</c> 够到别处。</summary>
    [Theory]
    [InlineData("../")]
    [InlineData(@"..\")]
    public void ImageFileNamesFromTheDatabaseCannotReachOutsideTheImagesDirectory(string prefix)
    {
        var store = _space.Store();
        Directory.CreateDirectory(store.ImagesDirectory);
        var sentinel = Path.Combine(Path.GetDirectoryName(store.ImagesDirectory)!, $"lyleclip-sentinel-{Guid.NewGuid():N}.txt");
        File.WriteAllText(sentinel, "keep");
        store.Db.Execute(
            "INSERT INTO trashed_clips(kind, content, search_text, hash, date, byte_size, image_file) VALUES ('image', '', '', 'forged', 0, 1, ?)",
            SqlValue.Text(prefix + Path.GetFileName(sentinel)));

        store.EmptyTrash();

        Assert.True(File.Exists(sentinel));
    }

    [Fact]
    public void TrashingMoreItemsThanOneStatementCanHandleStillRoundTrips()
    {
        var store = _space.Store();
        var all = store.Batch(() => Enumerable.Range(0, 1_200).Select(index => store.Save(Make.Draft($"item {index}", date: At(index)))).ToList());

        store.MoveToTrash(all);
        Assert.Equal(0, store.Count(new ItemQuery()));
        Assert.Equal(1_200, store.RestoreFromTrash().Count);
        Assert.Equal(1_200, store.Count(new ItemQuery()));
    }

    [Fact]
    public void TrashTableMirrorsEveryColumnOfTheClipsTable()
    {
        var store = _space.Store();
        List<string> ColumnsOf(string table) => store.Db.Query($"PRAGMA table_info({table})", row => row.Text(1) ?? "");
        Assert.Equal(ClipStore.ClipColumns, ColumnsOf("clips"));
        Assert.Equal(ClipStore.ClipColumns, ColumnsOf("trashed_clips"));
    }

    [Fact]
    public void BatchedWritesNotifyOnceWhenTheyFinish()
    {
        var store = _space.Store();
        var notifications = 0;
        store.Changed += () => notifications++;

        var saved = store.Batch(() => Enumerable.Range(0, 5).Select(index => store.Save(Make.Draft($"batched {index}"))).ToList());
        Assert.Equal(1, notifications);

        store.MoveToTrash(saved);
        Assert.Equal(2, notifications);
        store.RestoreFromTrash();
        Assert.Equal(3, notifications);
    }

    [Fact]
    public void AFailedBatchRollsBackEveryWrite()
    {
        var store = _space.Store();
        Assert.Throws<InvalidOperationException>(() => store.Batch(() =>
        {
            store.Save(Make.Draft("rolled back"));
            throw new InvalidOperationException("abort");
        }));
        Assert.Equal(0, store.Count(new ItemQuery()));
        // 回滚后事务状态必须干净,后续写入照常
        store.Save(Make.Draft("after"));
        Assert.Equal(1, store.Count(new ItemQuery()));
    }

    [Fact]
    public void BatchesNest()
    {
        var store = _space.Store();
        var notifications = 0;
        store.Changed += () => notifications++;

        store.Batch(() =>
        {
            store.Save(Make.Draft("outer"));
            store.Batch(() => store.Save(Make.Draft("inner")));
        });

        Assert.Equal(2, store.Count(new ItemQuery()));
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void TouchingSeveralItemsKeepsTheirRelativeOrder()
    {
        var store = _space.Store();
        var oldest = store.Save(Make.Draft("oldest", date: Base));
        var middle = store.Save(Make.Draft("middle", date: At(10)));
        var newest = store.Save(Make.Draft("newest", date: At(20)));
        var other = store.Save(Make.Draft("other", date: At(30)));

        // 按粘贴顺序给出:先粘贴 oldest,再粘贴 newest;提前后 newest 仍是最新的一条
        store.Touch([oldest, newest], At(100));
        Assert.Equal([newest, oldest, other, middle], Ids(All(store)));
        Assert.Equal(At(100), store.Item(newest)?.Date);
    }
}
