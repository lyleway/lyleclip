import Foundation
import Testing

/// 搜索性能基准:数据量按"重度用户一年的历史"设定,实测数据通过 print 输出供记录。
@Suite(.serialized) struct SearchBenchmarkTests {
    private static let rowCount = 50_000
    private static let words = ["swift", "clipboard", "panel", "项目", "会议", "invoice", "report", "design", "token", "buffer", "render", "测试"]

    /// 确定性伪随机,保证每次运行数据一致。
    private struct LinearCongruential {
        var state: UInt64
        mutating func next(_ bound: Int) -> Int {
            state = state &* 6_364_136_223_846_793_005 &+ 1_442_695_040_888_963_407
            return Int((state >> 33) % UInt64(bound))
        }
    }

    private func populatedStore() throws -> ClipStore {
        let store = try makeStore()
        var generator = LinearCongruential(state: 42)
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        try store.db.transaction {
            for row in 0..<Self.rowCount {
                let length = 20 + generator.next(60)
                let body = (0..<length).map { _ in Self.words[generator.next(Self.words.count)] }.joined(separator: " ")
                try store.save(makeDraft("\(body) #\(row)", kind: .text, date: base + Double(row)))
            }
        }
        return store
    }

    private func measureMilliseconds(_ work: () throws -> Void) rethrows -> Double {
        try cpuSeconds(of: work) * 1_000
    }

    @Test func searchAndListingStayFastOnLargeHistory() throws {
        let store = try populatedStore()
        #expect(try store.count(matching: ItemQuery()) == Self.rowCount)

        let listing = try measureMilliseconds { _ = try store.items(matching: ItemQuery()) }
        let rareTerm = try measureMilliseconds { _ = try store.items(matching: ItemQuery(search: "#49999")) }
        let commonTerm = try measureMilliseconds { _ = try store.items(matching: ItemQuery(search: "swift")) }
        let twoTerms = try measureMilliseconds { _ = try store.items(matching: ItemQuery(search: "swift 会议")) }
        // 类型筛选的最坏情形:唯一的链接是最旧的一条,按日期倒序要把整个库扫一遍才找得到
        try store.save(makeDraft("https://example.com/oldest", kind: .link, date: Date(timeIntervalSince1970: 1_600_000_000)))
        let rareKind = try measureMilliseconds { _ = try store.items(matching: ItemQuery(kind: .link)) }
        let rareKindCount = try measureMilliseconds { _ = try store.count(matching: ItemQuery(kind: .link)) }
        let commonKind = try measureMilliseconds { _ = try store.items(matching: ItemQuery(kind: .text)) }
        print("BENCH rows=\(Self.rowCount) listing300=\(String(format: "%.1f", listing))ms rare=\(String(format: "%.1f", rareTerm))ms common=\(String(format: "%.1f", commonTerm))ms twoTerms=\(String(format: "%.1f", twoTerms))ms")
        print("BENCH kind rareItems=\(String(format: "%.1f", rareKind))ms rareCount=\(String(format: "%.1f", rareKindCount))ms commonItems=\(String(format: "%.1f", commonKind))ms")

        // 按 CPU 时间计量,机器负载造成的等待不算在内;阈值再留足余量,只拦截数量级级别的退化
        #expect(listing < 100)
        #expect(rareTerm < 500)
        #expect(commonTerm < 500)
        #expect(twoTerms < 500)
        #expect(rareKind < 500)
        #expect(rareKindCount < 500)
        #expect(commonKind < 500)
        #expect(try store.items(matching: ItemQuery(search: "#49999")).count == 1)
        #expect(try store.items(matching: ItemQuery(kind: .link)).count == 1)
    }
}
