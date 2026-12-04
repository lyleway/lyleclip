using LyleClip.Platform.Shell;

namespace LyleClip.Platform.Tests;

public class ShellActionsTests
{
    [Theory]
    [InlineData("https://example.com/a?b=c#d")]
    [InlineData("http://example.com")]
    [InlineData("  https://example.com  ")]
    [InlineData("HTTPS://EXAMPLE.COM")]
    [InlineData("ftp://files.example.com/pub")]
    [InlineData("mailto:someone@example.com")]
    public void CommonInternetLinksAreSafe(string text) => Assert.True(ShellActions.IsSafeLink(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a link")]
    [InlineData("example.com")]
    [InlineData(@"C:\Windows\System32\calc.exe")]
    [InlineData(@"\\server\share\file.exe")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ms-msdt:/id PCWDiagnostic /skip force /param \"IT_RebrowseForFile=?\"")]
    [InlineData("search-ms:query=secret")]
    [InlineData("steam://run/1")]
    [InlineData("vscode://file/C:/secret")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    public void EverythingElseIsNeverHandedToTheSystem(string text)
    {
        Assert.False(ShellActions.IsSafeLink(text));
        Assert.False(ShellActions.OpenLink(text));
    }

    [Fact]
    public void RevealingSomethingThatNoLongerExistsDoesNothing() =>
        ShellActions.Reveal(Path.Combine(Path.GetTempPath(), $"lyleclip-{Guid.NewGuid():N}", "gone.txt"));
}
