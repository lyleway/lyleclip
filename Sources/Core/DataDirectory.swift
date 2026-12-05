import Foundation

/// 历史库与图片所在的目录。应用与命令行必须指向同一处,解析规则因此只写在这里。
enum DataDirectory {
    /// 设置了它就改用该目录:开发与测试时不会碰到真实的历史。
    static let environmentKey = "LYLECLIP_DATA_DIR"

    static func url(environment: [String: String] = ProcessInfo.processInfo.environment) -> URL {
        // 空值按没设置处理:否则空路径会解析成当前目录,把库建到调用者所在的任意位置
        if let override = environment[environmentKey], !override.isEmpty {
            return URL(fileURLWithPath: override, isDirectory: true)
        }
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return support.appendingPathComponent("LyleClip", isDirectory: true)
    }
}
