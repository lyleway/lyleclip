namespace LyleClip.Presentation;

public enum TransferStatusKind
{
    Idle,
    Running,
    Success,
    Failure,
}

/// <summary>设置里一行导入 / 导出任务右侧显示的内容。</summary>
/// <param name="Headline">一句话的进度、结果或失败原因。</param>
/// <param name="Notes">结果下面补充的说明,没有时为空。</param>
/// <param name="Progress">0 到 1 的进度;总数未知时为 null。</param>
public sealed record TransferStatus(TransferStatusKind Kind, string Headline, IReadOnlyList<string> Notes, double? Progress = null)
{
    public static TransferStatus Idle { get; } = new(TransferStatusKind.Idle, "", []);

    public static TransferStatus From(TransferKind kind, TransferState state) => state switch
    {
        TransferState.Running running => new TransferStatus(
            TransferStatusKind.Running,
            kind == TransferKind.Export ? Strings.TransferExporting : Strings.TransferImporting,
            [],
            running.Total > 0 ? (double)running.Done / running.Total : null),
        TransferState.Finished { Outcome: TransferOutcome.Exported exported } =>
            new TransferStatus(TransferStatusKind.Success, UiText.Exported(exported.Items), []),
        TransferState.Finished { Outcome: TransferOutcome.Imported imported } => Imported(imported),
        TransferState.Failed failed => new TransferStatus(TransferStatusKind.Failure, FailureText(kind, failed.Failure), []),
        _ => Idle,
    };

    private static TransferStatus Imported(TransferOutcome.Imported outcome)
    {
        var summary = outcome.Summary;
        List<string> notes = [];
        var otherSkipped = summary.Skipped - summary.LeftOutByLimits;
        if (otherSkipped > 0) notes.Add(UiText.Format(Strings.TransferSkipped, otherSkipped));
        if (summary.LeftOutByLimits > 0) notes.Add(UiText.Format(Strings.TransferLeftOut, summary.LeftOutByLimits));
        return new TransferStatus(TransferStatusKind.Success, UiText.Imported(summary.Imported), notes);
    }

    /// <summary>导出只可能败在写文件上,原因对用户没有区别;导入的失败原因各有不同的补救办法。</summary>
    private static string FailureText(TransferKind kind, TransferFailure failure) => (kind, failure) switch
    {
        (TransferKind.Export, _) => Strings.TransferExportFailed,
        (_, TransferFailure.WrongFormat) => Strings.TransferWrongFormat,
        (_, TransferFailure.Unreadable) => Strings.TransferUnreadable,
        (_, TransferFailure.NewerVersion) => Strings.TransferNewerVersion,
        _ => Strings.TransferFailed,
    };
}
