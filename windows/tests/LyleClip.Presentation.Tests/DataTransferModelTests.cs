using LyleClip.Core.Storage;

namespace LyleClip.Presentation.Tests;

public sealed class DataTransferModelTests
{
    private sealed class Unexpected : Exception;

    private static TransferOutcome.Imported Imported(int imported, int skipped = 0) => new(new ImportSummary(imported, skipped));

    [Fact]
    public async Task SuccessfulImportShowsTheSummary()
    {
        List<TransferState> seen = [];
        DataTransferModel? model = null;
        model = new DataTransferModel(TransferKind.Import, progress =>
        {
            progress.Report(new ArchiveProgress(1, 4));
            seen.Add(model!.State);
            progress.Report(new ArchiveProgress(4, 4));
            seen.Add(model.State);
            return Task.FromResult<TransferOutcome?>(Imported(4, 1));
        });

        await model.StartAsync();

        Assert.Equal([new TransferState.Running(1, 4), new TransferState.Running(4, 4)], seen);
        Assert.Equal(new TransferState.Finished(Imported(4, 1)), model.State);
        Assert.False(model.IsRunning);
    }

    [Fact]
    public async Task ExportReportsHowManyItemsWereWritten()
    {
        var model = new DataTransferModel(TransferKind.Export, _ => Task.FromResult<TransferOutcome?>(new TransferOutcome.Exported(12)));
        await model.StartAsync();
        Assert.Equal(new TransferState.Finished(new TransferOutcome.Exported(12)), model.State);
    }

    [Fact]
    public async Task CancellingTheFilePickerKeepsTheEarlierResult()
    {
        var answers = new Queue<TransferOutcome?>([Imported(2), null]);
        var model = new DataTransferModel(TransferKind.Import, _ => Task.FromResult(answers.Dequeue()));

        await model.StartAsync();
        await model.StartAsync();

        Assert.Equal(new TransferState.Finished(Imported(2)), model.State);
    }

    [Fact]
    public async Task CancellingTheFirstTimeLeavesTheModelIdle()
    {
        var model = new DataTransferModel(TransferKind.Import, _ => Task.FromResult<TransferOutcome?>(null));
        await model.StartAsync();
        Assert.Equal(TransferState.Idle, model.State);
    }

    [Fact]
    public async Task FailuresAreTranslatedForTheUser()
    {
        var errors = new Queue<Exception>([
            new DataTransferException(DataTransferFailure.WrongFormat),
            new DataTransferException(DataTransferFailure.Unreadable),
            new DataTransferException(DataTransferFailure.NewerVersion),
            new Unexpected(),
        ]);
        var model = new DataTransferModel(TransferKind.Import, _ => throw errors.Dequeue());

        await model.StartAsync();
        Assert.Equal(new TransferState.Failed(TransferFailure.WrongFormat), model.State);
        await model.StartAsync();
        Assert.Equal(new TransferState.Failed(TransferFailure.Unreadable), model.State);
        await model.StartAsync();
        Assert.Equal(new TransferState.Failed(TransferFailure.NewerVersion), model.State);
        await model.StartAsync();
        Assert.Equal(new TransferState.Failed(TransferFailure.Other), model.State);
    }

    [Fact]
    public async Task ASecondStartWhileRunningIsIgnored()
    {
        var calls = 0;
        DataTransferModel? model = null;
        model = new DataTransferModel(TransferKind.Import, async _ =>
        {
            calls++;
            await model!.StartAsync();
            return Imported(1);
        });

        await model.StartAsync();

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task TheRunningFlagFollowsTheStateForBindings()
    {
        List<bool> running = [];
        DataTransferModel? model = null;
        model = new DataTransferModel(TransferKind.Import, _ => Task.FromResult<TransferOutcome?>(Imported(1)));
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DataTransferModel.IsRunning)) running.Add(model.IsRunning);
        };

        await model.StartAsync();

        Assert.Equal([true, false], running);
    }
}
