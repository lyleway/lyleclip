namespace LyleClip.Presentation.Tests;

public sealed class ClipSelectionTests
{
    /// <summary>列表顺序:10 在最上面,50 在最下面。</summary>
    private static readonly IReadOnlyList<long> Order = [10, 20, 30, 40, 50];

    private static ClipSelection Selecting(long id)
    {
        var selection = new ClipSelection();
        selection.Select(id);
        return selection;
    }

    [Fact]
    public void SingleSelectionHasACursorButNoMarks()
    {
        var selection = Selecting(20);
        Assert.Equal(20, selection.Cursor);
        Assert.Equal(1, selection.Count);
        Assert.False(selection.IsMultiple);
        Assert.True(selection.Contains(20));
        Assert.False(selection.Contains(10));

        selection.Select(null);
        Assert.Null(selection.Cursor);
        Assert.Equal(0, selection.Count);
        Assert.False(selection.Contains(20));
    }

    [Fact]
    public void TogglingAddsAndRemovesItemsAndFallsBackToASingleSelection()
    {
        var selection = Selecting(20);
        selection.Toggle(40, Order);
        Assert.True(selection.IsMultiple);
        Assert.Equal(2, selection.Count);
        Assert.Equal(40, selection.Cursor);
        Assert.True(selection.Contains(20) && selection.Contains(40));

        selection.Toggle(20, Order);
        Assert.False(selection.IsMultiple);
        Assert.Equal(1, selection.Count);
        Assert.Equal(40, selection.Cursor);
        Assert.True(selection.Contains(40));
        Assert.False(selection.Contains(20));

        selection.Toggle(40, Order);
        Assert.Equal(40, selection.Cursor);
        Assert.Equal(1, selection.Count);
    }

    [Fact]
    public void TogglingWithoutAnyCursorStartsASelection()
    {
        var selection = new ClipSelection();
        selection.Toggle(30, Order);
        Assert.Equal(30, selection.Cursor);
        Assert.Equal(1, selection.Count);
    }

    [Fact]
    public void RemovingTheCursorItemMovesTheCursorToTheTopmostRemainingOne()
    {
        var selection = Selecting(40);
        selection.Toggle(20, Order);
        selection.Toggle(30, Order);

        selection.Toggle(30, Order);

        Assert.Equal([20, 40], selection.Ids(Order));
        Assert.Equal(20, selection.Cursor);
    }

    [Fact]
    public void ExtendingSelectsTheRangeFromTheAnchorInBothDirections()
    {
        var selection = Selecting(30);
        selection.Extend(50, Order);
        Assert.Equal([30, 40, 50], selection.Ids(Order));
        Assert.Equal(50, selection.Cursor);

        selection.Extend(10, Order);
        Assert.Equal([10, 20, 30], selection.Ids(Order));
        Assert.Equal(10, selection.Cursor);
    }

    [Fact]
    public void ExtendingBackTowardsTheAnchorShrinksTheSelection()
    {
        var selection = Selecting(20);
        selection.Extend(40, Order);
        selection.Extend(30, Order);
        Assert.Equal([20, 30], selection.Ids(Order));
        Assert.Equal(30, selection.Cursor);

        selection.Extend(20, Order);
        Assert.Equal([20], selection.Ids(Order));
        Assert.False(selection.IsMultiple);
        Assert.Equal(20, selection.Cursor);
    }

    [Fact]
    public void ExtendingToAnItemThatIsNotListedJustSelectsIt()
    {
        var selection = Selecting(20);
        selection.Extend(99, Order);
        Assert.Equal(99, selection.Cursor);
        Assert.Equal(1, selection.Count);
    }

    [Fact]
    public void SelectAllCoversTheWholeListAndKeepsTheCursor()
    {
        var selection = Selecting(30);
        selection.SelectAll(Order);
        Assert.Equal(5, selection.Count);
        Assert.True(selection.IsMultiple);
        Assert.Equal(30, selection.Cursor);

        var fresh = new ClipSelection();
        fresh.SelectAll(Order);
        Assert.Equal(5, fresh.Count);
        Assert.Equal(10, fresh.Cursor);

        var empty = new ClipSelection();
        empty.SelectAll([]);
        Assert.Equal(0, empty.Count);
        Assert.Null(empty.Cursor);
    }

    [Fact]
    public void SelectedIdsComeBackInListOrder()
    {
        var selection = Selecting(40);
        selection.Toggle(10, Order);
        selection.Toggle(30, Order);
        Assert.Equal([10, 30, 40], selection.Ids(Order));
    }

    [Fact]
    public void SelectingManyPutsTheCursorOnTheFirstListedItem()
    {
        var selection = new ClipSelection();
        selection.SelectMany([40, 20, 99], Order);
        Assert.Equal([20, 40], selection.Ids(Order));
        Assert.Equal(20, selection.Cursor);

        selection.SelectMany([99], Order);
        Assert.Equal([20, 40], selection.Ids(Order));
    }

    [Fact]
    public void ClearingMarksKeepsTheCursor()
    {
        var selection = Selecting(20);
        selection.Extend(40, Order);
        selection.ClearMarks();
        Assert.False(selection.IsMultiple);
        Assert.Equal(40, selection.Cursor);
        Assert.Equal(1, selection.Count);

        selection.Extend(50, Order);
        Assert.Equal([40, 50], selection.Ids(Order));
    }

    [Fact]
    public void PruningDropsMissingItemsAndRehomesTheCursor()
    {
        var selection = Selecting(20);
        selection.Extend(40, Order);

        selection.Prune([10, 20, 30]);
        Assert.Equal([20, 30], selection.Ids([10, 20, 30]));
        Assert.Equal(20, selection.Cursor);

        selection.Prune([10]);
        Assert.Equal(10, selection.Cursor);
        Assert.Equal(1, selection.Count);

        selection.Prune([]);
        Assert.Null(selection.Cursor);
        Assert.Equal(0, selection.Count);
    }

    [Fact]
    public void PruningAFreshSelectionLandsOnTheFirstItem()
    {
        var selection = new ClipSelection();
        selection.Prune(Order);
        Assert.Equal(10, selection.Cursor);
        Assert.Equal(1, selection.Count);
    }

    [Fact]
    public void ExtendingStillWorksFromTheAnchorAfterTheListIsPrunedUnderIt()
    {
        var selection = Selecting(20);
        selection.Prune([10, 30, 40]);
        Assert.Equal(10, selection.Cursor);

        selection.Extend(40, [10, 30, 40]);
        Assert.Equal([10, 30, 40], selection.Ids([10, 30, 40]));
    }
}
