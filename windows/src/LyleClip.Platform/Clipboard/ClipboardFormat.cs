using Windows.Win32;

namespace LyleClip.Platform.Clipboard;

/// <summary>用到的剪贴板格式:预定义格式是固定数值,其余要按名字向系统注册换取数值。</summary>
internal static class ClipboardFormat
{
    public const uint Text = 1;
    public const uint Bitmap = 2;
    public const uint MetafilePict = 3;
    public const uint OemText = 7;
    public const uint Dib = 8;
    public const uint Palette = 9;
    public const uint UnicodeText = 13;
    public const uint EnhMetafile = 14;
    public const uint Hdrop = 15;
    public const uint DibV5 = 17;

    /// <summary>"持有人自绘"一类格式的数值范围起点;它们的数据不是内存块。</summary>
    private const uint OwnerDisplay = 0x80;

    private const uint DisplayFormatsLast = 0x8E;

    private static readonly Dictionary<uint, string> PredefinedNames = new()
    {
        [1] = "CF_TEXT",
        [2] = "CF_BITMAP",
        [3] = "CF_METAFILEPICT",
        [4] = "CF_SYLK",
        [5] = "CF_DIF",
        [6] = "CF_TIFF",
        [7] = "CF_OEMTEXT",
        [8] = "CF_DIB",
        [9] = "CF_PALETTE",
        [10] = "CF_PENDATA",
        [11] = "CF_RIFF",
        [12] = "CF_WAVE",
        [13] = "CF_UNICODETEXT",
        [14] = "CF_ENHMETAFILE",
        [15] = "CF_HDROP",
        [16] = "CF_LOCALE",
        [17] = "CF_DIBV5",
    };

    public static uint Rtf { get; } = PInvoke.RegisterClipboardFormat("Rich Text Format");

    public static uint Html { get; } = PInvoke.RegisterClipboardFormat("HTML Format");

    public static uint Png { get; } = PInvoke.RegisterClipboardFormat("PNG");

    /// <summary>自己写入剪贴板时附带的标记,采集端据此跳过,避免把"粘贴"再记成一条新历史。</summary>
    public static uint Own { get; } = PInvoke.RegisterClipboardFormat("LyleClip.Internal");

    /// <summary>数值为 0 的 DWORD 表示该内容不该进入剪贴板历史。</summary>
    public static uint HistoryPermission { get; } = PInvoke.RegisterClipboardFormat("CanIncludeInClipboardHistory");

    public static string Name(uint format)
    {
        if (PredefinedNames.TryGetValue(format, out var known)) return known;
        Span<char> buffer = stackalloc char[256];
        var length = PInvoke.GetClipboardFormatName(format, buffer);
        return length > 0 ? new string(buffer[..length]) : $"#{format}";
    }

    /// <summary>数据是全局内存块,可以读取大小与内容。位图、图元文件、调色板和自绘格式的数据是别的句柄,不能当内存块读。</summary>
    public static bool IsMemoryBlock(uint format) =>
        format is not (Bitmap or MetafilePict or Palette or EnhMetafile) && (format < OwnerDisplay || format > DisplayFormatsLast);
}
