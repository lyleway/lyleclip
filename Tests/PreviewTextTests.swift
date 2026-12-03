import AppKit
import SwiftUI
import Testing

/// 能把文本排版拖慢的几类真实文本。
enum RenderCorpus: String, CaseIterable, Sendable {
    case shortLines
    case shortChineseLines
    case chinesePassages
    case englishPassages
    case codeLines
    case minifiedLine

    func text(characters: Int) -> String {
        var result = ""
        var length = 0
        var index = 0
        while length < characters {
            let piece = unit(index)
            result += piece
            length += piece.count
            index += 1
        }
        return String(result.prefix(characters))
    }

    private func unit(_ index: Int) -> String {
        switch self {
        case .shortLines:
            "line \(index)\n"
        case .shortChineseLines:
            "今天的会议纪要已经整理完毕。\n"
        case .chinesePassages:
            String(repeating: "剪贴板管理器会在后台静静地记录每一次复制的内容,方便以后随时查找和粘贴。", count: 3) + "\n"
        case .englishPassages:
            String(repeating: "The quick brown fox jumps over the lazy dog while the clipboard manager quietly records every copied snippet. ", count: 6) + "\n\n"
        case .codeLines:
            "    let value\(index) = compute(input\(index % 7), scale: \(index)) // note\n"
        case .minifiedLine:
            ",\"k\(index)\":\"v\(index)\""
        }
    }
}

/// 预览正文:完整显示长文本、只排视口里的那一屏,短文本贴合内容。
@MainActor
@Suite(.serialized) struct PreviewTextTests {
    /// 存储允许的最长文本(`ClipBuilder` 的 2 MB 上限)。
    private static let largestText = 2_000_000
    private static let viewport = PreviewDetailView.maxContentHeight
    private static let paragraphSeparator = "\u{2029}"

    /// 放进真实窗口里显示着文本的正文。窗口在所有屏幕之外,不会被用户看到。
    @MainActor
    private final class Fixture {
        let controller = PreviewTextController()
        private let window = NSWindow(
            contentRect: NSRect(x: -30_000, y: -30_000, width: PreviewDetailView.contentWidth, height: PreviewDetailView.maxContentHeight),
            styleMask: .borderless, backing: .buffered, defer: false
        )

        init(_ string: String, style: PreviewText.Style = .prose) {
            window.isReleasedWhenClosed = false
            window.contentView = controller.scrollView
            controller.show(PreviewText(string: string, style: style))
            controller.scrollView.layoutSubtreeIfNeeded()
        }

        var textView: NSTextView {
            guard let view = controller.scrollView.documentView as? NSTextView else { preconditionFailure("正文的文档视图应是文本视图") }
            return view
        }

        var scrollOffset: CGFloat { controller.scrollView.contentView.bounds.origin.y }

        func scroll(to y: CGFloat) {
            controller.scrollView.contentView.scroll(to: NSPoint(x: 0, y: y))
            controller.scrollView.reflectScrolledClipView(controller.scrollView.contentView)
        }

        /// 把当前视口画出来:文本视图在绘制时才会排版新露出来的那几行。
        func draw() {
            let scrollView = controller.scrollView
            guard let rep = scrollView.bitmapImageRepForCachingDisplay(in: scrollView.bounds) else { return }
            scrollView.cacheDisplay(in: scrollView.bounds, to: rep)
        }

        /// 像用户一直往下滚那样:滚到当前的底、画出来(文档随排版增长),直到不再增长。
        func scrollToTheBottom() {
            var previous: CGFloat = -1
            for _ in 0..<50 {
                let bottom = max(0, textView.frame.height - controller.scrollView.contentView.bounds.height)
                guard bottom != previous else { return }
                previous = bottom
                scroll(to: bottom)
                draw()
            }
        }

        /// 视口里看得见的字符范围。
        func visibleCharacters() throws -> NSRange {
            let layout = try #require(textView.layoutManager)
            let container = try #require(textView.textContainer)
            let glyphs = layout.glyphRange(forBoundingRect: controller.scrollView.contentView.documentVisibleRect, in: container)
            return layout.characterRange(forGlyphRange: glyphs, actualGlyphRange: nil)
        }
    }

