using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace LyleClip.Core.Clips;

/// <summary>
/// 剪贴板的 "HTML Format"(CF_HTML):一段带字节偏移头的 UTF-8 文档。
/// 历史里存的是不带头的 HTML 本体(与 macOS 版相同),所以读取时去掉头、写回时按当前内容重新生成偏移。
/// </summary>
public static class CfHtml
{
    private const string StartFragment = "<!--StartFragment-->";
    private const string EndFragment = "<!--EndFragment-->";

    // 偏移固定十位宽:头部长度因此与偏移的数值无关,可以先定头长再填偏移
    private static readonly CompositeFormat HeaderFormat =
        CompositeFormat.Parse("Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n");

    /// <summary>取出 StartHTML 到 EndHTML 之间的文档;头部缺失或偏移越界时为 null。</summary>
    public static byte[]? Decode(ReadOnlySpan<byte> data)
    {
        var start = Offset(data, "StartHTML:"u8);
        var end = Offset(data, "EndHTML:"u8);
        if (start is not { } from || end is not { } to || from < 0 || to > data.Length || from >= to) return null;
        return data[from..to].ToArray();
    }

    public static byte[] Encode(byte[] html)
    {
        var document = Encoding.UTF8.GetString(html);
        if (!document.Contains(StartFragment, StringComparison.Ordinal) || !document.Contains(EndFragment, StringComparison.Ordinal))
        {
            document = $"<html><body>{StartFragment}{document}{EndFragment}</body></html>";
        }

        var headerLength = Encoding.UTF8.GetByteCount(string.Format(CultureInfo.InvariantCulture, HeaderFormat, 0, 0, 0, 0));
        var startFragment = document.IndexOf(StartFragment, StringComparison.Ordinal) + StartFragment.Length;
        var endFragment = document.IndexOf(EndFragment, StringComparison.Ordinal);
        var body = Encoding.UTF8.GetBytes(document);
        var header = Encoding.UTF8.GetBytes(string.Format(
            CultureInfo.InvariantCulture,
            HeaderFormat,
            headerLength,
            headerLength + body.Length,
            headerLength + Encoding.UTF8.GetByteCount(document.AsSpan(0, startFragment)),
            headerLength + Encoding.UTF8.GetByteCount(document.AsSpan(0, endFragment))));

        // 末尾的 NUL 是约定:读取方按它判断数据结束
        return [.. header, .. body, 0];
    }

    private static int? Offset(ReadOnlySpan<byte> data, ReadOnlySpan<byte> key)
    {
        var index = data.IndexOf(key);
        if (index < 0) return null;
        var digits = data[(index + key.Length)..];
        var length = 0;
        while (length < digits.Length && digits[length] is >= (byte)'0' and <= (byte)'9') length++;
        return Utf8Parser.TryParse(digits[..length], out int value, out _) ? value : null;
    }
}
