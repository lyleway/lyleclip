using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LyleClip.TestTarget;

/// <summary>
/// 目标应用收到的激活、焦点、按键与粘贴事件,按时间顺序记录。测试没有得到预期结果时,
/// 靠它说明"按键到底有没有送到、送到时焦点在哪里"。
/// </summary>
internal static class Journal
{
    private static readonly List<string> Entries = [];

    public static string Text => string.Join(" | ", Entries);

    public static void Attach(Window window, TextBox box)
    {
        window.Activated += (_, _) => Add("window activated");
        window.Deactivated += (_, _) => Add("window deactivated");
        box.GotKeyboardFocus += (_, _) => Add("text box got keyboard focus");
        box.LostKeyboardFocus += (_, _) => Add("text box lost keyboard focus");
        box.PreviewKeyDown += (_, e) => Add($"key {(e.Key == Key.System ? e.SystemKey : e.Key)} down, modifiers {Keyboard.Modifiers}");
        DataObject.AddPastingHandler(box, (_, _) => Add("pasting"));
    }

    private static void Add(string entry) => Entries.Add($"{DateTime.UtcNow:mm:ss.fff} {entry}");
}
