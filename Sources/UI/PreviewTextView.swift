import AppKit
import SwiftUI

/// 预览里要显示的整段文本。
struct PreviewText: Equatable {
    enum Style {
        /// 普通文字与链接。
        case prose
        /// 代码:等宽字体加语法着色。
        case code
    }

    var string: String
    var style: Style

    private static let proseFont = NSFont.systemFont(ofSize: 13)
    private static let codeFont = NSFont.monospacedSystemFont(ofSize: 11.5, weight: .regular)
    /// 语法着色只覆盖前这么多个字符:分词耗时与长度成正比(实测约每千字符 0.2 毫秒),5 万字符约 10 毫秒;
    /// 更长的代码,剩下的部分按普通文字显示,不为着色拖慢打开预览。
    static let highlightLimit = 50_000
    /// 单个段落的长度上限(UTF-16 单元)。TextKit 以段落为单位排版,一整段几十万字的文本(压缩过的 JSON、base64)
    /// 光是排它的第一屏就要一两秒;更长的段落每隔这么多个字符断开一次,每一段的排版成本就有了上限。
    /// 取值大于 `PreviewTextController.exactLayoutLimit`,所以整段排完的小文本不会被断开。
    static let paragraphLimit = 32_768

    private static let paragraphSeparators = CharacterSet(charactersIn: "\n\r\u{2029}\u{85}")
    private static let codeColors = SyntaxHighlighter.palette.mapValues { NSColor($0) }

    /// 交给排版的字符串:不超过 `paragraphLimit` 的段落原样保留,更长的在中途插入段落分隔符。
    var displayString: String {
        let text = string as NSString
        var result = ""
        var copied = 0
        var start = 0
        while text.length - start > Self.paragraphLimit {
            let window = NSRange(location: start, length: Self.paragraphLimit)
            let separator = text.rangeOfCharacter(from: Self.paragraphSeparators, options: .backwards, range: window)
            if separator.location != NSNotFound {
                // 窗口里有段落分隔符:它之前的段落都没超限,从最后一个分隔符之后接着查
                start = NSMaxRange(separator)
                continue
            }
            // 整个窗口都在同一段里:在窗口末尾断开,断点不能落在代理对或组合字符中间
            let cut = max(text.rangeOfComposedCharacterSequence(at: start + Self.paragraphLimit).location, start + 1)
            result += text.substring(with: NSRange(location: copied, length: cut - copied)) + "\u{2029}"
            copied = cut
            start = cut
        }
        guard copied > 0 else { return string }
        return result + text.substring(from: copied)
    }

    func attributedString() -> NSAttributedString {
        switch style {
        case .prose:
            let paragraph = NSMutableParagraphStyle()
            paragraph.lineSpacing = 2
            return NSAttributedString(
                string: displayString,
                attributes: [.font: Self.proseFont, .foregroundColor: NSColor.labelColor, .paragraphStyle: paragraph]
            )
        case .code:
            return highlightedCode()
        }
    }

    /// 分词结果首尾相接、覆盖整段输入,所以按各词的 UTF-16 长度累加就是它在整段文本里的位置。
    private func highlightedCode() -> NSAttributedString {
        let display = displayString
        let plain = Self.codeColors[.plain] ?? .labelColor
        let result = NSMutableAttributedString(string: display, attributes: [.font: Self.codeFont, .foregroundColor: plain])
        result.beginEditing()
        var location = 0
        for token in SyntaxHighlighter.tokenize(String(display.prefix(Self.highlightLimit))) {
            let length = token.text.utf16.count
            if token.kind != .plain, let color = Self.codeColors[token.kind] {
                result.addAttribute(.foregroundColor, value: color, range: NSRange(location: location, length: length))
            }
            location += length
        }
        result.endEditing()
        return result
    }
}

/// 预览正文:只读、可滚动,长文本滚动即可看全。
///
/// 用 AppKit 的 TextKit 1 而不是 SwiftUI `Text`:`Text` 的布局成本随文本量陡增(四百多行、3,000 个字符就要约 600 毫秒),
/// 而非连续布局只排视口里的那一屏,2 MB 的文本也只要几十毫秒。
/// 窗口永远不是 key 窗口,所以正文不可选中、不接收键盘,只响应滚轮与触控板。
struct PreviewTextView: NSViewRepresentable {
    let text: PreviewText

    func makeCoordinator() -> PreviewTextController { PreviewTextController() }

    func makeNSView(context: Context) -> NSScrollView { context.coordinator.scrollView }

    func updateNSView(_ scrollView: NSScrollView, context: Context) { context.coordinator.show(text) }

