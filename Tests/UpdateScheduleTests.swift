import Foundation
import Testing

@Suite struct UpdateScheduleTests {
    private let now = Date(timeIntervalSince1970: 1_800_000_000)

    private func delay(lastCheck secondsAgo: TimeInterval?) -> TimeInterval {
        UpdateSchedule.firstDelay(afterLastCheck: secondsAgo.map { now.addingTimeInterval(-$0) }, now: now)
    }

    @Test func aFirstEverCheckWaitsOnlyForStartupToSettle() {
        #expect(delay(lastCheck: nil) == UpdateSchedule.startupDelay)
    }

    @Test func aCheckOverADayAgoIsDueRightAfterStartup() {
        #expect(delay(lastCheck: UpdateSchedule.interval) == UpdateSchedule.startupDelay)
        #expect(delay(lastCheck: 3 * UpdateSchedule.interval) == UpdateSchedule.startupDelay)
    }

    @Test func aRecentCheckWaitsUntilADayHasPassed() {
        #expect(delay(lastCheck: 3600) == UpdateSchedule.interval - 3600)
        #expect(delay(lastCheck: 0) == UpdateSchedule.interval)
    }

    @Test func neverWaitsLessThanTheStartupDelay() {
        #expect(delay(lastCheck: UpdateSchedule.interval - 5) == UpdateSchedule.startupDelay)
    }

    /// 系统时间被往回拨过:记录的"上次检查"在未来,不能让检查被推迟到那个时间之后。
    @Test func aLastCheckInTheFutureCountsAsNeverChecked() {
        #expect(delay(lastCheck: -3600) == UpdateSchedule.startupDelay)
        #expect(delay(lastCheck: -10 * UpdateSchedule.interval) == UpdateSchedule.startupDelay)
    }

    @Test func retryingAfterAFailureIsMuchSoonerThanTheDailyCheck() {
        #expect(UpdateSchedule.retryInterval < UpdateSchedule.interval)
        #expect(UpdateSchedule.retryInterval > UpdateSchedule.startupDelay)
    }
}
