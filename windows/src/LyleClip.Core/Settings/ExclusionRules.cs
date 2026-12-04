namespace LyleClip.Core.Settings;

/// <summary>用户可配置的忽略规则:来源应用、剪贴板格式、文本正则。</summary>
public sealed record ExclusionRules
{
    /// <summary>主流密码管理器。<c>Since</c> 是加入该项的内置默认项版本,新增默认项时标上新的版本号。</summary>
    private static readonly (string AppId, string Name, int Since)[] DefaultApps =
    [
        ("1password.exe", "1Password", 1),
        ("bitwarden.exe", "Bitwarden", 1),
        ("keepassxc.exe", "KeePassXC", 1),
        ("keepass.exe", "KeePass", 1),
        ("dashlane.exe", "Dashlane", 1),
        ("nordpass.exe", "NordPass", 1),
        ("enpass.exe", "Enpass", 1),
    ];

    /// <summary>
    /// 不是真实的格式名:剪贴板上 <c>CanIncludeInClipboardHistory</c> 格式的数值为 0 时,剪贴板读取层才会产生这一项,
    /// 让"声明不进入历史"和其他机密标记一样能用格式名匹配。
    /// </summary>
    public const string HistoryDisabledFormat = "CanIncludeInClipboardHistory=0";

    /// <summary>声明自己是机密内容的应用会在剪贴板上附带这些格式,剪贴板管理器应当跳过。</summary>
    private static readonly (string Format, int Since)[] DefaultFormats =
    [
        ("ExcludeClipboardContentFromMonitorProcessing", 1),
        ("Clipboard Viewer Ignore", 1),
        (HistoryDisabledFormat, 1),
    ];

    /// <summary>内置默认项的版本号:取各项加入版本的最大值,新增默认项时不必另外维护。</summary>
    public static int CurrentDefaultsRevision { get; } = DefaultApps.Select(app => app.Since).Concat(DefaultFormats.Select(format => format.Since)).Max();

    public static IReadOnlyList<string> DefaultAppIds { get; } = DefaultApps.Select(app => app.AppId).ToArray();

    /// <summary>这些应用多半没有安装,无法向系统查询名称,设置界面用这张表显示。</summary>
    public static IReadOnlyDictionary<string, string> DefaultAppNames { get; } = DefaultApps.ToDictionary(app => app.AppId, app => app.Name);

    public static IReadOnlyList<string> DefaultClipboardFormats { get; } = DefaultFormats.Select(format => format.Format).ToArray();

    public IReadOnlyList<string> AppIds { get; init; } = DefaultAppIds;

    public IReadOnlyList<string> ClipboardFormats { get; init; } = DefaultClipboardFormats;

    public IReadOnlyList<string> RegexPatterns { get; init; } = [];

    /// <summary>
    /// 这份规则已经合入到第几版内置默认项。设置里存的是用户自己的完整列表,新版本新增的默认项要靠它才补得进老用户的列表:
    /// 每一项只补一次,补过之后用户删掉它就不会再回来。
    /// </summary>
    public int DefaultsRevision { get; init; } = CurrentDefaultsRevision;

    /// <summary>把 <paramref name="revision"/> 之后才加入的默认项补到列表末尾。更早加入的默认项不在此列:用户删掉的,就让它保持删掉。</summary>
    public static IReadOnlyList<string> AddingDefaults(IEnumerable<(string Value, int Since)> defaults, IReadOnlyList<string> stored, int revision) =>
        [.. stored, .. defaults.Where(entry => entry.Since > revision && !stored.Contains(entry.Value)).Select(entry => entry.Value)];

    /// <summary>
    /// 读取用户保存的规则:把保存时还不存在的默认项补进去,并升到最新的修订号。
    /// </summary>
    public ExclusionRules WithNewDefaults() => this with
    {
        AppIds = AddingDefaults(DefaultApps.Select(app => (app.AppId, app.Since)), AppIds, DefaultsRevision),
        ClipboardFormats = AddingDefaults(DefaultFormats.Select(format => (format.Format, format.Since)), ClipboardFormats, DefaultsRevision),
        DefaultsRevision = Math.Max(DefaultsRevision, CurrentDefaultsRevision),
    };

    public bool Equals(ExclusionRules? other) =>
        other is not null
        && DefaultsRevision == other.DefaultsRevision
        && ListEquality.SequenceEqual(AppIds, other.AppIds)
        && ListEquality.SequenceEqual(ClipboardFormats, other.ClipboardFormats)
        && ListEquality.SequenceEqual(RegexPatterns, other.RegexPatterns);

    public override int GetHashCode() =>
        HashCode.Combine(DefaultsRevision, ListEquality.Hash(AppIds), ListEquality.Hash(ClipboardFormats), ListEquality.Hash(RegexPatterns));
}
