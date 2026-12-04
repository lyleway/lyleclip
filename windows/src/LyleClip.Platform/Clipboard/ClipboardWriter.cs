using System.Buffers.Binary;
using System.Text;
using LyleClip.Core;
using LyleClip.Core.Clips;
using Windows.Win32;

namespace LyleClip.Platform.Clipboard;

/// <summary>把准备好的内容写进系统剪贴板。每次写入都带本程序的标记,采集端据此跳过,不会把"粘贴"再记成新历史。</summary>
internal sealed class ClipboardWriter(MessageWindow owner)
{
    private const int DropFilesHeaderSize = 20;

    private static readonly byte[] OwnMarker = [1, 0, 0, 0];

    /// <summary>返回是否写入成功。剪贴板长时间被别的程序占着时失败,此时什么也没有改。</summary>
    public bool Write(ClipboardPayload payload)
    {
        using var clipboard = ClipboardLock.Open(owner.Window, attempts: 10, retryDelayMs: 20);
        if (clipboard is null)
        {
            Log.Error("The clipboard stayed locked by another program");
            return false;
        }
        // 清空之后本程序成为剪贴板的持有人
        if (!PInvoke.EmptyClipboard()) return false;

        // 富格式在前:接收方按格式顺序挑选第一个能理解的,最丰富的应当最先被看到
        var written = Set(ClipboardFormat.Html, payload.Html, CfHtml.Encode)
            & Set(ClipboardFormat.Rtf, payload.Rtf, WithNul)
            & Set(ClipboardFormat.UnicodeText, payload.Text, UnicodeText)
            & Set(ClipboardFormat.Png, payload.Png, bytes => bytes)
            & Set(ClipboardFormat.DibV5, payload.DibV5, bytes => bytes)
            & Set(ClipboardFormat.Hdrop, payload.Files.Count == 0 ? null : payload.Files, DropFiles)
            & ClipboardMemory.Write(ClipboardFormat.Own, OwnMarker);
        if (!written) Log.Error("Writing the clipboard failed");
        return written;
    }

    /// <summary>没有这项内容时视为成功;位按位与而不是短路:一项失败不影响其余项继续写。</summary>
    private static bool Set<T>(uint format, T? content, Func<T, byte[]> encode)
        where T : class =>
        content is null || ClipboardMemory.Write(format, encode(content));

    private static byte[] WithNul(byte[] data) => [.. data, 0];

    private static byte[] UnicodeText(string text)
    {
        var windowsText = TextNewlines.ToClipboard(text);
        var bytes = new byte[(windowsText.Length + 1) * sizeof(char)];
        Encoding.Unicode.GetBytes(windowsText, bytes);
        return bytes;
    }

    /// <summary>DROPFILES 头(文件名偏移、宽字符标志)后接以双 NUL 结尾的路径列表。</summary>
    private static byte[] DropFiles(IReadOnlyList<string> paths)
    {
        var list = string.Concat(paths.Select(path => path + '\0')) + '\0';
        var bytes = new byte[DropFilesHeaderSize + list.Length * sizeof(char)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, DropFilesHeaderSize);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 1);
        Encoding.Unicode.GetBytes(list, bytes.AsSpan(DropFilesHeaderSize));
        return bytes;
    }
}
