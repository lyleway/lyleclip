namespace LyleClip.Presentation;

/// <summary>
/// 剪贴板里的路径一律是 Windows 路径。表示层是跨平台的,不能用 <see cref="Path"/>:
/// 在非 Windows 系统上它不把反斜杠当分隔符。
/// </summary>
public static class PathText
{
    private static readonly char[] Separators = ['\\', '/'];

    /// <summary>最后一级的名字;文件夹路径末尾的分隔符不算。盘符根目录(<c>C:\</c>)没有名字,原样返回。</summary>
    public static string FileName(string path)
    {
        var trimmed = path.TrimEnd(Separators);
        if (trimmed.Length == 0 || trimmed.EndsWith(':')) return path;
        return trimmed[(trimmed.LastIndexOfAny(Separators) + 1)..];
    }
}
