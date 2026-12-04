using System.Buffers.Binary;
using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public class DibLayoutTests
{
    private static byte[] Dib(int headerSize, int bitCount = 24, uint compression = 0, uint colorsUsed = 0, byte[]? afterHeader = null)
    {
        var dib = new byte[headerSize + (afterHeader?.Length ?? 0)];
        BinaryPrimitives.WriteUInt32LittleEndian(dib, (uint)headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(14), (ushort)bitCount);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(16), compression);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(32), colorsUsed);
        afterHeader?.CopyTo(dib, headerSize);
        return dib;
    }

    /// <summary>写进信息头的 R、G、B 掩码(从第 40 字节起)。</summary>
    private static byte[] WithMasksInHeader(byte[] dib)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(40), 0x00FF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(44), 0x0000FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(48), 0x000000FF);
        return dib;
    }

    private static readonly byte[] Masks = [0, 0, 0xFF, 0, 0, 0xFF, 0, 0, 0xFF, 0, 0, 0];

    [Fact]
    public void PixelsFollowAnInfoHeaderDirectly()
    {
        Assert.Equal(40, DibLayout.PixelOffset(Dib(40, afterHeader: new byte[16])));
    }

    [Theory]
    [InlineData(3u, 12)]
    [InlineData(6u, 16)]
    public void ColorMasksAfterAnInfoHeaderAreSkipped(uint compression, int maskBytes)
    {
        Assert.Equal(40 + maskBytes, DibLayout.PixelOffset(Dib(40, 32, compression, afterHeader: new byte[maskBytes + 16])));
    }

    [Theory]
    [InlineData(8, 0u, 40 + 256 * 4)]
    [InlineData(8, 2u, 40 + 2 * 4)]
    [InlineData(4, 0u, 40 + 16 * 4)]
    [InlineData(24, 0u, 40)]
    [InlineData(24, 3u, 40 + 3 * 4)]
    public void ThePaletteIsSkipped(int bitCount, uint colorsUsed, int expected)
    {
        Assert.Equal(expected, DibLayout.PixelOffset(Dib(40, bitCount, colorsUsed: colorsUsed, afterHeader: new byte[expected - 40 + 16])));
    }

    [Fact]
    public void ThePaletteComesAfterTheMasks()
    {
        Assert.Equal(40 + 12 + 2 * 4, DibLayout.PixelOffset(Dib(40, 16, 3, colorsUsed: 2, afterHeader: new byte[12 + 8 + 16])));
    }

    [Theory]
    [InlineData(52)]
    [InlineData(56)]
    [InlineData(108)]
    [InlineData(124)]
    public void ALongerHeaderCarriesItsMasksItself(int headerSize)
    {
        var dib = WithMasksInHeader(Dib(headerSize, 32, 3, afterHeader: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]));

        Assert.Equal(headerSize, DibLayout.PixelOffset(dib));
    }

    [Fact]
    public void ARepeatedCopyOfTheMasksAfterALongerHeaderIsSkipped()
    {
        var dib = WithMasksInHeader(Dib(124, 32, 3, afterHeader: [.. Masks, 1, 2, 3, 4, 5, 6, 7, 8]));

        Assert.Equal(124 + 12, DibLayout.PixelOffset(dib));
    }

    [Fact]
    public void WindowsDibV5OfAWpfImageHasItsPixelsAfterTheRepeatedMasks()
    {
        var dib = ClipboardSamples.WpfImageDibV5;

        var offset = Assert.IsType<int>(DibLayout.PixelOffset(dib));

        Assert.Equal(136, offset);
        Assert.Equal(4 * 2 * 4, dib.Length - offset);
        Assert.Equal(Convert.FromHexString("0000FFFF0000FFFFFF0000FFFF0000FF"), dib[offset..(offset + 16)]);
    }

    [Fact]
    public void PixelsAreNotMistakenForRepeatedMasksUnlessTheyAreIdentical()
    {
        var almost = (byte[])Masks.Clone();
        almost[2] = 0xFE;

        Assert.Equal(124, DibLayout.PixelOffset(WithMasksInHeader(Dib(124, 32, 3, afterHeader: [.. almost, 1, 2, 3, 4]))));
    }

    [Fact]
    public void WithoutBitFieldsThereAreNoMasksToSkip()
    {
        var dib = WithMasksInHeader(Dib(124, 32, 0, afterHeader: [.. Masks, 1, 2, 3, 4]));

        Assert.Equal(124, DibLayout.PixelOffset(dib));
    }

    [Fact]
    public void ThingsThatAreNotDibsAreRejected()
    {
        Assert.Null(DibLayout.PixelOffset(new byte[10]));
        Assert.Null(DibLayout.PixelOffset(Dib(40).AsSpan(0, 30)));
        Assert.Null(DibLayout.PixelOffset(Dib(41, afterHeader: new byte[64])));
        Assert.Null(DibLayout.PixelOffset(Dib(124).AsSpan(0, 100)));
    }

    [Fact]
    public void AnOffsetBeyondTheDataIsRejected()
    {
        Assert.Null(DibLayout.PixelOffset(Dib(40, 8, colorsUsed: 0)));
        Assert.Null(DibLayout.PixelOffset(Dib(40, 32, 3, afterHeader: new byte[8])));
    }
}
