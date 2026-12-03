import AppKit
import Testing

@MainActor
@Suite struct PasteServiceTests {
    private final class DismissCounter {
        var count = 0
    }

    @MainActor
    private struct Fixture {
        let store: ClipStore
        let pasteboard: NSPasteboard
        let dismissals: DismissCounter
        let service: PasteService

        init() throws {
            let store = try makeStore()
            let pasteboard = makePasteboard()
            let dismissals = DismissCounter()
            self.store = store
            self.pasteboard = pasteboard
            self.dismissals = dismissals
            service = PasteService(store: store, settings: SettingsStore(defaults: makeIsolatedDefaults()), pasteboard: pasteboard) {
                dismissals.count += 1
            }
        }

        func save(_ text: String) throws -> ClipItem {
            try #require(try store.item(id: store.save(makeDraft(text))))
        }
    }

    @Test func copyPutsTheItemOnTheClipboardAndGetsThePanelOutOfTheWay() throws {
        let fixture = try Fixture()
        defer { fixture.pasteboard.releaseGlobally() }
        let item = try fixture.save("hello")

        #expect(fixture.service.copy([item], mode: .original))

        #expect(fixture.pasteboard.string(forType: .string) == "hello")
        #expect(fixture.dismissals.count == 1)
    }

    @Test func aCopyThatCannotBeWrittenReportsFailureAndChangesNothing() throws {
        let fixture = try Fixture()
        defer { fixture.pasteboard.releaseGlobally() }
        let item = try fixture.save("gone soon")
        try fixture.store.delete(id: item.id)
        fixture.pasteboard.replace(with: "keep me")

        #expect(!fixture.service.copy([item], mode: .original), "预览里的拷贝按钮靠它如实提示失败")

        #expect(fixture.pasteboard.string(forType: .string) == "keep me", "写入失败不能破坏用户当前的剪贴板")
        #expect(fixture.dismissals.count == 0, "没拷成面板就不能退场,否则失败提示没人看得见")
    }
}
