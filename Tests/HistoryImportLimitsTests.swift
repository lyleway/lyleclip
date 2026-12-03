import Foundation
import Testing

/// 导入遵守用户的历史保留设置:超出的内容不会留下,而不是导入之后在下一次复制时被悄悄清掉。
@MainActor
@Suite struct HistoryImportLimitsTests {
    private static let day: TimeInterval = 86_400
    private let now = Date(timeIntervalSinceReferenceDate: 700_000_000)

    /// 内存里的历史库:每条记录是一段文本,按复制时间排好序。
    private struct StubHistory: ExternalHistory {
        struct Record {
            let text: String
            let copiedAt: Date
            var listName: String?
        }

        let records: [Record]

        func headers() throws -> [ExternalClipHeader] {
            let headers = records.enumerated().map { index, record in
                ExternalClipHeader(id: Int64(index), copiedAt: record.copiedAt, bundleID: nil, title: nil, listName: record.listName)
            }
            return headers.sorted { $0.copiedAt > $1.copiedAt }
        }

        func contents(of id: Int64) throws -> [ExternalClipContent] {
            [ExternalClipContent(type: "public.utf8-plain-text", data: Data(records[Int(id)].text.utf8))]
        }
    }

    /// `daysAgo` 天前复制的一条文本。
    private func record(_ text: String, daysAgo: Double, list: String? = nil) -> StubHistory.Record {
        StubHistory.Record(text: text, copiedAt: now - daysAgo * Self.day, listName: list)
    }

    private func previews(_ store: ClipStore) throws -> [String] {
        try store.items(matching: ItemQuery()).map(\.preview)
    }

    @Test func keepsTheNewestItemsWithinTheLimitAndReportsTheRest() async throws {
        let store = try makeStore()
        let history = StubHistory(records: (1...10).map { record("item \($0)", daysAgo: Double($0)) })

        let summary = try await makeHistoryImporter(store, maxItems: 4, now: now).importHistory(from: history)

        #expect(summary == ImportSummary(imported: 4, skipped: 6, leftOutByLimits: 6))
        #expect(try previews(store) == ["item 1", "item 2", "item 3", "item 4"])
    }

    @Test func importedItemsCompeteWithTheExistingHistoryForTheSameLimit() async throws {
        let store = try makeStore()
        for index in 1...3 { try store.save(makeDraft("existing \(index)", date: now - Double(100 + index) * Self.day)) }
        let history = StubHistory(records: (1...4).map { record("imported \($0)", daysAgo: Double($0)) })

        let summary = try await makeHistoryImporter(store, maxItems: 5, now: now).importHistory(from: history)

        #expect(summary == ImportSummary(imported: 4, skipped: 0), "导入的都比原有的新,全部留下")
        #expect(try previews(store) == ["imported 1", "imported 2", "imported 3", "imported 4", "existing 1"])
    }

    @Test func listedItemsAreNotSubjectToTheLimits() async throws {
        let store = try makeStore()
        let history = StubHistory(records: [
            record("newest", daysAgo: 1), record("newer", daysAgo: 2), record("old", daysAgo: 3),
            record("ancient but listed", daysAgo: 400, list: "Work"),
        ])

        let summary = try await makeHistoryImporter(store, maxItems: 2, retentionDays: 30, now: now).importHistory(from: history)

        #expect(summary == ImportSummary(imported: 3, skipped: 1, leftOutByLimits: 1))
        #expect(Set(try previews(store)) == ["newest", "newer", "ancient but listed"])
    }

    @Test func zeroMeansNoLimit() async throws {
        let store = try makeStore()
        let history = StubHistory(records: (1...60).map { record("item \($0)", daysAgo: Double($0) * 30) })

        let summary = try await makeHistoryImporter(store, maxItems: 0, retentionDays: 0, now: now).importHistory(from: history)

        #expect(summary == ImportSummary(imported: 60, skipped: 0))
        #expect(try store.items(matching: ItemQuery()).count == 60)
    }

    @Test func itemsCopiedWhileImportingAreNotCountedAsImported() async throws {
        let store = try makeStore()
        let history = StubHistory(records: (1...60).map { record("item \($0)", daysAgo: Double($0)) })
        var copiedDuringImport = false
        let copyWhileImporting = { (_: Int, _: Int) in
            guard !copiedDuringImport else { return }
            copiedDuringImport = true
            _ = try? store.save(makeDraft("copied meanwhile"))
        }

        let summary = try await makeHistoryImporter(store, maxItems: 10, now: now)
            .importHistory(from: history, progress: copyWhileImporting)

        #expect(summary == ImportSummary(imported: 9, skipped: 51, leftOutByLimits: 51), "新复制的那条是最新的,占掉一个名额,但不算导入")
        #expect(try previews(store).first == "copied meanwhile")
        #expect(try store.items(matching: ItemQuery()).count == 10)
    }

    @Test func importingAgainAfterLooseningTheLimitsBringsTheRestBack() async throws {
        let store = try makeStore()
        let history = StubHistory(records: (1...6).map { record("item \($0)", daysAgo: Double($0)) })

        _ = try await makeHistoryImporter(store, maxItems: 2, now: now).importHistory(from: history)
        let second = try await makeHistoryImporter(store, maxItems: 0, now: now).importHistory(from: history)

        #expect(second == ImportSummary(imported: 4, skipped: 2), "已有的两条算跳过,其余补回来")
        #expect(try store.items(matching: ItemQuery()).count == 6)
    }
}
