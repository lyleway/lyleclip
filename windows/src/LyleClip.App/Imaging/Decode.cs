using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using LyleClip.Core;

namespace LyleClip.App.Imaging;

/// <summary>把图片文件解码成可跨线程使用的冻结位图。</summary>
internal static class Decode
{
    /// <summary>
    /// 解码并缩小到长边不超过 <paramref name="maxPixelSize"/> 像素:界面只需要缩略图,
    /// 不把几千万像素的截图整张载入内存。读完立即释放文件,不会妨碍存储层清理它。文件损坏或缺失时为 null。
    /// </summary>
    public static BitmapSource? Frozen(string path, int maxPixelSize)
    {
        try
        {
            var (width, height) = Dimensions(path);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (width >= height) bitmap.DecodePixelWidth = Math.Min(width, maxPixelSize);
            else bitmap.DecodePixelHeight = Math.Min(height, maxPixelSize);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or InvalidOperationException or COMException)
        {
            Log.Error($"Decoding {Path.GetFileName(path)} failed", error);
            return null;
        }
    }

    private static (int Width, int Height) Dimensions(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        return (frame.PixelWidth, frame.PixelHeight);
    }
}
