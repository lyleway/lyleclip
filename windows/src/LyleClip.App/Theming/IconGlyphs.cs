using System.Windows;
using System.Windows.Media;
using LyleClip.Core.Clips;

namespace LyleClip.App.Theming;

/// <summary>界面图标:Segoe Fluent Icons / Segoe MDL2 Assets 字体里的字符。字体随系统提供,不需要打包图标文件。</summary>
internal static class IconGlyphs
{
    private static FontFamily? _font;

    /// <summary>文字里夹带图标时,给那一段指定这个字体。</summary>
    public static FontFamily Font => _font ??= (FontFamily)Application.Current.FindResource("IconFont");

    public const string Search = "\uE721";
    public const string Pin = "\uE718";
    public const string PinFilled = "\uE840";
    public const string Settings = "\uE713";
    public const string Add = "\uE710";
    public const string More = "\uE712";
    public const string Close = "\uE711";
    public const string Check = "\uE73E";
    public const string Warning = "\uE7BA";
    public const string Download = "\uE896";
    public const string Copy = "\uE8C8";
    public const string Cards = "\uE8A9";
    public const string Compact = "\uE8FD";
    public const string Grid = "\uF0E2";
    public const string Clipboard = "\uE77F";
    public const string EmptyList = "\uE8F1";
    public const string SmartList = "\uE71C";

    private const string Text = "\uE8A5";
    private const string Link = "\uE71B";
    private const string Code = "\uE943";
    private const string Palette = "\uE790";
    private const string Image = "\uE91B";
    private const string File = "\uE7C3";

    /// <summary>卡片上没有来源应用图标时,按内容类型显示的符号。</summary>
    public static string ForKind(ClipKind kind) => kind switch
    {
        ClipKind.Text => Text,
        ClipKind.Link => Link,
        ClipKind.Code => Code,
        ClipKind.Color => Palette,
        ClipKind.Image => Image,
        ClipKind.File => File,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
