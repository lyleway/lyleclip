import Foundation
import Testing

@Suite struct ClipStoreSinceTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    /// 五条,每条晚一小时,名字对应 0…4 小时。
    private func makeLibrary() throws -> ClipStore {
        let store = try makeStore()
        for (hour, text) in ["h0", "h1", "h2", "h3", "h4"].enumerated() {
            try store.save(makeDraft(text, kind: .text, date: base.addingTimeInterval(Double(hour) * 3_600)))
        }
        return store
    }

    @Test func sinceKeepsClipsFromThatMomentOnwardsAndIncludesTheMomentItself() throws {
        let store = try makeLibrary()
        let cutoff = base.addingTimeInterval(2 * 3_600)
        #expect(try store.items(matching: ItemQuery(since: cutoff)).map(\.preview) == ["h4", "h3", "h2"])
        #expect(try store.count(matching: ItemQuery(since: cutoff)) == 3)
        #expect(try store.count(matching: ItemQuery(since: cutoff.addingTimeInterval(0.001))) == 2)
        #expect(try store.count(matching: ItemQuery(since: base.addingTimeInterval(99 * 3_600))) == 0)
        #expect(try store.count(matching: ItemQuery()) == 5, "不限时间就是全部")
    }

    @Test func sinceStacksWithTheTypeTheSearchTermsAndTheLimit() throws {
        let store = try makeLibrary()
        try store.save(makeDraft("https://example.com/h5", kind: .link, date: base.addingTimeInterval(5 * 3_600)))
        let cutoff = base.addingTimeInterval(3 * 3_600)

        #expect(try store.items(matching: ItemQuery(kind: .link, since: cutoff)).map(\.preview) == ["https://example.com/h5"])
        #expect(try store.items(matching: ItemQuery(search: "h3", since: cutoff)).map(\.preview) == ["h3"])
        #expect(try store.count(matching: ItemQuery(search: "h1", since: cutoff)) == 0)
        #expect(try store.items(matching: ItemQuery(since: cutoff, limit: 1)).map(\.preview) == ["https://example.com/h5"])
        #expect(try store.count(matching: ItemQuery(since: cutoff, limit: 1)) == 3, "总数不受条数上限影响")
    }

    @Test func sinceAppliesInsideManualAndSmartLists() throws {
        let store = try makeLibrary()
        let manual = try store.createList(name: "Some", color: .blue)
        for id in [1, 2, 4] as [Int64] { try store.setMembership(clipID: id, listID: manual.id, isMember: true) }
        let cutoff = base.addingTimeInterval(2 * 3_600)
        #expect(try store.items(matching: ItemQuery(scope: .list(manual), since: cutoff)).map(\.preview) == ["h3"], "成员是 h0、h1、h3,其中只有 h3 不早于时间点")

        let texts = ClipList(id: 0, name: "Texts", color: .gray, rules: SmartListRules(conditions: [.contentType(.text)]))
        #expect(try store.count(matching: ItemQuery(scope: .list(texts), since: cutoff)) == 3)
    }
}
