using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

public sealed class ShortcutFieldTests : IDisposable
{
    private const uint VkEscape = 0x1B;
    private const uint VkBack = 0x08;
    private const uint VkF = 0x46;

    private readonly SettingsHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public void FieldsExistForEverySlotInOrder() =>
        Assert.Equal(HotKeySlots.All, _harness.Model.Shortcuts.Select(field => field.Slot));

    [Fact]
    public void OnlyTheOptionalShortcutsCanBeCleared()
    {
        Assert.False(_harness.Field(HotKeySlot.Panel).IsClearable);
        Assert.True(_harness.Field(HotKeySlot.Cursor).IsClearable);
        Assert.True(_harness.Field(HotKeySlot.PasteLatestPlainText).IsClearable);
        Assert.True(_harness.Field(HotKeySlot.Pause).IsClearable);
    }

    [Fact]
    public void ButtonTextShowsTheCurrentComboThenThePromptWhileRecording()
    {
        var field = _harness.Field(HotKeySlot.Pause);
        Assert.Equal("Not Set", field.ButtonText);

        field.IsRecording = true;
        Assert.Equal("Type shortcut…", field.ButtonText);

        field.IsRecording = false;
        Assert.Equal("Not Set", field.ButtonText);
        Assert.Equal(HotKeyDisplay.Format(HotKeySpec.DefaultPanel), _harness.Field(HotKeySlot.Panel).ButtonText);
    }

    [Fact]
    public void AValidComboIsStoredAndEndsRecording()
    {
        var field = _harness.Field(HotKeySlot.Pause);
        field.IsRecording = true;

        var result = field.Capture(VkF, HotKeyModifiers.Control | HotKeyModifiers.Alt);

        Assert.Equal(HotKeyRecording.Accepted, result);
        Assert.Equal(new HotKeySpec(VkF, HotKeyModifiers.Control | HotKeyModifiers.Alt), _harness.Store.Current.PauseHotKey);
        Assert.False(field.IsRecording);
        Assert.Null(field.Message);
    }

    [Fact]
    public void EscapeKeepsTheOldShortcut()
    {
        var field = _harness.Field(HotKeySlot.Panel);
        field.IsRecording = true;

        Assert.Equal(HotKeyRecording.Cancelled, field.Capture(VkEscape, HotKeyModifiers.None));

        Assert.Equal(HotKeySpec.DefaultPanel, _harness.Store.Current.HotKey);
        Assert.False(field.IsRecording);
    }

    [Fact]
    public void BackspaceClearsAnOptionalShortcut()
    {
        _harness.Store.Update(settings => settings with { PauseHotKey = new HotKeySpec(VkF, HotKeyModifiers.Control | HotKeyModifiers.Alt) });
        var field = _harness.Field(HotKeySlot.Pause);
        field.IsRecording = true;

        Assert.Equal(HotKeyRecording.Cleared, field.Capture(VkBack, HotKeyModifiers.None));

        Assert.Null(_harness.Store.Current.PauseHotKey);
        Assert.False(field.IsRecording);
    }

    [Fact]
    public void ARequiredShortcutCannotBeCleared()
    {
        var field = _harness.Field(HotKeySlot.Panel);
        field.IsRecording = true;

        Assert.Equal(HotKeyRecording.Rejected, field.Capture(VkBack, HotKeyModifiers.None));

        Assert.Equal(HotKeySpec.DefaultPanel, _harness.Store.Current.HotKey);
        Assert.True(field.IsRecording);
    }

    [Fact]
    public void AComboWithoutAModifierKeepsWaitingWithoutScolding()
    {
        var field = _harness.Field(HotKeySlot.Pause);
        field.IsRecording = true;

        Assert.Equal(HotKeyRecording.Rejected, field.Capture(VkF, HotKeyModifiers.Shift));

        Assert.True(field.IsRecording);
        Assert.Null(field.Message);
    }

    [Fact]
    public void AComboUsedByAnotherShortcutIsRefusedWithAnExplanation()
    {
        var field = _harness.Field(HotKeySlot.Pause);
        field.IsRecording = true;

        var result = field.Capture(HotKeySpec.DefaultPanel.VirtualKey, HotKeySpec.DefaultPanel.Modifiers);

        Assert.Equal(HotKeyRecording.Rejected, result);
        Assert.Null(_harness.Store.Current.PauseHotKey);
        Assert.Equal($"{HotKeyDisplay.Format(HotKeySpec.DefaultPanel)} is already used by another LyleClip shortcut.", field.Message);
        Assert.True(field.IsRecording);
    }

