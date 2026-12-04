using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using LyleClip.App.Controls;
using LyleClip.DesktopKit;

namespace LyleClip.App.Tests;

/// <summary>在界面上"操作"控件、按用户看到的文字找控件。操作走无障碍接口,效果与点击或拨动开关相同。</summary>
internal static class Ui
{
    /// <summary>按下按钮,或拨动开关。控件不可用时与真人一样点不动,测试因此失败。</summary>
    public static async Task ClickAsync(UIElement element)
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(element)
            ?? throw new InvalidOperationException($"{element.GetType().Name} has no automation peer");
        if (peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke) invoke.Invoke();
        else if (peer.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle) toggle.Toggle();
        else throw new InvalidOperationException($"{element.GetType().Name} cannot be clicked");
        await Wpf.IdleAsync();
    }

    public static ButtonBase ButtonLabeled(this DependencyObject root, string text) =>
        root.Descendants<ButtonBase>().Single(button => button.Content as string == text);

    /// <summary>用无障碍名称(没有文字的图标按钮靠它辨认)找按钮。</summary>
    public static Button Named(this DependencyObject root, string name) =>
        root.Descendants<Button>().Single(button => AutomationProperties.GetName(button) == name);

    /// <summary>控件中心的屏幕坐标(物理像素):真实的鼠标输入在这里落点。</summary>
    public static (int X, int Y) CenterOnScreen(FrameworkElement element)
    {
        var center = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
        return ((int)Math.Round(center.X), (int)Math.Round(center.Y));
    }

    public static CheckBox CheckBoxLabeled(this DependencyObject root, string text) =>
        root.Descendants<CheckBox>().Single(box => box.Content as string == text);

    /// <summary>设置页里某一行右侧的下拉框。</summary>
    public static ComboBox ComboOf(this DependencyObject root, string label) =>
        root.Descendants<SettingRow>().Single(row => row.Label == label).Descendants<ComboBox>().Single();

    /// <summary>另一个窗口成了前台窗口,原来的窗口因此失去键盘焦点。</summary>
    public static async Task TakeFocusAwayAsync()
    {
        var other = new Window { Width = 120, Height = 80, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = 20, Top = 20 };
        other.Show();
        await Wpf.IdleAsync();
        await Desktop.BringToFrontAsync(new WindowInteropHelper(other).Handle);
    }

    public static async Task SelectAsync<T>(this ComboBox combo, T value)
    {
        combo.SelectedValue = value;
        await Wpf.IdleAsync();
    }
}
