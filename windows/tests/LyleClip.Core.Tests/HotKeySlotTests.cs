using LyleClip.Core.Settings;

namespace LyleClip.Core.Tests;

public sealed class HotKeySlotTests
{
    private static readonly HotKeySpec Custom = new(0x46, HotKeyModifiers.Control | HotKeyModifiers.Alt);

    [Fact]
    public void SlotNumbersAreStable()
    {
        // 编号同时是向系统注册时的标识,改动会让已注册的快捷键对不上
        Assert.Equal([1, 2, 3, 4], HotKeySlots.All.Select(slot => (int)slot));
        Assert.Equal([HotKeySlot.Panel, HotKeySlot.Cursor, HotKeySlot.PasteLatestPlainText, HotKeySlot.Pause], HotKeySlots.All);
    }

    [Fact]
    public void OnlyThePanelShortcutsAreRequired() =>
        Assert.Equal([HotKeySlot.Panel, HotKeySlot.Cursor], HotKeySlots.All.Where(slot => slot.IsRequired()));

    [Fact]
    public void GetReadsTheMatchingSetting()
    {
        var settings = new AppSettings { PauseHotKey = Custom };

        Assert.Equal(HotKeySpec.DefaultPanel, settings.Get(HotKeySlot.Panel));
        Assert.Equal(HotKeySpec.DefaultCursor, settings.Get(HotKeySlot.Cursor));
        Assert.Null(settings.Get(HotKeySlot.PasteLatestPlainText));
        Assert.Equal(Custom, settings.Get(HotKeySlot.Pause));
    }

    [Theory]
    [InlineData(HotKeySlot.Panel)]
    [InlineData(HotKeySlot.Cursor)]
    [InlineData(HotKeySlot.PasteLatestPlainText)]
    [InlineData(HotKeySlot.Pause)]
    public void WithChangesOnlyItsOwnSlot(HotKeySlot slot)
    {
        var before = new AppSettings();
        var after = before.With(slot, Custom);

        Assert.Equal(Custom, after.Get(slot));
        foreach (var other in HotKeySlots.All.Where(other => other != slot)) Assert.Equal(before.Get(other), after.Get(other));
    }

    [Theory]
    [InlineData(HotKeySlot.Panel)]
    [InlineData(HotKeySlot.Cursor)]
    public void ARequiredSlotIgnoresClearing(HotKeySlot slot)
    {
        var settings = new AppSettings();
        Assert.Equal(settings, settings.With(slot, null));
    }

    [Theory]
    [InlineData(HotKeySlot.PasteLatestPlainText)]
    [InlineData(HotKeySlot.Pause)]
    public void AnOptionalSlotCanBeCleared(HotKeySlot slot)
    {
        var settings = new AppSettings().With(slot, Custom);
        Assert.Null(settings.With(slot, null).Get(slot));
    }

    [Fact]
    public void DefaultsRestoreTheRequiredAndClearTheOptional()
    {
        var customised = new AppSettings
        {
            HotKey = Custom,
            CursorHotKey = Custom,
            PasteLatestPlainTextHotKey = Custom,
            PauseHotKey = Custom,
            AutoPaste = false,
        };

        var restored = customised.WithDefaultHotKeys();

        Assert.Equal(HotKeySpec.DefaultPanel, restored.HotKey);
        Assert.Equal(HotKeySpec.DefaultCursor, restored.CursorHotKey);
        Assert.Null(restored.PasteLatestPlainTextHotKey);
        Assert.Null(restored.PauseHotKey);
        Assert.False(restored.AutoPaste);
    }

    [Fact]
    public void UnknownSlotsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings().Get((HotKeySlot)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings().With((HotKeySlot)99, Custom));
    }
}
