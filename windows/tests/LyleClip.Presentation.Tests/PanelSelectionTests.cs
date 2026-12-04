using LyleClip.Core.Clips;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation.Tests;

public sealed class PanelSelectionTests
{
    // PanelHarness 的列表按相反顺序展示:["a", "b", "c", "d"] 在界面上是 d、c、b、a。

    // MARK: - 选择

    [Fact]
    public void ShiftArrowsGrowAndShrinkTheSelectionFromTheCursor()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.MoveSelection(1, extending: true);
        panel.Model.MoveSelection(1, extending: true);
        Assert.Equal(["d", "c", "b"], panel.SelectedPreviews);

        panel.Model.MoveSelection(-1, extending: true);
        Assert.Equal(["d", "c"], panel.SelectedPreviews);
        Assert.Equal("c", panel.Model.SelectedItem?.Preview);
    }

    [Fact]
    public void PlainArrowsCollapseTheSelectionBackToOneItem()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.MoveSelection(2, extending: true);
        panel.Model.MoveSelection(1);
        Assert.Equal(["a"], panel.SelectedPreviews);
        Assert.False(panel.Model.Selection.IsMultiple);
    }

    [Fact]
    public void ControlAndShiftClicksBuildASelection()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.Select(panel.Item("d"));
        panel.Model.ToggleSelection(panel.Item("b"));
        Assert.Equal(["d", "b"], panel.SelectedPreviews);

        panel.Model.ExtendSelection(panel.Item("a"));
        Assert.Equal(["b", "a"], panel.SelectedPreviews);
    }

    [Fact]
    public void ClicksSelectWithoutPastingAndOnlyADoubleClickPastesTheClickedItem()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        panel.Model.SelectAll();

        panel.Model.Click(panel.Item("b"), count: 1);
        Assert.Equal(["b"], panel.SelectedPreviews);
        Assert.Empty(panel.Pasted);

        panel.Model.Click(panel.Item("a"), count: 2);
        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a")], panel.Pasted);
    }

    [Fact]
    public void ModifiedClicksNeverPaste()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        panel.Model.Click(panel.Item("c"), count: 1);
        panel.Model.Click(panel.Item("a"), count: 2, shift: true);
        Assert.Equal(["c", "b", "a"], panel.SelectedPreviews);

        panel.Model.Click(panel.Item("b"), count: 2, control: true);
        Assert.Equal(["c", "a"], panel.SelectedPreviews);
        Assert.Empty(panel.Pasted);
    }

    [Fact]
    public void SelectAllReachesItemsBeyondTheFirstPage()
    {
        using var panel = PanelHarness.Bulk(700);
        Assert.Equal(ItemQuery.PageSize, panel.Model.Items.Count);

        panel.Model.SelectAll();

        Assert.Equal(700, panel.Model.Items.Count);
        Assert.Equal(700, panel.Model.Selection.Count);
        Assert.Equal(700, panel.Model.SelectedItems.Count);
    }

    [Fact]
    public void ChangingTheSearchDropsTheMultiSelection()
    {
        using var panel = PanelHarness.Create("apple", "apricot", "banana");
        panel.Model.SelectAll();
        Assert.Equal(3, panel.Model.Selection.Count);

        panel.Model.SearchText = "ap";

        Assert.False(panel.Model.Selection.IsMultiple);
        Assert.Equal("apricot", panel.Model.SelectedItem?.Preview);
    }

    [Fact]
    public void EscapePeelsOffPreviewThenSelectionThenSearchThenThePanel()
    {
        using var panel = PanelHarness.Create("apple", "apricot", "banana");
        var model = panel.Model;
        model.SearchText = "ap";
        model.SelectAll();
        model.TogglePreview();
        Assert.True(model.IsPreviewing);
        Assert.Equal(2, model.Selection.Count);

        model.HandleEscape();
        Assert.False(model.IsPreviewing);
        Assert.Equal(2, model.Selection.Count);
        model.HandleEscape();
        Assert.False(model.Selection.IsMultiple);
        Assert.Equal("ap", model.SearchText);
        model.HandleEscape();
        Assert.Equal("", model.SearchText);
        Assert.Equal(0, panel.DismissCount);
        model.HandleEscape();
        Assert.Equal(1, panel.DismissCount);
    }

    [Fact]
    public void ContextMenuTargetsFollowTheSelection()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.Select(panel.Item("d"));
        panel.Model.ExtendSelection(panel.Item("c"));

        Assert.Equal(["d", "c"], panel.Model.ContextTargets(panel.Item("c")).Select(item => item.Preview));
        Assert.Equal(["a"], panel.Model.ContextTargets(panel.Item("a")).Select(item => item.Preview));
    }

    [Fact]
    public void SelectionFlagsOnTheRowsFollowTheSelection()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var rows = panel.Model.Lines.SelectMany(line => line.Cells).ToList();
        Assert.Equal([true, false, false], rows.Select(row => row.IsSelected));

        panel.Model.ExtendSelection(panel.Item("a"));
        Assert.Equal([true, true, true], rows.Select(row => row.IsSelected));

        panel.Model.Select(panel.Item("b"));
        Assert.Equal([false, true, false], rows.Select(row => row.IsSelected));
    }

    // MARK: - 粘贴

    [Fact]
    public void PastingSeveralItemsKeepsTheOrderTheyWereCopiedIn()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.SelectAll();
        panel.Model.PasteSelected();
        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a", "b", "c", "d")], panel.Pasted);
    }

    [Fact]
    public void ListModesAreForwardedToThePasteAction()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.SelectAll();
        panel.Model.PasteSelected(PasteMode.List(ListMarker.Numbered));
        panel.Settings.Update(settings => settings with { PlainTextByDefault = true });
        panel.Model.PasteSelected();
        Assert.Equal([PasteMode.List(ListMarker.Numbered), PasteMode.PlainText], panel.Pasted.Select(batch => batch.Mode));
    }

    [Fact]
    public void PastingNothingDoesNotCallTheHost()
    {
        using var panel = PanelHarness.Create();
        panel.Model.PasteSelected();
        panel.Model.Paste([]);
        panel.Model.CopySelected();
        Assert.Empty(panel.Pasted);
        Assert.Empty(panel.Copied);
    }

    [Fact]
    public void CopyUsesTheSameOrderAndDefaultModeButNeverPastes()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        panel.Settings.Update(settings => settings with { PlainTextByDefault = true });
        panel.Model.SelectAll();

        panel.Model.CopySelected();
        panel.Model.Copy([panel.Item("b")], PasteMode.Original);

        Assert.Equal([PastedBatch.Of(PasteMode.PlainText, "a", "b", "c"), PastedBatch.Of(PasteMode.Original, "b")], panel.Copied);
        Assert.Empty(panel.Pasted);
    }

    // MARK: - 删除与撤销

    [Fact]
    public void DeletingTheSelectionTrashesItAndUndoBringsItBack()
    {
        using var panel = PanelHarness.Create("a", "b", "c", "d");
        panel.Model.Select(panel.Item("c"));
        panel.Model.ExtendSelection(panel.Item("b"));

        panel.Model.DeleteSelected();
        Assert.Equal(["d", "a"], panel.Previews);
        Assert.Equal(2, panel.Model.LastDeletedCount);
        Assert.True(panel.Model.CanUndoDelete);
        Assert.Equal("a", panel.Model.SelectedItem?.Preview);

        panel.Model.UndoDelete();
        Assert.Equal(["d", "c", "b", "a"], panel.Previews);
        Assert.Equal(["c", "b"], panel.SelectedPreviews);
        Assert.Equal(0, panel.Model.LastDeletedCount);
        Assert.False(panel.Model.CanUndoDelete);
    }

    [Fact]
    public void UndoWithoutADeletionChangesNothing()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.UndoDelete();
        Assert.Equal(2, panel.Model.Items.Count);
        Assert.Equal(0, panel.Model.LastDeletedCount);
    }

    [Fact]
    public void ShowingThePanelAgainRetiresTheUndoBanner()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.Delete(panel.Item("a"));
        Assert.Equal(1, panel.Model.LastDeletedCount);

        panel.Model.PrepareForShow();

        Assert.Equal(0, panel.Model.LastDeletedCount);
    }

    [Fact]
    public void ClearHistoryAsksForConfirmationBeforeDeletingAnything()
    {
        using var panel = PanelHarness.Create("a", "b");
        Action? proceed = null;
        panel.Model.Actions.ConfirmClearHistory = callback => proceed = callback;

        panel.Model.RequestClearHistory();
        Assert.Equal(2, panel.Model.ItemCount);

        proceed!();
        Assert.Equal(0, panel.Model.ItemCount);
        Assert.Empty(panel.Model.Items);
    }

    [Fact]
    public void ClearHistoryDoesNothingWhenTheHostNeverConfirms()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.RequestClearHistory();
        Assert.Equal(2, panel.Model.ItemCount);
    }

    [Fact]
    public void ClearHistoryAlsoRetiresTheUndoBanner()
    {
        using var panel = PanelHarness.Create("a", "b");
        panel.Model.Delete(panel.Item("a"));
        panel.Model.ClearHistory();
        Assert.Equal(0, panel.Model.LastDeletedCount);
        Assert.False(panel.Model.CanUndoDelete);
    }

    // MARK: - 手写文本与列表

    [Fact]
    public void TextClipsAreSavedAndBlankOnesAreRejected()
    {
        using var panel = PanelHarness.Create("old");
        Assert.True(panel.Model.AddTextClip("hello world"));
        panel.Model.Reload();
        Assert.Equal(["hello world", "old"], panel.Previews);

        Assert.False(panel.Model.AddTextClip("  \n "));
        panel.Model.Reload();
        Assert.Equal(2, panel.Model.Items.Count);
    }

    [Fact]
    public void ListMembershipAppliesToTheWholeBatch()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var list = panel.Store.CreateList("Work", ListColor.Blue);
        ClipItem[] targets = [panel.Item("c"), panel.Item("b")];

        panel.Model.SetMembership(true, targets, list);
        panel.Model.Reload();
        Assert.True(panel.Model.IsMember(targets, list));
        Assert.False(panel.Model.IsMember([panel.Item("a"), .. targets], list));

        panel.Model.SetMembership(false, targets, list);
        panel.Model.Reload();
        Assert.False(panel.Model.IsMember(targets, list));
        Assert.False(panel.Model.IsMember([], list));
    }

    [Fact]
    public void CommonListIdsListsOnlyTheListsThatHoldEveryTarget()
    {
        using var panel = PanelHarness.Create("a", "b");
        var both = panel.Store.CreateList("Both", ListColor.Blue);
        var onlyA = panel.Store.CreateList("OnlyA", ListColor.Green);
        panel.Model.Reload();
        panel.Model.SetMembership(true, [panel.Item("a"), panel.Item("b")], both);
        panel.Model.SetMembership(true, [panel.Item("a")], onlyA);

        Assert.Equal([both.Id], panel.Model.CommonListIds([panel.Item("a"), panel.Item("b")]));
        Assert.Equal([both.Id, onlyA.Id], panel.Model.CommonListIds([panel.Item("a")]).Order());
        Assert.Empty(panel.Model.CommonListIds([]));
    }

    [Fact]
    public void ListsCanBeReorderedFromTheTabBar()
    {
        using var panel = PanelHarness.Create("a");
        var work = panel.Store.CreateList("Work", ListColor.Blue);
        panel.Store.CreateList("Code", ListColor.Purple);
        panel.Model.Reload();
        Assert.False(panel.Model.CanMoveList(work, -1));
        Assert.True(panel.Model.CanMoveList(work, 1));

        panel.Model.MoveList(work, 1);
        panel.Model.Reload();
        Assert.Equal(["Code", "Work"], panel.Model.Lists.Select(list => list.Name));
        Assert.True(panel.Model.CanMoveList(work, -1));
        Assert.False(panel.Model.CanMoveList(work, 1));
    }
}
