import SwiftUI
import Testing

@MainActor
@Suite(.serialized) struct WelcomeViewTests {
    private let size = CGSize(width: 520, height: 640)

    private func offer(_ app: String, model: DataTransferModel? = nil) -> WelcomeView.ImportOffer {
        WelcomeView.ImportOffer(
            id: app, title: "Import from \(app)…", model: model ?? DataTransferModel { _ in nil },
            failureMessage: ImportFailureMessages.pasteNow
        )
    }

    private func render(_ offers: [WelcomeView.ImportOffer], name: String) throws -> NSBitmapImageRep {
        try Snapshot.render(
            WelcomeView(icon: .appIcon, shortcut: "⇧⌘V", offers: offers, close: {}).background(Color.white),
            size: size, name: name
        )
    }

    @Test func everyDetectedAppAddsAnImportRow() throws {
        let none = try render([], name: "welcome-plain")
        let one = try render([offer("PasteNow")], name: "welcome-one-app")
        let two = try render([offer("PasteNow"), offer("Maccy")], name: "welcome-two-apps")

        #expect(one.countPixelsDiffering(from: none, tolerance: 8) > 1_500, "检测到一个应用时要多出导入区")
        #expect(two.countPixelsDiffering(from: one, tolerance: 8) > 400, "每多检测到一个应用就多一行导入按钮")
    }

    @Test func importResultIsShownInsideTheWelcomeRow() async throws {
        let model = DataTransferModel { _ in .imported(ImportSummary(imported: 12, skipped: 0, leftOutByLimits: 0)) }
        let idle = try render([offer("PasteNow", model: model)], name: "welcome-idle")
        await model.start()
        let finished = try render([offer("PasteNow", model: model)], name: "welcome-imported")

        let green = try #require(NSColor.systemGreen.usingColorSpace(.deviceRGB))
        func greenPixels(_ rep: NSBitmapImageRep) -> Int {
            rep.countPixels(
                red: Int((green.redComponent * 255).rounded()), green: Int((green.greenComponent * 255).rounded()),
                blue: Int((green.blueComponent * 255).rounded()), tolerance: 30
            )
        }
        #expect(greenPixels(finished) > greenPixels(idle) + 20, "导入完成后,对勾与结果直接显示在欢迎页的那一行里")
    }
}
