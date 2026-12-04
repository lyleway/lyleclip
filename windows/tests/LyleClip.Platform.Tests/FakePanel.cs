using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace LyleClip.Platform.Tests;

/// <summary>产品面板的替身:无边框、置顶、会抢走前台。粘贴流程里它要先收起,焦点才能交还原应用。</summary>
internal sealed class FakePanel : IDisposable
{
    private readonly Window _window = new()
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
        Content = new TextBox(),
    };

    public nint Handle => new WindowInteropHelper(_window).EnsureHandle();

    public bool IsShown => _window.IsVisible;

    public async Task ShowAsync()
    {
        _window.Show();
        await Desktop.BringToFrontAsync(Handle);
    }

    public void Hide() => _window.Hide();

    public void Dispose() => _window.Close();
}