    private static func rgb(_ color: NSColor?) -> [CGFloat] {
        guard let converted = color?.usingColorSpace(.sRGB) else { return [] }
        return [converted.redComponent, converted.greenComponent, converted.blueComponent].map { ($0 * 255).rounded() }
    }

    private static func paletteColour(_ kind: SyntaxHighlighter.TokenKind) -> [CGFloat] {
        rgb(SyntaxHighlighter.palette[kind].map { NSColor($0) })
    }

    private static func colour(in text: NSAttributedString, at index: Int) -> [CGFloat] {
        rgb(text.attribute(.foregroundColor, at: index, effectiveRange: nil) as? NSColor)
    }

    /// 与被测代码无关的真实高度:连续布局、整段排完、同样的宽度。
    private static func fullLayoutHeight(of text: PreviewText) -> CGFloat {
        let storage = NSTextStorage(attributedString: text.attributedString())
        let layout = NSLayoutManager()
        storage.addLayoutManager(layout)
        let container = NSTextContainer(size: NSSize(width: PreviewDetailView.contentWidth, height: CGFloat.greatestFiniteMagnitude))
        container.lineFragmentPadding = 0
        layout.addTextContainer(container)
        layout.ensureLayout(for: container)
        return ceil(layout.usedRect(for: container).height)
    }

    // MARK: - 内容

    @Test(arguments: [PreviewText.Style.prose, .code])
    func keepsEveryCharacterIncludingBeyondTheHighlightLimit(style: PreviewText.Style) {
        let text = RenderCorpus.codeLines.text(characters: PreviewText.highlightLimit * 2 + 7)
        #expect(PreviewText(string: text, style: style).attributedString().string == text)
    }

    @Test func codeIsColouredByTheSyntaxPalette() {
        let attributed = PreviewText(string: "let x = \"hi\"", style: .code).attributedString()
        #expect(Self.colour(in: attributed, at: 0) == Self.paletteColour(.keyword), "let")
        #expect(Self.colour(in: attributed, at: 4) == Self.paletteColour(.plain), "x")
        #expect(Self.colour(in: attributed, at: 9) == Self.paletteColour(.string), "\"hi\"")
    }

    @Test func codeBeyondTheHighlightLimitStaysPlain() {
        let text = String(repeating: "let ", count: PreviewText.highlightLimit / 4 + 10)
        let attributed = PreviewText(string: text, style: .code).attributedString()
        #expect(Self.colour(in: attributed, at: 0) == Self.paletteColour(.keyword), "限额内的关键字着色")
        #expect(Self.colour(in: attributed, at: PreviewText.highlightLimit + 4) == Self.paletteColour(.plain), "限额外的不着色")
    }

    // MARK: - 过长的段落

    @Test func paragraphsWithinTheLimitAreLeftAlone() {
        let limit = PreviewText.paragraphLimit
        for string in ["", "短文本", String(repeating: "z", count: limit), String(repeating: "z\n", count: limit), String(repeating: "z", count: limit - 1) + "\n" + String(repeating: "y", count: limit)] {
            #expect(PreviewText(string: string, style: .prose).displayString == string, "长度 \(string.count)")
        }
    }

    @Test func aParagraphLongerThanTheLimitIsSplitWithoutLosingText() {
        let limit = PreviewText.paragraphLimit
        let text = String(repeating: "z", count: limit + 1)
        let display = PreviewText(string: text, style: .prose).displayString
        #expect(display.filter { String($0) == Self.paragraphSeparator }.count == 1)
        #expect(display.replacingOccurrences(of: Self.paragraphSeparator, with: "") == text)
    }

