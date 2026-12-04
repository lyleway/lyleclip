namespace LyleClip.Core.Clips;

/// <summary>
/// 把多条文本合并成一段:每条独占一行;列表模式给每条加行首符号,条目内部的换行缩进对齐,
/// 粘贴到 Markdown、备忘录里仍是一个完整的列表项。
/// </summary>
public static class ClipTextJoiner
{
    public static string Join(IReadOnlyList<string> texts, PasteMode mode)
    {
        if (mode.Style != PasteStyle.List) return string.Join('\n', texts);
        return string.Join('\n', texts.Select((text, index) =>
        {
            var prefix = Prefix(mode.Marker, index);
            var indent = new string(' ', prefix.Length);
            var aligned = text.Split('\n').Select((line, offset) => offset == 0 || line.Length == 0 ? line : indent + line);
            return prefix + string.Join('\n', aligned);
        }));
    }

    private static string Prefix(ListMarker marker, int index) => marker switch
    {
        ListMarker.Dash => "- ",
        ListMarker.Star => "* ",
        ListMarker.Numbered => $"{index + 1}. ",
        _ => throw new ArgumentOutOfRangeException(nameof(marker)),
    };
}
