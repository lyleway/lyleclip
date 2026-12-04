namespace LyleClip.Core.Settings;

/// <summary>应用提供的全局快捷键。编号同时是向系统注册时用的标识。</summary>
public enum HotKeySlot
{
    Panel = 1,
    Cursor = 2,
    PasteLatestPlainText = 3,
    Pause = 4,
}

public static class HotKeySlots
{
    public static IReadOnlyList<HotKeySlot> All { get; } = Enum.GetValues<HotKeySlot>();

    /// <summary>唤出面板的两个快捷键始终有值;其余的可以不设置。</summary>
    public static bool IsRequired(this HotKeySlot slot) => slot is HotKeySlot.Panel or HotKeySlot.Cursor;

    public static HotKeySpec? Get(this AppSettings settings, HotKeySlot slot) => slot switch
    {
        HotKeySlot.Panel => settings.HotKey,
        HotKeySlot.Cursor => settings.CursorHotKey,
        HotKeySlot.PasteLatestPlainText => settings.PasteLatestPlainTextHotKey,
        HotKeySlot.Pause => settings.PauseHotKey,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    /// <summary>必需的快捷键不接受 null:清除它没有意义,保持原值。</summary>
    public static AppSettings With(this AppSettings settings, HotKeySlot slot, HotKeySpec? spec) => slot switch
    {
        HotKeySlot.Panel => spec is { } panel ? settings with { HotKey = panel } : settings,
        HotKeySlot.Cursor => spec is { } cursor ? settings with { CursorHotKey = cursor } : settings,
        HotKeySlot.PasteLatestPlainText => settings with { PasteLatestPlainTextHotKey = spec },
        HotKeySlot.Pause => settings with { PauseHotKey = spec },
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    /// <summary>四个快捷键都回到出厂状态:唤出面板的用默认组合,可选的清空。</summary>
    public static AppSettings WithDefaultHotKeys(this AppSettings settings) => settings with
    {
        HotKey = HotKeySpec.DefaultPanel,
        CursorHotKey = HotKeySpec.DefaultCursor,
        PasteLatestPlainTextHotKey = null,
        PauseHotKey = null,
    };
}
