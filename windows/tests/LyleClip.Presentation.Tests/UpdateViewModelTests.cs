using LyleClip.Core.Updates;

namespace LyleClip.Presentation.Tests;

public sealed class UpdateViewModelTests : IDisposable
{
    private static readonly TimeSpan Startup = UpdateSchedule.StartupDelay;
    private static readonly TimeSpan Daily = UpdateSchedule.Interval;
    private static readonly TimeSpan Retry = UpdateSchedule.RetryInterval;

    private readonly UpdateRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private void TurnAutomaticChecks(bool on) => _rig.Settings.Update(settings => settings with { ChecksForUpdates = on });

    // MARK: - 用户主动检查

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

    // MARK: - 后台自动检查

    [Fact]
    public void TheFirstAutomaticCheckWaitsForStartupToSettle()
    {
        _rig.Succeeds(null);
        var model = _rig.Create();

        model.StartAutomaticChecks();

        Assert.Equal([Startup], _rig.Delays);
        Assert.Equal(0, _rig.Fetches);
        Assert.Equal(UpdatePhase.Idle, model.Phase);
    }

    [Fact]
    public void ChecksDailyAfterASuccess()
    {
        _rig.InstantDelays = 2;
        _rig.Succeeds("0.1.1");
        var model = _rig.Create();

        model.StartAutomaticChecks();

        Assert.Equal([Startup, Daily, Daily], _rig.Delays);
        Assert.Equal(2, _rig.Fetches);
    }

    [Fact]
    public void RetriesSoonAfterAFailureThenSettlesIntoTheDailyRhythm()
    {
        _rig.InstantDelays = 2;
        _rig.Fails();
        _rig.Succeeds(null);
        var model = _rig.Create();

        model.StartAutomaticChecks();

        Assert.Equal([Startup, Retry, Daily], _rig.Delays);
        Assert.Equal(2, _rig.Fetches);
    }

    [Fact]
    public void ACheckMadeEarlierTodayIsRememberedAcrossLaunches()
    {
        _rig.InstantDelays = 1;
        _rig.Succeeds(null);
        var first = _rig.Create();
        first.StartAutomaticChecks();
        first.Dispose();

        _rig.Clock.Advance(TimeSpan.FromHours(1));
        _rig.Create().StartAutomaticChecks();

        Assert.Equal(Daily - TimeSpan.FromHours(1), _rig.Delays[^1]);
        Assert.Equal(1, _rig.Fetches);
    }

    [Fact]
    public async Task AManualCheckCountsTowardsTheDailyRhythm()
    {
        _rig.Succeeds(null);
        await _rig.Create().CheckNowAsync();

        _rig.Create().StartAutomaticChecks();

        Assert.Equal([Daily], _rig.Delays);
    }

    [Fact]
    public void AFailedCheckIsNotRememberedAsDone()
    {
        _rig.InstantDelays = 1;
        _rig.Fails();
        var model = _rig.Create();

        model.StartAutomaticChecks();

        Assert.Null(_rig.LastCheck.Read());
        Assert.Equal(1, _rig.Fetches);
    }

    [Fact]
    public void AFailedBackgroundCheckLeavesNoTraceInTheStatus()
    {
        _rig.InstantDelays = 1;
        _rig.Fails();
        var model = _rig.Create();

        model.StartAutomaticChecks();

        Assert.Equal(1, _rig.Fetches);
        Assert.Equal(UpdatePhase.Idle, model.Phase);
        Assert.Equal(UpdateStatusKind.Hidden, model.Status.Kind);
    }

    [Fact]
    public async Task AFailedBackgroundCheckKeepsWhatWasKnownBefore()
    {
        _rig.Succeeds("0.2.0");
        _rig.Fails();
        var model = _rig.Create();
        await model.CheckNowAsync();

        _rig.InstantDelays = 1;
        model.StartAutomaticChecks();

        Assert.Equal(2, _rig.Fetches);
        Assert.Equal(UpdatePhase.Checked, model.Phase);
        Assert.Equal("0.2.0", model.Available?.Version.Text);
        Assert.Equal(UpdateStatusKind.Available, model.Status.Kind);
    }

