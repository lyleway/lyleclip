using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

public sealed class PanelReorderTests
{
    /// <summary>手动列表 Steps 含 a、b、c(列表里从上到下是 c、b、a),并已切换到该列表;"other" 不在列表里。</summary>
    private static (PanelHarness Panel, ClipList List) MakeListedModel()
    {
        var panel = PanelHarness.Create("a", "b", "c", "other");
        var list = panel.Store.CreateList("Steps", ListColor.Blue);
        panel.Model.SetMembership(true, [panel.Item("a"), panel.Item("b"), panel.Item("c")], list);
        panel.Model.Reload();
        panel.Model.ShowScope(ListScope.Of(list));
        return (panel, list);
    }

    [Fact]
    public void OnlyManualListsWithoutASearchAcceptReordering()
    {
        var (panel, _) = MakeListedModel();
        using var _ = panel;
        var model = panel.Model;
        Assert.True(model.CanReorderItems);

        model.SearchText = "a";
        Assert.False(model.CanReorderItems);

        model.SearchText = "";
        model.ShowScope(ListScope.All);
        Assert.False(model.CanReorderItems);

        var smart = panel.Store.CreateList("Smart", ListColor.Green, new SmartListRules { Conditions = [new SmartCondition.CreationDate(DatePeriod.Today)] });
        model.Reload();
        model.ShowScope(ListScope.Of(smart));
        Assert.False(model.CanReorderItems);
    }

    [Fact]
    public void DroppingACardOntoAnotherMovesItToThatPosition()
    {
        var (panel, _) = MakeListedModel();
        using var _ = panel;
        Assert.Equal(["c", "b", "a"], panel.Previews);

        panel.Model.Reorder(panel.Item("a").Id, panel.Item("c"));
        panel.Model.Reload();

        Assert.Equal(["a", "c", "b"], panel.Previews);
    }

    [Fact]
    public void ReorderingWhereItIsNotAllowedChangesNothing()
    {
        var (panel, list) = MakeListedModel();
        using var _ = panel;
        panel.Model.ShowScope(ListScope.All);
        panel.Model.Reorder(panel.Item("a").Id, panel.Item("other"));

        panel.Model.ShowScope(ListScope.Of(list));

        Assert.Equal(["c", "b", "a"], panel.Previews);
    }

    [Fact]
    public void PastingFromAnArrangedListFollowsTheListOrder()
    {
        var (panel, _) = MakeListedModel();
        using var _ = panel;
        panel.Model.Reorder(panel.Item("a").Id, panel.Item("c"));
        panel.Model.Reload();

        panel.Model.SelectAll();
        panel.Model.PasteSelected();

        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a", "c", "b")], panel.Pasted);
    }

    [Fact]
    public void SortingByTimePutsTheNewestOnTopAgain()
    {
        var (panel, list) = MakeListedModel();
        using var _ = panel;
        panel.Model.Reorder(panel.Item("a").Id, panel.Item("c"));
        panel.Model.Reload();
        Assert.Equal(["a", "c", "b"], panel.Previews);

        panel.Model.SortListByDate(list);
        panel.Model.Reload();

        Assert.Equal(["c", "b", "a"], panel.Previews);
    }
}
