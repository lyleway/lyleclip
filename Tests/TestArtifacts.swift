import Foundation

/// 测试在用户机器上创建的临时目录与 UserDefaults 文件的统一登记处,进程退出时一并删除。
///
/// 独立的 UserDefaults 域必须落在登记过的目录里:以普通名字创建的 suite 会把 plist 写进用户的 Preferences,
/// 而 `removePersistentDomain` 只清空内容、不删文件,退出前按路径删除也会被 cfprefsd 重新写回。
/// 用绝对路径做域名,plist 就跟着目录走,整个目录删掉即可。
enum TestArtifacts {
    private static let lock = NSLock()
    nonisolated(unsafe) private static var directories: [URL] = []

    /// 登记一个临时目录并返回它的路径;目录本身由使用者按需创建。
    static func reserveDirectory() -> URL {
        let directory = FileManager.default.temporaryDirectory
            .appendingPathComponent("lyleclip-tests-\(UUID().uuidString)", isDirectory: true)
        lock.withLock { directories.append(directory) }
        return directory
    }

    /// 新的 UserDefaults 域名:绝对路径形式,plist 落在已登记的临时目录里。
    static func makeDefaultsDomain() -> String {
        let directory = reserveDirectory()
        try? FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        return directory.appendingPathComponent("prefs").path
    }

    static func removeAll() {
        let registered = lock.withLock { directories }
        for directory in registered { try? FileManager.default.removeItem(at: directory) }
    }
}
