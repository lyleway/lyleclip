using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using LyleClip.Core.Settings;
using LyleClip.Presentation;

namespace LyleClip.App.Controls;

/// <summary>快捷键输入框:点击后录制下一次按下的组合键。是否合格由 <see cref="ShortcutField"/> 判定,这里只把键盘事件翻译给它。</summary>
internal sealed class ShortcutBox : Button
{
    public static readonly DependencyProperty FieldProperty =
        DependencyProperty.Register(nameof(Field), typeof(ShortcutField), typeof(ShortcutBox), new PropertyMetadata(null, OnFieldChanged));

    public ShortcutBox()
    {
        // 隐式样式只按控件的确切类型匹配:派生类拿不到应用里统一的按钮样式(Fluent 主题),会显示成无主题的经典按钮
        SetResourceReference(StyleProperty, typeof(Button));
    }

    public ShortcutField? Field
    {
        get => (ShortcutField?)GetValue(FieldProperty);
        set => SetValue(FieldProperty, value);
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (Field is { } field) field.IsRecording = true;
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (Field is { IsRecording: true } field) field.IsRecording = false;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (Field is not { IsRecording: true } field)
        {
            base.OnPreviewKeyDown(e);
            return;
        }
        // 录制期间所有按键都归录制框:包括 Tab、Space,以及 Alt 组合键(窗口收到的是 Key.System)
        e.Handled = true;
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key,
        };
        if (IsModifier(key)) return;
        field.Capture((uint)KeyInterop.VirtualKeyFromKey(key), ModifiersOf(e.KeyboardDevice.Modifiers));
    }

    private static void OnFieldChanged(DependencyObject box, DependencyPropertyChangedEventArgs e)
    {
        var target = (ShortcutBox)box;
        if (e.NewValue is ShortcutField field) target.SetBinding(ContentProperty, new Binding(nameof(ShortcutField.ButtonText)) { Source = field });
        else target.ClearValue(ContentProperty);
    }

    /// <summary>修饰键本身只是组合键的开头,等用户按下真正的键再判定。</summary>
    private static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static HotKeyModifiers ModifiersOf(ModifierKeys modifiers)
    {
        var result = HotKeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= HotKeyModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= HotKeyModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= HotKeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= HotKeyModifiers.Win;
        return result;
    }
}
