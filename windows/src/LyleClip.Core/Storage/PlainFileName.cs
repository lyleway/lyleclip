namespace LyleClip.Core.Storage;

/// <summary>
/// 数据库里的图片文件名只可能是内容哈希加扩展名,但备份文件是外部输入,不能信任。
/// 这里只放行最保守的一类名字:字母、数字、下划线、连字符、点;不含路径分隔符、盘符冒号,也不是 Windows 的保留设备名(CON、NUL 等),
/// 这样拼进图片目录之后,不可能指向目录之外,也不会被系统当成设备去打开。
/// </summary>
internal static class PlainFileName
{
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static bool IsValid(string name)
    {
        if (name.Length == 0 || name is "." or ".." || name.EndsWith('.')) return false;
        if (!name.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.')) return false;
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return !ReservedDeviceNames.Contains(dot < 0 ? name : name[..dot]);
    }
}
