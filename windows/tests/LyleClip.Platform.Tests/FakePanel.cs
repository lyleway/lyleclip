using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LyleClip.Platform.Tests;

/// <summary>产品面板的替身:无边框、置顶、会抢走前台。粘贴流程里它要先收起,焦点才能交还原应用。</summary>
internal sealed class FakePanel : IDisposable
{
    private readonly List<string> _journal = [];
    private readonly TextBox _box = new();
    private readonly Window _window;

    public FakePanel()
    {
        _window = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true,
            Background = Brushes.White,
            Topmost = true,
            ShowInTaskbar = false,
            Width = 300,
            Height = 200,
            Left = 60,
            Top = 360,
            Content = _box,
        };
        _window.Activated += (_, _) => Note("panel activated");
        _window.Deactivated += (_, _) => Note("panel deactivated");
        _box.PreviewKeyDown += (_, e) => Note($"panel got key {(e.Key == Key.System ? e.SystemKey : e.Key)}, modifiers {Keyboard.Modifiers}");
    }

    public nint Handle => new WindowInteropHelper(_window).EnsureHandle();

    public bool IsShown => _window.IsVisible;

    /// <summary>面板自己收到的激活与按键:粘贴落空时,用来判断按键是不是落进了面板。</summary>
    public string Journal => string.Join(" | ", _journal);

    public async Task ShowAsync()
    {
        _window.Show();
        await Desktop.BringToFrontAsync(Handle);
    }

    /// <summary>显示但不激活:前台仍是别的窗口,用来验证"夺取前台"的行为。</summary>
    public void ShowWithoutActivating()
    {
        _window.ShowActivated = false;
        _window.Show();
    }

    public void Hide() => _window.Hide();

    public void Dispose() => _window.Close();

    private void Note(string entry) => _journal.Add($"{DateTime.UtcNow:mm:ss.fff} {entry}");
}
