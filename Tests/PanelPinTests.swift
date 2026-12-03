import AppKit
import SwiftUI
import Testing

/// 顶栏上的图钉:一个开关,管的是整个面板而不是某个条目;按钮的位置、外观与点击。
@MainActor
@Suite(.keyWindow) struct PanelPinTests {
    private let headerSize = CGSize(width: Theme.panelWidth, height: 50)

    // MARK: - 模型

    @Test func thePanelStartsUnpinnedAndTheCommandTogglesIt() throws {
        let (model, _) = try makePanelModel(["a"])
        #expect(!model.isPinned)

        model.perform(.togglePin)
        #expect(model.isPinned)

        model.perform(.togglePin)
        #expect(!model.isPinned)
    }

    @Test func pinningIsPanelStateThatReshowingAndReloadingLeaveAlone() throws {
        let (model, _) = try makePanelModel(["a", "b"])
        model.togglePin()

        model.prepareForShow()
        model.searchText = "a"
        model.reload()
        model.searchText = ""

        #expect(model.isPinned, "固定的是面板:换内容、再次唤出都不会让它松开")
    }

    @Test func escapeStillLeavesThePanelWhenPinned() throws {
        let (model, recorder) = try makePanelModel(["a"])
        model.togglePin()

        model.handleEscape()

        #expect(recorder.dismissCount == 1, "是退场还是留在屏幕上,由面板窗口按固定状态决定")
    }

    @Test func theAccessibilityHintFollowsThePermissionWithoutReshowingThePanel() throws {
        let (model, _) = try makePanelModel(["a"])
        var granted = false
        model.actions.isAccessibilityGranted = { granted }
        model.prepareForShow()
        #expect(model.needsAccessibilityGrant)

        granted = true
        model.refreshAccessibilityHint()

        #expect(!model.needsAccessibilityGrant, "固定的面板常驻屏幕,授权回来后提示条要自己消失")
    }

    // MARK: - 顶栏按钮

    @Test func clickingThePinButtonTogglesThePanelPin() throws {
        let (model, recorder) = try makePanelModel(["a"])
        var settingsOpened = 0
        model.actions.openSettings = { settingsOpened += 1 }
        let rig = OffscreenMouseRig(PanelHeaderView(model: model), size: headerSize)
        defer { rig.close() }

        rig.click(at: PanelHeaderView.pinButtonCenter)
        #expect(model.isPinned, "点图钉:固定")

        rig.click(at: PanelHeaderView.pinButtonCenter)
        #expect(!model.isPinned, "再点一次:取消固定")

        #expect(settingsOpened == 0, "图钉与设置按钮挨着,点图钉不能点到设置")
        #expect(recorder.dismissCount == 0, "点图钉不会让面板退场")
    }

    @Test func theSettingsButtonStillWorksNextToThePin() throws {
        let (model, _) = try makePanelModel(["a"])
        var settingsOpened = 0
        model.actions.openSettings = { settingsOpened += 1 }
        let rig = OffscreenMouseRig(PanelHeaderView(model: model), size: headerSize)
        defer { rig.close() }

        rig.click(at: PanelHeaderView.gearButtonCenter)

        #expect(settingsOpened == 1)
        #expect(!model.isPinned)
    }

    @Test(arguments: [false, true])
    func aPinnedPanelDrawsAFilledPinInTheAccentColor(dark: Bool) throws {
        let accent = try #require(NSColor.controlAccentColor.usingColorSpace(.deviceRGB))
        func accentPixels(pinned: Bool) throws -> Int {
            let model = try makeSampleModel()
            if pinned { model.togglePin() }
            return try Snapshot.render(
                PanelBackdrop(dark: dark) { PanelView(model: model) }, size: CGSize(width: Theme.panelWidth + 32, height: 660), dark: dark,
                name: "panel-\(pinned ? "pinned" : "unpinned")-\(dark ? "dark" : "light")"
            ).countPixels(
                red: Int((accent.redComponent * 255).rounded()), green: Int((accent.greenComponent * 255).rounded()),
                blue: Int((accent.blueComponent * 255).rounded()), tolerance: 16
            )
        }

        #expect(try accentPixels(pinned: true) > accentPixels(pinned: false) + 20, "固定后图钉变成强调色的实心图标")
    }

    /// 顶栏多了一枚按钮之后,搜索框要仍然装得下完整的提示文字,而不是被截成省略号。
    @Test func theSearchFieldKeepsRoomForItsFullPlaceholder() throws {
        let (model, _) = try makePanelModel(["a"])
        let host = OffscreenHost(PanelHeaderView(model: model), size: headerSize)
        host.settle()

        let field = try #require(host.subviews(ofType: NSTextField.self).first)
        let placeholder = try #require(field.placeholderAttributedString?.size().width ?? field.placeholderString.map {
            NSAttributedString(string: $0, attributes: [.font: field.font ?? NSFont.systemFont(ofSize: 12)]).size().width
        })
        #expect(field.frame.width >= placeholder.rounded(.up), "搜索框 \(field.frame.width) pt,提示文字需要 \(placeholder) pt")
    }
}
