namespace LyleClip.Presentation.Tests;

public sealed class UpdateStatusTests
{
    [Theory]
    [InlineData(UpdatePhase.Idle, false, UpdateStatusKind.Hidden)]
    [InlineData(UpdatePhase.Idle, true, UpdateStatusKind.Available)]
    [InlineData(UpdatePhase.Checking, false, UpdateStatusKind.Checking)]
    [InlineData(UpdatePhase.Checking, true, UpdateStatusKind.Checking)]
    [InlineData(UpdatePhase.Failed, false, UpdateStatusKind.Failed)]
    [InlineData(UpdatePhase.Failed, true, UpdateStatusKind.Failed)]
    [InlineData(UpdatePhase.Checked, false, UpdateStatusKind.UpToDate)]
    [InlineData(UpdatePhase.Checked, true, UpdateStatusKind.Available)]
    public void OnlyOneThingIsSaidCheckingThenFailureThenANewVersionThenUpToDate(UpdatePhase phase, bool hasRelease, UpdateStatusKind expected) =>
        Assert.Equal(expected, UpdateStatus.From(phase, hasRelease ? UpdateRig.Release("0.2.0") : null).Kind);

    [Fact]
    public void EnglishTexts()
    {
        using var _ = UiCulture.Use("en-US");
        var release = UpdateRig.Release("0.2.0");

        Assert.Equal("", UpdateStatus.From(UpdatePhase.Idle, null).Text);
        Assert.Equal("Checking for updates…", UpdateStatus.From(UpdatePhase.Checking, null).Text);
        Assert.Equal("Couldn't check for updates. Try again later.", UpdateStatus.From(UpdatePhase.Failed, null).Text);
        Assert.Equal("LyleClip is up to date.", UpdateStatus.From(UpdatePhase.Checked, null).Text);
        Assert.Equal("Version 0.2.0 is available.", UpdateStatus.From(UpdatePhase.Checked, release).Text);
    }

    [Fact]
    public void ChineseTexts()
    {
        using var _ = UiCulture.Use("zh-Hans");
        var release = UpdateRig.Release("0.2.0");

        Assert.Equal("正在检查更新…", UpdateStatus.From(UpdatePhase.Checking, null).Text);
        Assert.Equal("无法检查更新，请稍后再试。", UpdateStatus.From(UpdatePhase.Failed, null).Text);
        Assert.Equal("LyleClip 已是最新版本。", UpdateStatus.From(UpdatePhase.Checked, null).Text);
        Assert.Equal("发现新版本 0.2.0。", UpdateStatus.From(UpdatePhase.Checked, release).Text);
    }

    [Fact]
    public void TheVersionIsShownAsPublishedWithoutTidyingIt() =>
        Assert.Contains("1.02.0", UpdateStatus.From(UpdatePhase.Checked, UpdateRig.Release("1.02.0")).Text, StringComparison.Ordinal);
}
