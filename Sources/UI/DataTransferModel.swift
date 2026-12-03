import Foundation
import Observation

/// 设置里一项导入 / 导出任务的状态机。选择文件、读写数据由宿主完成,这里只管进度与结果的展示状态。
@MainActor @Observable
final class DataTransferModel {
    enum Failure: Equatable {
        case wrongFormat, unreadable, newerVersion, other

        init(_ error: DataTransferError) {
            switch error {
            case .wrongFormat: self = .wrongFormat
            case .unreadable: self = .unreadable
            case .newerVersion: self = .newerVersion
            }
        }
    }

    enum Outcome: Equatable {
        case imported(ImportSummary)
        case exported(items: Int)
    }

    enum State: Equatable {
        case idle
        case running(done: Int, total: Int)
        case finished(Outcome)
        case failed(Failure)
    }

    /// 宿主返回 nil 表示用户在选择文件或确认的环节取消了,状态保持不变。
    typealias Runner = (_ progress: @escaping (Int, Int) -> Void) async throws -> Outcome?

    private(set) var state: State = .idle
    private let runner: Runner

    init(runner: @escaping Runner) {
        self.runner = runner
    }

    var isRunning: Bool {
        if case .running = state { true } else { false }
    }

    func start() async {
        guard !isRunning else { return }
        let previous = state
        state = .running(done: 0, total: 0)
        do {
            let outcome = try await runner { [weak self] done, total in self?.state = .running(done: done, total: total) }
            state = outcome.map(State.finished) ?? previous
        } catch let error as DataTransferError {
            state = .failed(Failure(error))
        } catch {
            Log.error("data transfer failed: \(error)")
            state = .failed(.other)
        }
    }
}
