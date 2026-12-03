import Foundation

/// 另一款剪贴板应用的历史库里的一条记录。各格式的数据不在其中,按需用 `ExternalHistory.contents(of:)` 读取。
struct ExternalClipHeader {
    let id: Int64
    let copiedAt: Date
    let bundleID: String?
    /// 原应用里为这条记录保存的标题。
    let title: String?
    /// 它在原应用里所属的手动列表(置顶也是一种列表)。
    let listName: String?
}

/// 一条记录里剪贴板的一种格式及其数据。
struct ExternalClipContent {
    let type: String
    let data: Data
}

/// 其他剪贴板应用的历史库,供迁移时按条目还原成剪贴板快照。实现必须只读取副本,不能触碰原应用的文件。
protocol ExternalHistory {
    /// 最近复制的在前。
    func headers() throws -> [ExternalClipHeader]
    /// 数据为空的格式也保留:忽略规则要看到条目声明过哪些类型(如机密标记)。
    /// 某条记录的数据损坏或读不到时返回空数组,由导入按"不支持"跳过,不让一条坏记录中止整个导入。
    func contents(of id: Int64) throws -> [ExternalClipContent]
}

extension URL {
    /// 用户在选择面板里可能选了历史库文件,也可能选了它所在的目录;目录就取其中名为 `fileName` 的库文件。
    /// 以文件系统里的实际类型为准:地址末尾有没有斜杠,取决于它是怎么构造出来的,并不可靠。
    func resolvingLibraryFile(named fileName: String) -> URL {
        let isDirectory = (try? resourceValues(forKeys: [.isDirectoryKey]).isDirectory) ?? false
        return isDirectory ? appendingPathComponent(fileName) : self
    }
}
