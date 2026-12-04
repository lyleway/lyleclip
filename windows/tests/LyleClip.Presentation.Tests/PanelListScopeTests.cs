using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

/// <summary>面板所在的列表:列表被删除、改名后的回退,以及在各个列表之间循环切换。</summary>
public sealed class PanelListScopeTests
{
    // PanelHarness 的列表按相反顺序展示:["a", "b", "c"] 在界面上是 c、b、a。

    [Fact]
    public void ListScopeFallsBackToAllWhenTheListIsDeleted()
    {
        using var panel = PanelHarness.Create("a", "b");
        var model = panel.Model;
        var list = panel.Store.CreateList("Work", ListColor.Blue);
        var item = model.Items[0];
        model.SetMembership(true, [item], list);
        model.Reload();
        Assert.True(model.IsMember([item], list));

        model.ShowScope(ListScope.Of(list));
        Assert.Equal([item.Id], model.Items.Select(candidate => candidate.Id));

        model.DeleteList(list);
        model.Reload();
        Assert.Equal(ListScope.All, model.Scope);
        Assert.Equal(2, model.Items.Count);
    }

    [Fact]
    public void ARenamedListReplacesTheStaleScope()
    {
        using var panel = PanelHarness.Create("a");
        var list = panel.Store.CreateList("Work", ListColor.Blue);
        panel.Model.Reload();
        panel.Model.ShowScope(ListScope.Of(list));

        panel.Store.Update(list with { Name = "Office" });
        panel.Model.Reload();

        Assert.Equal("Office", Assert.IsType<ListScope.ListOnly>(panel.Model.Scope).List.Name);
    }

    [Fact]
    public void CycleScopeWalksAllThenEveryListAndWrapsAroundBothWays()
    {
        using var panel = PanelHarness.Create("a");
        var model = panel.Model;
        var work = panel.Store.CreateList("Work", ListColor.Blue);
        var code = panel.Store.CreateList("Code", ListColor.Purple);
        model.Reload();

        List<ListScope> forward = [];
        for (var step = 0; step < 4; step++)
        {
            model.CycleScope(1);
            forward.Add(model.Scope);
        }
        Assert.Equal([ListScope.Of(work), ListScope.Of(code), ListScope.All, ListScope.Of(work)], forward);

        List<ListScope> backward = [];
        for (var step = 0; step < 3; step++)
        {
            model.CycleScope(-1);
            backward.Add(model.Scope);
        }
        Assert.Equal([ListScope.All, ListScope.Of(code), ListScope.Of(work)], backward);
    }

    [Fact]
    public void CycleScopeDoesNothingWithoutLists()
    {
        using var panel = PanelHarness.Create("a");
        panel.Model.CycleScope(1);
        panel.Model.CycleScope(-1);
        Assert.Equal(ListScope.All, panel.Model.Scope);
    }

    [Fact]
    public void CycleScopeReachesSmartListsAndReloadsItsItems()
    {
        using var panel = PanelHarness.Create("a", "b");
        var model = panel.Model;
        var smart = panel.Store.CreateList("Today", ListColor.Green, new SmartListRules { Conditions = [new SmartCondition.CreationDate(DatePeriod.Today)] });
        model.Reload();

        model.CycleScope(1);
        Assert.Equal(ListScope.Of(smart), model.Scope);
        Assert.Empty(model.Items);

        model.CycleScope(1);
        Assert.Equal(ListScope.All, model.Scope);
        Assert.Equal(2, model.Items.Count);
        Assert.NotNull(model.SelectedItem);
    }

    [Fact]
    public void CycleScopeStartsOverFromAllAfterTheCurrentListIsDeleted()
    {
        using var panel = PanelHarness.Create("a");
        var model = panel.Model;
        var work = panel.Store.CreateList("Work", ListColor.Blue);
        var code = panel.Store.CreateList("Code", ListColor.Purple);
        model.Reload();
        model.ShowScope(ListScope.Of(code));

        model.DeleteList(code);
        model.Reload();
        Assert.Equal(ListScope.All, model.Scope);

        model.CycleScope(1);
        Assert.Equal(ListScope.Of(work), model.Scope);
    }
}