    [Fact]
    public void StartingANewRecordingForgetsTheEarlierExplanation()
    {
        var field = _harness.Field(HotKeySlot.Pause);
        field.IsRecording = true;
        field.Capture(HotKeySpec.DefaultPanel.VirtualKey, HotKeySpec.DefaultPanel.Modifiers);
        Assert.NotNull(field.Message);

        field.IsRecording = false;
        field.IsRecording = true;

        Assert.Null(field.Message);
    }

    [Fact]
    public void RecordingTheCurrentComboAgainIsNotAConflict()
    {
        var field = _harness.Field(HotKeySlot.Panel);
        field.IsRecording = true;

        Assert.Equal(HotKeyRecording.Accepted, field.Capture(HotKeySpec.DefaultPanel.VirtualKey, HotKeySpec.DefaultPanel.Modifiers));
    }

    [Fact]
    public void ShortcutsTheSystemRefusedAreFlaggedWithAnExplanation()
    {
        _harness.Actions.UnavailableHotKeys = () => new HashSet<HotKeySlot> { HotKeySlot.Panel };

        var flagged = _harness.Field(HotKeySlot.Panel);
        var fine = _harness.Field(HotKeySlot.Pause);

        Assert.True(flagged.IsUnavailable);
        Assert.Equal(
            $"{HotKeyDisplay.Format(HotKeySpec.DefaultPanel)} is used by Windows or another program. Choose a different shortcut in Settings → Shortcuts.",
            flagged.UnavailableMessage);
        Assert.False(fine.IsUnavailable);
        Assert.Null(fine.UnavailableMessage);
    }

    [Fact]
    public void TheFlagFollowsTheHostAfterEachChange()
    {
        HashSet<HotKeySlot> refused = [HotKeySlot.Panel];
        _harness.Actions.UnavailableHotKeys = () => refused;
        var field = _harness.Field(HotKeySlot.Panel);
        Assert.True(field.IsUnavailable);

        // 用户换了一个组合键,宿主重新注册后不再报告它不可用
        refused = [];
        field.IsRecording = true;
        field.Capture(VkF, HotKeyModifiers.Control | HotKeyModifiers.Alt);

        Assert.False(field.IsUnavailable);
        Assert.Null(field.UnavailableMessage);
    }

    [Fact]
    public void RestoringDefaultsResetsEveryShortcut()
    {
        _harness.Store.Update(settings => settings with
        {
            HotKey = new HotKeySpec(VkF, HotKeyModifiers.Control | HotKeyModifiers.Alt),
            CursorHotKey = new HotKeySpec(VkF, HotKeyModifiers.Control | HotKeyModifiers.Win),
            PauseHotKey = new HotKeySpec(VkF, HotKeyModifiers.Win),
            PasteLatestPlainTextHotKey = new HotKeySpec(VkF, HotKeyModifiers.Win | HotKeyModifiers.Alt),
        });

        _harness.Model.RestoreDefaultShortcuts();

        var current = _harness.Store.Current;
        Assert.Equal(HotKeySpec.DefaultPanel, current.HotKey);
        Assert.Null(current.CursorHotKey);
        Assert.Null(current.PasteLatestPlainTextHotKey);
        Assert.Null(current.PauseHotKey);
        Assert.Equal(HotKeyDisplay.Format(HotKeySpec.DefaultPanel), _harness.Field(HotKeySlot.Panel).ButtonText);
    }

    private sealed class Suspension : IDisposable
    {
        public int Suspended { get; private set; }

        public int Resumed { get; private set; }

        public IDisposable Begin()
        {
            Suspended++;
            return new Scope(this);
        }

        private sealed class Scope(Suspension owner) : IDisposable
        {
            public void Dispose() => owner.Resumed++;
        }

        public void Dispose()
        {
        }
    }

    [Fact]
    public void GlobalShortcutsArePausedWhileAnyFieldRecordsAndResumedWhenItEnds()
    {
        var suspension = new Suspension();
        _harness.Actions.SuspendHotKeys = suspension.Begin;
        var panel = _harness.Field(HotKeySlot.Panel);
        var pause = _harness.Field(HotKeySlot.Pause);

        panel.IsRecording = true;
        pause.IsRecording = true;
        Assert.Equal((1, 0), (suspension.Suspended, suspension.Resumed));

        panel.IsRecording = false;
        Assert.Equal((1, 0), (suspension.Suspended, suspension.Resumed));

        pause.IsRecording = false;
        Assert.Equal((1, 1), (suspension.Suspended, suspension.Resumed));
    }

    [Fact]
    public void ClosingTheWindowWhileRecordingResumesGlobalShortcuts()
    {
        var suspension = new Suspension();
        _harness.Actions.SuspendHotKeys = suspension.Begin;
        _harness.Field(HotKeySlot.Panel).IsRecording = true;

        _harness.Model.Dispose();

        Assert.Equal(1, suspension.Resumed);
    }
}
