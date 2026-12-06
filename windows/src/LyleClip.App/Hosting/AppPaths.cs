namespace LyleClip.App.Hosting;

/// <summary>应用的数据都放在一个目录里,卸载时删掉它即可。</summary>
internal sealed class AppPaths(string directory)
{
    /// <summary>设置环境变量可以改用别的数据目录,测试与便携使用借此与日常数据隔离。</summary>
    public const string DirectoryVariable = "LYLECLIP_DATA_DIR";

    public string Directory { get; } = directory;

    public string Settings => Path.Combine(Directory, "settings.json");

    public string Log => Path.Combine(Directory, "lyleclip.log");

    /// <summary>来源应用的图标。复制那一刻应用还开着才取得到,存下来之后重启也能显示。</summary>
    public string AppIcons => Path.Combine(Directory, "app-icons");

    /// <summary>欢迎页只在全新安装的第一次启动出现一次;这个文件记录它已经出现过。</summary>
    public string WelcomeMarker => Path.Combine(Directory, "welcomed");

    /// <summary>上次成功检查更新的时间:每天只问 GitHub 一次,重启应用也不例外。</summary>
    public string LastUpdateCheck => Path.Combine(Directory, "update-check");

    public static AppPaths FromEnvironment() => new(
        Environment.GetEnvironmentVariable(DirectoryVariable) is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LyleClip"));
}
