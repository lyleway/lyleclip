using System.Text;
using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Clipboard;

/// <summary>剪贴板上的一种数据表示,用于剪贴板查看器展示。</summary>
/// <param name="TextPreview">可读的文本预览;二进制格式为 null。</param>
/// <param name="ImagePng">图片格式转成的 PNG;其他格式为 null。</param>
public sealed record ClipboardEntry(string Format, long ByteCount, string? TextPreview, byte[]? ImagePng);

/// <summary>读取剪贴板上全部格式及其内容,帮助用户理解"复制"实际放了什么(以及为什么某些内容被忽略)。</summary>
public static class ClipboardInspector
{
    private const int PreviewChars = 20_000;
    private const long MaxReadBytes = 64_000_000;

    /// <summary>剪贴板每变化一次就加一,用来判断是否需要重新读取;读取它不需要打开剪贴板。</summary>
    public static uint ChangeCount => PInvoke.GetClipboardSequenceNumber();

    /// <summary>阻塞(剪贴板可能被占用),在后台线程调用。读不到(一直被占用)时为空列表。</summary>
    public static IReadOnlyList<ClipboardEntry> Read()
    {
        ClipboardOwnerProbe.WaitUntilResponsive(PInvoke.GetClipboardOwner());
        using var clipboard = ClipboardLock.Open(HWND.Null);
        if (clipboard is null)
        {
            Log.Error("The clipboard stayed locked by another program");
            return [];
        }
        var entries = new List<ClipboardEntry>();
        for (var format = PInvoke.EnumClipboardFormats(0); format != 0; format = PInvoke.EnumClipboardFormats(format))
        {
            entries.Add(Describe(format));
        }
        return entries;
    }

    private static ClipboardEntry Describe(uint format)
    {
        var name = ClipboardFormat.Name(format);
        var size = ClipboardMemory.Size(format);
        if (size is 0 or > MaxReadBytes) return new ClipboardEntry(name, size, null, null);

        if (format == ClipboardFormat.UnicodeText) return new ClipboardEntry(name, size, Truncate(ClipboardMemory.ReadText(MaxReadBytes)), null);
        if (format == ClipboardFormat.Hdrop) return new ClipboardEntry(name, size, string.Join('\n', ClipboardReader.ReadFilesOfOpenClipboard()), null);
        if (IsTextEncoded(format)) return new ClipboardEntry(name, size, Truncate(DecodeBytes(format)), null);
        return new ClipboardEntry(name, size, null, ImageOf(format));
    }

    private static bool IsTextEncoded(uint format) =>
        format is ClipboardFormat.Text or ClipboardFormat.OemText || format == ClipboardFormat.Rtf || format == ClipboardFormat.Html;

    private static string? DecodeBytes(uint format)
    {
        var data = ClipboardMemory.Read(format, MaxReadBytes);
        if (data is null) return null;
        var end = Array.IndexOf(data, (byte)0);
        return Encoding.UTF8.GetString(data, 0, end < 0 ? data.Length : end);
    }

    private static byte[]? ImageOf(uint format)
    {
        if (format == ClipboardFormat.Png) return ClipboardMemory.Read(format, MaxReadBytes) is { } png ? ClipboardImages.TrimPng(png) : null;
        if (format is ClipboardFormat.Dib or ClipboardFormat.DibV5) return ClipboardMemory.Read(format, MaxReadBytes) is { } dib ? ClipboardImages.DibToPng(dib) : null;
        return null;
    }

    private static string? Truncate(string? text) => text is { Length: > PreviewChars } ? text[..PreviewChars] : text;
}
