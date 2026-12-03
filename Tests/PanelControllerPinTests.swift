import AppKit
import Testing

/// 固定的面板窗口:失去键盘焦点、粘贴、再按快捷键都不收起它,键盘焦点却要交还原应用;取消固定后恢复成失去焦点就收起。
/// 用真实的面板窗口检查。窗口放在屏幕之外:既不会闪现在用户眼前,也不会抢走他正在输入的焦点。
///
/// 键盘焦点属于整个系统,随时可能被别的窗口拿走,所以断言焦点的测试不跨 await:每次 await 都把主线程让给别的测试,
/// 机器忙时一等就是几秒。唤出面板与检查焦点之间不等待;必须等的地方,等的是"面板成为 key"这件事发生过(`keyGains`),
/// 而不是它此刻是不是 key。
@MainActor
@Suite(.keyWindow) struct PanelControllerPinTests {
    private static let home = NSRect(x: -30_000, y: -30_000, width: Theme.panelWidth, height: 600)
    private static let atCursor = NSRect(x: -29_000, y: -30_000, width: Theme.panelWidth, height: 600)

    /// 另一个能成为 key 的窗口:让它成为 key,就等于用户点了别处。
    private final class ElsewherePanel: NSPanel {
        override var canBecomeKey: Bool { true }
    }

    @MainActor
    private final class Fixture {
        let controller: PanelController
        let model: PanelViewModel
        let recorder: PanelRecorder
        private let elsewhere = ElsewherePanel(
            contentRect: NSRect(x: -30_000, y: -29_000, width: 100, height: 100),
            styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false
        )
        private var observers: [NSObjectProtocol] = []
        private var resignCount = 0
        /// 面板成为 key 窗口的累计次数。
        private(set) var keyGains = 0

        var panel: FloatingPanel { controller.panel }

        init() throws {
            NSApplication.shared.setActivationPolicy(.accessory)
            let made = try makePanelModel(["a", "b", "c"])
            model = made.0
            recorder = made.1
            controller = PanelController(model: model, settings: model.settings) { atCursor in
                atCursor ? PanelControllerPinTests.atCursor : PanelControllerPinTests.home
            }
            elsewhere.isReleasedWhenClosed = false
            let center = NotificationCenter.default
            // 与控制器同在主队列上按注册先后依次执行:这里看到失焦通知时,控制器已经处理完了它
            observers.append(center.addObserver(forName: NSWindow.didResignKeyNotification, object: panel, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.resignCount += 1 }
            })
            // 不指定队列:获得 key 的那一刻就同步计数,稍后查看不会漏掉,也不会混进更早的通知
            observers.append(center.addObserver(forName: NSWindow.didBecomeKeyNotification, object: panel, queue: nil) { [weak self] _ in
                MainActor.assumeIsolated { self?.keyGains += 1 }
            })
        }

        /// 唤出面板;`pinned` 为真时先固定、等固定落到窗口上,再唤出,返回时面板就是固定且拿着键盘焦点的。
        func show(pinned: Bool = false) async {
            if pinned {
                model.togglePin()
                await waitFor("面板固定后浮到固定层") { panel.level == .floating }
            }
            controller.show(atCursor: false)
        }

        /// 面板此刻应该是 key 窗口。失败信息附上此刻各窗口的键盘焦点与前台应用,
        /// 分得清是面板的代码有问题,还是进程里别的窗口、别的应用拿走了键盘焦点。
        func requireKey(_ message: String = "面板应该是 key 窗口", sourceLocation: SourceLocation = #_sourceLocation) throws {
            let windows = NSApp.windows.filter(\.isVisible).map { "\(type(of: $0))(key: \($0.isKeyWindow), level: \($0.level.rawValue))" }
            let front = NSWorkspace.shared.frontmostApplication?.localizedName ?? "无"
            let report = "\(message)。前台应用: \(front);本进程可见窗口: \(windows.joined(separator: ", "))"
            try #require(panel.isKeyWindow, Comment(rawValue: report), sourceLocation: sourceLocation)
        }

