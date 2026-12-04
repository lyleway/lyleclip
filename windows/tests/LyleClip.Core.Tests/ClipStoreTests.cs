using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    [Fact]
    public void ListsNewestFirstAndDeduplicatesByHash()
    {
        var store = _space.Store();
        var first = store.Save(Make.Draft("alpha", date: Base));
        var second = store.Save(Make.Draft("beta", date: At(10)));
        Assert.Equal([second, first], Ids(All(store)));

        var bumped = store.Save(Make.Draft("alpha", date: At(20)));
        Assert.Equal(first, bumped);
        var items = All(store);
        Assert.Equal([first, second], Ids(items));
        Assert.Equal(At(20), items[0].Date);
    }

    [Fact]
    public void SearchesAllTermsCaseInsensitivelyAcrossLanguages()
    {
        var store = _space.Store();
        var swift = store.Save(Make.Draft("Swift Concurrency 笔记"));
        var german = store.Save(Make.Draft("Großer Ärger heute"));
        store.Save(Make.Draft("unrelated"));

        Assert.Equal([swift], Search(store, "swift CONCURRENCY"));
        Assert.Equal([swift], Search(store, "笔记"));
        Assert.Equal([german], Search(store, "ärger"));
        Assert.Equal([german], Search(store, "ÄRGER"));
        Assert.Empty(Search(store, "swift missing"));
        Assert.Equal(3, Search(store, "   ").Count);
    }

    [Fact]
    public void TitlesArePersistedAndSearchable()
    {
        var store = _space.Store();
        var id = store.Save(Make.Draft("Dear [Recipient's Name],"));
        store.SetTitle("  Product sale ", id);
        Assert.Equal("Product sale", store.Item(id)?.Title);
        Assert.Equal([id], Search(store, "product"));

        store.SetTitle("   ", id);
        Assert.Null(store.Item(id)?.Title);
        Assert.Empty(Search(store, "product"));
    }

    [Fact]
    public void EditingTextReclassifiesAndDropsRichData()
    {
        var store = _space.Store();
        var id = store.Save(Make.Draft("plain words") with { Rtf = [1, 2, 3] });

        store.SetText("https://example.com", id);
        Assert.Equal(ClipKind.Link, store.Item(id)!.Kind);
        Assert.Equal("https://example.com", store.FullContent(id));
        Assert.Null(store.RichData(id)?.Rtf);
        Assert.Equal([id], Search(store, "example"));
        Assert.Empty(Search(store, "plain"));
    }

    [Fact]
    public void EditingTheTextOfAnImageDoesNothing()
    {
        var store = _space.Store();
        var id = store.Save(Make.ImageDraft("photo"));
        store.SetText("not allowed", id);
        Assert.Equal(ClipKind.Image, store.Item(id)!.Kind);
        Assert.Equal("", store.FullContent(id));
    }

    [Fact]
    public void PreviewIsTruncatedButFullContentIsComplete()
    {
        var store = _space.Store();
        var long_ = new string('x', ClipStore.PreviewLength + 500);
        var id = store.Save(Make.Draft(long_, ClipKind.Text));
        Assert.Equal(ClipStore.PreviewLength, store.Item(id)!.Preview.Length);
        Assert.Equal(long_.Length, store.FullContent(id)?.Length);
    }

    [Fact]
    public void StoresRichDataAndImagesOnDisk()
    {
        var store = _space.Store();
        var textId = store.Save(Make.Draft("styled") with { Rtf = [7], Html = [8] });
        var rich = store.RichData(textId)!;
        Assert.Equal(new byte[] { 7 }, rich.Rtf);
        Assert.Equal(new byte[] { 8 }, rich.Html);

        byte[] png = [0x89, 0x50, 0x4E, 0x47];
        var imageId = store.Save(new ClipDraft(ClipKind.Image, "", "img-hash", DateTimeOffset.UtcNow) { ImageData = png, ImageExtension = "png" });
        var path = store.ImagePath(store.Item(imageId)!)!;
        Assert.Equal(png, File.ReadAllBytes(path));

        store.Delete(imageId);
        Assert.False(File.Exists(path));
        Assert.Null(store.Item(imageId));
    }

    [Fact]
    public void AnImageWriteLeavesNoPartialFileBehind()
    {
        var store = _space.Store();
        store.Save(Make.ImageDraft("one"));
        var file = Assert.Single(Directory.GetFiles(store.ImagesDirectory));
        Assert.EndsWith(".png", file, StringComparison.Ordinal);
    }

    [Fact]
    public void TrimKeepsListedItemsAndRespectsLimits()
    {
        var store = _space.Store();
        var now = Base;
        var old = store.Save(Make.Draft("old", date: now.AddDays(-40)));
        var kept = store.Save(Make.Draft("kept", date: now.AddDays(-50)));
        var list = store.CreateList("Saved", ListColor.Blue);
        store.SetMembership(kept, list.Id, isMember: true);
        for (var index = 0; index < 5; index++) store.Save(Make.Draft($"recent {index}", date: now.AddSeconds(-index)));

        store.Trim(maxItems: 3, retentionDays: 0, now);
        var afterCount = Ids(All(store)).ToHashSet();
        Assert.Contains(kept, afterCount);
        Assert.DoesNotContain(old, afterCount);
        Assert.Equal(4, afterCount.Count);

        store.Trim(maxItems: 100, retentionDays: 1, now);
        Assert.Equal(afterCount, Ids(All(store)).ToHashSet());
        store.Trim(maxItems: 100, retentionDays: 1, now.AddDays(3));
        Assert.Equal([kept], Ids(All(store)));
    }

    [Fact]
    public void TrimTreatsZeroAsNoLimit()
    {
        var store = _space.Store();
        var now = Base;
        for (var index = 0; index < 5; index++) store.Save(Make.Draft($"clip {index}", date: now.AddDays(-index * 30)));

        store.Trim(maxItems: 0, retentionDays: 0, now);
        Assert.Equal(5, All(store).Count);

        store.Trim(maxItems: 0, retentionDays: 45, now);
        Assert.Equal(["clip 0", "clip 1"], All(store).Select(item => item.Preview));
    }

    [Fact]
    public void NewestClipIdAndCountAfterTrackNewClips()
    {
        var store = _space.Store();
        Assert.Equal(0, store.NewestClipId());

        var first = store.Save(Make.Draft("a"));
        Assert.Equal(first, store.NewestClipId());
        Assert.Equal(0, store.ClipCount(after: first));

        store.Save(Make.Draft("b"));
        store.Save(Make.Draft("c"));
        Assert.Equal(2, store.ClipCount(after: first));
        Assert.Equal(3, store.ClipCount());
    }

    [Fact]
    public void ClearHistoryKeepsListedItems()
    {
        var store = _space.Store();
        var kept = store.Save(Make.Draft("keep me"));
        store.Save(Make.Draft("drop me"));
        var list = store.CreateList("L", ListColor.Pink);
        store.SetMembership(kept, list.Id, isMember: true);
        store.ClearHistory();
        Assert.Equal([kept], Ids(All(store)));
    }

    [Fact]
    public void ListsTrackMembershipAndCascadeOnDelete()
    {
        var store = _space.Store();
        var first = store.Save(Make.Draft("one"));
        var second = store.Save(Make.Draft("two"));
        var list = store.CreateList("Email Template", ListColor.Cyan);

        store.SetMembership(first, list.Id, isMember: true);
        store.SetMembership(first, list.Id, isMember: true);
        Assert.Equal([first], Ids(InList(store, list)));
        Assert.Equal($"{first}:[{list.Id}]", Describe(store.Memberships([first, second])));
        Assert.Equal(1, store.Count(new ItemQuery { Scope = ListScope.Of(list) }));

        var renamed = list with { Name = "Mail", Color = ListColor.Purple };
        store.Update(renamed);
        Assert.Equal([renamed], store.Lists());

        store.SetMembership(first, list.Id, isMember: false);
        Assert.Empty(InList(store, list));

        store.SetMembership(second, list.Id, isMember: true);
        store.DeleteList(list.Id);
        Assert.Empty(store.Lists());
        Assert.Empty(store.Memberships([first, second]));
        Assert.NotNull(store.Item(second));
    }

    [Fact]
    public void ListsKeepTheirTabOrderAndMoveWithinTheEnds()
    {
        var store = _space.Store();
        var a = store.CreateList("A", ListColor.Blue);
        var b = store.CreateList("B", ListColor.Blue);
        var c = store.CreateList("C", ListColor.Blue);

        store.MoveList(c.Id, -1);
        Assert.Equal(["A", "C", "B"], store.Lists().Select(list => list.Name));
        store.MoveList(a.Id, -5);
        Assert.Equal(["A", "C", "B"], store.Lists().Select(list => list.Name));
        store.MoveList(a.Id, 99);
        Assert.Equal(["C", "B", "A"], store.Lists().Select(list => list.Name));
        store.MoveList(12345, 1);
        Assert.Equal(b.Id, store.Lists()[1].Id);
    }

    [Fact]
    public void SourceAppsAreListedByRecency()
    {
        var store = _space.Store();
        store.Save(Make.Draft("a", source: "old.exe", date: Base));
        store.Save(Make.Draft("b", source: "new.exe", date: At(10)));
        store.Save(Make.Draft("c", date: At(20)));
        Assert.Equal(["new.exe", "old.exe"], store.SourceApps().Select(app => app.Id));
    }

    [Fact]
    public void NotifiesOnChangeAfterWrites()
    {
        var store = _space.Store();
        var notifications = 0;
        store.Changed += () => notifications++;
        var id = store.Save(Make.Draft("a"));
        store.SetTitle("t", id);
        store.Delete(id);
        Assert.Equal(3, notifications);
    }

    [Fact]
    public void TouchingDoesNotNotify()
    {
        var store = _space.Store();
        var id = store.Save(Make.Draft("a"));
        var notifications = 0;
        store.Changed += () => notifications++;
        store.Touch([id]);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public void PersistsAcrossReopenOnDisk()
    {
        var directory = Path.Combine(_space.Directory, "用户 数据");
        using (var store = ClipStore.Open(directory))
        {
            var id = store.Save(Make.Draft("persisted"));
            store.SetMembership(id, store.CreateList("L", ListColor.Green).Id, isMember: true);
        }

        using var reopened = ClipStore.Open(directory);
        Assert.Equal(["persisted"], All(reopened).Select(item => item.Preview));
        Assert.Equal(["L"], reopened.Lists().Select(list => list.Name));
    }

    [Fact]
    public void ImagePathsOutsideTheImagesDirectoryAreNeverProduced()
    {
        var store = _space.Store();
        string[] hostile = [@"..\escape.png", "../escape.png", @"C:\Windows\win.ini", "CON", "nul.txt", "a:b.png", ""];
        foreach (var name in hostile)
        {
            var item = new ClipItem(1, ClipKind.Image, "", null, null, null, Base, name, 1);
            Assert.Null(store.ImagePath(item));
        }
        Assert.NotNull(store.ImagePath(new ClipItem(1, ClipKind.Image, "", null, null, null, Base, "0123abcd.png", 1)));
    }

    [Fact]
    public void MembershipsOfManyItemsAreReadInBatchesBeneathTheVariableLimit()
    {
        var store = _space.Store();
        var list = store.CreateList("Work", ListColor.Blue);
        var ids = store.Batch(() => Enumerable.Range(0, 1_200).Select(index => store.Save(Make.Draft($"clip {index}"))).ToList());
        store.SetMembership(ids.Where((_, index) => index % 7 == 0).ToList(), list.Id, isMember: true);

        var memberships = store.Memberships(ids);

        Assert.Equal(ids.Where((_, index) => index % 7 == 0).Order(), memberships.Keys.Order());
        Assert.All(memberships.Values, lists => Assert.Equal([list.Id], lists));
        Assert.Empty(store.Memberships([.. Enumerable.Range(1_000_000, 100_000).Select(value => (long)value)]));
    }
}
