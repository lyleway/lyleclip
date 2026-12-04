using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation.Tests;

public sealed class PanelViewModelTests
{
    // PanelHarness 的列表按相反顺序展示:["a", "b", "c"] 在界面上是 c、b、a。

    [Fact]
    public void SelectionStartsAtNewestAndClampsAtBothEnds()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var model = panel.Model;
        Assert.Equal("c", model.SelectedItem?.Preview);

        model.MoveSelection(-1);
        Assert.Equal("c", model.SelectedItem?.Preview);
        model.MoveSelection(1);
        model.MoveSelection(1);
        model.MoveSelection(1);
        Assert.Equal("a", model.SelectedItem?.Preview);
    }

    [Fact]
    public void GridStyleStepsByRows()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.SetListStyle(ListStyle.Grid);
        Assert.Equal(2, panel.Model.Columns);

        panel.Model.MoveSelection(panel.Model.Columns);
        Assert.Equal("b", panel.Model.SelectedItem?.Preview);
    }

    [Fact]
    public void QuickPasteIsOneBasedAndIgnoresOutOfRange()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.QuickPaste(2);
        panel.Model.QuickPaste(3);
        panel.Model.QuickPaste(0);
        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a")], panel.Pasted);
    }

    [Fact]
    public void PasteModeFollowsSettingAndCanBeOverridden()
    {
        using var panel = PanelHarness.Create("a");
        panel.Model.PasteSelected();
        panel.Settings.Update(settings => settings with { PlainTextByDefault = true });
        panel.Model.PasteSelected();
        panel.Model.PasteSelected(PasteMode.Original);
        Assert.Equal([PasteMode.Original, PasteMode.PlainText, PasteMode.Original], panel.Pasted.Select(batch => batch.Mode));
    }

    [Fact]
    public void TheAlternateModeIsTheOppositeOfTheDefault()
    {
        using var panel = PanelHarness.Create("a");
        Assert.Equal(PasteMode.PlainText, panel.Model.AlternatePasteMode);
        panel.Settings.Update(settings => settings with { PlainTextByDefault = true });
        Assert.Equal(PasteMode.Original, panel.Model.AlternatePasteMode);
    }

    [Fact]
    public void EscapeClosesPreviewThenClearsSearchThenDismisses()
    {
        using var panel = PanelHarness.Create("apple", "banana");
        var model = panel.Model;
        model.SearchText = "ban";
        model.TogglePreview();
        Assert.True(model.IsPreviewing);

        model.HandleEscape();
        Assert.False(model.IsPreviewing);
        Assert.Equal("ban", model.SearchText);
        model.HandleEscape();
        Assert.Equal("", model.SearchText);
        Assert.Equal(0, panel.DismissCount);
        model.HandleEscape();
        Assert.Equal(1, panel.DismissCount);
    }

    [Fact]
    public void ThePreviewCarriesTheWholeText()
    {
        var longText = new string('x', 300_000);
        using var panel = PanelHarness.Create("short", longText);
        var model = panel.Model;
        Assert.Null(model.CurrentPreview());

        model.Select(panel.Item("short"));
        model.TogglePreview();
        Assert.Equal("short", model.CurrentPreview()?.Text);

        model.Select(model.Items.First(item => item.Preview != "short"));
        Assert.Equal(longText, model.CurrentPreview()?.Text);
    }

    /// <summary>预览每次刷新(选中项、卡片位置变化)都会重新取一遍全文,最大的 2 MB 文本也要取得很快。</summary>
    [Fact]
    public void FetchingTheWholeTextOfTheLargestClipIsCheap()
    {
        // 存储上限是 2,000,000 字节:60 万字节的汉字加 140 万字节的英文正好顶满
        var largest = new string('剪', 200_000) + new string('x', 1_400_000);
        using var panel = PanelHarness.Create(largest);
        panel.Model.Select(panel.Model.Items[0]);
        panel.Model.TogglePreview();

        PreviewPayload? payload = null;
        var cost = CpuTime.Of(() => payload = panel.Model.CurrentPreview());

        Assert.Equal(largest, payload?.Text);
        Assert.True(cost < 0.25, $"取 2 MB 全文花了 {cost} 秒");
    }

    [Fact]
    public void AnEmptyListSaysWhyItIsEmpty()
    {
        using var panel = PanelHarness.Create();
        var model = panel.Model;
        Assert.Equal(EmptyListState.NothingCopied, model.EmptyState);

        var manual = panel.Store.CreateList("Work", ListColor.Blue);
        var smart = panel.Store.CreateList("Today", ListColor.Green, new SmartListRules { Conditions = [new SmartCondition.CreationDate(DatePeriod.Today)] });
        model.Reload();
        model.ShowScope(ListScope.Of(manual));
        Assert.Equal(EmptyListState.EmptyList, model.EmptyState);
        model.ShowScope(ListScope.Of(smart));
        Assert.Equal(EmptyListState.NoMatches, model.EmptyState);

        model.SearchText = "zzz";
        Assert.Equal(EmptyListState.NoResults, model.EmptyState);
        model.ShowScope(ListScope.All);
        Assert.Equal(EmptyListState.NoResults, model.EmptyState);
    }

    [Fact]
    public void CopyReportsWhetherTheClipboardWasWritten()
    {
        using var panel = PanelHarness.Create("a");
        var item = panel.Item("a");

        Assert.True(panel.Model.Copy([item]));
        panel.CopySucceeds = false;
        Assert.False(panel.Model.Copy([item]));
        Assert.False(panel.Model.Copy([]));
        Assert.Equal(2, panel.Copied.Count);
    }

    [Fact]
    public void SearchFiltersAndKeepsSelectionValid()
    {
        using var panel = PanelHarness.Create("apple", "banana");
        var model = panel.Model;
        model.SearchText = "apple";
        Assert.Equal(["apple"], panel.Previews);
        Assert.Equal("apple", model.SelectedItem?.Preview);

        model.SearchText = "zzz";
        Assert.Empty(model.Items);
        Assert.Null(model.SelectedId);
        model.TogglePreview();
        Assert.False(model.IsPreviewing);
    }

    [Fact]
    public void DeleteMovesSelectionToTheNeighbour()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var model = panel.Model;
        model.MoveSelection(1);
        var selected = model.SelectedItem!;
        Assert.Equal("b", selected.Preview);

        model.Delete(selected);
        Assert.Equal(["c", "a"], panel.Previews);
        Assert.Equal("a", model.SelectedItem?.Preview);
        Assert.Equal(2, model.ItemCount);
    }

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

    // MARK: - 切换列表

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

    [Fact]
    public void PrepareForShowResetsTransientState()
    {
        using var panel = PanelHarness.Create("a", "b");
        var model = panel.Model;
        var focusRequests = 0;
        model.SearchFocusRequested += () => focusRequests++;
        model.SearchText = "a";
        model.TogglePreview();

        model.PrepareForShow();

        Assert.Equal("", model.SearchText);
        Assert.False(model.IsPreviewing);
        Assert.Equal("b", model.SelectedItem?.Preview);
        Assert.Equal(1, focusRequests);
    }

    [Fact]
    public void CyclingListStyleWrapsAround()
    {
        using var panel = PanelHarness.Create();
        List<ListStyle> seen = [];
        foreach (var _ in Enum.GetValues<ListStyle>())
        {
            panel.Model.CycleListStyle();
            seen.Add(panel.Model.ListStyle);
        }
        Assert.Equal([ListStyle.Compact, ListStyle.Grid, ListStyle.Cards], seen);
    }

    // MARK: - 分页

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

    // MARK: - 唤出面板

    [Fact]
    public void PanelCapturesTheClipboardBeforeListingItems()
    {
        using var panel = PanelHarness.Create("old");
        panel.Model.Actions.CaptureClipboard = () => panel.Store.Save(Make.Draft("fresh"));

        panel.Model.PrepareForShow();

        Assert.Equal(["fresh", "old"], panel.Previews);
        Assert.Equal("fresh", panel.Model.SelectedItem?.Preview);
    }

    // MARK: - 存储变化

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

    [Fact]
    public void ChangingTheListStyleRearrangesTheLinesWithoutTouchingTheItems()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var model = panel.Model;
        Assert.Equal([1, 1, 1], model.Lines.Select(line => line.Cells.Count));
        var changes = new List<string?>();
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        panel.SetListStyle(ListStyle.Grid);

        Assert.Equal([2, 1], model.Lines.Select(line => line.Cells.Count));
        Assert.Equal(["c", "b", "a"], model.Lines.SelectMany(line => line.Cells).Select(row => row.Item.Preview));
        Assert.Contains(nameof(PanelViewModel.Columns), changes);
        Assert.Contains(nameof(PanelViewModel.ListStyle), changes);
    }
}