    [Fact]
    public void StartingTwiceKeepsASingleLoop()
    {
        _rig.Succeeds(null);
        var model = _rig.Create();

        model.StartAutomaticChecks();
        model.StartAutomaticChecks();

        Assert.Equal([Startup], _rig.Delays);
    }

    // MARK: - "自动检查更新"开关

    [Fact]
    public void NothingHappensWhileAutomaticChecksAreOffUntilTheyAreTurnedOn()
    {
        _rig.Succeeds(null);
        TurnAutomaticChecks(false);
        var model = _rig.Create();

        model.StartAutomaticChecks();
        Assert.Empty(_rig.Delays);
        Assert.Equal(0, _rig.Fetches);

        TurnAutomaticChecks(true);
        Assert.Equal([Startup], _rig.Delays);
    }

    [Fact]
    public void TurningThemOffStopsTheLoopAndRemovesTheNoticeAndTurningThemOnStartsItAgain()
    {
        _rig.InstantDelays = 1;
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();
        model.StartAutomaticChecks();
        Assert.Equal("0.2.0", model.Available?.Version.Text);

        TurnAutomaticChecks(false);

        Assert.Null(model.Available);
        Assert.Equal(UpdatePhase.Idle, model.Phase);
        Assert.Equal(UpdateStatusKind.Hidden, model.Status.Kind);

        TurnAutomaticChecks(true);

        // 刚刚才检查过,所以要等满一天
        Assert.Equal(Daily, _rig.Delays[^1]);
        Assert.Equal(1, _rig.Fetches);
    }

    [Fact]
    public async Task AManualCheckStillWorksWhileAutomaticChecksAreOff()
    {
        _rig.Succeeds("0.2.0");
        TurnAutomaticChecks(false);
        var model = _rig.Create();

        await model.CheckNowAsync();

        Assert.Equal("0.2.0", model.Available?.Version.Text);
    }

    [Fact]
    public async Task UnrelatedSettingsChangesDoNotDisturbTheLoop()
    {
        _rig.Succeeds(null);
        var model = _rig.Create();
        model.StartAutomaticChecks();

        _rig.Settings.Update(settings => settings with { MaxItems = 5 });
        model.StartAutomaticChecks();

        Assert.Equal([Startup], _rig.Delays);
        await model.CheckNowAsync();
        Assert.Equal(UpdatePhase.Checked, model.Phase);
    }

    [Fact]
    public async Task CancellingAnAutomaticCheckInFlightIsNotAFailure()
    {
        _rig.HangsFetches = true;
        _rig.InstantDelays = 1;
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();
        model.StartAutomaticChecks();
        Assert.True(model.IsChecking);

        TurnAutomaticChecks(false);

        await UpdateRig.EventuallyAsync(() => model.Phase == UpdatePhase.Idle, "the cancelled check is back to idle");
        Assert.Equal(UpdateStatusKind.Hidden, model.Status.Kind);
        Assert.Null(model.Available);
    }

    [Fact]
    public async Task ACheckFinishingAfterTheLoopWasStoppedIsStillShownBecauseTheUserAskedForIt()
    {
        _rig.HoldsFetches = true;
        _rig.Succeeds("0.2.0");
        var model = _rig.Create();
        var manual = model.CheckNowAsync();

        TurnAutomaticChecks(false);
        _rig.FinishHeldFetches();
        await manual;

        Assert.Equal("0.2.0", model.Available?.Version.Text);
    }

    [Fact]
    public void ADisposedModelStopsItsLoopAndStopsListeningToSettings()
    {
        _rig.Succeeds(null);
        var model = _rig.Create();
        model.StartAutomaticChecks();
        model.Dispose();

        TurnAutomaticChecks(false);
        TurnAutomaticChecks(true);

        Assert.Equal([Startup], _rig.Delays);
        Assert.Equal(0, _rig.Fetches);
    }
}
