using LyleClip.Platform.Clipboard;

namespace LyleClip.Platform.Tests;

public class ClipboardImagesTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47];

    private static void AssertQuadrants(byte[] png, int tolerance = 0)
    {
        var (width, height, bgra) = TestImages.Decode(png);
        Assert.Equal((2, 2), (width, height));
        TestImages.AssertPixel(TestImages.Red, bgra, 0, tolerance);
        TestImages.AssertPixel(TestImages.Green, bgra, 1, tolerance);
        TestImages.AssertPixel(TestImages.Blue, bgra, 2, tolerance);
        TestImages.AssertPixel(TestImages.White, bgra, 3, tolerance);
    }

    [Fact]
    public void A24BitBottomUpDibKeepsItsOrientationAndColors()
    {
        // 自下而上:先存下面一行(蓝、白),再存上面一行(红、绿);每行补齐到 4 字节
        byte[] pixels = [255, 0, 0, 255, 255, 255, 0, 0, 0, 0, 255, 0, 255, 0, 0, 0];
        var png = ClipboardImages.DibToPng(TestImages.Dib(2, 2, 24, 0, pixels));

        AssertQuadrants(Assert.IsType<byte[]>(png));
    }

    [Fact]
    public void ATopDownDibWithANegativeHeightIsNotFlipped()
    {
        byte[] pixels = [0, 0, 255, 0, 255, 0, 0, 0, 255, 0, 0, 255, 255, 255, 0, 0];
        var png = ClipboardImages.DibToPng(TestImages.Dib(2, -2, 24, 0, pixels));

        AssertQuadrants(Assert.IsType<byte[]>(png));
    }

    [Fact]
    public void ThePaletteIsSkippedToFindThePixels()
    {
        // 两个调色板项(红、蓝),一行两个像素(索引 0、1),补齐到 4 字节
        byte[] palette = [0, 0, 255, 0, 255, 0, 0, 0];
        var png = ClipboardImages.DibToPng(TestImages.Dib(2, 1, 8, 0, [0, 1, 0, 0], palette, colorsUsed: 2));

        var (_, _, bgra) = TestImages.Decode(Assert.IsType<byte[]>(png));
        TestImages.AssertPixel(TestImages.Red, bgra, 0);
        TestImages.AssertPixel(TestImages.Blue, bgra, 1);
    }

    [Fact]
    public void TheColorMasksAreSkippedToFindThePixels()
    {
        byte[] masks = [0, 0, 0xFF, 0, 0, 0xFF, 0, 0, 0xFF, 0, 0, 0];
        var png = ClipboardImages.DibToPng(TestImages.Dib(1, 1, 32, 3, [1, 2, 3, 0], masks));

        var (_, _, bgra) = TestImages.Decode(Assert.IsType<byte[]>(png));
        TestImages.AssertPixel([1, 2, 3, 255], bgra, 0);
    }

    [Fact]
    public void ADibV5MadeByWindowsFromAWpfImageDecodesWithTheRightColors()
    {
        var png = ClipboardImages.DibToPng(ClipboardSamples.WpfImageDibV5);

        var (width, height, bgra) = TestImages.Decode(Assert.IsType<byte[]>(png));

        // 上下两行都是 红 红 蓝 蓝
        Assert.Equal((4, 2), (width, height));
        foreach (var row in new[] { 0, 4 })
        {
            TestImages.AssertPixel(TestImages.Red, bgra, row);
            TestImages.AssertPixel(TestImages.Red, bgra, row + 1);
            TestImages.AssertPixel(TestImages.Blue, bgra, row + 2);
            TestImages.AssertPixel(TestImages.Blue, bgra, row + 3);
        }
    }

    [Fact]
    public void ADibV5RoundTripKeepsOrientationColorsAndTransparency()
    {
        byte[] translucent = [0, 0, 255, 128];
        var source = TestImages.Png(2, 2, [.. translucent, .. TestImages.Green, .. TestImages.Blue, .. TestImages.White]);

        var dib = Assert.IsType<byte[]>(ClipboardImages.ToDibV5(source));
        var (_, _, bgra) = TestImages.Decode(Assert.IsType<byte[]>(ClipboardImages.DibToPng(dib)));

        // 半透明像素经过一次预乘换算,颜色允许有 1~2 的舍入误差
        TestImages.AssertPixel(translucent, bgra, 0, tolerance: 2);
        TestImages.AssertPixel(TestImages.Green, bgra, 1);
        TestImages.AssertPixel(TestImages.Blue, bgra, 2);
        TestImages.AssertPixel(TestImages.White, bgra, 3);
    }

    [Fact]
    public void ADibV5IsBottomUpWithABitfieldsHeader()
    {
        var dib = Assert.IsType<byte[]>(ClipboardImages.ToDibV5(TestImages.Png(2, 2, TestImages.Quadrants)));

        Assert.Equal(124u, BitConverter.ToUInt32(dib, 0));
        Assert.Equal(2, BitConverter.ToInt32(dib, 8));
        Assert.Equal(32, BitConverter.ToUInt16(dib, 14));
        Assert.Equal(3u, BitConverter.ToUInt32(dib, 16));
        Assert.Equal(124 + 16, dib.Length);
        // 第一行像素是图的最下面一行:蓝、白
        Assert.Equal(TestImages.Blue, dib[124..128]);
        Assert.Equal(TestImages.White, dib[128..132]);
    }

    [Fact]
    public void ADibWhoseAlphaByteIsJustPaddingIsNotTransparent()
    {
        // 32 位、带 Alpha 掩码的信息头,但第四个字节全是 0:很多程序这样写,解码出来会是一张全透明的图
        byte[] opaqueRed = [0, 0, 255, 0];
        var header = new byte[124];
        BitConverter.GetBytes(124u).CopyTo(header, 0);
        BitConverter.GetBytes(1).CopyTo(header, 4);
        BitConverter.GetBytes(1).CopyTo(header, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(header, 12);
        BitConverter.GetBytes((ushort)32).CopyTo(header, 14);
        BitConverter.GetBytes(3u).CopyTo(header, 16);
        BitConverter.GetBytes(0x00FF0000u).CopyTo(header, 40);
        BitConverter.GetBytes(0x0000FF00u).CopyTo(header, 44);
        BitConverter.GetBytes(0x000000FFu).CopyTo(header, 48);
        BitConverter.GetBytes(0xFF000000u).CopyTo(header, 52);
        BitConverter.GetBytes(0x73524742u).CopyTo(header, 56);
        BitConverter.GetBytes(4u).CopyTo(header, 108);

        var png = ClipboardImages.DibToPng([.. header, .. opaqueRed]);

        var (_, _, bgra) = TestImages.Decode(Assert.IsType<byte[]>(png));
        TestImages.AssertPixel(TestImages.Red, bgra, 0);
    }

    [Fact]
    public void OtherImageFormatsBecomePngAndPngsAreKeptAsTheyAre()
    {
        var bmp = TestImages.Bmp(2, 2, TestImages.Quadrants);
        var png = Assert.IsType<byte[]>(ClipboardImages.ToPng(bmp));

        Assert.Equal(PngSignature, png[..4]);
        AssertQuadrants(png);
        Assert.Same(png, ClipboardImages.ToPng(png));
    }

    [Fact]
    public void TrailingPaddingAfterThePngEndIsRemoved()
    {
        var png = TestImages.Png(2, 2, TestImages.Quadrants);
        var padded = new byte[png.Length + 5000];
        png.CopyTo(padded, 0);

        Assert.Equal(png, ClipboardImages.TrimPng(padded));
        Assert.Same(png, ClipboardImages.TrimPng(png));
    }

    [Fact]
    public void ATruncatedPngAndOtherDataAreReturnedUntouched()
    {
        var png = TestImages.Png(2, 2, TestImages.Quadrants);
        var truncated = png[..(png.Length - 20)];
        byte[] other = [1, 2, 3, 4];

        Assert.Same(truncated, ClipboardImages.TrimPng(truncated));
        Assert.Same(other, ClipboardImages.TrimPng(other));
    }

    [Fact]
    public void GarbageIsRejectedInsteadOfThrowing()
    {
        byte[] garbage = [1, 2, 3, 4, 5, 6, 7, 8];

        Assert.Null(ClipboardImages.DibToPng(garbage));
        Assert.Null(ClipboardImages.DibToPng([]));
        Assert.Null(ClipboardImages.ToPng(garbage));
        Assert.Null(ClipboardImages.ToDibV5(garbage));
    }
}
