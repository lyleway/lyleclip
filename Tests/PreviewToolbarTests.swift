import AppKit
import SwiftUI
import Testing

@MainActor
@Suite struct PreviewToolbarTests {
    private final class Tally {
        var copies = 0
        var copySucceeds = true
    }

    private static let buttonSize = PreviewToolbar.buttonSize
    /// 工具栏单独放进窗口:拷贝按钮靠右,位置只取决于按钮尺寸。
    private static let size = CGSize(width: 200, height: buttonSize.height)
    private static let copyCenter = CGPoint(x: size.width - buttonSize.width / 2, y: size.height / 2)

    private func makeRig(_ tally: Tally, feedback: Duration = .seconds(1)) -> OffscreenMouseRig {
        let actions = PreviewActions(copy: { tally.copies += 1; return tally.copySucceeds })
        let toolbar = PreviewToolbar(onDarkBackground: false, actions: actions, feedbackDuration: feedback)
        return OffscreenMouseRig(toolbar, size: Self.size, host: .detailPanel)
    }

    // MARK: - 点击

    @Test func theFirstClickOnCopyWorksAndThePanelNeverBecomesKey() {
        let tally = Tally()
        let rig = makeRig(tally)
        defer { rig.close() }

        rig.click(at: Self.copyCenter)

        #expect(tally.copies == 1)
        #expect(!rig.isKeyWindow, "点击预览里的按钮不能夺走面板的键盘焦点,否则面板会因失去焦点而收起")
    }

    @Test func everyClickCopiesAgainEvenWhileTheFeedbackIsShowing() {
        let tally = Tally()
        let rig = makeRig(tally)
        defer { rig.close() }

        rig.click(at: Self.copyCenter)
        rig.click(at: Self.copyCenter)

        #expect(tally.copies == 2)
    }

    // MARK: - 反馈

    private enum Feedback {
        case copied, failed

        /// 系统绿(拷贝成功)与系统橙(没能拷贝)的色相范围,浅色与深色外观下都落在其中。
        var hues: ClosedRange<CGFloat> {
            switch self {
            case .copied: 0.25...0.5
            case .failed: 0.04...0.15
            }
        }
    }

    /// 拷贝按钮上彩色像素的平均色相;没有明显的彩色像素时为 nil。空闲时的图标是灰色,只有反馈才会出现彩色。
    /// 看色相而不是数"与某个色值相近"的像素:细线条的符号经抗锯齿后几乎没有纯色像素,数量随缩放比例忽多忽少。
    private func tintHue(in rig: OffscreenMouseRig) -> CGFloat? {
        guard let rep = rig.pixels() else { return nil }
        let scale = CGFloat(rep.pixelsWide) / Self.size.width
        var hues: [CGFloat] = []
        for y in 0..<rep.pixelsHigh {
            for x in Int((Self.size.width - Self.buttonSize.width) * scale)..<rep.pixelsWide {
                guard let color = rep.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB),
                      color.alphaComponent > 0.3, color.saturationComponent > 0.25, color.brightnessComponent > 0.4
                else { continue }
                hues.append(color.hueComponent)
            }
        }
        return hues.count >= 3 ? hues.reduce(0, +) / CGFloat(hues.count) : nil
    }

    private func showsFeedback(_ feedback: Feedback, in rig: OffscreenMouseRig) -> Bool {
        tintHue(in: rig).map(feedback.hues.contains) ?? false
    }

    /// 轮询到条件成立为止:点击后的重绘与到点恢复都是异步的,固定等待在机器忙时会误判。
    /// 等待时要把主 actor 让出来,到点恢复才排得上队;整套测试并行时别的用例会占着主 actor 好几秒(单个渲染用例就是),
    /// 所以超时给得很宽——正常一秒出头就成立,超时只在真的坏了的时候才会走到。
    private func waitUntil(timeout: Duration = .seconds(60), _ condition: () -> Bool) async -> Bool {
        let clock = ContinuousClock()
        let deadline = clock.now + timeout
        while clock.now < deadline {
            if condition() { return true }
            try? await Task.sleep(for: .milliseconds(50))
        }
        return condition()
    }

    @Test func copyButtonReportsTheOutcomeAndThenFades() async {
        let tally = Tally()
        let rig = makeRig(tally)
        defer { rig.close() }
        #expect(tintHue(in: rig) == nil, "没点之前不应有任何反馈颜色")

        rig.click(at: Self.copyCenter)
        #expect(await waitUntil { showsFeedback(.copied, in: rig) }, "拷贝成功:按钮变绿")
        #expect(await waitUntil { tintHue(in: rig) == nil }, "反馈到点恢复原样")

        tally.copySucceeds = false
        rig.click(at: Self.copyCenter)
        #expect(await waitUntil { showsFeedback(.failed, in: rig) }, "没能拷贝:按钮变橙,不能假装成功")
        #expect(!showsFeedback(.copied, in: rig))
    }
}

@MainActor
@Suite struct DetailPanelTests {
    @Test func neverBecomesKeyAndNeverActivatesTheApp() {
        let panel = DetailPanel()

        #expect(!panel.canBecomeKey && !panel.canBecomeMain)
        #expect(panel.styleMask.contains(.nonactivatingPanel))
        #expect(panel.level == .statusBar, "预览气泡要盖在面板上面")
        #expect(!panel.isOpaque && panel.backgroundColor == .clear)
        #expect(panel.collectionBehavior.contains(.canJoinAllSpaces), "气泡要出现在用户当前所在的桌面")
        #expect(!panel.hidesOnDeactivate, "气泡的显隐只由面板决定")
    }
}
