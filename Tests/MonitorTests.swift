import AppKit
import Foundation
import Testing

@MainActor
@Suite struct MonitorTests {
    @MainActor private final class Rig {
        let pasteboard = makePasteboard()
        let store: ClipStore
        let settings = SettingsStore(defaults: makeIsolatedDefaults())
        let monitor: PasteboardMonitor

        init() throws {
            store = try makeStore()
            monitor = PasteboardMonitor(store: store, settings: settings, reader: PasteboardReader(pasteboard: pasteboard))
        }

        deinit { pasteboard.releaseGlobally() }

        func copy(_ text: String, extraTypes: [NSPasteboard.PasteboardType] = []) {
            pasteboard.replace(with: text, extraTypes: extraTypes)
            monitor.poll()
        }

        var contents: [String] {
            get throws { try store.items(matching: ItemQuery()).map(\.preview) }
        }
    }

    @Test func capturesNewContentNewestFirstAndDeduplicates() throws {
        let rig = try Rig()
        rig.copy("alpha")
        rig.copy("beta")
        rig.copy("alpha")
        #expect(try rig.contents == ["alpha", "beta"])
    }

    @Test func copiesThatDifferOnlyInSurroundingWhitespaceAreOneEntry() throws {
        let rig = try Rig()
        rig.copy("git status\n")
        rig.copy("other")
        rig.copy("git status")
        #expect(try rig.contents == ["git status", "other"], "后一次复制提到最前,留下的是它的原文")
    }

    @Test func ignoresPollsWithoutChange() throws {
        let rig = try Rig()
        rig.copy("alpha")
        let id = try #require(try rig.store.items(matching: ItemQuery()).first?.id)
        try rig.store.delete(id: id)
        rig.monitor.poll()
        #expect(try rig.contents.isEmpty, "changeCount 未变化时不应重新采集")
    }

    @Test func capturesContentWrittenAfterAPollSawTheClearedBoard() throws {
        let rig = try Rig()
        rig.pasteboard.clearContents()
        rig.monitor.poll()
        #expect(try rig.contents.isEmpty)

        // setString 不会再改变 changeCount:clear 与写入之间被轮询到的变化不能当作已处理
        rig.pasteboard.setString("written late", forType: .string)
        rig.monitor.poll()
        #expect(try rig.contents == ["written late"])
    }

    @Test func skipsConcealedAndTransientContent() throws {
        let rig = try Rig()
        rig.copy("hunter2", extraTypes: [NSPasteboard.PasteboardType("org.nspasteboard.ConcealedType")])
        rig.copy("one-time code", extraTypes: [NSPasteboard.PasteboardType("org.nspasteboard.TransientType")])
        #expect(try rig.contents.isEmpty)
        rig.copy("normal")
        #expect(try rig.contents == ["normal"])
    }

    @Test func skipsContentWrittenByThisApp() throws {
        let rig = try Rig()
        rig.copy("from the panel", extraTypes: [PasteboardReader.internalMarker])
        #expect(try rig.contents.isEmpty)
    }

    @Test func pausedContentIsNeverCapturedLater() throws {
        let rig = try Rig()
        rig.monitor.setPaused(true)
        rig.copy("while paused")
        rig.monitor.setPaused(false)
        rig.monitor.poll()
        #expect(try rig.contents.isEmpty)
        rig.copy("after resume")
        #expect(try rig.contents == ["after resume"])
    }

    @Test func appliesRegexExclusionsAndPicksUpRuleChanges() throws {
        let rig = try Rig()
        rig.settings.settings.exclusion.regexPatterns = ["^sk-[a-z0-9]+$"]
        rig.copy("sk-abc123")
        #expect(try rig.contents.isEmpty)

        rig.settings.settings.exclusion.regexPatterns = []
        rig.copy("sk-abc123")
        #expect(try rig.contents == ["sk-abc123"])
    }

    @Test func trimsHistoryToTheConfiguredLimit() throws {
        let rig = try Rig()
        rig.settings.settings.maxItems = 2
        for text in ["one", "two", "three"] { rig.copy(text) }
        #expect(try rig.contents == ["three", "two"])
    }

    @Test func capturesImagesAndFiles() throws {
        let rig = try Rig()
        rig.pasteboard.clearContents()
        rig.pasteboard.setData(makePNGData(), forType: .png)
        rig.monitor.poll()
        #expect(try rig.store.items(matching: ItemQuery()).map(\.kind) == [.image])

        let file = FileManager.default.temporaryDirectory.appendingPathComponent("\(UUID().uuidString).txt")
        try Data("x".utf8).write(to: file)
        defer { try? FileManager.default.removeItem(at: file) }
        rig.pasteboard.clearContents()
        rig.pasteboard.writeObjects([file as NSURL])
        rig.monitor.poll()
        #expect(try rig.store.items(matching: ItemQuery()).map(\.kind) == [.file, .image])
    }
}
