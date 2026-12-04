using LyleClip.Core.Clips;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

/// <summary>面板模型的选中、粘贴、预览、搜索、删除与列表样式。</summary>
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

    [Fact]
    public void PanelCapturesTheClipboardBeforeListingItems()
    {
        using var panel = PanelHarness.Create("old");
        panel.Model.Actions.CaptureClipboard = () => panel.Store.Save(Make.Draft("fresh"));

        panel.Model.PrepareForShow();

        Assert.Equal(["fresh", "old"], panel.Previews);
        Assert.Equal("fresh", panel.Model.SelectedItem?.Preview);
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
