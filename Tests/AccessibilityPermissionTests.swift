import Testing

@MainActor
private final class StepRecorder {
    private(set) var events: [String] = []

    func record(_ event: String) { events.append(event) }

    /// `resetDelay` 模拟系统工具耗时:登记必须等清除真正结束之后才能开始。
    func steps(trusted: Bool, resetDelay: Duration = .zero) -> AccessibilityPermission.Steps {
        AccessibilityPermission.Steps(
            isTrusted: { trusted },
            resetOwnRecord: { [self] in
                try? await Task.sleep(for: resetDelay)
                record("reset")
            },
            register: { [self] in record("register") },
            openSettingsPane: { [self] in record("open") }
        )
    }
}

@MainActor
@Suite struct AccessibilityPermissionTests {
    @Test func alreadyGrantedRunsNoSteps() async {
        let recorder = StepRecorder()
        await AccessibilityPermission.requestAccess(using: recorder.steps(trusted: true))
        #expect(recorder.events.isEmpty)
    }

    @Test func clearsTheOldRecordBeforeRegisteringThenOpensTheList() async {
        let recorder = StepRecorder()
        await AccessibilityPermission.requestAccess(using: recorder.steps(trusted: false, resetDelay: .milliseconds(30)))
        #expect(recorder.events == ["reset", "register", "open"])
    }
}
