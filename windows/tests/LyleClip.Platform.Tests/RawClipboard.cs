using System.Text;
using LyleClip.Platform.Clipboard;
using Windows.Win32;

namespace LyleClip.Platform.Tests;

/// <summary>
/// 绕过产品的写入逻辑,直接把指定格式放上剪贴板(不带本程序的标记),模拟别的应用的复制结果。
/// 产品的读取逻辑因此可以被独立地检验。
/// </summary>
internal static class RawClipboard
{
    public static void Set(MessageWindow owner, params (uint Format, byte[] Data)[] formats)
    {
        using var clipboard = ClipboardLock.Open(owner.Window) ?? throw new InvalidOperationException("The clipboard is locked");
        Assert.True(PInvoke.EmptyClipboard());
        foreach (var (format, data) in formats) Assert.True(ClipboardMemory.Write(format, data), $"writing format {format}");
    }

    public static void Clear(MessageWindow owner)
    {
        using var clipboard = ClipboardLock.Open(owner.Window) ?? throw new InvalidOperationException("The clipboard is locked");
        Assert.True(PInvoke.EmptyClipboard());
    }

    public static (uint, byte[]) Text(string text) => (ClipboardFormat.UnicodeText, Encoding.Unicode.GetBytes(text + '\0'));

    public static (uint, byte[]) Dword(uint format, int value) => (format, BitConverter.GetBytes(value));

    public static uint Register(string name) => PInvoke.RegisterClipboardFormat(name);
}
