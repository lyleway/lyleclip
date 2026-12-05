import Foundation

/// `lyleclip` 命令行的一次调用:要执行的命令,以及输出是否用 JSON。
struct CLIInvocation: Equatable {
    var command: CLICommand
    var json = false
}

enum CLICommand: Equatable {
    case search(CLISearch)
    case get(CLIGetTarget)
    /// `text` 为 nil 时从标准输入读取。
    case add(text: String?)
    case copy(id: Int64)
    case help
    case version
}

struct CLISearch: Equatable {
    static let defaultLimit = 20
    static let maxLimit = 10_000

    var query = ""
    var kind: ClipKind?
    /// 只要这么多秒以内复制的。
    var within: TimeInterval?
    var limit = CLISearch.defaultLimit
}

enum CLIGetTarget: Equatable {
    case id(Int64)
    case latest
}

/// 命令行的失败。`code` 与退出码是对外契约:脚本靠它们区分失败的原因。可以新增,不能改动已有的。
enum CLIError: Error, Equatable {
    /// 命令行写得不对。
    case usage(String)
    /// 命令行没错,但给出的内容不能保存:空的、太大或不是文本。
    case invalidInput(String)
    case notFound(String)
    /// 找不到或打不开应用的历史库。
    case databaseUnavailable(String)
    case failed(String)

    var exitCode: Int32 {
        switch self {
        case .failed: 1
        case .usage, .invalidInput: 2
        case .notFound: 3
        case .databaseUnavailable: 4
        }
    }

    var code: String {
        switch self {
        case .failed: "failed"
        case .usage: "usage"
        case .invalidInput: "invalid_input"
        case .notFound: "not_found"
        case .databaseUnavailable: "database_unavailable"
        }
    }

    var message: String {
        switch self {
        case .failed(let message), .usage(let message), .invalidInput(let message),
             .notFound(let message), .databaseUnavailable(let message): message
        }
    }
}
