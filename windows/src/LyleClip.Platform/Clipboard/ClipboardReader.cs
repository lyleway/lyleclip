using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace LyleClip.Platform.Clipboard;

/// <summary>
/// 把系统剪贴板读成纯数据快照(来源应用由调用方补充)。会阻塞:剪贴板可能被占用,
/// 延迟渲染的格式要等持有者生成数据,所以只能在后台线程调用,不能占着界面线程。
/// </summary>
internal static class ClipboardReader
{
    // 比采集的大小上限(CaptureLimits)略宽:超出上限的内容读进来也会被丢弃,不如不读
    private const long MaxTextBytes = 8_000_000;
    private const long MaxRichBytes = 2_000_000;

    /// <summary>未压缩位图比它的 PNG 大得多,上限放宽。</summary>
    private const long MaxImageBytes = 128_000_000;

    /// <summary>
    /// 返回 null:剪贴板是空的、一直被别的程序占用,或内容是本程序自己写入的。
    /// 文件 > 文本 > 图片:Excel、网页等会同时提供文本和渲染图,此时文本才是用户想要的,因此有文本时不读图片。
    /// </summary>
    /// <param name="owner">写入剪贴板的窗口;打开剪贴板之前先等它的线程能回应,免得和它互相等待。</param>
    public static ClipboardSnapshot? Read(HWND owner)
    {
        ClipboardOwnerProbe.WaitUntilResponsive(owner);
        using var clipboard = ClipboardLock.Open(HWND.Null);
        if (clipboard is null)
        {
            Log.Error("The clipboard stayed locked by another program");
            return null;
        }
        return ReadOpened();
    }

    private static ClipboardSnapshot? ReadOpened()
    {
        var formats = Enumerate();
        if (formats.Count == 0 || formats.Contains(ClipboardFormat.Own)) return null;

        var names = formats.ConvertAll(ClipboardFormat.Name);
        if (formats.Contains(ClipboardFormat.HistoryPermission) && ClipboardMemory.ReadDword(ClipboardFormat.HistoryPermission) == 0)
        {
            names.Add(ExclusionRules.HistoryDisabledFormat);
        }

        var files = formats.Contains(ClipboardFormat.Hdrop) ? ReadFilesOfOpenClipboard() : [];
        var text = formats.Contains(ClipboardFormat.UnicodeText) ? ClipboardMemory.ReadText(MaxTextBytes) : null;
        var hasRichSource = text is not null;
        var image = text is null && files.Count == 0 ? ReadImage(formats) : null;

        return new ClipboardSnapshot
        {
            Formats = names,
            Text = text is null ? null : TextNewlines.ToStored(text),
            Rtf = hasRichSource && formats.Contains(ClipboardFormat.Rtf) ? TrimNul(ClipboardMemory.Read(ClipboardFormat.Rtf, MaxRichBytes)) : null,
            Html = hasRichSource && formats.Contains(ClipboardFormat.Html) ? DecodeHtml(ClipboardMemory.Read(ClipboardFormat.Html, MaxRichBytes)) : null,
            ImageData = image,
            ImageExtension = image is null ? null : "png",
            FilePaths = files,
        };
    }

    private static List<uint> Enumerate()
    {
        var formats = new List<uint>();
        for (var format = PInvoke.EnumClipboardFormats(0); format != 0; format = PInvoke.EnumClipboardFormats(format))
        {
            formats.Add(format);
        }
        return formats;
    }

    /// <summary>PNG 优先:无损且带透明度,多数截图与浏览器都提供;其次是带透明通道的 DIBv5,最后是普通 DIB。</summary>
    private static byte[]? ReadImage(List<uint> formats)
    {
        if (formats.Contains(ClipboardFormat.Png) && ClipboardMemory.Read(ClipboardFormat.Png, MaxImageBytes) is { } png)
        {
            return ClipboardImages.TrimPng(png);
        }
        foreach (var format in new[] { ClipboardFormat.DibV5, ClipboardFormat.Dib })
        {
            if (formats.Contains(format) && ClipboardMemory.Read(format, MaxImageBytes) is { } dib) return ClipboardImages.DibToPng(dib);
        }
        return null;
    }

    /// <summary>文件列表(CF_HDROP)。要求剪贴板已被调用方打开。</summary>
    internal static unsafe List<string> ReadFilesOfOpenClipboard()
    {
        var handle = PInvoke.GetClipboardData(ClipboardFormat.Hdrop);
        if (handle.IsNull) return [];
        var drop = new HDROP(handle.Value);
        var count = PInvoke.DragQueryFile(drop, uint.MaxValue, []);
        var paths = new List<string>((int)count);
        for (uint index = 0; index < count; index++)
        {
            var length = PInvoke.DragQueryFile(drop, index, []);
            if (length == 0) continue;
            var buffer = new char[length + 1];
            var copied = PInvoke.DragQueryFile(drop, index, buffer);
            if (copied > 0) paths.Add(new string(buffer, 0, (int)copied));
        }
        return paths;
    }

    private static byte[]? DecodeHtml(byte[]? data) => data is null ? null : CfHtml.Decode(data);

    /// <summary>RTF 与 HTML 以 NUL 结尾,内存块里 NUL 之后是填充。</summary>
    private static byte[]? TrimNul(byte[]? data)
    {
        if (data is null) return null;
        var end = Array.IndexOf(data, (byte)0);
        return end < 0 ? data : data[..end];
    }
}
