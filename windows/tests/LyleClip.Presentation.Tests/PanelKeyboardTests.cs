using LyleClip.Core.Clips;
using static LyleClip.Presentation.KeyModifiers;

namespace LyleClip.Presentation.Tests;

public sealed class PanelKeyboardTests
{
    private static readonly PanelKeyContext SingleColumn = new(1, SearchIsEmpty: true);
    private static readonly PanelKeyContext Grid = new(2, SearchIsEmpty: true);
    private static readonly PanelKeyContext Typing = new(1, SearchIsEmpty: false);

    private static PanelCommand? Key(PanelKey key, KeyModifiers modifiers, PanelKeyContext context) =>
        PanelKeyboard.Command(key, modifiers, context);

    [Fact]
    public void ArrowsMoveByRowsAndShiftExtends()
    {
        Assert.Equal(PanelCommand.Move(1, false), Key(PanelKey.Down, None, SingleColumn));
        Assert.Equal(PanelCommand.Move(-1, false), Key(PanelKey.Up, None, SingleColumn));
        Assert.Equal(PanelCommand.Move(1, true), Key(PanelKey.Down, Shift, SingleColumn));
        Assert.Equal(PanelCommand.Move(-2, true), Key(PanelKey.Up, Shift, Grid));
    }

    [Fact]
    public void LeftAndRightOnlyMoveInGridStyle()
    {
        Assert.Equal(PanelCommand.Move(1, false), Key(PanelKey.Right, None, Grid));
        Assert.Equal(PanelCommand.Move(-1, true), Key(PanelKey.Left, Shift, Grid));
        Assert.Null(Key(PanelKey.Right, None, SingleColumn));
    }

    [Fact]
    public void EnterPastesAndShiftEnterUsesTheOtherMode()
    {
        Assert.Equal(PanelCommand.PasteSelected(alternate: false), Key(PanelKey.Enter, None, Typing));
        Assert.Equal(PanelCommand.PasteSelected(alternate: true), Key(PanelKey.Enter, Shift, Typing));
    }

    [Fact]
    public void SpacePreviewsOnlyWhileTheSearchIsEmpty()
    {
        Assert.Equal(PanelCommand.TogglePreview, Key(PanelKey.Space, None, SingleColumn));
        Assert.Null(Key(PanelKey.Space, None, Typing));
        Assert.Null(Key(PanelKey.Space, Control, SingleColumn));
    }

    [Fact]
    public void DeleteRemovesTheSelectionUnlessItIsEditingTheSearchText()
    {
        Assert.Equal(PanelCommand.DeleteSelected, Key(PanelKey.Delete, None, SingleColumn));
        Assert.Null(Key(PanelKey.Delete, None, Typing));
        Assert.Equal(PanelCommand.DeleteSelected, Key(PanelKey.Delete, Control, Typing));
        Assert.Null(Key(PanelKey.Delete, Control | Shift, Typing));
        Assert.Null(Key(PanelKey.Delete, Shift, SingleColumn));
    }

    [Fact]
    public void ControlTabCyclesLists()
    {
        Assert.Equal(PanelCommand.CycleScope(1), Key(PanelKey.Tab, Control, Typing));
        Assert.Equal(PanelCommand.CycleScope(-1), Key(PanelKey.Tab, Control | Shift, Typing));
        Assert.Null(Key(PanelKey.Tab, None, Typing));
    }

    [Fact]
    public void ControlDigitsQuickPasteOneThroughNine()
    {
        for (var digit = 1; digit <= 9; digit++)
        {
            Assert.Equal(PanelCommand.QuickPaste(digit), Key(PanelKey.D1 + digit - 1, Control, Typing));
        }
        Assert.Null(Key(PanelKey.D1, Control | Shift, Typing));
        Assert.Null(Key(PanelKey.D1, None, Typing));
    }

    [Fact]
    public void ControlLettersMapToPanelActions()
    {
        Assert.Equal(PanelCommand.FocusSearch, Key(PanelKey.F, Control, Typing));
        Assert.Equal(PanelCommand.OpenSettings, Key(PanelKey.Comma, Control, Typing));
        Assert.Equal(PanelCommand.NewTextClip, Key(PanelKey.N, Control, Typing));
        Assert.Equal(PanelCommand.CycleListStyle, Key(PanelKey.L, Control, Typing));
        Assert.Null(Key(PanelKey.L, Control | Shift, Typing));
        Assert.Null(Key(PanelKey.L, None, Typing));
        Assert.Equal(PanelCommand.TogglePin, Key(PanelKey.P, Control, Typing));
        Assert.Null(Key(PanelKey.P, Control | Shift, Typing));
        Assert.Null(Key(PanelKey.P, None, Typing));
    }

