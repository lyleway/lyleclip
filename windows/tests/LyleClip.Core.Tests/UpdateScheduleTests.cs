using LyleClip.Core.Updates;

namespace LyleClip.Core.Tests;

public sealed class UpdateScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NeverCheckedWaitsOnlyForStartupToSettle() => Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(null, Now));

    [Fact]
    public void ACheckLongAgoIsDueRightAfterStartup()
    {
        Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(Now - TimeSpan.FromDays(3), Now));
        Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(Now - UpdateSchedule.Interval, Now));
    }

    [Fact]
    public void ARecentCheckWaitsUntilADayHasPassed()
    {
        Assert.Equal(TimeSpan.FromHours(23), UpdateSchedule.FirstDelay(Now - TimeSpan.FromHours(1), Now));
        Assert.Equal(UpdateSchedule.Interval, UpdateSchedule.FirstDelay(Now, Now));
    }

    [Fact]
    public void ACheckThatIsDueWithinTheStartupDelayStillWaitsForStartup() =>
        Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(Now - UpdateSchedule.Interval + TimeSpan.FromSeconds(5), Now));

    [Fact]
    public void ACheckRecordedInTheFutureCountsAsNeverChecked()
    {
        Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(Now + TimeSpan.FromDays(400), Now));
        Assert.Equal(UpdateSchedule.StartupDelay, UpdateSchedule.FirstDelay(Now + TimeSpan.FromSeconds(1), Now));
    }

    [Fact]
    public void ARetryComesSoonerThanTheNextDailyCheck() => Assert.True(UpdateSchedule.RetryInterval < UpdateSchedule.Interval);
}
