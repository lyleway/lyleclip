import os
import Testing

/// 键盘焦点属于整个测试进程:同一时刻只有一个窗口是 key 窗口。
/// 要让窗口成为 key、或要断言谁是 key 的测试带上这个特性,彼此排队执行。
/// 否则异步测试每次 await 都把主线程让给别的测试,别人的窗口趁机抢走 key,这边的断言就随机失败;
/// 反过来,合成点击也会被另一个测试里的窗口与事件队列扰乱。
struct KeyWindowTrait: SuiteTrait, TestTrait, TestScoping {
    /// 标在套件上时对其中每个测试生效。
    var isRecursive: Bool { true }

    /// 锁加在单个测试上:套件整体持锁的话,整个套件跑完之前别的套件都进不来。
    func scopeProvider(for test: Test, testCase: Test.Case?) -> Self? {
        test.isSuite ? nil : self
    }

    func provideScope(for test: Test, testCase: Test.Case?, performing function: @Sendable () async throws -> Void) async throws {
        // 参数化的测试先为整个函数、再为每个用例各套一次作用域:已经持有锁就直接放行,否则会自己等自己
        guard !KeyWindowLock.isHeld else { return try await function() }
        await KeyWindowLock.acquire()
        defer { KeyWindowLock.release() }
        try await KeyWindowLock.$isHeld.withValue(true, operation: function)
    }
}

extension Trait where Self == KeyWindowTrait {
    static var keyWindow: Self { Self() }
}

/// 一次只放一个测试进来的互斥锁,按先来后到交接。
enum KeyWindowLock {
    /// 当前测试是否在锁里。让窗口成为 key 的测试工具用它确认调用方带了 `.keyWindow` 特性。
    @TaskLocal static var isHeld = false

    private struct State {
        var held = false
        var waiters: [CheckedContinuation<Void, Never>] = []
    }

    private static let guarded = OSAllocatedUnfairLock(initialState: State())

    static func acquire() async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            let acquired = guarded.withLock { state -> Bool in
                guard state.held else {
                    state.held = true
                    return true
                }
                state.waiters.append(continuation)
                return false
            }
            if acquired { continuation.resume() }
        }
    }

    /// 有人在等就把锁直接交给下一位(`held` 保持为真),没人等才放开。
    static func release() {
        let next = guarded.withLock { state -> CheckedContinuation<Void, Never>? in
            guard !state.waiters.isEmpty else {
                state.held = false
                return nil
            }
            return state.waiters.removeFirst()
        }
        next?.resume()
    }
}
