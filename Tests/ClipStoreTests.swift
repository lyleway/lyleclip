import Foundation
import Testing

@Suite struct ClipStoreTests {
    @Test func listsNewestFirstAndDeduplicatesByHash() throws {
        let store = try makeStore()
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        let first = try store.save(makeDraft("alpha", date: base))
        let second = try store.save(makeDraft("beta", date: base + 10))
        #expect(ids(try store.items(matching: ItemQuery())) == [second, first])

        let bumped = try store.save(makeDraft("alpha", date: base + 20))
        #expect(bumped == first)
        let items = try store.items(matching: ItemQuery())
        #expect(ids(items) == [first, second])
        #expect(items[0].date == base + 20)
    }

    @Test func searchesAllTermsCaseInsensitivelyAcrossLanguages() throws {
        let store = try makeStore()
        let swift = try store.save(makeDraft("Swift Concurrency 笔记"))
        let german = try store.save(makeDraft("Großer Ärger heute"))
        _ = try store.save(makeDraft("unrelated"))

        func search(_ text: String) throws -> [Int64] {
            ids(try store.items(matching: ItemQuery(search: text)))
        }
        #expect(try search("swift CONCURRENCY") == [swift])
        #expect(try search("笔记") == [swift])
        #expect(try search("ärger") == [german])
        #expect(try search("ÄRGER") == [german])
        #expect(try search("swift missing").isEmpty)
        #expect(try search("   ").count == 3)
    }

    @Test func titlesArePersistedAndSearchable() throws {
        let store = try makeStore()
        let id = try store.save(makeDraft("Dear [Recipient's Name],"))
        try store.setTitle("  Product sale ", for: id)
        #expect(try store.item(id: id)?.title == "Product sale")
        #expect(ids(try store.items(matching: ItemQuery(search: "product"))) == [id])

        try store.setTitle("   ", for: id)
        #expect(try store.item(id: id)?.title == nil)
        #expect(try store.items(matching: ItemQuery(search: "product")).isEmpty)
    }

    @Test func editingTextReclassifiesAndDropsRichData() throws {
        let store = try makeStore()
        var draft = makeDraft("plain words")
        draft.rtf = Data([1, 2, 3])
        let id = try store.save(draft)

        try store.setText("https://example.com", for: id)
        let item = try #require(try store.item(id: id))
        #expect(item.kind == .link)
        #expect(try store.fullContent(of: id) == "https://example.com")
        #expect(try store.richData(of: id)?.rtf == nil)
        #expect(ids(try store.items(matching: ItemQuery(search: "example"))) == [id])
        #expect(try store.items(matching: ItemQuery(search: "plain")).isEmpty)
    }

    @Test func previewIsTruncatedButFullContentIsComplete() throws {
        let store = try makeStore()
        let long = String(repeating: "x", count: ClipStore.previewLength + 500)
        let id = try store.save(makeDraft(long, kind: .text))
        #expect(try #require(try store.item(id: id)).preview.count == ClipStore.previewLength)
        #expect(try store.fullContent(of: id)?.count == long.count)
    }

    @Test func storesRichDataAndImagesOnDisk() throws {
        let store = try makeStore()
        var textDraft = makeDraft("styled")
        textDraft.rtf = Data([7]); textDraft.html = Data([8])
        let textID = try store.save(textDraft)
        #expect(try store.richData(of: textID) == RichPasteboardData(rtf: Data([7]), html: Data([8])))

        let png = Data([0x89, 0x50, 0x4E, 0x47])
        let imageDraft = ClipDraft(kind: .image, content: "", hash: "img-hash", imageData: png, imageExtension: "png")
        let imageID = try store.save(imageDraft)
        let item = try #require(try store.item(id: imageID))
        let url = try #require(store.imageURL(for: item))
        #expect(try Data(contentsOf: url) == png)

        try store.delete(id: imageID)
        #expect(!FileManager.default.fileExists(atPath: url.path))
        #expect(try store.item(id: imageID) == nil)
    }

