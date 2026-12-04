using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LyleClip.Core;

namespace LyleClip.Platform.Clipboard;

/// <summary>剪贴板上的位图(DIB)与历史里存的 PNG 之间的转换。</summary>
internal static class ClipboardImages
{
    private const int FileHeaderSize = 14;
    private const int DibV5HeaderSize = 124;
    private const int BytesPerPixel = 4;

    /// <summary>写出 DIB 需要一整块连续内存;超出这个大小的图只以 PNG 提供,不再额外生成 DIB。</summary>
    private const long MaxDibBytes = 256_000_000;

    private static readonly byte[] PngSignature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] SupportedHeaderSizes = [40, 52, 56, 108, DibV5HeaderSize];

    /// <summary>
    /// 全局内存块按分配粒度取整,PNG 读出来会带着尾部的填充字节:截到 IEND 块结束。
    /// 否则同一张图因填充不同而得到不同的哈希,去重就失效了。
    /// </summary>
    public static byte[] TrimPng(byte[] data)
    {
        if (!IsPng(data)) return data;
        var offset = PngSignature.Length;
        while (offset + 12L <= data.Length)
        {
            var next = offset + 12L + BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
            if (next > data.Length) return data;
            var isEnd = data.AsSpan(offset + 4, 4).SequenceEqual("IEND"u8);
            offset = (int)next;
            if (isEnd) return offset == data.Length ? data : data[..offset];
        }
        return data;
    }

    /// <summary>DIB(位图信息头 + 像素)转成 PNG。无法解码时为 null。</summary>
    public static byte[]? DibToPng(ReadOnlySpan<byte> dib) =>
        WithFileHeader(dib) is { } bitmap && Decode(bitmap) is { } frame ? EncodePng(IgnoreUnusedAlpha(frame)) : null;

    /// <summary>任意常见格式的图片转成 PNG;已经是 PNG 的原样返回。</summary>
    public static byte[]? ToPng(byte[] encoded) =>
        IsPng(encoded) ? encoded : Decode(encoded) is { } frame ? EncodePng(frame) : null;

    /// <summary>
    /// 转成带透明通道的 DIBv5,供不认识 PNG 格式的应用粘贴(自下而上的 32 位 BGRA,透明度为非预乘)。
    /// 图过大或无法解码时为 null。
    /// </summary>
    public static byte[]? ToDibV5(byte[] encoded)
    {
        if (Decode(encoded) is not { } frame) return null;
        if ((long)frame.PixelWidth * frame.PixelHeight * BytesPerPixel > MaxDibBytes) return null;

        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * BytesPerPixel;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);

        var dib = new byte[DibV5HeaderSize + pixels.Length];
        WriteDibV5Header(dib, converted.PixelWidth, converted.PixelHeight, pixels.Length);
        for (var row = 0; row < converted.PixelHeight; row++)
        {
            Buffer.BlockCopy(pixels, (converted.PixelHeight - 1 - row) * stride, dib, DibV5HeaderSize + row * stride, stride);
        }
        return dib;
    }

    /// <summary>
    /// 不少程序写 32 位 DIB 时把第四个字节当填充(全 0),而解码器看到透明通道的掩码就当它是透明度,得到一张全透明的图;
    /// 这样的图没有任何用处,按不透明处理。
    /// </summary>
    private static BitmapSource IgnoreUnusedAlpha(BitmapFrame frame)
    {
        if (frame.Format != PixelFormats.Bgra32) return frame;
        var stride = frame.PixelWidth * BytesPerPixel;
        var pixels = new byte[stride * frame.PixelHeight];
        frame.CopyPixels(pixels, stride, 0);
        for (var alpha = BytesPerPixel - 1; alpha < pixels.Length; alpha += BytesPerPixel)
        {
            if (pixels[alpha] != 0) return frame;
        }
        return new FormatConvertedBitmap(frame, PixelFormats.Bgr32, null, 0);
    }

    private static bool IsPng(byte[] data) => data.AsSpan().StartsWith(PngSignature);

    /// <summary>
    /// 给 DIB 补上 BMP 文件头,交给系统的图片解码器。像素数据的偏移要跳过信息头、颜色掩码和调色板。
    /// </summary>
    private static byte[]? WithFileHeader(ReadOnlySpan<byte> dib)
    {
        if (dib.Length < 40) return null;
        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dib);
        if (!SupportedHeaderSizes.Contains(headerSize)) return null;

        var bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]);
        var compression = BinaryPrimitives.ReadUInt32LittleEndian(dib[16..]);
        var colorsUsed = BinaryPrimitives.ReadUInt32LittleEndian(dib[32..]);
        var paletteEntries = colorsUsed != 0 ? colorsUsed : bitCount <= 8 ? 1u << bitCount : 0;
        // 40 字节的信息头不含颜色掩码,BI_BITFIELDS 为三个、BI_ALPHABITFIELDS 为四个紧随其后;更长的信息头自带掩码
        var maskBytes = headerSize == 40 ? compression switch { 3 => 12u, 6 => 16u, _ => 0u } : 0u;
        var pixelOffset = FileHeaderSize + headerSize + maskBytes + paletteEntries * 4;

        var file = new byte[FileHeaderSize + dib.Length];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(2), (uint)file.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(10), pixelOffset);
        dib.CopyTo(file.AsSpan(FileHeaderSize));
        return file;
    }

    private static BitmapFrame? Decode(byte[] encoded)
    {
        try
        {
            using var stream = new MemoryStream(encoded);
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception error) when (error is NotSupportedException or FileFormatException or InvalidOperationException or ArgumentException or COMException)
        {
            Log.Error("Decoding a clipboard image failed", error);
            return null;
        }
    }

    private static byte[] EncodePng(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    private static void WriteDibV5Header(Span<byte> dib, int width, int height, int pixelBytes)
    {
        const uint BitFields = 3;
        const uint SrgbColorSpace = 0x73524742;
        const uint ImagesIntent = 4;

        BinaryPrimitives.WriteUInt32LittleEndian(dib, DibV5HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(dib[4..], width);
        // 正的高度表示自下而上存储,比负高度(自上而下)被更多的旧应用接受
        BinaryPrimitives.WriteInt32LittleEndian(dib[8..], height);
        BinaryPrimitives.WriteUInt16LittleEndian(dib[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(dib[14..], BytesPerPixel * 8);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[16..], BitFields);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[20..], (uint)pixelBytes);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[40..], 0x00FF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[44..], 0x0000FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[48..], 0x000000FF);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[52..], 0xFF000000);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[56..], SrgbColorSpace);
        BinaryPrimitives.WriteUInt32LittleEndian(dib[108..], ImagesIntent);
    }
}
