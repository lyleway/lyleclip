using LyleClip.Core.Settings;
using static LyleClip.Core.Settings.HotKeyModifiers;

namespace LyleClip.Presentation.Tests;

public sealed class HotKeyTests
{
    private const uint VkV = 0x56;
    private static readonly HotKeySpec Current = new(VkV, Win | Alt);

    [Theory]
    [InlineData(0x56u, 8u | 1u, "Win+Alt+V")]
    [InlineData(0x56u, 8u | 2u | 1u, "Win+Ctrl+Alt+V")]
    [InlineData(0x70u, 2u | 4u, "Ctrl+Shift+F1")]
    [InlineData(0x87u, 1u, "Alt+F24")]
    [InlineData(0x20u, 2u, "Ctrl+Space")]
    [InlineData(0x31u, 2u, "Ctrl+1")]
    [InlineData(0x60u, 2u, "Ctrl+Num 0")]
    [InlineData(0xBCu, 2u, "Ctrl+,")]
    [InlineData(0xE9u, 2u, "Ctrl+Key 233")]
    public void TheDisplayListsModifiersBeforeTheKey(uint key, uint modifiers, string expected) =>
        Assert.Equal(expected, HotKeyDisplay.Format(new HotKeySpec(key, (HotKeyModifiers)modifiers)));

    [Fact]
    public void TheDefaultsReadNaturally()
    {
        Assert.Equal("Win+Alt+V", HotKeyDisplay.Format(HotKeySpec.DefaultPanel));
        Assert.Equal("Win+Ctrl+Alt+V", HotKeyDisplay.Format(HotKeySpec.DefaultCursor));
    }

    private static (HotKeyRecording Result, HotKeySpec? Spec) Record(
        uint key, HotKeyModifiers modifiers, bool isClearable = false, Func<HotKeySpec, bool>? isTaken = null) =>
        HotKeyRecorder.Capture(key, modifiers, Current, isClearable, isTaken ?? (_ => false));

    [Fact]
    public void ACombinationWithControlAltOrWinIsAccepted()
    {
        foreach (var modifier in new[] { Control, Alt, Win })
        {
            Assert.Equal((HotKeyRecording.Accepted, new HotKeySpec(0x42, modifier | Shift)), Record(0x42, modifier | Shift));
        }
    }

    [Fact]
    public void WithoutAQualifyingModifierTheKeyIsRejectedBecauseItWouldStealTyping()
    {
        Assert.Equal(HotKeyRecording.Rejected, Record(0x42, None).Result);
        Assert.Equal(HotKeyRecording.Rejected, Record(0x42, Shift).Result);
    }

    [Fact]
    public void ACombinationAlreadyUsedByAnotherFeatureIsRejectedButRerecordingTheCurrentOneIsFine()
    {
        Assert.Equal(HotKeyRecording.Rejected, Record(0x42, Control, isTaken: _ => true).Result);
        Assert.Equal((HotKeyRecording.Accepted, Current), Record(VkV, Win | Alt, isTaken: _ => true));
    }

    [Fact]
    public void EscapeCancelsAndOnlyOptionalShortcutsCanBeCleared()
    {
        Assert.Equal(HotKeyRecording.Cancelled, Record(0x1B, None).Result);
        Assert.Equal(HotKeyRecording.Cancelled, Record(0x1B, Control).Result);
        Assert.Equal(HotKeyRecording.Cleared, Record(0x08, None, isClearable: true).Result);
        Assert.Equal(HotKeyRecording.Cleared, Record(0x2E, None, isClearable: true).Result);
        Assert.Equal(HotKeyRecording.Rejected, Record(0x08, None, isClearable: false).Result);
        Assert.Equal(HotKeyRecording.Accepted, Record(0x08, Control, isClearable: true).Result);
    }
}
