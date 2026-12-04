using System.Windows;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.UI.Shell;

namespace LyleClip.Platform.Shell;

/// <summary>应用与文件类型的图标。</summary>
public static class ProgramIcons
{
    /// <summary>
    /// 本次运行中见过的应用的图标,编码为 PNG 以便存盘。来源应用复制时正在运行,此时能查到它的程序文件;
    /// 重启之后查不到,所以调用方应在复制当时保存下来。
    /// </summary>
    public static byte[]? AppPng(string appId, int size)
    {
        if (WindowOwner.PathOf(appId) is not { } path) return null;
        using var icon = NativeIcon.Load(path, size);
        return icon is null ? null : EncodePng(Bitmap(icon.Handle));
    }

    /// <summary>
    /// 文件类型的图标(扩展名带点,如 ".pdf";文件夹传空字符串)。只按扩展名向系统查询,不访问文件本身:
    /// 路径可能在已断开的网络位置,访问它会让界面卡住。
    /// </summary>
    public static unsafe BitmapSource? FileType(string extension, bool isFolder)
    {
        var info = default(SHFILEINFOW);
        var attributes = isFolder ? FILE_FLAGS_AND_ATTRIBUTES.FILE_ATTRIBUTE_DIRECTORY : FILE_FLAGS_AND_ATTRIBUTES.FILE_ATTRIBUTE_NORMAL;
        fixed (char* name = extension)
        {
            var queried = PInvoke.SHGetFileInfo(
                new PCWSTR(name), attributes, &info, (uint)sizeof(SHFILEINFOW),
                SHGFI_FLAGS.SHGFI_ICON | SHGFI_FLAGS.SHGFI_LARGEICON | SHGFI_FLAGS.SHGFI_USEFILEATTRIBUTES);
            if (queried == 0 || info.hIcon.IsNull) return null;
        }
        try
        {
            return Bitmap(info.hIcon);
        }
        finally
        {
            PInvoke.DestroyIcon(info.hIcon);
        }
    }

    private static BitmapSource Bitmap(nint icon)
    {
        var bitmap = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] EncodePng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
