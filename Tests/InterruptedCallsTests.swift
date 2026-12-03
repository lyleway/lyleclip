import Foundation
import Testing

@Suite struct InterruptedCallsTests {
    private struct Unrelated: Error {}

    /// Foundation 抛出的形态:笼统的"读取失败",真正的 errno 在 `NSUnderlyingErrorKey` 里。
    private func interruptedRead() -> NSError {
        NSError(
            domain: NSCocoaErrorDomain,
            code: CocoaError.fileReadUnknown.rawValue,
            userInfo: [NSUnderlyingErrorKey: NSError(domain: NSPOSIXErrorDomain, code: Int(EINTR))]
        )
    }

    @Test func recognizesInterruptedSystemCallsWhetherWrappedOrNot() {
        #expect(interruptedRead().isInterruptedSystemCall)
        #expect(NSError(domain: NSPOSIXErrorDomain, code: Int(EINTR)).isInterruptedSystemCall)
        #expect(!NSError(domain: NSPOSIXErrorDomain, code: Int(ENOENT)).isInterruptedSystemCall)
        #expect(!CocoaError(.fileNoSuchFile).isInterruptedSystemCall)
        #expect(!Unrelated().isInterruptedSystemCall)
    }

    @Test func retriesUntilTheCallIsNoLongerInterrupted() throws {
        var calls = 0
        let result = try retryingInterruptedCalls {
            calls += 1
            if calls < 3 { throw interruptedRead() }
            return "done"
        }
        #expect(result == "done")
        #expect(calls == 3)
    }

    @Test func givesUpAfterTheGivenAttemptsAndReportsTheLastError() {
        var calls = 0
        #expect(throws: NSError.self) {
            try retryingInterruptedCalls(attempts: 3) {
                calls += 1
                throw interruptedRead()
            }
        }
        #expect(calls == 3)
    }

    @Test func otherErrorsFailImmediately() {
        var calls = 0
        #expect(throws: Unrelated.self) {
            try retryingInterruptedCalls {
                calls += 1
                throw Unrelated()
            }
        }
        #expect(calls == 1)
    }

    @Test func aSingleAttemptStillRunsTheCall() throws {
        var calls = 0
        _ = try retryingInterruptedCalls(attempts: 1) { calls += 1 }
        #expect(calls == 1)
    }
}
