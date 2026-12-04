using System.Windows;
using System.Windows.Controls;

namespace LyleClip.App.Controls;

/// <summary>
/// 把折行的文字限制在若干行以内。WPF 的 TextBlock 没有"最多几行"的属性:
/// 固定行高、把高度限制为整数行,多出的部分被裁掉,最后一行末尾由 <see cref="TextBlock.TextTrimming"/> 补上省略号。
/// </summary>
internal static class LineClamp
{
    /// <summary>行高与字号之比:接近 Segoe UI 的自然行距,固定下来才能把高度换算成整数行。</summary>
    private const double LineSpacing = 1.35;

    public static void Apply(TextBlock block, int lines)
    {
        var lineHeight = Math.Round(block.FontSize * LineSpacing);
        block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        block.LineHeight = lineHeight;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        block.MaxHeight = lineHeight * lines;
    }
}
