using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>预览底部的工具栏:拷贝按钮。拷贝之后按钮如实反馈结果,到点恢复原样。</summary>
internal sealed class PreviewToolbar : Grid
{
    private static readonly TimeSpan FeedbackDuration = TimeSpan.FromSeconds(1.5);
    private static readonly Brush CopiedBrush = Frozen(Color.FromRgb(0x2E, 0xA0, 0x4F));

    private readonly Func<bool> _copy;
    private readonly Button _button;
    private readonly TextBlock _glyph = new() { FontSize = 13 };
    private readonly DispatcherTimer _revert = new() { Interval = FeedbackDuration };
    private string _idleBrushKey = "TextSecondary";

    public PreviewToolbar(Func<bool> copy)
    {
        _copy = copy;
        _glyph.SetResourceReference(StyleProperty, "IconGlyph");
        _button = new Button
        {
            Style = (Style)FindResource("FlatButton"),
            Width = 28,
            Height = 24,
            HorizontalAlignment = HorizontalAlignment.Right,
            Content = _glyph,
        };
        _button.Click += (_, _) => ShowResult(_copy());
        _revert.Tick += (_, _) => ShowIdle();
        Children.Add(_button);
        ShowIdle();
    }

    /// <summary>代码预览是深色底,图标要用浅色才看得清。</summary>
    public void UseDarkBackground(bool isDark)
    {
        _idleBrushKey = isDark ? "CodeMeta" : "TextSecondary";
        if (!_revert.IsEnabled) ShowIdle();
    }

    /// <summary>换了另一条预览:上一次拷贝的反馈不属于它。</summary>
    public void Reset()
    {
        _revert.Stop();
        ShowIdle();
    }

    private void ShowResult(bool succeeded)
    {
        _glyph.Text = succeeded ? IconGlyphs.Check : IconGlyphs.Warning;
        if (succeeded) _glyph.Foreground = CopiedBrush;
        else _glyph.SetResourceReference(TextBlock.ForegroundProperty, "WarningText");
        SetHelp(succeeded ? Strings.PreviewCopied : Strings.PreviewCopyFailed);
        // 再次点击重新计时:上一轮的等待不能提前把新的反馈清掉
        _revert.Stop();
        _revert.Start();
    }

    private void ShowIdle()
    {
        _revert.Stop();
        _glyph.Text = IconGlyphs.Copy;
        _glyph.SetResourceReference(TextBlock.ForegroundProperty, _idleBrushKey);
        SetHelp(Strings.Copy);
    }

    private void SetHelp(string text)
    {
        _button.ToolTip = text;
        AutomationProperties.SetName(_button, text);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
