import AppKit

/// 命令行入口。`lyleclip` 命令是指向应用可执行文件的符号链接:用这个名字启动就走命令行,不启动界面。
enum CLITool {
    static let name = "lyleclip"

    static func isInvoked(arguments: [String] = CommandLine.arguments) -> Bool {
        arguments.first.map { URL(fileURLWithPath: $0).lastPathComponent == name } ?? false
    }

    /// 执行命令,把结果写到标准输出与标准错误,返回退出码,由调用方结束进程。
    @MainActor
    static func run(arguments: [String] = CommandLine.arguments) -> Int32 {
        let runner = CLIRunner(
            openStore: { try CLIRunner.openSharedStore(in: DataDirectory.url()) },
            settings: { AppSettings(storedData: storedSettings()) },
            readInput: { try readInput(from: STDIN_FILENO, limit: $0) },
            copyToPasteboard: { item, store in try PasteboardWriter(store: store).write([item], mode: .original) },
            version: AppIdentity.versionDisplay(of: appBundle)
        )
        let result = runner.run(Array(arguments.dropFirst()))
        write(result.output, to: STDOUT_FILENO)
        write(result.errorOutput, to: STDERR_FILENO)
        return result.exitCode
    }

    /// 应用把设置存在它自己的偏好域里;命令行进程的偏好域是另一个,所以要按应用的标识去读。
    static func storedSettings(applicationID: String = AppIdentity.bundleID) -> Data? {
        CFPreferencesCopyAppValue(AppSettings.storageKey as CFString, applicationID as CFString) as? Data
    }

    /// 经符号链接启动时 `Bundle.main` 指向链接所在的目录:顺着链接找到真正的可执行文件,往上三层才是应用包。
    private static var appBundle: Bundle {
        let executable = Bundle.main.executableURL?.resolvingSymlinksInPath()
        let bundleURL = executable?.deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        return bundleURL.flatMap(Bundle.init(url:)) ?? .main
    }

    /// 描述符是终端时返回 nil:没有管道也没有重定向,等用户在终端里敲完没有意义。
    /// 读不下去(例如重定向了一个目录)就报错,而不是把读到一半的内容当成全部存下来。
    static func readInput(from descriptor: Int32, limit: Int) throws -> Data? {
        guard isatty(descriptor) == 0 else { return nil }
        var data = Data()
        var chunk = [UInt8](repeating: 0, count: 1 << 16)
        while data.count < limit {
            let count = read(descriptor, &chunk, chunk.count)
            if count > 0 {
                data.append(contentsOf: chunk[..<count])
            } else if count == 0 {
                break
            } else if errno != EINTR {
                throw CLIError.invalidInput("Couldn't read the input.")
            }
        }
        return data
    }

    /// 用会抛错的接口:写不进去(标准输出被关掉等)时不能触发异常而崩溃。管道另一端提前关闭时按惯例由 SIGPIPE 静默结束进程。
    private static func write(_ text: String, to descriptor: Int32) {
        guard !text.isEmpty else { return }
        try? FileHandle(fileDescriptor: descriptor, closeOnDealloc: false).write(contentsOf: Data(text.utf8))
    }
}
