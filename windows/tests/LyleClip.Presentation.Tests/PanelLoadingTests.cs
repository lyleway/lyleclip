using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

/// <summary>面板的列表怎样得到内容:分页加载,以及存储变化后的刷新。</summary>
public sealed class PanelLoadingTests
{
    // PanelHarness 的列表按相反顺序展示:["a", "b", "c"] 在界面上是 c、b、a。

    [Fact]
    public void ListLoadsOnePageAtATimeWhileTheFooterCountsEverything()
    {
        using var panel = PanelHarness.Bulk(700);
        var model = panel.Model;
        Assert.Equal(ItemQuery.PageSize, model.Items.Count);
        Assert.Equal(700, model.ItemCount);

        model.LoadMoreIfNeeded(0);
        Assert.Equal(ItemQuery.PageSize, model.Items.Count);

        model.LoadMoreIfNeeded(model.Items.Count - 1);
        Assert.Equal(2 * ItemQuery.PageSize, model.Items.Count);
        model.LoadMoreIfNeeded(model.Items.Count - 1);
        Assert.Equal(700, model.Items.Count);
        model.LoadMoreIfNeeded(model.Items.Count - 1);
        Assert.Equal(700, model.Items.Count);
        Assert.Equal("item 699", model.Items[0].Preview);
        Assert.Equal("item 0", model.Items[^1].Preview);
    }

    [Fact]
    public void MovingTheSelectionNearTheEndLoadsTheNextPageAndKeepsTheSelection()
    {
        using var panel = PanelHarness.Bulk(400);
        panel.Model.MoveSelection(ItemQuery.PageSize - 20);
        Assert.Equal(400, panel.Model.Items.Count);
        Assert.Equal($"item {399 - (ItemQuery.PageSize - 20)}", panel.Model.SelectedItem?.Preview);
    }

    [Fact]
    public void NewQueriesAndNewShowsGoBackToTheFirstPage()
    {
        using var panel = PanelHarness.Bulk(700);
        var model = panel.Model;
        const int LastOfPage = ItemQuery.PageSize - 1;

        model.MoveSelection(LastOfPage);
        Assert.Equal(2 * ItemQuery.PageSize, model.Items.Count);
        model.SearchText = "item";
        Assert.Equal(700, model.ItemCount);
        Assert.Equal(ItemQuery.PageSize, model.Items.Count);

        model.MoveSelection(LastOfPage);
        model.ShowScope(ListScope.All);
        Assert.Equal(ItemQuery.PageSize, model.Items.Count);

        model.MoveSelection(LastOfPage);
        model.PrepareForShow();
        Assert.Equal(ItemQuery.PageSize, model.Items.Count);
    }

    [Fact]
    public void StoreChangesRefreshTheListOnceAtTheNextOpportunity()
    {
        using var panel = PanelHarness.Create("a");

        panel.Store.Save(Make.Draft("b", date: Samples.At(10)));
        panel.Store.Save(Make.Draft("c", date: Samples.At(20)));
        Assert.Equal(["a"], panel.Previews);
        Assert.Single(panel.Posted);

        panel.RunPosted();
        Assert.Equal(["c", "b", "a"], panel.Previews);
        Assert.Empty(panel.Posted);

        panel.Store.Save(Make.Draft("d", date: Samples.At(30)));
        Assert.Single(panel.Posted);
    }

    [Fact]
    public void ADisposedModelStopsFollowingTheStore()
    {
        using var panel = PanelHarness.Create("a");
        panel.Model.Dispose();

        panel.Store.Save(Make.Draft("b", date: Samples.At(10)));

        Assert.Empty(panel.Posted);
    }
}
