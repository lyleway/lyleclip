import Foundation
import Testing

@Suite struct SmartListTests {
    private let calendar = Calendar.current
    /// 固定在当天中午,保证"今天 / 昨天"的边界在任何时区下都确定。
    private var now: Date { calendar.date(bySettingHour: 12, minute: 0, second: 0, of: Date(timeIntervalSince1970: 1_800_000_000))! }

    private func date(daysAgo: Int, hour: Int) -> Date {
        let day = calendar.date(byAdding: .day, value: -daysAgo, to: now)!
        return calendar.date(bySettingHour: hour, minute: 0, second: 0, of: day)!
    }

    private func fixtureStore() throws -> (ClipStore, [String: Int64]) {
        let store = try makeStore()
        var byName: [String: Int64] = [:]
        func add(_ name: String, _ content: String, kind: ClipKind? = nil, source: String?, date: Date) throws {
            byName[name] = try store.save(makeDraft(content, kind: kind, source: source, date: date))
        }
        try add("todayMail", "Dear team", source: "com.apple.mail", date: date(daysAgo: 0, hour: 9))
        try add("yesterdaySafari", "https://example.com", source: "com.apple.Safari", date: date(daysAgo: 1, hour: 23))
        try add("weekCode", "def f():\n    return 1", source: "com.apple.dt.Xcode", date: date(daysAgo: 5, hour: 10))
        try add("oldMail", "Quarterly report", source: "com.apple.mail", date: date(daysAgo: 40, hour: 10))
        try add("files", "/tmp/Report.PDF\n/tmp/notes.txt", kind: .file, source: "com.apple.finder", date: date(daysAgo: 2, hour: 8))
        return (store, byName)
    }

    private func matching(_ rules: SmartListRules, in store: ClipStore) throws -> Set<Int64> {
        let list = ClipList(id: 0, name: "smart", color: .blue, rules: rules)
        return Set(ids(try store.items(matching: ItemQuery(scope: .list(list)), now: now)))
    }

    @Test func creationDatePeriods() throws {
        let (store, item) = try fixtureStore()
        func period(_ value: DatePeriod) throws -> Set<Int64> {
            try matching(SmartListRules(conditions: [.creationDate(value)]), in: store)
        }
        #expect(try period(.today) == [item["todayMail"]!])
        #expect(try period(.yesterday) == [item["yesterdaySafari"]!])
        #expect(try period(.last7Days) == [item["todayMail"]!, item["yesterdaySafari"]!, item["weekCode"]!, item["files"]!])
        #expect(try period(.last30Days) == Set(item.values).subtracting([item["oldMail"]!]))
    }

    @Test func allVersusAnySemantics() throws {
        let (store, item) = try fixtureStore()
        let conditions: [SmartCondition] = [.creationDate(.today), .sourceApp(bundleID: "com.apple.mail")]
        #expect(try matching(SmartListRules(match: .all, conditions: conditions), in: store) == [item["todayMail"]!])
        #expect(try matching(SmartListRules(match: .any, conditions: conditions), in: store) == [item["todayMail"]!, item["oldMail"]!])
    }

    @Test func contentTypeAndTextConditions() throws {
        let (store, item) = try fixtureStore()
        #expect(try matching(SmartListRules(conditions: [.contentType(.code)]), in: store) == [item["weekCode"]!])
        #expect(try matching(SmartListRules(conditions: [.contentType(.link)]), in: store) == [item["yesterdaySafari"]!])
        #expect(try matching(SmartListRules(conditions: [.textContains("REPORT")]), in: store) == [item["oldMail"]!, item["files"]!])
    }

    @Test func fileExtensionMatchesAnyPathCaseInsensitively() throws {
        let (store, item) = try fixtureStore()
        #expect(try matching(SmartListRules(conditions: [.fileExtension("pdf")]), in: store) == [item["files"]!])
        #expect(try matching(SmartListRules(conditions: [.fileExtension(".TXT")]), in: store) == [item["files"]!])
        #expect(try matching(SmartListRules(conditions: [.fileExtension("png")]), in: store).isEmpty)
    }

    @Test func emptyOrBlankConditionsDoNotFilter() throws {
        let (store, item) = try fixtureStore()
        #expect(try matching(SmartListRules(), in: store) == Set(item.values))
        #expect(try matching(SmartListRules(conditions: [.textContains(""), .fileExtension(" ")]), in: store) == Set(item.values))
    }

    @Test func smartListCombinesWithSearchAndPersistsRules() throws {
        let (store, item) = try fixtureStore()
        let rules = SmartListRules(match: .all, conditions: [.sourceApp(bundleID: "com.apple.mail")])
        let created = try store.createList(name: "Mail", color: .cyan, rules: rules)
        #expect(try store.lists() == [created])
        #expect(created.isSmart)

        let query = ItemQuery(search: "quarterly", scope: .list(created))
        #expect(ids(try store.items(matching: query, now: now)) == [item["oldMail"]!])
        #expect(try store.count(matching: ItemQuery(scope: .list(created)), now: now) == 2)
    }

    @Test func sqlSpecialCharactersAreTreatedLiterally() throws {
        let store = try makeStore()
        let id = try store.save(makeDraft("/tmp/a_b%c.txt", kind: .file))
        _ = try store.save(makeDraft("/tmp/aXbYc.txt", kind: .file))
        let rules = SmartListRules(conditions: [.fileExtension("txt")])
        let list = ClipList(id: 0, name: "s", color: .blue, rules: rules)
        #expect(try store.items(matching: ItemQuery(scope: .list(list))).count == 2)

        let underscore = ClipList(id: 0, name: "s", color: .blue, rules: SmartListRules(conditions: [.fileExtension("t_t")]))
        #expect(try store.items(matching: ItemQuery(scope: .list(underscore))).isEmpty)
        #expect(try store.item(id: id) != nil)
    }
}