        /// 用户点了别处:另一个窗口成为 key,面板失去键盘焦点,收到的失焦通知也已经处理完。
        func clickElsewhere() async {
            let before = resignCount
            elsewhere.makeKeyAndOrderFront(nil)
            await waitFor("面板收到失焦通知") { resignCount > before }
        }

        func waitFor(_ what: String, _ condition: () -> Bool) async {
            let reached = await waitUntil(condition)
            #expect(reached, "等待超时:\(what)")
        }

        func close() {
            observers.forEach { NotificationCenter.default.removeObserver($0) }
            panel.orderOut(nil)
            elsewhere.orderOut(nil)
        }
    }

    // MARK: - 失去键盘焦点

    @Test func anUnpinnedPanelClosesWhenItLosesKeyFocus() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show()
        try fixture.requireKey("唤出的面板拿到键盘焦点")

        await fixture.clickElsewhere()

        #expect(!fixture.controller.isVisible)
    }

    @Test func aPinnedPanelStaysWhenItLosesKeyFocus() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        try fixture.requireKey()

        await fixture.clickElsewhere()

        #expect(fixture.controller.isVisible)
        #expect(fixture.panel.isVisible)
        #expect(!fixture.panel.isKeyWindow)
    }

    // MARK: - 粘贴与 Esc 时让出焦点

    /// 粘贴、拷贝、打开别的窗口、Esc 都走 `dismiss`:普通面板收起,固定的面板只把键盘焦点还回去,
    /// 合成的 ⌘V 才不会被面板自己截走。
    @Test(arguments: [false, true])
    func dismissingClosesAnUnpinnedPanelAndOnlyReleasesTheKeyFocusOfAPinnedOne(pinned: Bool) async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: pinned)
        try fixture.requireKey()

        fixture.controller.dismiss(animated: false)

        #expect(fixture.controller.isVisible == pinned)
        #expect(!fixture.panel.isKeyWindow, "⌘V 要发给原应用,面板不能再是 key 窗口")
    }

    // MARK: - 快捷键

    @Test func theShortcutOnAPinnedPanelMovesKeyFocusInsteadOfClosingIt() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        try fixture.requireKey()

        fixture.controller.toggle(atCursor: false)
        #expect(fixture.panel.isVisible, "固定的面板不会被快捷键收起")
        #expect(!fixture.panel.isKeyWindow, "有键盘焦点时再按:还给原应用")

        fixture.controller.toggle(atCursor: false)
        #expect(fixture.panel.isVisible)
        #expect(fixture.panel.isKeyWindow, "没有键盘焦点时再按:把键盘焦点带回来")
    }

    @Test func theShortcutOnAnUnpinnedPanelStillTogglesIt() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }

        fixture.controller.toggle(atCursor: false)
        #expect(fixture.controller.isVisible)

        fixture.controller.dismiss(animated: false)
        #expect(!fixture.controller.isVisible)
    }

    @Test func showingAgainBringsBackKeyFocusWithoutMovingAPinnedPanel() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        fixture.controller.dismiss(animated: false)
        let placed = fixture.panel.frame

        fixture.controller.show(atCursor: true)

        #expect(fixture.panel.frame == placed, "固定的面板留在原处,不会跳到光标旁")
        #expect(fixture.panel.isKeyWindow)
    }

    @Test func showingAnUnpinnedPanelPlacesItAtTheRequestedSpot() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }

        fixture.controller.show(atCursor: false)
        #expect(fixture.panel.frame == Self.home)
        fixture.controller.dismiss(animated: false)

        fixture.controller.show(atCursor: true)
        #expect(fixture.panel.frame == Self.atCursor)
    }

    // MARK: - 固定与取消固定

    @Test func thePanelFloatsLowerWhilePinned() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show()
        #expect(fixture.panel.level == .statusBar)

        fixture.model.togglePin()
        await fixture.waitFor("固定后降到浮动层") { fixture.panel.level == .floating }

        fixture.model.togglePin()
        await fixture.waitFor("取消固定后回到状态栏层") { fixture.panel.level == .statusBar }
    }

    /// 固定的面板可以没有键盘焦点;取消固定后它又是"失去键盘焦点就收起",此刻不拿回焦点的话,点别处不会有失焦通知,
    /// 面板就收不掉了。拿回焦点之后点别处会收起面板,见 `anUnpinnedPanelClosesWhenItLosesKeyFocus`。
    @Test func unpinningTakesTheKeyFocusBack() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        await fixture.clickElsewhere()
        let before = fixture.keyGains

        fixture.model.togglePin()

        await fixture.waitFor("取消固定后拿回键盘焦点") { fixture.keyGains > before }
    }

    // MARK: - 辅助功能提示条

    @Test func theAccessibilityHintOfAPinnedPanelClearsWhenTheUserComesBackFromSettings() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        var granted = false
        fixture.model.actions.isAccessibilityGranted = { granted }
        await fixture.show(pinned: true)
        try #require(fixture.model.needsAccessibilityGrant)

        granted = true
        NSWorkspace.shared.notificationCenter.post(name: NSWorkspace.didActivateApplicationNotification, object: nil)

        await fixture.waitFor("授权回来后提示条消失") { !fixture.model.needsAccessibilityGrant }
    }

    // MARK: - 真实点击

    @Test func clickingACardOfAPinnedPanelWorksOnTheFirstClickAndKeepsTheKeyFocusAway() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        fixture.controller.dismiss(animated: false)
        let rig = OffscreenMouseRig(attachedTo: fixture.panel)
        fixture.model.select(try fixture.model.item("c"))
        rig.settle()
        let card = try #require(fixture.model.selectedCardFrame)

        rig.click(at: CGPoint(x: card.midX, y: card.midY), count: 2)

        #expect(fixture.recorder.pasted.map(\.previews) == [["c"]], "没有键盘焦点的面板,第一下点击也要送达卡片")
        #expect(!fixture.panel.isKeyWindow)
    }

    @Test func theHeaderButtonsOfAPinnedPanelWorkWithoutTakingTheKeyFocus() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        var settingsOpened = 0
        fixture.model.actions.openSettings = { settingsOpened += 1 }
        await fixture.show(pinned: true)
        fixture.controller.dismiss(animated: false)
        let rig = OffscreenMouseRig(attachedTo: fixture.panel)
        rig.settle()

        rig.click(at: PanelHeaderView.gearButtonCenter)

        #expect(settingsOpened == 1)
        #expect(!fixture.panel.isKeyWindow, "点按钮不能把键盘焦点从用户正在打字的应用手里抢走")
    }

    @Test func clickingThePinOfAPinnedPanelUnpinsItAndTakesTheKeyFocusBack() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        await fixture.clickElsewhere()
        let rig = OffscreenMouseRig(attachedTo: fixture.panel)
        rig.settle()
        let before = fixture.keyGains

        rig.click(at: PanelHeaderView.pinButtonCenter)

        #expect(!fixture.model.isPinned)
        await fixture.waitFor("取消固定后拿回键盘焦点") { fixture.keyGains > before }
        #expect(fixture.panel.level == .statusBar)
    }

    @Test func clickingTheSearchFieldOfAPinnedPanelGivesItTheKeyFocusForTyping() async throws {
        let fixture = try Fixture()
        defer { fixture.close() }
        await fixture.show(pinned: true)
        fixture.controller.dismiss(animated: false)
        let rig = OffscreenMouseRig(attachedTo: fixture.panel)
        rig.settle()
        try #require(!fixture.panel.isKeyWindow)

        rig.clickIntoTextField(at: PanelHeaderView.searchFieldPoint)

        #expect(fixture.panel.isKeyWindow, "要打字就得有键盘焦点")
        #expect(fixture.model.isPinned, "点进搜索框不会改变固定状态")
    }
}
