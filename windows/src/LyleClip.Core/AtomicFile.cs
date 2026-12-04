namespace LyleClip.Core;

/// <summary>先写临时文件再改名:写到一半失败或断电,目标文件要么是旧的完整内容,要么是新的完整内容,不会残缺。</summary>
internal static class AtomicFile
{
    public static void WriteAllBytes(string path, byte[] data) => Write(path, staging => File.WriteAllBytes(staging, data));

    public static void WriteAllText(string path, string text) => Write(path, staging => File.WriteAllText(staging, text));

    private static void Write(string path, Action<string> writeTo)
    {
        var staging = path + ".partial";
        try
        {
            writeTo(staging);
            File.Move(staging, path, overwrite: true);
        }
        catch
        {
            // 失败时不留下半截的临时文件
            FileCleanup.TryDeleteFile(staging);
            throw;
        }
    }
}
