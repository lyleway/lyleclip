import Foundation

/// 命令行测试的装置:内存里的库、可控的标准输入与剪贴板、固定的时钟与时区。
/// 时间固定为 `now`,断言不依赖运行时刻。
@MainActor
final class CLIRig {
    let store: ClipStore
    let now = Date(timeIntervalSince1970: 1_800_000_000)
    var settings = AppSettings()
    var limits = CaptureLimits()
    /// 标准输入的内容;nil 表示标准输入是终端。
    var input: Data?
    var copyFails = false
    private(set) var copied: [Int64] = []
    private(set) var storeOpenCount = 0
    private(set) var ids: [String: Int64] = [:]

    init() throws {
        store = try makeStore()
    }

    func run(_ arguments: String...) -> CLIResult {
        run(arguments)
    }

    func run(_ arguments: [String]) -> CLIResult {
        runner { self.store }.run(arguments)
    }

    /// 打开库的方式由调用者决定:有的测试要验证库打不开时的表现。
    func runner(openStore: @escaping () throws -> ClipStore) -> CLIRunner {
        CLIRunner(
            openStore: { [self] in
                storeOpenCount += 1
                return try openStore()
            },
            settings: { [self] in settings },
            readInput: { [self] _ in input },
            copyToPasteboard: { [self] item, _ in
                if copyFails { throw PasteboardWriteError.contentUnavailable(item.id) }
                copied.append(item.id)
            },
            version: "9.9 (1)",
            limits: limits,
            now: now,
            timeZone: TimeZone(secondsFromGMT: 0)!
        )
    }

    /// 七条内容,类型各异,时间从旧到新;名字对应 `ids`:
    /// notes(30 天前)、docs(10 天前)、code(3 天前)、color(2 天前)、files(1 天前)、shot(1 小时前,图中有字)、checklist(10 秒前)。
    @discardableResult
    func seed() throws -> CLIRig {
        func add(_ name: String, _ draft: ClipDraft) throws { ids[name] = try store.save(draft) }
        func ago(_ seconds: TimeInterval) -> Date { now.addingTimeInterval(-seconds) }
        let day: TimeInterval = 86_400
        try add("notes", makeDraft("quarterly planning notes\nsecond line", kind: .text, source: "Notes", date: ago(30 * day)))
        try add("docs", makeDraft("https://example.com/docs", kind: .link, source: "Safari", date: ago(10 * day)))
        try add("code", makeDraft("func deploy() {}", kind: .code, source: "Xcode", date: ago(3 * day)))
        try add("color", makeDraft("#336699", kind: .color, date: ago(2 * day)))
        try add("files", makeDraft("/Users/me/report.pdf\n/Users/me/other.txt", kind: .file, date: ago(day)))
        try add("shot", makeImageDraft("shot", date: ago(3_600)))
        try store.setRecognizedText("Invoice no. 2026-117", for: ids["shot"]!)
        try add("checklist", makeDraft("deploy checklist", kind: .text, date: ago(10)))
        return self
    }

    func id(_ name: String) -> Int64 { ids[name] ?? 0 }

    /// 与命令行输出里的日期同一种写法。
    func iso(secondsAgo seconds: TimeInterval) -> String {
        ISO8601DateFormatter().string(from: now.addingTimeInterval(-seconds))
    }

    /// 历史里现在的条目,从新到旧。
    func currentIDs() throws -> [Int64] {
        try store.items(matching: ItemQuery(), now: now).map(\.id)
    }
}
