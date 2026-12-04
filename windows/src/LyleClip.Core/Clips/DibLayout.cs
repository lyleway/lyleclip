using System.Buffers.Binary;

namespace LyleClip.Core.Clips;

/// <summary>
/// 剪贴板上的 DIB 是"位图信息头 + 颜色掩码 + 调色板 + 像素"连在一起的一块内存,只有信息头说明了它的结构。
/// 这里算出像素从哪里开始,交给解码器之前要用它补上 BMP 文件头。
/// </summary>
public static class DibLayout
{
    private const uint BitFields = 3;
    private const uint AlphaBitFields = 6;

    /// <summary>BITMAPINFOHEADER 的大小,也是颜色掩码在更长信息头里开始的位置。</summary>
    private const int InfoHeaderSize = 40;

    /// <summary>信息头版本:V1(40)、V2(52)、V3(56)、V4(108)、V5(124)。</summary>
    private static readonly uint[] SupportedHeaderSizes = [InfoHeaderSize, 52, 56, 108, 124];

    /// <summary>像素数据从 DIB 开头算起的偏移。不是能解读的 DIB 时为 null。</summary>
    public static int? PixelOffset(ReadOnlySpan<byte> dib)
    {
        if (dib.Length < InfoHeaderSize) return null;
        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dib);
        if (!SupportedHeaderSizes.Contains(headerSize) || dib.Length < headerSize) return null;

        var bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]);
        var compression = BinaryPrimitives.ReadUInt32LittleEndian(dib[16..]);
        var colorsUsed = BinaryPrimitives.ReadUInt32LittleEndian(dib[32..]);
        var paletteEntries = colorsUsed != 0 ? colorsUsed : bitCount <= 8 ? 1u << bitCount : 0;
        var maskBytes = compression switch { BitFields => 12, AlphaBitFields => 16, _ => 0 };

        var offset = (long)headerSize + paletteEntries * 4;
        // 40 字节的信息头不含颜色掩码,掩码紧随其后;更长的信息头自带掩码,
        // 但 Windows 生成的剪贴板位图(如由 HBITMAP 合成的 CF_DIBV5)仍会在信息头后重复一份,像素排在这份副本之后
        if (headerSize == InfoHeaderSize || HasRepeatedMasks(dib, (int)headerSize, maskBytes)) offset += maskBytes;
        return offset <= dib.Length ? (int)offset : null;
    }

    /// <summary>信息头后紧跟的是否就是信息头里那几个掩码的副本。真实的像素恰好与三个掩码逐字节相同几乎不可能。</summary>
    private static bool HasRepeatedMasks(ReadOnlySpan<byte> dib, int headerSize, int maskBytes) =>
        maskBytes > 0
        && headerSize >= InfoHeaderSize + maskBytes
        && dib.Length >= headerSize + maskBytes
        && dib.Slice(InfoHeaderSize, maskBytes).SequenceEqual(dib.Slice(headerSize, maskBytes));
}
