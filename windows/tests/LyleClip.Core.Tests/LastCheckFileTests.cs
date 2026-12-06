using LyleClip.Core.Updates;

namespace LyleClip.Core.Tests;

public sealed class LastCheckFileTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    private string PathInSpace => Path.Combine(_space.Directory, "last-update-check");

    public void Dispose() => _space.Dispose();

    [Fact]
    public void AMissingFileMeansNeverChecked() => Assert.Null(new LastCheckFile(PathInSpace).Read());

    [Fact]
    public void TheTimeSurvivesTheRoundTripToTheSameInstant()
    {
        var time = new DateTimeOffset(2026, 12, 5, 12, 34, 56, 789, TimeSpan.FromHours(8));
        new LastCheckFile(PathInSpace).Write(time);

        var read = new LastCheckFile(PathInSpace).Read();

        Assert.Equal(time.UtcDateTime, read?.UtcDateTime);
    }

    [Fact]
    public void AnUnreadableFileMeansNeverChecked()
    {
        File.WriteAllText(PathInSpace, "yesterday-ish");
        Assert.Null(new LastCheckFile(PathInSpace).Read());

        File.WriteAllText(PathInSpace, "");
        Assert.Null(new LastCheckFile(PathInSpace).Read());
    }

    [Fact]
    public void ALaterWriteReplacesTheEarlierOneAndLeavesNoTemporaryFile()
    {
        var file = new LastCheckFile(PathInSpace);
        file.Write(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        file.Write(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), file.Read());
        Assert.Equal(["last-update-check"], Directory.GetFiles(_space.Directory).Select(Path.GetFileName));
    }

    [Fact]
    public void WritingCreatesTheFolderWhenItIsMissing()
    {
        var nested = Path.Combine(_space.Directory, "not", "yet", "there", "last-update-check");
        new LastCheckFile(nested).Write(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero));
        Assert.NotNull(new LastCheckFile(nested).Read());
    }

    [Fact]
    public void AFailedWriteIsNotAnError()
    {
        var blocker = Path.Combine(_space.Directory, "blocker");
        File.WriteAllText(blocker, "a file where a folder is needed");
        var file = new LastCheckFile(Path.Combine(blocker, "last-update-check"));

        file.Write(Now());

        Assert.Null(file.Read());
    }

    private static DateTimeOffset Now() => new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
}