    @Test func splittingNeverCutsACharacterInHalf() {
        let limit = PreviewText.paragraphLimit
        // 表情是两个 UTF-16 单元:让它正好跨在断点上;其后接 CRLF、多字节字符与更多段落
        let text = String(repeating: "a", count: limit - 1) + "😀" + String(repeating: "b", count: 3 * limit)
            + "\r\n" + String(repeating: "é", count: limit + 5) + "\n\n" + String(repeating: "x", count: 2 * limit)
        let display = PreviewText(string: text, style: .prose).displayString
        #expect(!display.contains("\u{FFFD}"))
        #expect(display.replacingOccurrences(of: Self.paragraphSeparator, with: "") == text)
        #expect(display.contains("😀"))
    }

    // MARK: - 内容高度

    /// 内容高度是气泡高度的依据,必须与整段排完的真实高度一致:不足一屏时相等,超出时不小于一屏。
    /// 覆盖整段排完与只排一部分两种模式的分界(`exactLayoutLimit`)。
    @Test(arguments: RenderCorpus.allCases)
    func contentHeightMatchesAFullLayoutOfTheSameText(corpus: RenderCorpus) {
        let exact = PreviewTextController.exactLayoutLimit
        for style in [PreviewText.Style.prose, .code] {
            for size in [1, 100, 500, 1_000, 3_000, 10_000, exact, exact + 1, 2 * exact] {
                let text = PreviewText(string: corpus.text(characters: size), style: style)
                let controller = PreviewTextController()
                controller.show(text)
                let truth = Self.fullLayoutHeight(of: text)
                let label = "\(corpus.rawValue)/\(style)/\(size)"
                if truth >= Self.viewport {
                    #expect(controller.contentHeight >= Self.viewport, "\(label): 内容超出视口,量得 \(controller.contentHeight)")
                } else {
                    #expect(controller.contentHeight == truth, "\(label): 内容不足一屏,量得 \(controller.contentHeight),实际 \(truth)")
                }
            }
        }
    }

    @Test func shortTextFitsItsContentAndLongTextFillsTheViewport() {
        let oneLine = Fixture("one line").controller.contentHeight
        let tenLines = Fixture(RenderCorpus.shortLines.text(characters: 100)).controller.contentHeight
        #expect(oneLine > 0 && oneLine < tenLines && tenLines < Self.viewport)
        #expect(Fixture(RenderCorpus.shortLines.text(characters: 5_000)).controller.contentHeight >= Self.viewport)
    }

    // MARK: - 排版只做视口那一屏

    /// 2 MB 的各类文本:排版只推进到视口那一屏(单段的压缩文本是它的第一个断开的段落),而不是把整段文本排完。
    /// 断言排版进度而不是耗时:进度与机器速度、负载无关,有人换成整段排版时它立刻变成文本总长。
    @Test(arguments: RenderCorpus.allCases)
    func onlyTheViewportIsLaidOutEvenForTheLargestText(corpus: RenderCorpus) throws {
        let fixture = Fixture(corpus.text(characters: Self.largestText))
        let layout = try #require(fixture.textView.layoutManager)
        let laidOut = layout.firstUnlaidCharacterIndex()

        #expect(fixture.controller.contentHeight >= Self.viewport)
        #expect(laidOut > 0 && laidOut <= 2 * PreviewText.paragraphLimit, "\(corpus.rawValue): 已排版 \(laidOut) 个字符")
    }

    // MARK: - 滚动

    @Test func aTextThatIsLaidOutInFullIsReachableInOneScroll() throws {
        let text = (0..<1_500).map { "line \($0)" }.joined(separator: "\n") + "\nLAST-LINE-MARKER"
        let fixture = Fixture(text)
        #expect((text as NSString).length <= PreviewTextController.exactLayoutLimit)

        fixture.textView.scrollToEndOfDocument(nil)
        let marker = (text as NSString).range(of: "LAST-LINE-MARKER")
        #expect(NSIntersectionRange(try fixture.visibleCharacters(), marker).length == marker.length)
    }

