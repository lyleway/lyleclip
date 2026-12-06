import Foundation

/// 历史库与图片所在的目录。应用与命令行必须指向同一处,解析规则因此只写在这里。
enum DataDirectory {
    /// 设置了它就改用该目录:开发与测试时不会碰到真实的历史。
    static let environmentKey = "LYLECLIP_DATA_DIR"

    static func url(environment: [String: String] = ProcessInfo.processInfo.environment) -> URL {
        if let path = overridePath(in: environment) {
            return URL(fileURLWithPath: path, isDirectory: true)
        }
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return support.appendingPathComponent("LyleClip", isDirectory: true)
    }

    /// 是否换了数据目录。偏好设置不会跟着换:记在偏好里、描述历史库内容的状态,
    /// 在换了目录的运行里不能读写,否则临时库会替真实的历史把它改掉。
    static func isOverridden(environment: [String: String] = ProcessInfo.processInfo.environment) -> Bool {
        overridePath(in: environment) != nil
    }

    /// 空值按没设置处理:否则空路径会解析成当前目录,把库建到调用者所在的任意位置
    private static func overridePath(in environment: [String: String]) -> String? {
        guard let path = environment[environmentKey], !path.isEmpty else { return nil }
        return path
    }
}
