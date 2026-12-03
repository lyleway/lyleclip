import Foundation
import Observation
import Testing

@MainActor @Observable
private final class ObservedValue { var value = 0 }

@MainActor
private final class Calls { var count = 0 }

@MainActor
@Suite struct ObservationLoopTests {
    private func makeLoop(watching source: ObservedValue, calls: Calls) -> ObservationLoop {
        ObservationLoop(track: { _ = source.value }, onChange: { calls.count += 1 })
    }

    /// 回调经由 Task 延后到下个主线程周期;测试函数必须挂起让出主 actor,排队的 Task 才有机会执行。
    private func settle() async {
        try? await Task.sleep(for: .milliseconds(20))
    }

    @Test func callsBackOncePerChangeAndRearmsItself() async {
        let source = ObservedValue()
        let calls = Calls()
        let loop = makeLoop(watching: source, calls: calls)
        loop.start()

        source.value = 1
        await settle()
        source.value = 2
        await settle()
        #expect(calls.count == 2)
    }

    @Test func repeatedStartsNeverMultiplyCallbacks() async {
        // 面板每次显示都会 start;早期手写的订阅在显示 N 次后,一次变化会回调 N+1 次
        let source = ObservedValue()
        let calls = Calls()
        let loop = makeLoop(watching: source, calls: calls)
        for _ in 0..<50 {
            loop.start()
            await settle()
            loop.stop()
            await settle()
        }
        loop.start()
        let before = calls.count

        source.value = 1
        await settle()
        #expect(calls.count - before == 1)
    }

    @Test func startingTwiceInARowKeepsASingleSubscription() async {
        let source = ObservedValue()
        let calls = Calls()
        let loop = makeLoop(watching: source, calls: calls)
        loop.start()
        loop.start()

        source.value = 1
        await settle()
        #expect(calls.count == 1)
    }

    @Test func stoppedLoopStaysSilentUntilStartedAgain() async {
        let source = ObservedValue()
        let calls = Calls()
        let loop = makeLoop(watching: source, calls: calls)
        loop.start()
        loop.stop()

        source.value = 1
        await settle()
        #expect(calls.count == 0)

        loop.start()
        source.value = 2
        await settle()
        #expect(calls.count == 1)
    }

    @Test func changeThatArrivedBeforeRestartIsStillDelivered() async {
        // 隐藏期间订阅可能已被触发但回调尚未执行;立刻重新显示时不能丢掉这次变化
        let source = ObservedValue()
        let calls = Calls()
        let loop = makeLoop(watching: source, calls: calls)
        loop.start()

        source.value = 1
        loop.start()
        await settle()
        #expect(calls.count == 1)
    }
}
