using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LyleClip.Presentation;

namespace LyleClip.App.Imaging;

/// <summary>应用自己的图标与版本号,关于页和欢迎窗口展示用。</summary>
internal static class AppLogo
{
    private static readonly Uri IconUri = new("pack://application:,,,/LyleClip;component/Assets/AppIcon.ico");

    /// <summary>图标文件里有多种尺寸,取最大的一帧,缩小显示才清晰。</summary>
    public static ImageSource Image { get; } = Load();

    public static string VersionText { get; } =
        UiText.Format(Strings.AboutVersion, Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "");

    private static BitmapFrame Load()
    {
        var decoder = new IconBitmapDecoder(IconUri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var largest = decoder.Frames.MaxBy(frame => frame.PixelWidth) ?? decoder.Frames[0];
        largest.Freeze();
        return largest;
    }
}
