using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Core.Capture;

/// <summary>
/// 一次剪贴板快照进入历史的完整流程:套用忽略规则、生成条目、保存、按设置裁剪历史。
/// 平台层只负责把系统剪贴板读成快照。只在界面线程使用。
/// </summary>
public sealed class CaptureService(ClipStore store, SettingsStore settings, TimeProvider? clock = null)
{
    /// <summary>
    /// 同一内容紧接着再来一次,多半不是用户又复制了一遍:Windows 上不少程序一次复制会触发两次剪贴板变化
    /// (系统把数据整体刷新一遍、或分几步写入)。窗口之内的重复视为同一次复制,不重复入库、不重复提示。
    /// </summary>
    private static readonly TimeSpan EchoWindow = TimeSpan.FromMilliseconds(1500);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private ExclusionRules? _compiledRules;
    private ExclusionPolicy _policy = new(new ExclusionRules());
    private ClipDraft? _previous;

    /// <summary>一条新内容写入历史后触发,供提示音、图片文字识别等后续处理挂接。</summary>
    public event Action<ClipDraft>? Captured;

    /// <summary>返回 null 表示这次内容被忽略(命中忽略规则、为空、超过大小限制、是上一次的重复)或保存失败。</summary>
    public ClipDraft? Capture(ClipboardSnapshot snapshot)
    {
        RefreshPolicyIfNeeded();
        if (ClipBuilder.Draft(snapshot, _policy, now: _clock.GetUtcNow()) is not { } draft || IsEchoOfPrevious(draft)) return null;
        try
        {
            store.Save(draft);
            _previous = draft;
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

    private bool IsEchoOfPrevious(ClipDraft draft) => _previous is { } previous && previous.Hash == draft.Hash && draft.Date - previous.Date < EchoWindow;

    /// <summary>规则变化时才重新编译正则。</summary>
    private void RefreshPolicyIfNeeded()
    {
        var rules = settings.Current.Exclusion;
        if (rules == _compiledRules) return;
        _policy = new ExclusionPolicy(rules);
        _compiledRules = rules;
    }
}
