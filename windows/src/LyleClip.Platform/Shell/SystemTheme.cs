using System.Runtime.InteropServices;
using LyleClip.Core.Clips;
using Microsoft.Win32;
using Windows.UI.ViewManagement;
using Windows.Win32;

namespace LyleClip.Platform.Shell;

/// <summary>系统的明暗主题与强调色。变化由系统设置广播通知,所以窗口必须是能收到广播的顶层窗口。</summary>
public sealed class SystemTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>主题与强调色变化时,系统设置广播携带的区域名。</summary>
    private const string ColorSetChanged = "ImmersiveColorSet";

    private readonly UISettings _settings = new();

    public SystemTheme(MessageWindow broadcastWindow)
    {
        Accent = ReadAccent();
        broadcastWindow.Subscribe(PInvoke.WM_SETTINGCHANGE, OnSettingChange);
    }

    /// <summary>"应用模式"为深色:用户在设置里为应用选的主题,与任务栏的主题可以不同。</summary>
    public bool IsDark { get; private set; } = ReadIsDark();

    public RgbaColor Accent { get; private set; }

    /// <summary>主题或强调色变化之后触发,此时 <see cref="IsDark"/> 与 <see cref="Accent"/> 已更新。</summary>
    public event Action? Changed;

    public static bool ReadIsDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    private RgbaColor ReadAccent()
    {
        var color = _settings.GetColorValue(UIColorType.Accent);
        return new RgbaColor(color.R / 255.0, color.G / 255.0, color.B / 255.0);
    }

    private bool OnSettingChange(nuint wParam, nint lParam)
    {
        if (Marshal.PtrToStringUni(lParam) != ColorSetChanged) return false;
        IsDark = ReadIsDark();
        Accent = ReadAccent();
        Changed?.Invoke();
        return false;
    }
}
