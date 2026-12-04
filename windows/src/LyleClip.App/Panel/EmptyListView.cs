using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>列表为空时的提示:说明它为什么是空的,以及能做什么。</summary>
internal sealed class EmptyListView : StackPanel
{
    private readonly TextBlock _icon = new() { FontSize = 28, Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBlock _title = new() { FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _hint = new() { FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    public EmptyListView()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness(32, 0, 32, 0);
        IsHitTestVisible = false;

        _icon.SetResourceReference(StyleProperty, "IconGlyph");
        _icon.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        _title.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        Children.Add(_icon);
        Children.Add(_title);
        Children.Add(_hint);
    }

    public void Show(EmptyListState state)
    {
        var (title, hint) = UiText.EmptyMessage(state);
        _icon.Text = Icon(state);
        _title.Text = title;
        _hint.Text = hint ?? "";
        _hint.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string Icon(EmptyListState state) => state switch
    {
        EmptyListState.NothingCopied => IconGlyphs.Clipboard,
        EmptyListState.NoResults => IconGlyphs.Search,
        EmptyListState.EmptyList => IconGlyphs.EmptyList,
        EmptyListState.NoMatches => IconGlyphs.SmartList,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
