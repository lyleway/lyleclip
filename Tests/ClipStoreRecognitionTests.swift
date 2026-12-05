import Foundation
import Testing

@Suite struct ClipStoreRecognitionTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    private func search(_ store: ClipStore, _ text: String) throws -> [Int64] {
        ids(try store.items(matching: ItemQuery(search: text)))
    }

    @Test func recognizedTextMakesAnImageSearchable() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("receipt"))
        #expect(try search(store, "invoice").isEmpty)

        try store.setRecognizedText("Invoice 2024 Total 99", for: id)
        #expect(try search(store, "invoice total") == [id])
    }

    @Test func onlyUnrecognizedImagesAreQueuedNewestFirst() throws {
        let store = try makeStore()
        let oldest = try store.save(makeImageDraft("a", date: base))
        let newest = try store.save(makeImageDraft("b", date: base + 20))
        let middle = try store.save(makeImageDraft("c", date: base + 10))
        _ = try store.save(makeDraft("text clips are never recognized"))

        #expect(try store.imagesAwaitingRecognition(limit: 10).map(\.id) == [newest, middle, oldest])
        #expect(try store.imagesAwaitingRecognition(limit: 2).map(\.id) == [newest, middle])

        try store.setRecognizedText("done", for: newest)
        #expect(try store.imagesAwaitingRecognition(limit: 10).map(\.id) == [middle, oldest])
    }

    @Test func imagesWithoutAnyTextAreNotQueuedAgain() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("landscape"))
        try store.setRecognizedText("", for: id)
        #expect(try store.imagesAwaitingRecognition(limit: 10).isEmpty)
    }

    @Test func pendingImagesPointAtTheirFilesOnDisk() throws {
        let store = try makeStore()
        _ = try store.save(makeImageDraft("on-disk"))
        let pending = try #require(try store.imagesAwaitingRecognition(limit: 1).first)
        #expect(FileManager.default.fileExists(atPath: pending.url.path))
    }

    @Test func editingTheTitleKeepsRecognizedTextSearchable() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("whiteboard"))
        try store.setRecognizedText("quarterly roadmap", for: id)

        try store.setTitle("Planning", for: id)
        #expect(try search(store, "roadmap") == [id])
        #expect(try search(store, "planning") == [id])
    }

    @Test func recognizingAnItemThatWasDeletedIsHarmless() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("gone"))
        try store.delete(id: id)

        try store.setRecognizedText("late result", for: id)
        #expect(try store.count(matching: ItemQuery()) == 0)
    }

    @Test func requeueingMakesEveryRecognizedImagePendingAgain() throws {
        let store = try makeStore()
        let first = try store.save(makeImageDraft("first", date: base))
        let second = try store.save(makeImageDraft("second", date: base + 10))
        let landscape = try store.save(makeImageDraft("landscape", date: base + 5))
        let unrecognized = try store.save(makeImageDraft("unrecognized", date: base + 20))
        _ = try store.save(makeDraft("text clips are never recognized"))
        try store.setRecognizedText("alpha", for: first)
        try store.setRecognizedText("beta", for: second)
        try store.setRecognizedText("", for: landscape)

        #expect(try store.requeueRecognizedImages() == 3, "识别过的都重来,包括识别出空的;没识别过的与文本条目不算")
        #expect(try store.imagesAwaitingRecognition(limit: 10).map(\.id) == [unrecognized, second, landscape, first])
        #expect(try search(store, "beta") == [second])
    }

    @Test func requeuedImagesStayFindableByTheirOldTextUntilTheNewResultReplacesIt() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("page"))
        try store.setRecognizedText("old words", for: id)

        try store.requeueRecognizedImages()
        #expect(try search(store, "old") == [id])

        try store.setRecognizedText("fresh words", for: id)
        #expect(try search(store, "old").isEmpty)
        #expect(try search(store, "fresh") == [id])
        #expect(try store.imagesAwaitingRecognition(limit: 10).isEmpty)
    }

    @Test func requeueingWhenNoImageWasRecognizedChangesNothing() throws {
        let store = try makeStore()
        let pending = try store.save(makeImageDraft("pending"))
        _ = try store.save(makeDraft("a note"))

        #expect(try store.requeueRecognizedImages() == 0)
        #expect(try store.imagesAwaitingRecognition(limit: 10).map(\.id) == [pending])
    }

    @Test func recognizedTextIsReadBackAsStored() throws {
        let store = try makeStore()
        let image = try store.save(makeImageDraft("ticket"))
        let note = try store.save(makeDraft("a note"))
        #expect(try store.recognizedText(of: image) == nil, "还没识别")

        try store.setRecognizedText("https://example.com/Pay\nTicket 42", for: image)
        #expect(try store.recognizedText(of: image) == "https://example.com/Pay\nTicket 42", "原样返回,不改大小写与换行")

        try store.setRecognizedText("", for: image)
        #expect(try store.recognizedText(of: image) == "", "识别过但什么也没有")
        #expect(try store.recognizedText(of: note) == nil, "只有图片有识别出的文字")
        #expect(try store.recognizedText(of: 9_999) == nil)
    }

    @Test func recognizedTextSurvivesTrashAndRestore() throws {
        let store = try makeStore()
        let id = try store.save(makeImageDraft("kept"))
        try store.setRecognizedText("remember me", for: id)

        try store.moveToTrash(ids: [id])
        try store.restoreFromTrash()
        #expect(try search(store, "remember") == [id])
        #expect(try store.imagesAwaitingRecognition(limit: 10).isEmpty)
    }
}
