using LyleClip.Core;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation;

public enum TransferKind
{
    Export,
    Import,
}

public enum TransferFailure
{
    WrongFormat,
    Unreadable,
    NewerVersion,
    Other,
}

/// <summary>一次导入或导出的结果。</summary>
public abstract record TransferOutcome
{
    private TransferOutcome()
    {
    }

    public sealed record Imported(ImportSummary Summary) : TransferOutcome;

    public sealed record Exported(int Items) : TransferOutcome;
}

public abstract record TransferState
{
    public static TransferState Idle { get; } = new IdleState();

    private TransferState()
    {
    }

    public sealed record Running(int Done, int Total) : TransferState;

    public sealed record Finished(TransferOutcome Outcome) : TransferState;

    public sealed record Failed(TransferFailure Failure) : TransferState;

    private sealed record IdleState : TransferState;
}

/// <summary>
/// 设置里一项导入 / 导出任务的状态机。选择文件、读写数据由宿主完成,这里只管进度与结果的展示状态。
/// </summary>
/// <param name="kind">任务的种类,决定进度与失败原因的措辞。</param>
/// <param name="runner">宿主返回 null 表示用户在选择文件或确认的环节取消了,状态保持不变。</param>
public sealed class DataTransferModel(TransferKind kind, Func<IProgress<ArchiveProgress>, Task<TransferOutcome?>> runner) : ObservableObject
{
    private TransferState _state = TransferState.Idle;

    public TransferState State
    {
        get => _state;
        private set
        {
            if (!Set(ref _state, value)) return;
            Raise(nameof(IsRunning));
            Raise(nameof(Status));
        }
    }

    /// <summary>该显示给用户的进度、结果或失败原因。</summary>
    public TransferStatus Status => TransferStatus.From(kind, _state);

    public bool IsRunning => _state is TransferState.Running;

    public async Task StartAsync()
    {
        if (IsRunning) return;
        var previous = State;
        State = new TransferState.Running(0, 0);
        try
        {
            var outcome = await runner(new InlineProgress(report => State = new TransferState.Running(report.Done, report.Total)));
            State = outcome is null ? previous : new TransferState.Finished(outcome);
        }
        catch (DataTransferException error)
        {
            State = new TransferState.Failed(Translate(error.Failure));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // 任务边界:任何失败都以"失败"呈现给用户,而不是让界面崩溃
            Log.Error("Data transfer failed", error);
            State = new TransferState.Failed(TransferFailure.Other);
        }
    }

    private static TransferFailure Translate(DataTransferFailure failure) => failure switch
    {
        DataTransferFailure.WrongFormat => TransferFailure.WrongFormat,
        DataTransferFailure.Unreadable => TransferFailure.Unreadable,
        DataTransferFailure.NewerVersion => TransferFailure.NewerVersion,
        _ => TransferFailure.Other,
    };

    /// <summary>同步转交进度:<see cref="Progress{T}"/> 会把回调排到稍后执行,界面可能先看到"完成"再看到最后一次进度。</summary>
    private sealed class InlineProgress(Action<ArchiveProgress> report) : IProgress<ArchiveProgress>
    {
        public void Report(ArchiveProgress value) => report(value);
    }
}
