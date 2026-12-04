using LyleClip.Platform.Clipboard;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

/// <summary>失败时需要知道剪贴板上实际放着什么:各格式的大小,位图格式再加上头部字节。</summary>
internal static class ClipboardDiagnostics
{
    private const int HeadBytes = 140;

    public static string DescribeFormats()
    {
        using var clipboard = ClipboardLock.Open(HWND.Null) ?? throw new InvalidOperationException("The clipboard is locked");
        List<string> parts = [];
        for (var format = PInvoke.EnumClipboardFormats(0); format != 0; format = PInvoke.EnumClipboardFormats(format))
        {
            var description = $"{ClipboardFormat.Name(format)}: size={ClipboardMemory.Size(format)}";
            if (format is ClipboardFormat.Dib or ClipboardFormat.DibV5 && ClipboardMemory.Read(format, 1 << 20) is { } data)
            {
                description += $" head={Convert.ToHexString(data.AsSpan(0, Math.Min(HeadBytes, data.Length)))} tail={Convert.ToHexString(data.AsSpan(Math.Max(0, data.Length - 64)))}";
            }
            parts.Add(description);
        }
        return string.Join(" | ", parts);
    }
}
