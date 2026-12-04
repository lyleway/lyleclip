namespace LyleClip.Core.Tests;

public sealed class LogFileTests : IDisposable
{
    private readonly TestWorkspace _space = new();
    private readonly Action<string> _originalSink = Log.Sink;

    private string LogPath => Path.Combine(_space.Directory, "logs", "lyleclip.log");

    public void Dispose()
    {
        Log.Sink = _originalSink;
        _space.Dispose();
    }

    [Fact]
    public void ErrorsAreAppendedWithATimestampAndTheDirectoryIsCreated()
    {
        LogFile.Attach(LogPath);

        Log.Error("first");
        Log.Error("second", new InvalidOperationException("boom"));

        var lines = File.ReadAllLines(LogPath);
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} first$", lines[0]);
        Assert.EndsWith("second: InvalidOperationException: boom", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AFullLogIsRotatedSoTheDiskKeepsAtMostTwoFiles()
    {
        LogFile.Attach(LogPath, maxBytes: 200);

        foreach (var index in Enumerable.Range(0, 30)) Log.Error($"entry {index:D2} padding padding padding");

        Assert.True(File.Exists(LogPath + ".old"));
        Assert.True(new FileInfo(LogPath).Length < 400);
        Assert.Contains("entry 29", File.ReadAllText(LogPath), StringComparison.Ordinal);
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(LogPath)!).Length);
    }

    [Fact]
    public void AFileThatCannotBeWrittenNeverBreaksTheCaller()
    {
        Directory.CreateDirectory(LogPath);
        LogFile.Attach(LogPath);

        var failure = Record.Exception(() => Log.Error("nowhere to go"));

        Assert.Null(failure);
    }
}
