using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Panel;
using LyleClip.App.Preview;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.DesktopKit;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 用真实的键盘与鼠标操作显示在桌面上的面板:按键、点击、输入文字、右键菜单、固定与失焦收起。
/// 断言的是用户看得到的结果(选中了哪一条、粘贴了什么、窗口还在不在)。
/// </summary>
public class PanelInteractionTests
{
    [Fact]
    public Task ArrowKeysMoveTheSelectionAndEnterPastesIt() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var model = harness.Model;
        Assert.Equal(model.Items[0].Id, model.SelectedId);

        Desktop.Chord(VirtualKey.Down);
        await UiThread.WaitUntilAsync(() => model.SelectedId == model.Items[1].Id, "the selection to move down");
        Desktop.Chord(VirtualKey.Enter);
        await UiThread.WaitUntilAsync(() => harness.Pasted.Count == 1, "the clip to be pasted");

        var (items, mode) = harness.Pasted.Single();
        Assert.Equal(model.Items[1].Id, items.Single().Id);
        Assert.Equal(PasteMode.Original, mode);
    });

    [Fact]
    public Task ShiftEnterPastesWithTheOtherMode() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        Desktop.Chord(VirtualKey.Shift, VirtualKey.Enter);
        await UiThread.WaitUntilAsync(() => harness.Pasted.Count == 1, "the clip to be pasted");

        Assert.Equal(PasteMode.PlainText, harness.Pasted.Single().Mode);
    });

    [Fact]
    public Task NumberShortcutsPasteTheClipAtThatPosition() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        Desktop.Chord(VirtualKey.Control, VirtualKey.D2);
        await UiThread.WaitUntilAsync(() => harness.Pasted.Count == 1, "the second clip to be pasted");

        Assert.Equal(harness.Model.Items[1].Id, harness.Pasted.Single().Items.Single().Id);
    });

    [Fact]
    public Task GridNavigationMovesByColumnsAndByOne() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync(ListStyle.Grid);
        var model = harness.Model;
        long?[] expected = [model.Items[2].Id, model.Items[3].Id, model.Items[2].Id, model.Items[0].Id];
        VirtualKey[] keys = [VirtualKey.Down, VirtualKey.Right, VirtualKey.Left, VirtualKey.Up];

        for (var step = 0; step < keys.Length; step++)
        {
            Desktop.Chord(keys[step]);
            await UiThread.WaitUntilAsync(() => model.SelectedId == expected[step], $"step {step + 1} ({keys[step]}) to move the selection");
        }
    });

    [Fact]
    public Task SpaceShowsThePreviewAndEscapeLeavesOneLayerAtATime() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var bubble = Application.Current.Windows.OfType<PreviewWindow>().Single();

        Desktop.Chord(VirtualKey.Space);
        await UiThread.WaitUntilAsync(() => bubble.IsVisible, "the preview bubble to appear");

        Desktop.Chord(VirtualKey.Escape);
        await UiThread.WaitUntilAsync(() => !bubble.IsVisible, "the preview bubble to close");
        Assert.True(harness.Panel.IsVisible, "the first Escape must only close the preview");

        Desktop.Chord(VirtualKey.Escape);
        await UiThread.WaitUntilAsync(() => !harness.Panel.IsVisible, "the panel to close on the second Escape");
    });

    [Fact]
    public Task TypingFiltersTheListAndEscapeClearsTheSearch() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var model = harness.Model;
        var total = model.Items.Count;

        Desktop.Type("hello@example");
        await UiThread.WaitUntilAsync(() => model.Items.Count == 1, "the list to be filtered down to the one match");
        Assert.Equal("hello@example.com", model.Items.Single().Preview);

        Desktop.Chord(VirtualKey.Escape);
        await UiThread.WaitUntilAsync(() => model.SearchText.Length == 0 && model.Items.Count == total, "Escape to clear the search");
        Assert.True(harness.Panel.IsVisible, "clearing the search must keep the panel open");
    });

    [Fact]
    public Task SpaceIsTextOnceTheSearchBoxHasWords() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        Desktop.Type("hello");
        await UiThread.WaitUntilAsync(() => harness.Model.SearchText == "hello", "the typed text to reach the search box");
        Desktop.Chord(VirtualKey.Space);
        await UiThread.WaitUntilAsync(() => harness.Model.SearchText == "hello ", "the space to be typed into the search box");

        Assert.False(harness.Model.IsPreviewing, "Space must not toggle the preview while searching");
    });

    [Fact]
    public Task ClickSelectsAndDoubleClickPastes() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var model = harness.Model;
        var (x, y) = Ui.CenterOnScreen(harness.CardOf(2));
        var window = harness.Panel.Window;
        var clock = Stopwatch.StartNew();
        List<string> events = [];
        window.PreviewMouseLeftButtonDown += (_, e) => events.Add($"down x{e.ClickCount} at {clock.ElapsedMilliseconds} ms on {e.OriginalSource.GetType().Name}");
        window.PreviewMouseLeftButtonUp += (_, e) => events.Add($"up x{e.ClickCount} at {clock.ElapsedMilliseconds} ms");
        window.Deactivated += (_, _) => events.Add($"deactivated at {clock.ElapsedMilliseconds} ms");
        window.IsVisibleChanged += (_, e) => events.Add($"visible={e.NewValue} at {clock.ElapsedMilliseconds} ms");

        Pointer.Click(x, y);
        await UiThread.WaitUntilAsync(() => model.SelectedId == model.Items[2].Id, "the clicked card to be selected");
        Assert.Empty(harness.Pasted);

        await Pointer.WaitOutDoubleClickAsync();
        events.Add($"double click starts at {clock.ElapsedMilliseconds} ms");
        Pointer.Click(x, y);
        await Task.Delay(80);
        events.Add($"before the second click the window under the pointer is [{Desktop.Describe(Pointer.WindowAt(x, y))}], the panel is [{Desktop.Describe(window.Handle)}], capture={System.Windows.Input.Mouse.Captured?.GetType().Name}");
        Pointer.Click(x, y);
        events.Add($"second click sent at {clock.ElapsedMilliseconds} ms");
        await UiThread.WaitUntilAsync(() => harness.Pasted.Count > 0, () => $"the double-clicked clip to be pasted (events: {string.Join("; ", events)})");
        await UiThread.AssertStaysAsync(() => harness.Pasted.Count > 1, "a double click must paste exactly once");
        Assert.Equal(model.Items[2].Id, harness.Pasted.Single().Items.Single().Id);
    });

    [Fact]
    public Task RightClickOpensTheMenuAndDeleteRemovesTheClip() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var model = harness.Model;
        var card = harness.CardOf(1);
        var (id, total) = (model.Items[1].Id, model.Items.Count);
        var (x, y) = Ui.CenterOnScreen(card);

        Pointer.Click(x, y, right: true);
        await UiThread.WaitUntilAsync(() => card.ContextMenu is { IsOpen: true }, "the context menu to open");

        var entries = card.ContextMenu!.Items.OfType<MenuItem>().ToList();
        string[] headers = [.. entries.Select(entry => entry.Header as string ?? "")];
        Assert.Contains(Strings.ItemPaste, headers);
        Assert.Contains(Strings.ItemCopy, headers);
        Assert.Contains(Strings.ItemDelete, headers);

        await Ui.ClickAsync(entries.Single(entry => entry.Header as string == Strings.ItemDelete));
        await UiThread.WaitUntilAsync(() => model.Items.Count == total - 1 && model.Items.All(item => item.Id != id), "the clip to be deleted");
        Assert.True(model.CanUndoDelete);
    });

    [Theory]
    [InlineData(ListStyle.Compact)]
    [InlineData(ListStyle.Grid)]
    [InlineData(ListStyle.Cards)]
    public Task StyleButtonsSwitchTheLayout(ListStyle style) => Wpf.RunAsync(async () =>
    {
        // 从与目标不同的样式开始,切换才看得出效果
        using var harness = await PanelHarness.OpenAsync(style == ListStyle.Compact ? ListStyle.Cards : ListStyle.Compact);

        await Ui.ClickAsync(harness.Panel.Window.Named(UiText.ListStyleName(style)));

        Assert.Equal(style, harness.Scenario.Settings.Current.ListStyle);
        Assert.Equal(style == ListStyle.Grid ? 2 : 1, harness.Model.Columns);
        Assert.NotEmpty(harness.Panel.Window.List.Descendants<ClipCard>());
    });

    [Fact]
    public Task CtrlLCyclesTheListStyle() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        Desktop.Chord(VirtualKey.Control, VirtualKey.L);
        await UiThread.WaitUntilAsync(() => harness.Scenario.Settings.Current.ListStyle == ListStyle.Compact, "the list style to change");
    });

    [Fact]
    public Task ListTabsFilterTheClipsAndCtrlTabCyclesThem() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();
        var model = harness.Model;
        var work = harness.Scenario.Store.CreateList("Work", ListColor.Blue);
        model.AddToList(model.Items[0].Id, work);
        model.AddToList(model.Items[1].Id, work);
        model.Reload();
        await Wpf.IdleAsync();

        await Ui.ClickAsync(harness.Panel.Window.Named("Work"));
        Assert.Equal(2, model.Items.Count);

        Desktop.Chord(VirtualKey.Control, VirtualKey.Tab);
        await UiThread.WaitUntilAsync(() => model.Scope == ListScope.All, "Ctrl+Tab to wrap around to all clips");
        Assert.True(model.Items.Count > 2);
    });

    [Fact]
    public Task TheSettingsButtonOpensSettings() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        await Ui.ClickAsync(harness.Panel.Window.Header.SettingsButton);

        Assert.Equal(1, harness.SettingsOpened);
    });

    [Fact]
    public Task AnUnpinnedPanelClosesWhenAnotherWindowTakesTheFocus() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        await Ui.TakeFocusAwayAsync();

        await UiThread.WaitUntilAsync(() => !harness.Panel.IsVisible, "the panel to close once it lost the focus");
    });

    [Fact]
    public Task APinnedPanelStaysWhenAnotherWindowTakesTheFocus() => Wpf.RunAsync(async () =>
    {
        using var harness = await PanelHarness.OpenAsync();

        Desktop.Chord(VirtualKey.Control, VirtualKey.P);
        await UiThread.WaitUntilAsync(() => harness.Model.IsPinned, "Ctrl+P to pin the panel");
        await Ui.TakeFocusAwayAsync();

        await UiThread.AssertStaysAsync(() => !harness.Panel.IsVisible, "a pinned panel must stay on screen");
    });
}
