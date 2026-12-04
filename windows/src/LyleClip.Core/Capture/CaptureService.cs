using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Core.Capture;

/// <summary>
/// 一次剪贴板快照进入历史的完整流程:套用忽略规则、生成条目、保存、按设置裁剪历史。
/// 平台层只负责把系统剪贴板读成快照。只在界面线程使用。
/// </summary>
public sealed class CaptureService(ClipStore store, SettingsStore settings)
{
    private ExclusionRules? _compiledRules;
    private ExclusionPolicy _policy = new(new ExclusionRules());

    /// <summary>一条新内容写入历史后触发,供提示音、图片文字识别等后续处理挂接。</summary>
    public event Action<ClipDraft>? Captured;

    /// <summary>返回 null 表示这次内容被忽略(命中忽略规则、为空或超过大小限制)或保存失败。</summary>
    public ClipDraft? Capture(ClipboardSnapshot snapshot)
    {
        RefreshPolicyIfNeeded();
        if (ClipBuilder.Draft(snapshot, _policy) is not { } draft) return null;
        try
        {
            store.Save(draft);
            Captured?.Invoke(draft);
            store.Trim(settings.Current.MaxItems, settings.Current.RetentionDays);
            return draft;
        }
        catch (Exception error) when (error is SqlException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Capturing the clipboard failed", error);
            return null;
        }
    }

    /// <summary>规则变化时才重新编译正则。</summary>
    private void RefreshPolicyIfNeeded()
    {
        var rules = settings.Current.Exclusion;
        if (rules == _compiledRules) return;
        _policy = new ExclusionPolicy(rules);
        _compiledRules = rules;
    }
}
