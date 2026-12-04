using LyleClip.Core.Storage;

namespace LyleClip.Presentation.Tests;

public sealed class TransferStatusTests : IDisposable
{
    private readonly UiCulture _culture = UiCulture.Use("en-US");

    public void Dispose() => _culture.Dispose();

    private static TransferState.Finished Imported(ImportSummary summary) => new TransferState.Finished(new TransferOutcome.Imported(summary));

    [Fact]
    public void IdleShowsNothing()
    {
        var status = TransferStatus.From(TransferKind.Import, TransferState.Idle);
        Assert.Equal(TransferStatusKind.Idle, status.Kind);
        Assert.Equal("", status.Headline);
        Assert.Empty(status.Notes);
    }

    [Fact]
    public void ProgressIsTheFractionDone()
    {
        var status = TransferStatus.From(TransferKind.Import, new TransferState.Running(3, 4));
        Assert.Equal(TransferStatusKind.Running, status.Kind);
        Assert.Equal("Importing…", status.Headline);
        Assert.Equal(0.75, status.Progress);
        Assert.Equal("Exporting…", TransferStatus.From(TransferKind.Export, new TransferState.Running(0, 0)).Headline);
    }

    [Fact]
    public void UnknownTotalMeansIndeterminate() =>
        Assert.Null(TransferStatus.From(TransferKind.Import, new TransferState.Running(0, 0)).Progress);

    [Fact]
    public void ExportReportsTheCount()
    {
        var status = TransferStatus.From(TransferKind.Export, new TransferState.Finished(new TransferOutcome.Exported(1)));
        Assert.Equal(TransferStatusKind.Success, status.Kind);
        Assert.Equal("Exported 1 item", status.Headline);
    }

    [Fact]
    public void ImportExplainsSkippedItemsAndThoseTheLimitsLeftOut()
    {
        var status = TransferStatus.From(TransferKind.Import, Imported(new ImportSummary(Imported: 5, Skipped: 3, LeftOutByLimits: 2)));

        Assert.Equal("Imported 5 items", status.Headline);
        Assert.Equal(2, status.Notes.Count);
        Assert.StartsWith("1 skipped", status.Notes[0], StringComparison.Ordinal);
        Assert.StartsWith("2 didn't fit your history limits", status.Notes[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ItemsLeftOutByLimitsAreNotCountedAsSkippedTwice()
    {
        var status = TransferStatus.From(TransferKind.Import, Imported(new ImportSummary(Imported: 0, Skipped: 4, LeftOutByLimits: 4)));
        Assert.Single(status.Notes);
        Assert.StartsWith("4 didn't fit", status.Notes[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ACleanImportHasNoNotes() =>
        Assert.Empty(TransferStatus.From(TransferKind.Import, Imported(new ImportSummary(Imported: 2))).Notes);

    [Fact]
    public void ExportFailureHasOneReason()
    {
        foreach (var failure in Enum.GetValues<TransferFailure>())
        {
            var status = TransferStatus.From(TransferKind.Export, new TransferState.Failed(failure));
            Assert.Equal(TransferStatusKind.Failure, status.Kind);
            Assert.Equal("The backup could not be saved.", status.Headline);
        }
    }

    [Theory]
    [InlineData(TransferFailure.WrongFormat, "This is not a LyleClip backup.")]
    [InlineData(TransferFailure.Unreadable, "Couldn't read the backup file.")]
    [InlineData(TransferFailure.NewerVersion, "This backup was made by a newer version of LyleClip. Update LyleClip and try again.")]
    [InlineData(TransferFailure.Other, "The import failed.")]
    public void ImportFailureNamesTheReason(TransferFailure failure, string expected) =>
        Assert.Equal(expected, TransferStatus.From(TransferKind.Import, new TransferState.Failed(failure)).Headline);
}
