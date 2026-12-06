namespace LyleClip.Presentation.Tests;

public sealed class UpdateViewModelTests : IDisposable
{
    private readonly UpdateRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ANewerReleaseIsOffered()
    {
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();

        await model.CheckNowAsync();

        Assert.Equal(UpdatePhase.Checked, model.Phase);
        Assert.Equal(UpdateRig.Release("0.2.0"), model.Available);
        Assert.Equal(new UpdateStatus(UpdateStatusKind.Available, "Version 0.2.0 is available."), model.Status);
    }

    [Theory]
    [InlineData("0.1.1")]
    [InlineData("0.1.1.0")]
    [InlineData("0.1")]
    [InlineData("0.1.0")]
    [InlineData("0.0.9")]
    public async Task AReleaseThatIsNotNewerIsNotOffered(string released)
    {
        _rig.Succeeds(released);
        var model = _rig.Create("0.1.1");

        await model.CheckNowAsync();

        Assert.Null(model.Available);
        Assert.Equal(UpdateStatusKind.UpToDate, model.Status.Kind);
    }

    [Fact]
    public async Task NoReleaseForThisPlatformMeansNothingToOffer()
    {
        _rig.Succeeds(null);
        var model = _rig.Create();

        await model.CheckNowAsync();

        Assert.Null(model.Available);
        Assert.Equal(UpdateStatusKind.UpToDate, model.Status.Kind);
    }

    [Fact]
    public async Task AnUnknownCurrentVersionNeverOffersAnything()
    {
        _rig.Succeeds("99.0");
        var model = _rig.Create(current: null);

        await model.CheckNowAsync();

        Assert.Null(model.Available);
    }

    [Fact]
    public async Task AFailedManualCheckIsShownButKeepsTheNewVersionAlreadyFound()
    {
        _rig.Succeeds("0.2.0");
        _rig.Fails();
        var model = _rig.Create();
        await model.CheckNowAsync();

        await model.CheckNowAsync();

        Assert.Equal(UpdatePhase.Failed, model.Phase);
        Assert.Equal(UpdateStatusKind.Failed, model.Status.Kind);
        Assert.Equal("Couldn't check for updates. Try again later.", model.Status.Text);
        Assert.Equal("0.2.0", model.Available?.Version.Text);
    }

    [Fact]
    public async Task ALaterSuccessfulCheckReplacesWhatWasKnownAndClearsTheFailure()
    {
        _rig.Fails();
        _rig.Succeeds("0.2.0");
        _rig.Succeeds("0.3.0");
        _rig.Succeeds("0.1.1");
        var model = _rig.Create();

        await model.CheckNowAsync();
        Assert.Equal(UpdateStatusKind.Failed, model.Status.Kind);

        await model.CheckNowAsync();
        Assert.Equal("0.2.0", model.Available?.Version.Text);
        Assert.Equal(UpdatePhase.Checked, model.Phase);

        await model.CheckNowAsync();
        Assert.Equal("0.3.0", model.Available?.Version.Text);

        await model.CheckNowAsync();
        Assert.Null(model.Available);
        Assert.Equal(UpdateStatusKind.UpToDate, model.Status.Kind);
    }

    [Fact]
    public async Task AnUnexpectedErrorIsAFailureTooAndNeverLeavesTheCheckHanging()
    {
        _rig.Fails(new InvalidOperationException("boom"));
        var model = _rig.Create();

        await model.CheckNowAsync();

        Assert.Equal(UpdatePhase.Failed, model.Phase);
        Assert.False(model.IsChecking);
    }

    [Fact]
    public async Task ACheckInProgressIsNotSentTwice()
    {
        _rig.HoldsFetches = true;
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();

        var first = model.CheckNowAsync();
        Assert.True(model.IsChecking);
        Assert.Equal(UpdateStatusKind.Checking, model.Status.Kind);
        await model.CheckNowAsync();
        Assert.Equal(1, _rig.Fetches);

        _rig.FinishHeldFetches();
        await first;

        Assert.False(model.IsChecking);
        Assert.Equal("0.2.0", model.Available?.Version.Text);
        Assert.Equal(1, _rig.Fetches);
    }

    [Fact]
    public async Task OpeningTheReleaseHandsItsPageToTheBrowser()
    {
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();

        model.OpenAvailableRelease();
        Assert.Empty(_rig.Opened);

        await model.CheckNowAsync();
        model.OpenAvailableRelease();

        Assert.Equal([new Uri("https://github.com/lyleway/lyleclip/releases/tag/windows-v0.2.0")], _rig.Opened);
    }

    [Fact]
    public async Task EveryStateChangeIsAnnouncedToTheBindings()
    {
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();
        List<string?> announced = [];
        model.PropertyChanged += (_, args) => announced.Add(args.PropertyName);

        await model.CheckNowAsync();

        Assert.Contains(nameof(UpdateViewModel.Phase), announced);
        Assert.Contains(nameof(UpdateViewModel.IsChecking), announced);
        Assert.Contains(nameof(UpdateViewModel.Available), announced);
        Assert.Contains(nameof(UpdateViewModel.Status), announced);
    }
}