    [Fact]
    public void SelectAllCopyAndUndoBelongToTheListOnlyWhenSearchIsEmpty()
    {
        Assert.Equal(PanelCommand.SelectAll, Key(PanelKey.A, Control, SingleColumn));
        Assert.Equal(PanelCommand.CopySelected, Key(PanelKey.C, Control, SingleColumn));
        Assert.Equal(PanelCommand.UndoDelete, Key(PanelKey.Z, Control, SingleColumn));
        Assert.Null(Key(PanelKey.A, Control, Typing));
        Assert.Null(Key(PanelKey.C, Control, Typing));
        Assert.Null(Key(PanelKey.Z, Control, Typing));
        Assert.Null(Key(PanelKey.Z, Control | Shift, SingleColumn));
    }

    [Fact]
    public void EscapeAlwaysClosesOneLayer()
    {
        Assert.Equal(PanelCommand.Escape, Key(PanelKey.Escape, None, Typing));
        Assert.Equal(PanelCommand.Escape, Key(PanelKey.Escape, None, Grid));
    }

    [Fact]
    public void UnrelatedKeysFallThroughToTheSearchField()
    {
        Assert.Null(Key(PanelKey.Other, None, Typing));
        Assert.Null(Key(PanelKey.Other, Control, Typing));
        Assert.Null(Key(PanelKey.Other, Alt, Typing));
        Assert.Null(Key(PanelKey.C, Alt, SingleColumn));
    }
}

public sealed class PanelCommandTests
{
    [Fact]
    public void CommandsRouteToTheModelAndHost()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        var model = panel.Model;
        var newClipRequests = 0;
        model.Actions.NewTextClip = () => newClipRequests++;

        model.Perform(PanelCommand.SelectAll);
        Assert.Equal(3, model.Selection.Count);
        model.Perform(PanelCommand.PasteSelected(alternate: true));
        Assert.Equal([PastedBatch.Of(PasteMode.PlainText, "a", "b", "c")], panel.Pasted);
        model.Perform(PanelCommand.CopySelected);
        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a", "b", "c")], panel.Copied);
        Assert.Single(panel.Pasted);

        model.Perform(PanelCommand.NewTextClip);
        Assert.Equal(1, newClipRequests);

        model.Perform(PanelCommand.DeleteSelected);
        Assert.Empty(model.Items);
        Assert.Equal(3, model.LastDeletedCount);
        model.Perform(PanelCommand.UndoDelete);
        Assert.Equal(3, model.Items.Count);
    }

    [Fact]
    public void ListStyleCommandSwitchesTheStyleTheArrowKeysFollow()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        Assert.Equal(1, panel.Model.Columns);

        panel.Model.Perform(PanelCommand.CycleListStyle);
        panel.Model.Perform(PanelCommand.CycleListStyle);

        Assert.Equal(Core.Settings.ListStyle.Grid, panel.Model.ListStyle);
        Assert.Equal(2, panel.Model.Columns);
    }

    [Fact]
    public void QuickPasteAndMoveUseTheListOrder()
    {
        using var panel = PanelHarness.Create("a", "b", "c");
        panel.Model.Perform(PanelCommand.Move(1, extending: false));
        Assert.Equal("b", panel.Model.SelectedItem?.Preview);

        panel.Model.Perform(PanelCommand.QuickPaste(3));
        Assert.Equal([PastedBatch.Of(PasteMode.Original, "a")], panel.Pasted);
    }

    [Fact]
    public void PinningIsPanelStateThatReshowingAndReloadingLeaveAlone()
    {
        using var panel = PanelHarness.Create("a", "b");
        Assert.False(panel.Model.IsPinned);

        panel.Model.Perform(PanelCommand.TogglePin);
        panel.Model.PrepareForShow();
        panel.Model.SearchText = "a";
        panel.Model.Reload();
        panel.Model.SearchText = "";
        Assert.True(panel.Model.IsPinned);

        panel.Model.Perform(PanelCommand.TogglePin);
        Assert.False(panel.Model.IsPinned);
    }

    [Fact]
    public void EscapeStillLeavesThePanelWhenPinned()
    {
        using var panel = PanelHarness.Create("a");
        panel.Model.TogglePin();

        panel.Model.HandleEscape();

        Assert.Equal(1, panel.DismissCount);
    }

    [Fact]
    public void FocusSearchRaisesTheFocusRequest()
    {
        using var panel = PanelHarness.Create("a");
        var requests = 0;
        panel.Model.SearchFocusRequested += () => requests++;

        panel.Model.Perform(PanelCommand.FocusSearch);

        Assert.Equal(1, requests);
    }
}
