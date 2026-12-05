import Foundation
import Testing

@Suite struct ClipStoreKindFilterTests {
    private struct Library {
        let store: ClipStore
        let ids: [String: Int64]
    }

    /// 六种类型各一条,再多一条链接;日期递增,名字越靠后越新。
    private func makeLibrary() throws -> Library {
        let store = try makeStore()
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        var ids: [String: Int64] = [:]
        func add(_ name: String, _ draft: ClipDraft) throws { ids[name] = try store.save(draft) }
        try add("note", makeDraft("quarterly planning note", kind: .text, date: base))
        try add("docs", makeDraft("https://example.com/docs", kind: .link, date: base + 1))
        try add("code", makeDraft("func plan() {}", kind: .code, date: base + 2))
        try add("color", makeDraft("#336699", kind: .color, date: base + 3))
        try add("shot", makeImageDraft("shot", date: base + 4))
        try add("files", makeDraft("/tmp/plan.pdf", kind: .file, date: base + 5))
        try add("blog", makeDraft("https://example.com/blog", kind: .link, date: base + 6))
        return Library(store: store, ids: ids)
    }

    @Test func aKindKeepsOnlyItemsOfThatKindNewestFirst() throws {
        let library = try makeLibrary()
        let store = library.store

        #expect(ids(try store.items(matching: ItemQuery(kind: .link))) == [library.ids["blog"]!, library.ids["docs"]!])
        for kind in ClipKind.allCases {
            let items = try store.items(matching: ItemQuery(kind: kind))
            #expect(!items.isEmpty && items.allSatisfy { $0.kind == kind })
            #expect(try store.count(matching: ItemQuery(kind: kind)) == items.count)
        }
        #expect(try store.count(matching: ItemQuery()) == 7, "不指定类型就是全部")
    }

    @Test func theKindStacksWithSearchTerms() throws {
        let library = try makeLibrary()
        let store = library.store

        #expect(try store.count(matching: ItemQuery(search: "plan")) == 3, "纯文本、代码、文件的内容里都有 plan")
        #expect(ids(try store.items(matching: ItemQuery(search: "plan", kind: .code))) == [library.ids["code"]!])
        #expect(try store.count(matching: ItemQuery(search: "example", kind: .text)) == 0)
        #expect(try store.count(matching: ItemQuery(search: "example blog", kind: .link)) == 1, "多个词仍然全部要满足")
    }

    @Test func theKindStacksWithManualAndSmartLists() throws {
        let library = try makeLibrary()
        let store = library.store
        let manual = try store.createList(name: "Work", color: .blue)
        for name in ["note", "docs", "code"] { try store.setMembership(clipID: library.ids[name]!, listID: manual.id, isMember: true) }

        #expect(ids(try store.items(matching: ItemQuery(scope: .list(manual), kind: .link))) == [library.ids["docs"]!], "只剩列表里的那条链接")
        #expect(try store.count(matching: ItemQuery(scope: .list(manual), kind: .image)) == 0)

        let links = ClipList(id: 0, name: "Links", color: .gray, rules: SmartListRules(conditions: [.contentType(.link)]))
        #expect(try store.count(matching: ItemQuery(scope: .list(links), kind: .link)) == 2)
        #expect(try store.count(matching: ItemQuery(scope: .list(links), kind: .text)) == 0, "智能列表的规则与类型筛选取交集")
    }

    @Test func theKindAppliesBeforeThePageLimit() throws {
        let store = try makeStore()
        let base = Date(timeIntervalSince1970: 1_700_000_000)
        try store.save(makeImageDraft("old shot", date: base))
        for index in 1...5 { try store.save(makeDraft("note \(index)", kind: .text, date: base + Double(index))) }

        let items = try store.items(matching: ItemQuery(kind: .image, limit: 2))
        #expect(items.count == 1, "筛选在分页之前:最新的几条都是文本,也要翻到更早的那张图片")
    }
}
