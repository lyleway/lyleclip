using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace LyleClip.DesktopKit;

/// <summary>
/// 屏幕截图:取的是系统合成之后的画面(包含半透明背景、圆角、阴影),与用户看到的一致。
/// 截图保存成 PNG,供人工核对界面。
/// </summary>
public static class Screenshot
{
    /// <summary>截取屏幕上的一块区域(屏幕坐标,像素)并保存。</summary>
    public static unsafe void Save(string path, Int32Rect area)
    {
        var screen = PInvoke.GetDC(HWND.Null);
        var memory = PInvoke.CreateCompatibleDC(screen);
        var bitmap = PInvoke.CreateCompatibleBitmap(screen, area.Width, area.Height);
        var previous = PInvoke.SelectObject(memory, bitmap);
        try
        {
            if (!PInvoke.BitBlt(memory, 0, 0, area.Width, area.Height, screen, area.X, area.Y, ROP_CODE.SRCCOPY | ROP_CODE.CAPTUREBLT))
            {
                throw new InvalidOperationException("The screen could not be captured");
            }
            Write(path, Imaging.CreateBitmapSourceFromHBitmap((nint)bitmap.Value, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()));
        }
        finally
        {
            PInvoke.SelectObject(memory, previous);
            PInvoke.DeleteObject(bitmap);
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }

    /// <summary>截取窗口所在的区域。窗口必须在屏幕上可见、没有被别的窗口盖住。</summary>
    public static void Save(string path, nint window)
    {
        var (left, top, width, height) = Desktop.Bounds(window);
        Save(path, new Int32Rect(left, top, width, height));
    }

    /// <summary>把位图保存成 PNG;所在目录不存在时先创建。</summary>
    public static void Write(string path, BitmapSource image)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
