import AppKit
import SwiftUI
import Testing

/// 设置、查看器、编辑器等普通窗口的离屏渲染。输出 PNG 供肉眼检查,断言只确认内容确实画出来了(非空白)。
@MainActor
@Suite(.serialized) struct WindowSnapshotTests {
    /// 通用页(含隐藏图标后多出的说明)能完整放下的尺寸。
    private let generalTabSize = CGSize(width: SettingsTabsController.contentWidth, height: 720)

    private func makeSettings() -> SettingsStore {
        SettingsStore(defaults: makeIsolatedDefaults())
    }

    /// 与窗口底色不同的像素占比:空白渲染接近 0。
    private func inkRatio(_ rep: NSBitmapImageRep) -> Double {
        let background = rep.colorAt(x: 1, y: 1)?.usingColorSpace(.deviceRGB)
        var different = 0
        var total = 0
        for y in stride(from: 0, to: rep.pixelsHigh, by: 3) {
            for x in stride(from: 0, to: rep.pixelsWide, by: 3) {
                total += 1
                guard let color = rep.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB), let background else { continue }
                let delta = abs(color.redComponent - background.redComponent) + abs(color.greenComponent - background.greenComponent)
                    + abs(color.blueComponent - background.blueComponent)
                if delta > 0.08 { different += 1 }
            }
        }
        return Double(different) / Double(max(total, 1))
    }

    /// 每页按窗口里实际给它的高度渲染,图上能看到整页内容。
    @Test func rendersEverySettingsTab() throws {
        let fixture = try SettingsWindowFixture(
            area: SettingsWindowFixture.tallArea, actions: SettingsActions(commandLineTool: try InstallerFixture.make().installer)
        )
        for pane in SettingsPane.allCases {
            fixture.select(pane)
            let size = CGSize(width: SettingsTabsController.contentWidth, height: fixture.tabs.selectedPageSize.height.rounded(.up))
            let content = pane.content(store: fixture.store, actions: fixture.actions)
            let rep = try Snapshot.render(content, size: size, name: "settings-\(pane)")
            #expect(inkRatio(rep) > 0.004, "\(pane.title) 标签页渲染为空白")
        }
    }

    @Test func generalTabExplainsHowToGetBackWhenTheMenuBarIconIsHidden() throws {
        let hidden = makeSettings()
        hidden.settings.showsMenuBarIcon = false
        let shown = try Snapshot.render(GeneralSettingsTab(store: makeSettings()), size: generalTabSize, name: "settings-general")
        let withoutIcon = try Snapshot.render(GeneralSettingsTab(store: hidden), size: generalTabSize, name: "settings-general-icon-hidden")

        #expect(withoutIcon.countPixelsDiffering(from: shown, tolerance: 8) > 1_500, "隐藏图标后要出现说明文字")
    }

    @Test func rendersPasteboardViewer() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.replace(with: "Hello, pasteboard")
        pasteboard.setData(makeRTFData("Hello, pasteboard"), forType: .rtf)
        pasteboard.setData(makePNGData(side: 32), forType: .png)

        let rep = try Snapshot.render(PasteboardViewerView(inspector: PasteboardInspector(pasteboard: pasteboard)), size: CGSize(width: 640, height: 360), name: "pasteboard-viewer")
        #expect(inkRatio(rep) > 0.02)
    }

    @Test func rendersEditors() throws {
                let apps = [SourceApp(bundleID: "com.apple.Safari", name: "Safari"), SourceApp(bundleID: "com.apple.dt.Xcode", name: "Xcode")]
        let rules = SmartListRules(match: .any, conditions: [
            .creationDate(.last7Days), .sourceApp(bundleID: "com.apple.Safari"), .fileExtension("pdf"),
        ])
        let existing = ClipList(id: 1, name: "Reading", color: .orange, rules: rules)

        try Snapshot.render(TextEditorForm(text: "Dear [Recipient's Name],\n\nThank you for your inquiry.", onSave: { _ in }, onCancel: {}), size: CGSize(width: 520, height: 340), name: "editor-text")
        try Snapshot.render(TitleEditorForm(title: "Product sale", onSave: { _ in }, onCancel: {}), size: CGSize(width: 360, height: 120), name: "editor-title")
        try Snapshot.render(ListEditorForm(name: "Email Template", color: .cyan, onSave: { _, _ in }, onCancel: {}), size: CGSize(width: 360, height: 150), name: "editor-list")
        try Snapshot.render(SmartListEditorView(list: nil, apps: apps, onSave: { _, _, _ in }, onCancel: {}), size: CGSize(width: 560, height: 280), name: "editor-smart-new")
        try Snapshot.render(SmartListEditorView(list: existing, apps: apps, onSave: { _, _, _ in }, onCancel: {}), size: CGSize(width: 560, height: 360), name: "editor-smart-existing")
    }
}
