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
