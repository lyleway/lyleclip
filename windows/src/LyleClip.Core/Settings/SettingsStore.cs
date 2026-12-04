namespace LyleClip.Core.Settings;

/// <summary>设置的内存副本 + JSON 文件持久化。只在界面线程使用。</summary>
public sealed class SettingsStore
{
    private readonly string _path;

    public SettingsStore(string path)
    {
        _path = path;
        Current = File.Exists(path) ? SettingsJson.Read(ReadFile(path)) : new AppSettings();
    }

    public AppSettings Current { get; private set; }

    /// <summary>设置确有变化并已保存后触发,参数是变化前的设置。</summary>
    public event Action<AppSettings>? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        var previous = Current;
        var updated = change(previous);
        if (updated == previous) return;
        Current = updated;
        Persist();
        Changed?.Invoke(previous);
    }

    private static string ReadFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Reading settings failed", error);
            return "";
        }
    }

    /// <summary>保存失败不影响本次运行里的设置。</summary>
    private void Persist()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            AtomicFile.WriteAllText(_path, SettingsJson.Write(Current));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Saving settings failed", error);
        }
    }
}
