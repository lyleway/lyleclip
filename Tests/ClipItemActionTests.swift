import Foundation
import Testing

@MainActor
@Suite struct ClipItemActionTests {
    @Test func menuActionsFollowTheContentKind() {
        #expect(ClipItemAction.available(for: .link) == [.openLink])
        #expect(ClipItemAction.available(for: .file) == [.showInFinder])
        for kind in [ClipKind.text, .code, .image] {
            #expect(ClipItemAction.available(for: kind) == [.saveToFile])
        }
        #expect(ClipItemAction.available(for: .color).isEmpty)
    }

    @Test func aRecognizedImageCanCopyItsTextAndOpenItsLinks() throws {
        let address = try #require(URL(string: "https://example.com/pay"))

        #expect(ClipItemAction.available(for: .image, imageText: "Scan to pay") == [.copyImageText, .saveToFile])
        #expect(
            ClipItemAction.available(for: .image, imageText: "Scan to pay\nhttps://example.com/pay")
                == [.copyImageText, .openImageLink(address), .saveToFile]
        )
    }

    @Test func imagesWithoutRecognizedTextOfferNoTextActions() {
        #expect(ClipItemAction.available(for: .image, imageText: nil) == [.saveToFile])
        #expect(ClipItemAction.available(for: .image, imageText: "") == [.saveToFile])
    }

    @Test func recognizedTextIsIgnoredForOtherKinds() {
        for kind in [ClipKind.text, .code, .link, .file, .color] {
            #expect(ClipItemAction.available(for: kind, imageText: "https://example.com") == ClipItemAction.available(for: kind))
        }
    }

    @Test func menuListsAtMostAFewLinksPerImage() {
        let text = (1...10).map { "https://example.com/\($0)" }.joined(separator: "\n")
        let actions = ClipItemAction.available(for: .image, imageText: text)
        #expect(actions.count == 1 + ClipItemAction.maxImageLinks + 1)
        #expect(actions.first == .copyImageText && actions.last == .saveToFile)
    }

    @Test func theModelOffersRecognizedTextOnlyForRecognizedImages() throws {
        let store = try makeStore()
        let recognized = try store.save(makeImageDraft("recognized", date: .now + 3))
        let pending = try store.save(makeImageDraft("pending", date: .now + 2))
        let blank = try store.save(makeImageDraft("blank", date: .now + 1))
        _ = try store.save(makeDraft("a note"))
        try store.setRecognizedText("https://example.com/pay", for: recognized)
        try store.setRecognizedText("", for: blank)
        let model = PanelViewModel(store: store, settings: SettingsStore(defaults: makeIsolatedDefaults()))

        func text(of id: Int64) throws -> String? {
            model.recognizedText(of: try #require(model.items.first { $0.id == id }))
        }
        #expect(try text(of: recognized) == "https://example.com/pay")
        #expect(try text(of: pending) == nil, "还没识别完")
        #expect(try text(of: blank) == nil, "识别过但图里没有文字")
        #expect(model.recognizedText(of: try #require(model.items.first { $0.kind == .text })) == nil)
    }
}
