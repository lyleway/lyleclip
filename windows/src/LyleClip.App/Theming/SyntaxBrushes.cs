using System.Windows;
using System.Windows.Media;
using LyleClip.Presentation;

namespace LyleClip.App.Theming;

/// <summary>语法着色的画刷。代码卡片与预览的底色不随明暗主题变化,着色也就只取一次,不必跟着主题刷新。</summary>
internal static class SyntaxBrushes
{
    private static Brush[]? _brushes;

    public static Brush For(TokenKind kind) => (_brushes ??= Load())[(int)kind];

    private static Brush[] Load() =>
        [.. Enum.GetValues<TokenKind>().Select(kind => (Brush)Application.Current.FindResource("Syntax" + kind))];
}
