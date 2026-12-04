using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>预览正文:只读、可滚动。窗口不会成为前台,所以不接收键盘,只响应滚轮。</summary>
internal sealed partial class PreviewTextView : ItemsControl
{
    private PreviewStyle _style;

    public PreviewTextView()
    {
        InitializeComponent();
    }

    public void Show(PreviewText text)
    {
        _style = text.Style;
        ItemsSource = new ParagraphList(text);
        // 新内容从头开始看,不沿用上一条滚动到的位置
        ApplyTemplate();
        (Template.FindName("PART_Scroller", this) as ScrollViewer)?.ScrollToTop();
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => item is ParagraphBlock;

    protected override DependencyObject GetContainerForItemOverride() => new ParagraphBlock();

    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        ((ParagraphBlock)element).Show((PreviewParagraph)item, _style);
    }
}

/// <summary>预览里的一个段落。</summary>
internal sealed class ParagraphBlock : TextBlock
{
    private const double ProseSize = 13;
    private const double CodeSize = 11.5;
    private static readonly FontFamily CodeFont = new("Cascadia Mono, Consolas");

    public ParagraphBlock()
    {
        TextWrapping = TextWrapping.Wrap;
    }

    public void Show(PreviewParagraph paragraph, PreviewStyle style)
    {
        if (style == PreviewStyle.Code)
        {
            FontFamily = CodeFont;
            FontSize = CodeSize;
            Inlines.Clear();
            // 空行也要占一行的高度,否则段落之间的空行在预览里就消失了
            if (paragraph.Text.Length == 0) Inlines.Add(new Run(" "));
            foreach (var token in paragraph.Tokens) Inlines.Add(new Run(token.Text) { Foreground = SyntaxBrushes.For(token.Kind) });
            return;
        }
        ClearValue(FontFamilyProperty);
        FontSize = ProseSize;
        Text = paragraph.Text.Length == 0 ? " " : paragraph.Text;
        SetResourceReference(ForegroundProperty, "TextPrimary");
    }
}
