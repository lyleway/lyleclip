import Foundation
import Testing

@MainActor
@Suite struct ClipDragTests {
    private func provider(for text: String) throws -> (NSItemProvider, Int64) {
        let store = try makeStore()
        let id = try store.save(makeDraft(text))
        let item = try #require(try store.item(id: id))
        return (ClipDrag.provider(for: item, store: store), id)
    }

    @Test func offersTheRealTextToOtherApps() throws {
        let (provider, _) = try provider(for: "drag me out")
        #expect(provider.canLoadObject(ofClass: NSString.self))
    }

    @Test func clipIDRoundTripsToListChips() async throws {
        let (provider, id) = try provider(for: "drag me onto a list")
        let received = await withCheckedContinuation { continuation in
            let accepted = ClipDrag.loadClipID(from: [provider]) { continuation.resume(returning: $0) }
            #expect(accepted)
        }
        #expect(received == id)
    }

    @Test func ignoresDropsThatDoNotCarryAClipID() {
        let foreign = NSItemProvider(object: "dragged from another app" as NSString)
        #expect(!ClipDrag.loadClipID(from: [foreign]) { _ in })
    }
}
