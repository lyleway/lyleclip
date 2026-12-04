using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>忽略列表里的一个应用。</summary>
public sealed record ExcludedApp(string Id, string Name);

/// <summary>忽略规则:来源应用、剪贴板格式、文本正则。</summary>
public sealed partial class SettingsViewModel
{
    private IReadOnlyList<ExcludedApp> _excludedApps = [];

    /// <summary>名字来自三处:内置的密码管理器、历史里出现过的应用、用户刚添加的应用;都没有时显示可执行文件名。</summary>
    private readonly Dictionary<string, string> _appNames = new(ExclusionRules.DefaultAppNames, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ExcludedApp> ExcludedApps => _excludedApps;

    public IReadOnlyList<string> IgnoredFormats => _store.Current.Exclusion.ClipboardFormats;

    public IReadOnlyList<string> IgnoredPatterns => _store.Current.Exclusion.RegexPatterns;

    /// <summary>"添加应用"菜单里的候选:正在运行、且还没被忽略的应用。</summary>
    public IReadOnlyList<AppIdentity> AddableApps()
    {
        var ignored = _store.Current.Exclusion.AppIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. _actions.RunningApps().Where(app => !ignored.Contains(app.Id))];
    }

    /// <summary>弹出文件对话框选一个程序加入忽略列表;用户取消或已经在列表里时什么都不做。</summary>
    public void ChooseAndAddApp()
    {
        if (_actions.ChooseApplication() is { } app) AddApp(app);
    }

    public void AddApp(AppIdentity app)
    {
        _appNames[app.Id] = app.Name;
        ChangeExclusion(rules => ContainsApp(rules, app.Id) ? rules : rules with { AppIds = [.. rules.AppIds, app.Id] });
    }

    public void RemoveApp(string id) =>
        ChangeExclusion(rules => rules with { AppIds = [.. rules.AppIds.Where(existing => !SameApp(existing, id))] });

    public bool CanAddFormat(string draft) => CanAdd(draft, IgnoredFormats, static _ => true);

    public void AddFormat(string draft)
    {
        if (!CanAddFormat(draft)) return;
        var format = draft.Trim();
        ChangeExclusion(rules => rules with { ClipboardFormats = [.. rules.ClipboardFormats, format] });
    }

    public void RemoveFormat(string format) =>
        ChangeExclusion(rules => rules with { ClipboardFormats = [.. rules.ClipboardFormats.Where(existing => existing != format)] });

    public bool CanAddPattern(string draft) => CanAdd(draft, IgnoredPatterns, ExclusionPolicy.IsValidPattern);

    /// <summary>输入框里有内容、但不是合法正则:界面据此提示"无效的正则表达式"。</summary>
    public static bool IsInvalidPattern(string draft) => draft.Trim() is { Length: > 0 } pattern && !ExclusionPolicy.IsValidPattern(pattern);

    public void AddPattern(string draft)
    {
        if (!CanAddPattern(draft)) return;
        var pattern = draft.Trim();
        ChangeExclusion(rules => rules with { RegexPatterns = [.. rules.RegexPatterns, pattern] });
    }

    public void RemovePattern(string pattern) =>
        ChangeExclusion(rules => rules with { RegexPatterns = [.. rules.RegexPatterns.Where(existing => existing != pattern)] });

    public void RestoreDefaultExclusionRules() => Change(settings => settings with { Exclusion = new ExclusionRules() });

    private static bool CanAdd(string draft, IReadOnlyList<string> existing, Func<string, bool> isValid) =>
        draft.Trim() is { Length: > 0 } value && isValid(value) && !existing.Contains(value);

    private static bool SameApp(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsApp(ExclusionRules rules, string id) => rules.AppIds.Any(existing => SameApp(existing, id));

    private void ChangeExclusion(Func<ExclusionRules, ExclusionRules> change) =>
        Change(settings => settings with { Exclusion = change(settings.Exclusion) });

    /// <summary>历史里的应用只在窗口打开时查一次:设置窗口开着的时候它们几乎不会变,不值得每次改设置都查一遍库。</summary>
    private void LearnKnownApps()
    {
        foreach (var app in _actions.KnownApps()) _appNames.TryAdd(app.Id, app.Name);
    }

    private void RefreshExclusions()
    {
        _excludedApps = [.. _store.Current.Exclusion.AppIds.Select(id => new ExcludedApp(id, _appNames.GetValueOrDefault(id, id)))];
    }
}
