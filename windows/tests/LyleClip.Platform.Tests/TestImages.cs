using System.Buffers.Binary;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LyleClip.Platform.Tests;

/// <summary>构造与检查图片的测试工具;像素统一用 B,G,R,A 的字节顺序。</summary>
internal static class TestImages
{
    public static readonly byte[] Red = [0, 0, 255, 255];
    public static readonly byte[] Green = [0, 255, 0, 255];
    public static readonly byte[] Blue = [255, 0, 0, 255];
    public static readonly byte[] White = [255, 255, 255, 255];

    /// <summary>2×2:左上红、右上绿、左下蓝、右下白。方位错了(上下颠倒、左右镜像、红蓝互换)都会被发现。</summary>
    public static byte[] Quadrants => [.. Red, .. Green, .. Blue, .. White];

    public static byte[] Png(int width, int height, byte[] bgra) => Encode(new PngBitmapEncoder(), width, height, bgra);

    public static byte[] Bmp(int width, int height, byte[] bgra) => Encode(new BmpBitmapEncoder(), width, height, bgra);

    /// <summary>一张纯色的 PNG,不同的颜色得到不同的内容。</summary>
    public static byte[] SolidPng(byte blue, byte green, byte red) => Png(1, 1, [blue, green, red, 255]);

    public static (int Width, int Height, byte[] Bgra) Decode(byte[] encoded)
    {
        using var stream = new MemoryStream(encoded);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
        return (converted.PixelWidth, converted.PixelHeight, pixels);
    }

    /// <summary>BITMAPINFOHEADER(40 字节)+ 额外部分(掩码或调色板)+ 像素。</summary>
    public static byte[] Dib(int width, int height, ushort bitCount, uint compression, byte[] pixels, byte[]? extra = null, uint colorsUsed = 0)
    {
        var header = new byte[40];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 40);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(8), height);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(14), bitCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), compression);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(20), (uint)pixels.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(32), colorsUsed);
        return [.. header, .. extra ?? [], .. pixels];
    }

    public static void AssertPixel(byte[] expected, byte[] bgra, int index, int tolerance = 0)
    {
        var matches = Enumerable.Range(0, 4).All(channel => Math.Abs(bgra[index * 4 + channel] - expected[channel]) <= tolerance);
        Assert.True(
            matches,
            $"pixel {index}: expected BGRA {Convert.ToHexString(expected)} (±{tolerance}) but the image is {Convert.ToHexString(bgra)}");
    }

    private static byte[] Encode(BitmapEncoder encoder, int width, int height, byte[] bgra)
    {
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
