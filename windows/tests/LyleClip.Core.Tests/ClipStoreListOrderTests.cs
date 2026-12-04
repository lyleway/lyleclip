using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class ClipStoreListOrderTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    /// <summary>三条按时间递增复制的内容,按乱序加入同一个手动列表。</summary>
    private sealed record Fixture(ClipStore Store, ClipList List, long Oldest, long Middle, long Newest)
    {
        public long[] Order() => Ids(InList(Store, List));
    }

    private Fixture MakeFixture()
    {
        var store = _space.Store();
        var oldest = store.Save(Make.Draft("oldest", date: Base));
        var middle = store.Save(Make.Draft("middle", date: At(10)));
        var newest = store.Save(Make.Draft("newest", date: At(20)));
        var list = store.CreateList("Steps", ListColor.Blue);
        foreach (var id in new[] { middle, newest, oldest }) store.SetMembership(id, list.Id, isMember: true);
        return new Fixture(store, list, oldest, middle, newest);
    }

    [Fact]
    public void MembersStartInDateOrderRegardlessOfTheOrderTheyWereAdded()
    {
        var f = MakeFixture();
        Assert.Equal([f.Newest, f.Middle, f.Oldest], f.Order());
    }

    [Fact]
    public void MovingAnItemTakesTheTargetsPlaceAndKeepsTheRestInOrder()
    {
        var f = MakeFixture();

        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);
        Assert.Equal([f.Oldest, f.Newest, f.Middle], f.Order());

        f.Store.MoveListItem(f.Oldest, f.Middle, f.List.Id);
        Assert.Equal([f.Newest, f.Middle, f.Oldest], f.Order());
    }

    [Fact]
    public void MovingWithUnknownOrIdenticalItemsChangesNothing()
    {
        var f = MakeFixture();
        var outsider = f.Store.Save(Make.Draft("outsider"));

        f.Store.MoveListItem(outsider, f.Newest, f.List.Id);
        f.Store.MoveListItem(f.Newest, outsider, f.List.Id);
        f.Store.MoveListItem(f.Middle, f.Middle, f.List.Id);

        Assert.Equal([f.Newest, f.Middle, f.Oldest], f.Order());
    }

    [Fact]
    public void AMoveIsOneChangeNotification()
    {
        var f = MakeFixture();
        var notifications = 0;
        f.Store.Changed += () => notifications++;

        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);

        Assert.Equal(1, notifications);
    }

    [Fact]
    public void ItemsAddedAfterArrangingAppearAboveTheArrangement()
    {
        var f = MakeFixture();
        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);
        var older = f.Store.Save(Make.Draft("older than everything", date: At(-500)));
        var newer = f.Store.Save(Make.Draft("newer than everything", date: At(500)));

        f.Store.SetMembership(older, f.List.Id, isMember: true);
        f.Store.SetMembership(newer, f.List.Id, isMember: true);

        Assert.Equal([newer, older, f.Oldest, f.Newest, f.Middle], f.Order());
    }

    [Fact]
    public void SortingByTimeDiscardsTheManualArrangement()
    {
        var f = MakeFixture();
        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);

        f.Store.SortListByDate(f.List.Id);

        Assert.Equal([f.Newest, f.Middle, f.Oldest], f.Order());
    }

    [Fact]
    public void ArrangingOneListLeavesOtherListsAlone()
    {
        var f = MakeFixture();
        var other = f.Store.CreateList("Other", ListColor.Green);
        foreach (var id in new[] { f.Oldest, f.Newest }) f.Store.SetMembership(id, other.Id, isMember: true);

        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);

        Assert.Equal([f.Newest, f.Oldest], f.Store.ListOrder(other.Id));
    }

    [Fact]
    public void ArrangingNeverChangesAnItemsOwnDate()
    {
        var f = MakeFixture();
        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);
        Assert.Equal(Base, f.Store.Item(f.Oldest)?.Date);
        Assert.Equal([f.Newest, f.Middle, f.Oldest], Ids(All(f.Store)));
    }

    [Fact]
    public void RestoringADeletedItemPutsItBackWhereItWas()
    {
        var f = MakeFixture();
        f.Store.MoveListItem(f.Oldest, f.Newest, f.List.Id);
        Assert.Equal([f.Oldest, f.Newest, f.Middle], f.Order());

        f.Store.MoveToTrash([f.Oldest]);
        Assert.Equal([f.Newest, f.Middle], f.Order());
        f.Store.RestoreFromTrash();

        Assert.Equal([f.Oldest, f.Newest, f.Middle], f.Order());
    }

    [Fact]
    public void SettingAnOrderRenumbersMembersAndSkipsStrangers()
    {
        var f = MakeFixture();

        f.Store.SetListOrder([f.Middle, 9_999, f.Oldest, f.Newest], f.List.Id);

        Assert.Equal([f.Middle, f.Oldest, f.Newest], f.Order());
    }
}
