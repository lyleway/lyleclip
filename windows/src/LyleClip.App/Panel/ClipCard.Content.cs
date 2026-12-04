using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LyleClip.App.Controls;
using LyleClip.App.Theming;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>卡片里按内容类型变化的部分:来源图标与正文。</summary>
internal sealed partial class ClipCard
{
    /// <summary>文本卡片最多三行,每行不会超过几十个字符;多给一些余量,窄字符也排得满。</summary>
    private const int TextExcerptLength = 300;

    /// <summary>代码在卡片上只显示开头一段,着色(分词)的成本因此有上限。</summary>
    private const int CodeExcerptLength = 400;

    private const double ThumbnailRounding = 6;

    /// <summary>屏幕缩放到 200% 时,卡片里 240 个界面单位宽的缩略图需要 480 像素。</summary>
    private const int ThumbnailPixels = 480;

    private static readonly FontFamily CodeFont = new("Cascadia Mono, Consolas");

    private readonly Grid _thumbnailHost = new() { HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Image _thumbnail = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _thumbnailPlaceholder = new() { Text = IconGlyphs.ForKind(ClipKind.Image), FontSize = 20 };

    private void InitializeThumbnail()
    {
        RenderOptions.SetBitmapScalingMode(_thumbnail, BitmapScalingMode.HighQuality);
        // 圆角裁切要等到排版出实际尺寸后才知道范围
        _thumbnail.SizeChanged += (_, e) => _thumbnail.Clip = new RectangleGeometry(new Rect(e.NewSize), ThumbnailRounding, ThumbnailRounding);
        _thumbnailPlaceholder.SetResourceReference(StyleProperty, "IconGlyph");
        _thumbnailPlaceholder.HorizontalAlignment = HorizontalAlignment.Left;
        _thumbnailHost.Children.Add(_thumbnailPlaceholder);
        _thumbnailHost.Children.Add(_thumbnail);
    }

    // MARK: - 图标

    private void ShowIcon(ClipItem item, CardMetrics metrics, CardPalette palette)
    {
        var stacked = metrics.IconDock == Dock.Top;
        DockPanel.SetDock(_iconHost, metrics.IconDock);
        _iconHost.Width = _iconHost.Height = metrics.IconSize;
        _iconHost.Margin = stacked ? new Thickness(0, 0, 0, metrics.IconGap) : new Thickness(0, 0, metrics.IconGap, 0);
        _iconHost.VerticalAlignment = stacked ? VerticalAlignment.Top : VerticalAlignment.Center;
        _iconHost.HorizontalAlignment = HorizontalAlignment.Left;

        var source = IconSource(item);
        _icon.Source = source;
        _icon.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
        _iconGlyph.Visibility = source is null ? Visibility.Visible : Visibility.Collapsed;
        if (source is not null) return;
        // 没有来源应用的图标时,用内容类型的符号代替
        _iconGlyph.Text = IconGlyphs.ForKind(item.Kind);
        _iconGlyph.FontSize = metrics.IconSize * 0.62;
        palette.Secondary.Apply(_iconGlyph, TextBlock.ForegroundProperty);
    }

    private ImageSource? IconSource(ClipItem item)
    {
        if (item.Kind == ClipKind.File)
        {
            var paths = CardText.FilePaths(item.Preview);
            return paths.Count > 0 ? _services.FileIcons.For(paths[0]) : null;
        }
        return item.SourceAppId is { } appId ? _services.AppIcons.Get(appId) : null;
    }

    // MARK: - 正文

    private void ShowBody(ClipItem item, CardMetrics metrics, CardPalette palette, bool hasTitle)
    {
        var showsThumbnail = item.Kind == ClipKind.Image && metrics.ImageMaxHeight > 0;
        var gap = new Thickness(0, hasTitle ? 3 : 0, 0, 0);
        _body.Visibility = showsThumbnail ? Visibility.Collapsed : Visibility.Visible;
        _thumbnailHost.Visibility = showsThumbnail ? Visibility.Visible : Visibility.Collapsed;
        _body.Margin = gap;
        _thumbnailHost.Margin = gap;
        if (showsThumbnail)
        {
            ShowThumbnail(item, metrics);
            return;
        }

        _body.ClearValue(TextBlock.FontFamilyProperty);
        _body.FontSize = metrics.FontSize;
        _body.FontWeight = FontWeights.Normal;
        (hasTitle ? palette.Secondary : palette.Primary).Apply(_body, TextBlock.ForegroundProperty);
        switch (item.Kind)
        {
            case ClipKind.Code:
                ShowCode(item.Preview, metrics);
                break;
            case ClipKind.Color:
                _body.Text = CardText.ColorValue(item.Preview);
                _body.FontSize = metrics.FontSize + 0.5;
                _body.FontWeight = FontWeights.Medium;
                palette.Secondary.Apply(_body, TextBlock.ForegroundProperty);
                break;
            case ClipKind.Image:
                // 紧凑样式一行放不下缩略图,只写一个标签
                _body.Inlines.Clear();
                _body.Inlines.Add(new Run(IconGlyphs.ForKind(ClipKind.Image)) { FontFamily = IconGlyphs.Font });
                _body.Inlines.Add(new Run("  " + Strings.Image));
                break;
            case ClipKind.File:
                _body.Text = CardText.FileSummary(item.Preview);
                break;
            default:
                _body.Text = CardText.Excerpt(item.Preview, TextExcerptLength);
                break;
        }
        // 字号在上面的分支里才最终确定,行高要按最终的字号来算
        LineClamp.Apply(_body, item.Kind == ClipKind.Color ? 1 : metrics.Lines);
    }

    private void ShowCode(string preview, CardMetrics metrics)
    {
        _body.FontFamily = CodeFont;
        _body.FontSize = metrics.FontSize - 1.5;
        _body.Inlines.Clear();
        foreach (var token in SyntaxHighlighter.Tokenize(CardText.Excerpt(preview, CodeExcerptLength)))
        {
            _body.Inlines.Add(new Run(token.Text) { Foreground = SyntaxBrushes.For(token.Kind) });
        }
    }

    // MARK: - 缩略图

    private void ShowThumbnail(ClipItem item, CardMetrics metrics)
    {
        _thumbnail.MaxHeight = metrics.ImageMaxHeight;
        var path = _services.Model.Store.ImagePath(item);
        var cached = path is null ? null : _services.Thumbnails.TryGet(path);
        SetThumbnail(cached);
        if (path is not null && cached is null) _ = LoadThumbnailAsync(item.Id, path);
    }

    private async Task LoadThumbnailAsync(long id, string path)
    {
        var image = await _services.Thumbnails.LoadAsync(path, ThumbnailPixels);
        // 等待期间这张卡片可能已被回收去显示别的条目
        if (image is not null && _row?.Id == id) SetThumbnail(image);
    }

    private void SetThumbnail(ImageSource? image)
    {
        _thumbnail.Source = image;
        _thumbnail.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        _thumbnailPlaceholder.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
    }
}
