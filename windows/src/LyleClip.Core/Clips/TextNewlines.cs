namespace LyleClip.Core.Clips;

/// <summary>
/// 历史里的文本统一用 LF 换行(与 macOS 版一致,同一段文字在两个平台上是同一条);
/// Windows 的剪贴板与大多数应用约定 CRLF,写回时再换成 CRLF。
/// </summary>
public static class TextNewlines
{
    public static string ToStored(string text) => text.Contains('\r') ? text.Replace("\r\n", "\n", StringComparison.Ordinal) : text;

    /// <summary>已经是 CRLF 的换行保持不变,只补上单独的 LF 前面缺的 CR。</summary>
    public static string ToClipboard(string text)
    {
        var missing = 0;
        for (var index = text.IndexOf('\n', StringComparison.Ordinal); index >= 0; index = text.IndexOf('\n', index + 1))
        {
            if (index == 0 || text[index - 1] != '\r') missing++;
        }
        if (missing == 0) return text;

        return string.Create(text.Length + missing, text, static (target, source) =>
        {
            var written = 0;
            for (var index = 0; index < source.Length; index++)
            {
                if (source[index] == '\n' && (index == 0 || source[index - 1] != '\r')) target[written++] = '\r';
                target[written++] = source[index];
            }
        });
    }
}
