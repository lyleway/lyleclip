using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreDedupeTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    [Fact]
    public void RecopyingWithOtherSurroundingWhitespaceKeepsOneEntryHoldingTheLatestText()
    {
        var store = _space.Store();
        var id = store.Save(Make.Draft("deploy now\n", source: "Terminal", date: Base));
        store.SetTitle("Deploy", id);
        var list = store.CreateList("Work", ListColor.Blue);
        store.SetMembership(id, list.Id, isMember: true);
        var other = store.Save(Make.Draft("unrelated", date: At(10)));

        var again = store.Save(Make.Draft("deploy now", date: At(20)));

        Assert.Equal(id, again);
        Assert.Equal([id, other], Ids(All(store)));
        Assert.Equal("deploy now", store.FullContent(id));
        var item = store.Item(id)!;
        Assert.Equal(At(20), item.Date);
        Assert.Equal("Deploy", item.Title);
        Assert.Equal("Terminal", item.SourceName);
        Assert.Equal(10, item.ByteSize);
        Assert.Equal($"{id}:[{list.Id}]", Describe(store.Memberships([id])));
        Assert.Equal([id], Search(store, "deploy"));
    }

    [Fact]
    public void AVariantCopyBringsItsOwnRichDataButAnIdenticalCopyKeepsTheStoredOne()
    {
        var store = _space.Store();
        var styled = Make.Draft("styled\n") with { Rtf = [1], Html = [2] };
        var id = store.Save(styled);

        store.Save(Make.Draft("styled\n", date: Base));
        var kept = store.RichData(id)!;
        Assert.Equal(new byte[] { 1 }, kept.Rtf);
        Assert.Equal(new byte[] { 2 }, kept.Html);

        store.Save(Make.Draft("styled") with { Rtf = [3] });
        var replaced = store.RichData(id)!;
        Assert.Equal(new byte[] { 3 }, replaced.Rtf);
        Assert.Null(replaced.Html);
    }

    [Fact]
    public void EditingTextIntoAnotherEntrysContentMergesThemKeepingTheEditedEntry()
    {
        var store = _space.Store();
        var existing = store.Save(Make.Draft("final answer", date: At(50)));
        var edited = store.Save(Make.Draft("final answre", date: Base));
        store.SetTitle("Theirs", existing);
        store.SetTitle("Mine", edited);
        var work = store.CreateList("Work", ListColor.Blue);
        var later = store.CreateList("Later", ListColor.Green);
        store.SetMembership(edited, work.Id, isMember: true);
        store.SetMembership(existing, later.Id, isMember: true);

        store.SetText("final answer\n", edited);

        Assert.Equal([edited], Ids(All(store)));
        Assert.Equal("final answer\n", store.FullContent(edited));
        var item = store.Item(edited)!;
        Assert.Equal("Mine", item.Title);
        Assert.Equal(At(50), item.Date);
        Assert.Equal($"{edited}:[{work.Id},{later.Id}]", Describe(store.Memberships([edited])));
        Assert.Equal([edited], Search(store, "answer"));
        Assert.Empty(Search(store, "theirs"));
    }

    [Fact]
    public void EditingTextAdoptsTheMergedEntrysTitleWhenItHasNone()
    {
        var store = _space.Store();
        var existing = store.Save(Make.Draft("final answer"));
        store.SetTitle("Keep me", existing);
        var edited = store.Save(Make.Draft("typo"));

        store.SetText("final answer", edited);

        Assert.Equal("Keep me", store.Item(edited)?.Title);
        Assert.Equal([edited], Search(store, "keep"));
    }

    [Fact]
    public void TheDatabaseItselfRefusesTwoEntriesWithTheSameHash()
    {
        var store = _space.Store();
        var draft = Make.Draft("unique");
        store.Save(draft);

        Assert.Throws<SqlException>(() => store.Db.Execute(
            "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', 'x', 'x', ?, 0, 1)",
            SqlValue.Text(draft.Hash)));
    }
}
