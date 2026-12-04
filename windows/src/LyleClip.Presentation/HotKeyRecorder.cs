using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

public enum HotKeyRecording
{
    /// <summary>按键不合格(缺修饰键或与别的功能冲突),继续等待下一次按键。</summary>
    Rejected,

    /// <summary>用户放弃录制,保持原快捷键。</summary>
    Cancelled,

    /// <summary>用户清除了可选的快捷键。</summary>
    Cleared,

    /// <summary>录到了合格的新组合键。</summary>
    Accepted,
}

/// <summary>点击后录制一个组合键的判定规则,与具体的按键事件来源无关。</summary>
public static class HotKeyRecorder
{
    private const uint VkBack = 0x08;
    private const uint VkEscape = 0x1B;
    private const uint VkDelete = 0x2E;

    /// <summary>快捷键必须带这三个修饰键之一,否则会抢占普通打字(单独的 Shift 也不行)。</summary>
    private const HotKeyModifiers Required = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Win;

    /// <param name="current">正在编辑的快捷键;重新录入当前值不算冲突。</param>
    /// <param name="isClearable">可选的快捷键允许录制时按 Backspace / Delete 清除;必需的快捷键始终有值。</param>
    /// <param name="isTaken">组合键已被应用内别的功能占用时返回 true:两个功能共用一个组合键,后注册的会静默失效。</param>
    public static (HotKeyRecording Result, HotKeySpec? Spec) Capture(
        uint virtualKey, HotKeyModifiers modifiers, HotKeySpec? current, bool isClearable, Func<HotKeySpec, bool> isTaken)
    {
        if (virtualKey == VkEscape) return (HotKeyRecording.Cancelled, null);
        if (isClearable && modifiers == HotKeyModifiers.None && virtualKey is VkBack or VkDelete) return (HotKeyRecording.Cleared, null);

        var candidate = new HotKeySpec(virtualKey, modifiers);
        var qualifies = (modifiers & Required) != 0 && (candidate == current || !isTaken(candidate));
        return qualifies ? (HotKeyRecording.Accepted, candidate) : (HotKeyRecording.Rejected, null);
    }
}
