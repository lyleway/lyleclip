using System.Text.Json.Serialization;

namespace LyleClip.Core.Settings;

public enum PanelPlacement
{
    Right,
    Left,
}

/// <summary>列表样式:卡片 / 紧凑单行 / 双列网格。</summary>
public enum ListStyle
{
    Cards,
    Compact,
    Grid,
}

public enum AppLanguage
{
    System,
    English,
    SimplifiedChinese,
}

public sealed record AppSettings
{
    /// <summary>设置里"最多保留"提供的档位;另有"不限",即 0。</summary>
    public static IReadOnlyList<int> HistoryLimitChoices { get; } = [100, 500, 1000, 5000, 10000];

    public PanelPlacement Placement { get; init; } = PanelPlacement.Right;

    public ListStyle ListStyle { get; init; } = ListStyle.Cards;

    public bool ShowsTrayIcon { get; init; } = true;

    public HotKeySpec HotKey { get; init; } = HotKeySpec.DefaultPanel;

    /// <summary>在鼠标位置唤出面板。默认不设置:全局组合键是对系统的一次占用,由用户决定要不要。</summary>
    public HotKeySpec? CursorHotKey { get; init; }

    /// <summary>
    /// 不借助面板,直接把最新一条以纯文本粘贴到当前应用。默认不设置:全局组合键是对系统的一次占用,由用户决定要不要。
    /// </summary>
    public HotKeySpec? PasteLatestPlainTextHotKey { get; init; }

    /// <summary>暂停 / 继续记录剪贴板。</summary>
    public HotKeySpec? PauseHotKey { get; init; }

    public bool AutoPaste { get; init; } = true;

    public bool PlainTextByDefault { get; init; }

    /// <summary>粘贴后把条目提到最前;关闭后条目留在它被复制时的位置。</summary>
    public bool MoveToTopAfterPasting { get; init; } = true;

    public bool PlaysSoundOnCopy { get; init; }

    /// <summary>历史最多保留的条目数,0 表示不限。</summary>
    public int MaxItems { get; init; } = 1000;

    /// <summary>历史保留的天数,0 表示不限。</summary>
    public int RetentionDays { get; init; }

    public ExclusionRules Exclusion { get; init; } = new();

    public AppLanguage Language { get; init; } = AppLanguage.System;

    /// <summary>每天向 GitHub 问一次有没有新版本。默认开启:这个应用不会自己更新,不主动告知,用户永远不会知道有新版。</summary>
    public bool ChecksForUpdates { get; init; } = true;

    /// <summary>已分配出去的全局快捷键,录入新组合键时据此避免两个功能共用同一个。</summary>
    [JsonIgnore]
    public IReadOnlyList<HotKeySpec> AssignedHotKeys =>
        [HotKey, .. new[] { CursorHotKey, PasteLatestPlainTextHotKey, PauseHotKey }.OfType<HotKeySpec>()];

    /// <summary>暂停记录时图标始终显示:否则隐藏图标的用户按下暂停快捷键后,没有任何地方能看出现在没在记录。</summary>
    public bool IsTrayIconVisible(bool whileRecordingPaused) => ShowsTrayIcon || whileRecordingPaused;

    /// <summary>要完整容纳 <paramref name="count"/> 条历史,"最多保留"至少要设成多少:当前上限够用就不变,档位都不够时为不限(0)。</summary>
    public int HistoryLimit(int toHold)
    {
        if (MaxItems <= 0 || toHold <= MaxItems) return MaxItems;
        var choice = HistoryLimitChoices.Where(limit => limit >= toHold).Cast<int?>().FirstOrDefault();
        return choice ?? 0;
    }
}