    @Test func trimKeepsListedItemsAndRespectsLimits() throws {
        let store = try makeStore()
        let now = Date(timeIntervalSince1970: 1_700_000_000)
        let old = try store.save(makeDraft("old", date: now - 40 * 86_400))
        let kept = try store.save(makeDraft("kept", date: now - 50 * 86_400))
        let list = try store.createList(name: "Saved", color: .blue)
        try store.setMembership(clipID: kept, listID: list.id, isMember: true)
        for index in 0..<5 { try store.save(makeDraft("recent \(index)", date: now - Double(index))) }

        try store.trim(maxItems: 3, retentionDays: 0, now: now)
        let afterCount = Set(ids(try store.items(matching: ItemQuery())))
        #expect(afterCount.contains(kept))
        #expect(!afterCount.contains(old))
        #expect(afterCount.count == 4)

        try store.trim(maxItems: 100, retentionDays: 1, now: now)
        #expect(Set(ids(try store.items(matching: ItemQuery()))) == afterCount, "最近的条目都在 1 天内,不应被清理")
        try store.trim(maxItems: 100, retentionDays: 1, now: now + 3 * 86_400)
        #expect(ids(try store.items(matching: ItemQuery())) == [kept], "超过保留天数的条目被清理,列表内条目保留")
    }

    @Test func trimTreatsZeroAsNoLimit() throws {
        let store = try makeStore()
        let now = Date(timeIntervalSince1970: 1_700_000_000)
        for index in 0..<5 { try store.save(makeDraft("clip \(index)", date: now - Double(index) * 30 * 86_400)) }

        try store.trim(maxItems: 0, retentionDays: 0, now: now)
        #expect(try store.items(matching: ItemQuery()).count == 5, "两项都不限时一条也不删")

        try store.trim(maxItems: 0, retentionDays: 45, now: now)
        #expect(try store.items(matching: ItemQuery()).map(\.preview) == ["clip 0", "clip 1"], "数量不限时,期限照常生效")
    }

    @Test func newestClipIDAndCountAfterTrackNewClips() throws {
        let store = try makeStore()
        #expect(try store.newestClipID() == 0)

        let first = try store.save(makeDraft("a"))
        #expect(try store.newestClipID() == first)
        #expect(try store.clipCount(after: first) == 0)

        let second = try store.save(makeDraft("b"))
        let third = try store.save(makeDraft("c"))
        #expect(try store.clipCount(after: first) == 2)
        #expect(try store.clipIDs(after: first) == [second, third])
        #expect(try store.clipCount() == 3)
    }

    @Test func clearHistoryKeepsListedItems() throws {
        let store = try makeStore()
        let kept = try store.save(makeDraft("keep me"))
        _ = try store.save(makeDraft("drop me"))
        let list = try store.createList(name: "L", color: .pink)
        try store.setMembership(clipID: kept, listID: list.id, isMember: true)
        try store.clearHistory()
        #expect(ids(try store.items(matching: ItemQuery())) == [kept])
    }

    @Test func listsTrackMembershipAndCascadeOnDelete() throws {
        let store = try makeStore()
        let first = try store.save(makeDraft("one"))
        let second = try store.save(makeDraft("two"))
        let list = try store.createList(name: "Email Template", color: .cyan)

        try store.setMembership(clipID: first, listID: list.id, isMember: true)
        try store.setMembership(clipID: first, listID: list.id, isMember: true)
        #expect(ids(try store.items(matching: ItemQuery(scope: .list(list)))) == [first])
        #expect(try store.memberships(of: [first, second]) == [first: [list.id]])
        #expect(try store.count(matching: ItemQuery(scope: .list(list))) == 1)

        var renamed = list
        renamed.name = "Mail"; renamed.color = .purple
        try store.update(renamed)
        #expect(try store.lists() == [renamed])

        try store.setMembership(clipID: first, listID: list.id, isMember: false)
        #expect(try store.items(matching: ItemQuery(scope: .list(list))).isEmpty)

        try store.setMembership(clipID: second, listID: list.id, isMember: true)
        try store.deleteList(id: list.id)
        #expect(try store.lists().isEmpty)
        #expect(try store.memberships(of: [first, second]).isEmpty)
        #expect(try store.item(id: second) != nil, "删除列表不应删除条目")
    }

    @Test func notifiesOnChangeAfterWrites() throws {
        let store = try makeStore()
        var notifications = 0
        store.onChange = { notifications += 1 }
        let id = try store.save(makeDraft("a"))
        try store.setTitle("t", for: id)
        try store.delete(id: id)
        #expect(notifications == 3)
    }

    @Test func persistsAcrossReopenOnDisk() throws {
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-\(UUID().uuidString)")
        defer { try? FileManager.default.removeItem(at: directory) }
        do {
            let store = try ClipStore.open(directory: directory)
            let id = try store.save(makeDraft("persisted"))
            try store.setMembership(clipID: id, listID: try store.createList(name: "L", color: .green).id, isMember: true)
        }
        let reopened = try ClipStore.open(directory: directory)
        #expect(try reopened.items(matching: ItemQuery()).map(\.preview) == ["persisted"])
        #expect(try reopened.lists().map(\.name) == ["L"])
    }
}
