namespace LyleClip.Core.Tests;

public class AppCommandTests
{
    [Theory]
    [InlineData("--show", AppCommand.Show)]
    [InlineData("--show-cursor", AppCommand.ShowCursor)]
    [InlineData("--toggle", AppCommand.Toggle)]
    [InlineData("--settings", AppCommand.Settings)]
    [InlineData("--viewer", AppCommand.Viewer)]
    [InlineData("--pause", AppCommand.Pause)]
    [InlineData("--resume", AppCommand.Resume)]
    [InlineData("lyleclip://pause", AppCommand.Pause)]
    [InlineData("LyleClip://Show-Cursor/", AppCommand.ShowCursor)]
    public void RecognizedCommandsParse(string argument, AppCommand expected) => Assert.Equal(expected, AppCommands.Parse(argument));

    [Theory]
    [InlineData("")]
    [InlineData("show")]
    [InlineData("--bogus")]
    [InlineData("--")]
    [InlineData("lyleclip://")]
    [InlineData("https://show")]
    [InlineData("--show --pause")]
    public void UnrecognizedArgumentsAreRejected(string argument) => Assert.Null(AppCommands.Parse(argument));

    [Fact]
    public void EveryCommandHasANameThatParsesBack()
    {
        foreach (var command in Enum.GetValues<AppCommand>())
        {
            Assert.Equal(command, AppCommands.Parse($"--{command.Name()}"));
            Assert.Equal(command, AppCommands.Parse($"lyleclip://{command.Name()}"));
        }
    }

    [Fact]
    public void TheFirstRecognizedArgumentWins()
    {
        Assert.Equal(AppCommand.Settings, AppCommands.FromArguments(["C:\\x", "--unknown", "--settings", "--pause"]));
        Assert.Null(AppCommands.FromArguments([]));
        Assert.Null(AppCommands.FromArguments(["--unknown"]));
    }
}
