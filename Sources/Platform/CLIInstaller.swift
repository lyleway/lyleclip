import Foundation

/// 把命令行装进用户目录:`~/.local/bin/lyleclip` 是一个指向应用可执行文件的符号链接。
/// 装在用户目录里,不需要管理员密码;不改 PATH,也不碰任何 shell 配置。
struct CLIInstaller {
    enum Status: Equatable {
        case notInstalled
        case installed
        /// 同名链接指向另一份 LyleClip(应用被移动过,或有两份):重新安装会把它指向当前这份。
        case pointsElsewhere
        /// 那个位置已经被别的文件占用。不是我们建的,不碰。
        case occupied
    }

    enum Failure: Error, Equatable {
        case occupied
        /// 应用正在系统的隔离路径里运行(没挪出下载文件夹就直接打开):这个路径重新打开后就失效,链接会变成死链。
        case runningFromQuarantine
        case systemError
    }

    private static let commandName = "lyleclip"

    let directory: URL
    let executableURL: URL

    /// 正式的安装位置与当前应用。没有可执行文件(不在应用包里运行)时为 nil。
    static var standard: CLIInstaller? {
        guard let executable = Bundle.main.executableURL else { return nil }
        let directory = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".local/bin", isDirectory: true)
        return CLIInstaller(directory: directory, executableURL: executable.resolvingSymlinksInPath())
    }

    var linkURL: URL { directory.appendingPathComponent(Self.commandName) }

    func status() -> Status {
        let fileManager = FileManager.default
        guard let type = try? fileManager.attributesOfItem(atPath: linkURL.path)[.type] as? FileAttributeType else { return .notInstalled }
        guard type == .typeSymbolicLink, let stored = try? fileManager.destinationOfSymbolicLink(atPath: linkURL.path) else { return .occupied }
        // 链接里可以写相对路径,按链接所在的目录解析
        let destination = URL(fileURLWithPath: stored, relativeTo: directory).standardizedFileURL.path
        if destination == executableURL.standardizedFileURL.path { return .installed }
        return Self.isLyleClipExecutable(destination) ? .pointsElsewhere : .occupied
    }

    func install() throws {
        guard !executableURL.path.contains("/AppTranslocation/") else { throw Failure.runningFromQuarantine }
        switch status() {
        case .installed: return
        case .occupied: throw Failure.occupied
        case .pointsElsewhere: try attempt { try FileManager.default.removeItem(at: linkURL) }
        case .notInstalled: break
        }
        try attempt {
            try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
            try FileManager.default.createSymbolicLink(at: linkURL, withDestinationURL: executableURL)
        }
    }

    /// 只拆自己建的链接:同名的别的文件不是 LyleClip 的,不能删。
    func uninstall() throws {
        switch status() {
        case .notInstalled: return
        case .occupied: throw Failure.occupied
        case .installed, .pointsElsewhere: try attempt { try FileManager.default.removeItem(at: linkURL) }
        }
    }

    // MARK: - Private

    /// 应用的可执行文件总是 `<名字>.app/Contents/MacOS/LyleClip`。
    private static func isLyleClipExecutable(_ path: String) -> Bool {
        path.hasSuffix(".app/Contents/MacOS/LyleClip")
    }

    private func attempt(_ work: () throws -> Void) throws {
        do { try work() } catch {
            Log.error("command line tool install failed: \(error)")
            throw Failure.systemError
        }
    }
}
