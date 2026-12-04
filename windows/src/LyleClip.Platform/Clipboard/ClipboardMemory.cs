using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;

namespace LyleClip.Platform.Clipboard;

/// <summary>剪贴板数据(全局内存块)的读写。读取要求剪贴板已被调用方打开。</summary>
internal static unsafe class ClipboardMemory
{
    /// <summary>当前剪贴板上某个格式的数据字节数;没有这个格式或不是内存块时为 0。</summary>
    public static long Size(uint format)
    {
        if (!ClipboardFormat.IsMemoryBlock(format)) return 0;
        var handle = PInvoke.GetClipboardData(format);
        return handle.IsNull ? 0 : (long)PInvoke.GlobalSize(new HGLOBAL(handle.Value));
    }

    /// <summary>
    /// 复制出某个格式的数据。数据超过 <paramref name="maxBytes"/> 就不读:
    /// 一次复制了几百 MB 的内容时,不该为一条注定被丢弃的记录先把它整个拷进内存。
    /// 内存块可能比真实数据大(按分配粒度取整),需要精确长度的格式由调用方自行截取。
    /// </summary>
    public static byte[]? Read(uint format, long maxBytes)
    {
        if (!TryLock(format, maxBytes, out var global, out var pointer, out var size)) return null;
        try
        {
            return new ReadOnlySpan<byte>(pointer, (int)size).ToArray();
        }
        finally
        {
            PInvoke.GlobalUnlock(global);
        }
    }

    /// <summary>读取以 NUL 结尾的 UTF-16 文本。</summary>
    public static string? ReadText(long maxBytes)
    {
        if (!TryLock(ClipboardFormat.UnicodeText, maxBytes, out var global, out var pointer, out var size)) return null;
        try
        {
            var chars = new ReadOnlySpan<char>(pointer, (int)(size / sizeof(char)));
            var end = chars.IndexOf('\0');
            return new string(end < 0 ? chars : chars[..end]);
        }
        finally
        {
            PInvoke.GlobalUnlock(global);
        }
    }

    /// <summary>读取一个 DWORD 值的格式(隐私标记);没有或太短时为 null。</summary>
    public static int? ReadDword(uint format)
    {
        var data = Read(format, sizeof(int));
        return data is { Length: >= sizeof(int) } ? BitConverter.ToInt32(data) : null;
    }

    /// <summary>
    /// 把数据交给系统:成功后内存归系统所有,失败时由这里释放。
    /// 不允许空数据:零长度的内存块会被系统当作已丢弃。
    /// </summary>
    public static bool Write(uint format, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return false;
        var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)data.Length);
        if (memory.IsNull) return false;
        var target = PInvoke.GlobalLock(memory);
        if (target is null)
        {
            _ = PInvoke.GlobalFree(memory);
            return false;
        }
        data.CopyTo(new Span<byte>(target, data.Length));
        PInvoke.GlobalUnlock(memory);
        if (!PInvoke.SetClipboardData(format, new HANDLE(memory.Value)).IsNull) return true;
        _ = PInvoke.GlobalFree(memory);
        return false;
    }

    private static bool TryLock(uint format, long maxBytes, out HGLOBAL global, out void* pointer, out long size)
    {
        global = default;
        pointer = null;
        size = 0;
        if (!ClipboardFormat.IsMemoryBlock(format)) return false;
        var handle = PInvoke.GetClipboardData(format);
        if (handle.IsNull) return false;
        global = new HGLOBAL(handle.Value);
        size = (long)PInvoke.GlobalSize(global);
        if (size <= 0 || size > maxBytes) return false;
        pointer = PInvoke.GlobalLock(global);
        return pointer is not null;
    }
}