    /// 高度随内容走、不超过视口:短文本贴合,长文本撑满视口并出现滚动。
    /// SwiftUI 量尺寸与调用 `updateNSView` 的先后不做保证,所以这里先确认内容;内容没变时什么都不做。
    func sizeThatFits(_ proposal: ProposedViewSize, nsView: NSScrollView, context: Context) -> CGSize? {
        context.coordinator.show(text)
        return CGSize(width: PreviewDetailView.contentWidth, height: min(context.coordinator.contentHeight, PreviewDetailView.maxContentHeight))
    }
}

/// 持有预览正文的文本系统。内容相同的重复调用不会重新排版,也不会把用户滚动到的位置拉回开头。
@MainActor
final class PreviewTextController {
    /// 不超过这个长度的文本整段排完:内容高度与滚动范围都是精确的(实测两万字符约 15 到 45 毫秒)。
    /// 更长的文本只排视口里的那一屏,滚动范围按估算,边滚边修正。
    static let exactLayoutLimit = 20_000
    /// 长文本先排这么多字符,看够不够填满视口,不够再成倍扩大。
    private static let viewportProbeLength = 2_000

    /// 视图的尺寸一开始就是正文的尺寸:文档视图的宽度跟着滚动视图走,而折行位置取决于这个宽度。
    let scrollView = NSScrollView(
        frame: NSRect(x: 0, y: 0, width: PreviewDetailView.contentWidth, height: PreviewDetailView.maxContentHeight)
    )
    private let layoutManager = NSLayoutManager()
    private let storage = NSTextStorage()
    private let container = NSTextContainer(size: NSSize(width: PreviewDetailView.contentWidth, height: CGFloat.greatestFiniteMagnitude))
    private var shown: PreviewText?
    /// 内容的高度:不足一屏时是它的实际高度,超出时不小于一屏。
    private(set) var contentHeight: CGFloat = 0

    init() {
        // 非连续布局:只排视口里的那一屏,其余部分按估算高度计入滚动范围。
        // 关掉后台排版,否则它会在空闲时把整段文本接着排完,白白占用主线程。
        layoutManager.allowsNonContiguousLayout = true
        layoutManager.backgroundLayoutEnabled = false
        storage.addLayoutManager(layoutManager)
        container.lineFragmentPadding = 0
        layoutManager.addTextContainer(container)

        let textView = NSTextView(frame: NSRect(x: 0, y: 0, width: container.size.width, height: 0), textContainer: container)
        textView.isEditable = false
        textView.isSelectable = false
        textView.drawsBackground = false
        textView.textContainerInset = .zero
        textView.isVerticallyResizable = true
        textView.isHorizontallyResizable = false
        textView.minSize = .zero
        textView.maxSize = NSSize(width: CGFloat.greatestFiniteMagnitude, height: CGFloat.greatestFiniteMagnitude)
        textView.autoresizingMask = .width

        scrollView.documentView = textView
        scrollView.drawsBackground = false
        scrollView.hasVerticalScroller = true
        scrollView.autohidesScrollers = true
        // 固定为浮层滚动条:外接鼠标时系统默认的常驻滚动条会占去一截宽度,折行就与排版时量好的宽度对不上
        scrollView.scrollerStyle = .overlay
    }

    func show(_ text: PreviewText) {
        guard text != shown else { return }
        shown = text
        storage.setAttributedString(text.attributedString())
        contentHeight = measureContentHeight()

        scrollView.contentView.scroll(to: .zero)
        scrollView.reflectScrolledClipView(scrollView.contentView)
        // 滚动条平时不显示;内容超出视口时闪一下,告诉用户还有更多。
        // 首次显示时视图还没放进窗口,闪动要等到它放进去之后才有效
        if contentHeight > PreviewDetailView.maxContentHeight {
            Task { @MainActor [scrollView] in scrollView.flashScrollers() }
        }
    }

    /// 排版并量出内容高度。不能用 `usedRect(for:)` 直接量:没排过的部分它按字符数估算,
    /// 与真实高度可以差出好几倍(几百字的短行文本被估成几十点高,一屏英文又被估成几百点)。
    private func measureContentHeight() -> CGFloat {
        let total = storage.length
        var covered = total <= Self.exactLayoutLimit ? total : Self.viewportProbeLength
        while true {
            layoutManager.ensureLayout(forCharacterRange: NSRange(location: 0, length: covered))
            if covered == total { return ceil(layoutManager.usedRect(for: container).height) }
            // 排完的这一部分已经够高,说明内容超出视口,不必再排
            let lastGlyph = layoutManager.glyphIndexForCharacter(at: covered - 1)
            let bottom = layoutManager.lineFragmentRect(forGlyphAt: lastGlyph, effectiveRange: nil).maxY
            if bottom >= PreviewDetailView.maxContentHeight { return ceil(bottom) }
            covered = min(total, covered * 4)
        }
    }
}
