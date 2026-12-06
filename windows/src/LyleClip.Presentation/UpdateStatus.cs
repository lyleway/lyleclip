using LyleClip.Core.Updates;

namespace LyleClip.Presentation;

public enum UpdateStatusKind
{
    /// <summary>从没检查过:什么都不说。</summary>
    Hidden,
    Checking,
    Failed,
    UpToDate,
    Available,
}

/// <summary>设置"关于"页里检查结果那一行说的话。</summary>
public sealed record UpdateStatus(UpdateStatusKind Kind, string Text)
{
    /// <summary>一次只说一件事:正在检查 &gt; 刚才没检查成 &gt; 有新版本 &gt; 已是最新。</summary>
    public static UpdateStatus From(UpdatePhase phase, ReleaseInfo? available) => (phase, available) switch
    {
        (UpdatePhase.Checking, _) => new UpdateStatus(UpdateStatusKind.Checking, Strings.AboutChecking),
        (UpdatePhase.Failed, _) => new UpdateStatus(UpdateStatusKind.Failed, Strings.AboutCheckFailed),
        (_, { } release) => new UpdateStatus(UpdateStatusKind.Available, UiText.Format(Strings.AboutUpdateAvailable, release.Version.Text)),
        (UpdatePhase.Checked, null) => new UpdateStatus(UpdateStatusKind.UpToDate, Strings.AboutUpToDate),
        _ => new UpdateStatus(UpdateStatusKind.Hidden, ""),
    };
}
