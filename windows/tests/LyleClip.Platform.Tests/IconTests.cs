using LyleClip.Platform.Shell;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

public class IconTests
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Fact]
    public void AnIconIsExtractedFromAProgramFileAtTheRequestedSize()
    {
        using var icon = NativeIcon.Load(Notepad, 32);

        Assert.NotNull(icon);
        Assert.NotEqual(0, icon.Handle);
    }

    [Fact]
    public void AMissingFileHasNoIcon()
    {
        Assert.Null(NativeIcon.Load(Path.Combine(Path.GetTempPath(), "lyleclip-missing", "none.exe"), 32));
    }

    [Fact]
    public void TheSmallIconSizeFollowsTheSystemMetrics()
    {
        Assert.InRange(NativeIcon.SmallSize, 16, 64);
    }

    [Fact]
    public void AnAppSeenWhileRunningHasItsIconEncodedAsPng()
    {
        var taskbar = new HWND(Desktop.Taskbar);
        var shell = WindowOwner.Identity(taskbar);

        var png = ProgramIcons.AppPng(shell!.Id, 64);

        Assert.NotNull(png);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }

    [Fact]
    public void AnAppThatWasNeverSeenHasNoIcon()
    {
        Assert.Null(ProgramIcons.AppPng("never-seen.exe", 64));
    }

    [Theory]
    [InlineData(".txt", false)]
    [InlineData(".pdf", false)]
    [InlineData("", true)]
    public Task AFileTypeHasAFrozenIconThatIsUsableOnAnyThread(string extension, bool isFolder) => UiThread.RunAsync(async () =>
    {
        var icon = ProgramIcons.FileType(extension, isFolder);

        Assert.NotNull(icon);
        Assert.True(icon.IsFrozen);
        Assert.True(icon.PixelWidth >= 16);
        await Task.Run(() => Assert.True(icon.PixelHeight >= 16));
    });

    [Fact]
    public void AnUnregisteredFileTypeGetsTheGenericFileIcon()
    {
        Assert.NotNull(ProgramIcons.FileType(".definitely-not-a-registered-type", isFolder: false));
    }
}
