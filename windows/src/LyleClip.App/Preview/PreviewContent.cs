using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LyleClip.App.Imaging;
using LyleClip.App.Panel;
using LyleClip.App.Theming;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>气泡里的内容:按内容类型显示的正文,加底部的工具栏。尺寸只取决于内容。</summary>
internal sealed class PreviewContent : StackPanel
{
    public const double ContentWidth = 400;
    public const double MaxContentHeight = 420;
    private const int ImagePixels = 1200;
    private const int MaxFiles = 8;

    private readonly FileIcons _fileIcons;
    private readonly Grid _body = new() { Width = ContentWidth, MaxHeight = MaxContentHeight, ClipToBounds = true };
    private readonly PreviewTextView _text = new();
    private readonly StackPanel _color = new();
    private readonly Border _swatch = new() { Height = 120, CornerRadius = new CornerRadius(12) };
    private readonly TextBlock _colorValue = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _colorRgb = new() { FontSize = 12, Margin = new Thickness(0, 10, 0, 0) };
    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _unavailable = new() { Text = Strings.PreviewImageUnavailable, FontSize = 13 };
    private readonly StackPanel _files = new();
    private readonly PreviewToolbar _toolbar;

    private PreviewPayload? _current;

    public PreviewContent(FileIcons fileIcons, Func<bool> copy)
    {
        _fileIcons = fileIcons;
        _toolbar = new PreviewToolbar(copy) { Margin = new Thickness(0, 10, 0, 0) };
        _color.Children.Add(_swatch);
        _color.Children.Add(_colorValue);
        _color.Children.Add(_colorRgb);
        _colorValue.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        _colorRgb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        _unavailable.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        // 圆角裁切要等到排版出实际尺寸后才知道范围
        _image.SizeChanged += (_, e) => _image.Clip = new RectangleGeometry(new Rect(e.NewSize), 8, 8);
        foreach (UIElement view in new UIElement[] { _text, _color, _image, _unavailable, _files }) _body.Children.Add(view);
        Children.Add(_body);
        Children.Add(_toolbar);
    }

    /// <summary>内容的尺寸在异步加载完成后会变,宿主据此重新量尺寸、重新摆放窗口。</summary>
    public event Action? SizeMayHaveChanged;

    public void Show(PreviewPayload payload)
    {
        if (!ReferenceEquals(_current, payload)) _toolbar.Reset();
        _current = payload;
        var kind = payload.Item.Kind;
        _toolbar.UseDarkBackground(kind == ClipKind.Code);
        foreach (UIElement view in _body.Children) view.Visibility = Visibility.Collapsed;
        switch (kind)
        {
            case ClipKind.Code or ClipKind.Text or ClipKind.Link:
                _text.Visibility = Visibility.Visible;
                _text.Show(new PreviewText(payload.Text, kind == ClipKind.Code ? PreviewStyle.Code : PreviewStyle.Prose));
                break;
            case ClipKind.Color:
                ShowColor(payload.Text);
                break;
            case ClipKind.Image:
                ShowImage(payload);
                break;
            case ClipKind.File:
                ShowFiles(payload.Text);
                break;
        }
    }

    // MARK: - 颜色

    private void ShowColor(string text)
    {
        var color = ColorParser.Parse(text);
        _color.Visibility = Visibility.Visible;
        _swatch.Background = color is { } parsed
            ? new SolidColorBrush(Color.FromArgb(Channel(parsed.Alpha), Channel(parsed.Red), Channel(parsed.Green), Channel(parsed.Blue)))
            : Brushes.Transparent;
        _colorValue.Text = CardText.ColorValue(text);
        _colorRgb.Text = color is { } rgb ? CardText.RgbDescription(rgb) : "";
        _colorRgb.Visibility = color is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static byte Channel(double value) => (byte)Math.Round(value * 255);

    // MARK: - 图片

    private void ShowImage(PreviewPayload payload)
    {
        _image.Source = null;
        _image.MaxWidth = ContentWidth;
        _image.MaxHeight = MaxContentHeight;
        var path = payload.ImagePath;
        _image.Visibility = path is null ? Visibility.Collapsed : Visibility.Visible;
        _unavailable.Visibility = path is null ? Visibility.Visible : Visibility.Collapsed;
        if (path is not null) _ = LoadImageAsync(payload, path);
    }

    private async Task LoadImageAsync(PreviewPayload payload, string path)
    {
        var image = await Task.Run(() => Decode.Frozen(path, ImagePixels));
        // 等待期间预览可能已经换成了别的条目
        if (!ReferenceEquals(_current, payload)) return;
        _image.Source = image;
        _image.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        _unavailable.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
        SizeMayHaveChanged?.Invoke();
    }

    // MARK: - 文件

    private void ShowFiles(string text)
    {
        _files.Visibility = Visibility.Visible;
        _files.Children.Clear();
        var paths = CardText.FilePaths(text);
        foreach (var path in paths.Take(MaxFiles)) _files.Children.Add(FileRow(path));
        if (paths.Count <= MaxFiles) return;
        var more = new TextBlock { Text = UiText.PreviewMore(paths.Count - MaxFiles), FontSize = 11 };
        more.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        _files.Children.Add(more);
    }

    private DockPanel FileRow(string path)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var icon = new Image { Width = 24, Height = 24, Source = _fileIcons.For(path), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(icon, Dock.Left);
        var name = new TextBlock { Text = PathText.FileName(path), FontSize = 13, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis };
        var full = new TextBlock { Text = path, FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis };
        name.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        full.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        row.Children.Add(icon);
        row.Children.Add(new StackPanel { Children = { name, full } });
        return row;
    }
}