    @Test func aLongerTextIsReachableByKeepingOnScrolling() throws {
        let text = (0..<5_000).map { "line \($0)" }.joined(separator: "\n") + "\nLAST-LINE-MARKER"
        let fixture = Fixture(text)
        #expect((text as NSString).length > PreviewTextController.exactLayoutLimit)

        fixture.scrollToTheBottom()
        let marker = (text as NSString).range(of: "LAST-LINE-MARKER")
        #expect(NSIntersectionRange(try fixture.visibleCharacters(), marker).length == marker.length, "一直滚下去应该能看到最后一行")
    }

    @Test func theSameTextKeepsTheScrollPositionAndNewTextStartsAtTheTop() {
        let text = RenderCorpus.shortLines.text(characters: 50_000)
        let fixture = Fixture(text)
        fixture.scroll(to: 500)
        #expect(fixture.scrollOffset == 500)

        fixture.controller.show(PreviewText(string: text, style: .prose))
        #expect(fixture.scrollOffset == 500, "同一段文本重复显示(例如选中项的位置变了)不能把阅读位置拉回开头")

        fixture.controller.show(PreviewText(string: text + "!", style: .prose))
        #expect(fixture.scrollOffset == 0)
    }

    @Test func theTextIsReadOnlyAndNeverTakesTheKeyboard() {
        let view = Fixture("text").textView
        #expect(!view.isEditable && !view.isSelectable)
    }

    /// 预览窗口切换内容种类时会换掉正文视图:被换掉的那一份必须连同它装着的文本一起释放(一份最多 2 MB)。
    /// AppKit 在运行循环的后几圈才真正释放,所以要等一等。
    @Test func theTextIsReleasedWithItsController() async {
        weak var storage: NSTextStorage?
        autoreleasepool {
            let controller = PreviewTextController()
            controller.show(PreviewText(string: RenderCorpus.englishPassages.text(characters: 200_000), style: .prose))
            storage = (controller.scrollView.documentView as? NSTextView)?.textStorage
        }
        #expect(await waitUntil { storage == nil }, "文本系统没有随正文视图释放")
    }

    // MARK: - 气泡

    /// 与预览窗口一致的路径:`NSHostingView` 作为窗口的 contentView,再量 `fittingSize`。
    private func bubbleHeight(_ kind: ClipKind, text: String) -> CGFloat {
        let item = ClipItem(id: 1, kind: kind, preview: "", date: .now, byteSize: 0)
        let payload = PreviewPayload(item: item, text: text)
        let hosting = NSHostingView(rootView: PreviewBubbleView(payload: payload, arrowOnTrailingEdge: true, arrowCenterY: 40))
        let window = NSPanel(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        window.contentView = hosting
        return hosting.fittingSize.height
    }

    @Test(arguments: [ClipKind.text, .code])
    func theBubbleGrowsWithShortTextAndStopsAtTheViewport(kind: ClipKind) {
        let oneLine = bubbleHeight(kind, text: "one line")
        let tenLines = bubbleHeight(kind, text: RenderCorpus.shortLines.text(characters: 100))
        let full = bubbleHeight(kind, text: RenderCorpus.shortLines.text(characters: 5_000))
        #expect(oneLine < tenLines && tenLines < full)

        for corpus in RenderCorpus.allCases {
            #expect(bubbleHeight(kind, text: corpus.text(characters: 200_000)) == full, "\(corpus.rawValue)")
        }
    }

    @Test func openingThePreviewOfTheLargestTextIsCheap() {
        _ = bubbleHeight(.text, text: "warm up")
        for kind in [ClipKind.text, .code] {
            for corpus in RenderCorpus.allCases {
                let text = corpus.text(characters: Self.largestText)
                let cost = cpuSeconds { _ = bubbleHeight(kind, text: text) }
                print(String(format: "PreviewCost %@/%@ 2 MB: %.1f ms", kind.rawValue, corpus.rawValue, cost * 1_000))
                // 实测在几十到一百多毫秒;留出一个数量级以上的余量,只拦截退回整段排版(数秒以上)的情形
                #expect(cost < 2, "\(kind.rawValue)/\(corpus.rawValue): 打开 2 MB 文本的预览花了 \(cost) 秒")
            }
        }
    }
}
