import CryptoKit
import Foundation
import Testing

/// "同一内容"的判定:类型相同,去掉首尾空白与换行后的文字相同。
@Suite struct ContentIdentityTests {
    @Test func surroundingWhitespaceDoesNotChangeTheIdentity() {
        let identity = ClipBuilder.hash(kind: .text, content: "hello world")
        for variant in ["hello world\n", "\n  hello world", "\t hello world \r\n", "\u{00A0}hello world\u{3000}", "hello world   "] {
            #expect(ClipBuilder.hash(kind: .text, content: variant) == identity, "\(variant.debugDescription)")
        }
    }

    @Test func whitespaceInsideTheContentAndTheKindStillDistinguish() {
        let identity = ClipBuilder.hash(kind: .text, content: "hello world")
        for different in ["hello  world", "hello\nworld", "hello world!", "Hello world"] {
            #expect(ClipBuilder.hash(kind: .text, content: different) != identity, "\(different.debugDescription)")
        }
        #expect(ClipBuilder.hash(kind: .code, content: "hello world") != identity)
    }

    /// 已存的哈希必须仍然有效,否则升级会把整个库的哈希都改写一遍。旧公式:SHA-256(类型 + NUL + 原文) 的前 16 字节。
    @Test func contentWithoutSurroundingWhitespaceKeepsTheHashStoredByEarlierVersions() {
        func storedByEarlierVersions(_ kind: ClipKind, _ content: String) -> String {
            SHA256.hash(data: Data((kind.rawValue + "\u{0}" + content).utf8)).prefix(16).map { String(format: "%02x", $0) }.joined()
        }
        let samples: [(ClipKind, String)] = [
            (.text, "hello"), (.link, "https://example.com/a?b=c"), (.code, "let x = 1\n  return x"),
            (.file, "/a/b\n/c/d"), (.text, "中文  内容"),
        ]
        for (kind, content) in samples {
            #expect(ClipBuilder.hash(kind: kind, content: content) == storedByEarlierVersions(kind, content), "\(content.debugDescription)")
        }
    }

    /// 剪贴板给出的字符串多是 Objective-C 桥接来的,内部存储与 Swift 原生字符串不同,身份必须一样。
    @Test func theIdentityDoesNotDependOnHowTheStringIsStored() {
        let text = "  report \u{00E9}\n"
        let fromObjectiveC = NSString(string: text) as String
        #expect(ClipBuilder.hash(kind: .text, content: fromObjectiveC) == ClipBuilder.hash(kind: .text, content: text))
    }

    /// 身份含类型:首尾空白不同的两份必须被判成同一类型,才会并成一条。
    @Test func whitespaceVariantsAreClassifiedAlike() {
        for text in ["https://example.com", "#ff8800", "let value = compute()\nreturn value", "plain words", "/tmp/report.pdf"] {
            #expect(ContentClassifier.classify("\n \(text) \t\n") == ContentClassifier.classify(text), "\(text.debugDescription)")
        }
    }
}

@Suite struct ClipStoreDedupeTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    @Test func recopyingWithOtherSurroundingWhitespaceKeepsOneEntryHoldingTheLatestText() throws {
        let store = try makeStore()
        let id = try store.save(makeDraft("deploy now\n", source: "Terminal", date: base))
        try store.setTitle("Deploy", for: id)
        let list = try store.createList(name: "Work", color: .blue)
        try store.setMembership(clipID: id, listID: list.id, isMember: true)
        let other = try store.save(makeDraft("unrelated", date: base + 10))

        let again = try store.save(makeDraft("deploy now", date: base + 20))

        #expect(again == id)
        #expect(ids(try store.items(matching: ItemQuery())) == [id, other], "提到最前,没有多出一条")
        #expect(try store.fullContent(of: id) == "deploy now", "以最近复制的原文为准")
        let item = try #require(try store.item(id: id))
        #expect(item.date == base + 20)
        #expect(item.title == "Deploy")
        #expect(item.sourceName == "Terminal", "这次没有来源信息时沿用原来的")
        #expect(item.byteSize == 10)
        #expect(try store.memberships(of: [id]) == [id: [list.id]])
        #expect(ids(try store.items(matching: ItemQuery(search: "deploy"))) == [id], "搜索文本跟着换")
    }

    @Test func aVariantCopyBringsItsOwnRichDataButAnIdenticalCopyKeepsTheStoredOne() throws {
        let store = try makeStore()
        var styled = makeDraft("styled\n")
        styled.rtf = Data([1]); styled.html = Data([2])
        let id = try store.save(styled)

        _ = try store.save(makeDraft("styled\n", date: base))
        #expect(try store.richData(of: id) == RichPasteboardData(rtf: Data([1]), html: Data([2])), "同样的文字再复制,不丢已有的格式")

        var variant = makeDraft("styled")
        variant.rtf = Data([3])
        _ = try store.save(variant)
        #expect(try store.richData(of: id) == RichPasteboardData(rtf: Data([3]), html: nil), "换成刚复制的那一份")
    }

    @Test func editingTextIntoAnotherEntrysContentMergesThemKeepingTheEditedEntry() throws {
        let store = try makeStore()
        let existing = try store.save(makeDraft("final answer", date: base + 50))
        let edited = try store.save(makeDraft("final answre", date: base))
        try store.setTitle("Theirs", for: existing)
        try store.setTitle("Mine", for: edited)
        let work = try store.createList(name: "Work", color: .blue)
        let later = try store.createList(name: "Later", color: .green)
        try store.setMembership(clipID: edited, listID: work.id, isMember: true)
        try store.setMembership(clipID: existing, listID: later.id, isMember: true)

        try store.setText("final answer\n", for: edited)

        #expect(ids(try store.items(matching: ItemQuery())) == [edited], "撞上的那条并入被编辑的这条")
        #expect(try store.fullContent(of: edited) == "final answer\n")
        let item = try #require(try store.item(id: edited))
        #expect(item.title == "Mine")
        #expect(item.date == base + 50, "时间取较新的")
        #expect(try store.memberships(of: [edited]) == [edited: [work.id, later.id]])
        #expect(ids(try store.items(matching: ItemQuery(search: "answer"))) == [edited])
        #expect(try store.items(matching: ItemQuery(search: "theirs")).isEmpty)
    }

    @Test func editingTextAdoptsTheMergedEntrysTitleWhenItHasNone() throws {
        let store = try makeStore()
        let existing = try store.save(makeDraft("final answer"))
        try store.setTitle("Keep me", for: existing)
        let edited = try store.save(makeDraft("typo"))

        try store.setText("final answer", for: edited)

        #expect(try store.item(id: edited)?.title == "Keep me")
        #expect(ids(try store.items(matching: ItemQuery(search: "keep"))) == [edited], "搜索文本按合并后的标题算")
    }

    @Test func theDatabaseItselfRefusesTwoEntriesWithTheSameHash() throws {
        let store = try makeStore()
        let draft = makeDraft("unique")
        _ = try store.save(draft)

        #expect(throws: SQLiteError.self) {
            try store.db.execute(
                "INSERT INTO clips(kind, content, search_text, hash, date, byte_size) VALUES ('text', 'x', 'x', ?, 0, 1)",
                [.text(draft.hash)]
            )
        }
    }
}
