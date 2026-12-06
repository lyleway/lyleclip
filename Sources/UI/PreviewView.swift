import SwiftUI

/// 空格预览的内容快照,由面板视图模型生成,预览窗口只负责展示。
struct PreviewPayload: Equatable {
    var item: ClipItem
    var text: String
    var imageURL: URL?
}

/// 预览上的按钮做什么,由宿主窗口决定。默认什么都不做,渲染测试里无需提供。
struct PreviewActions {
    /// 拷贝这一条。返回 false 表示没能写进剪贴板(例如这条已被删除),按钮会如实提示。
    var copy: () -> Bool = { true }
}

/// 带箭头的气泡轮廓,箭头指向面板上被选中的卡片。
struct BubbleShape: Shape {
    static let arrowWidth: CGFloat = 10
    static let arrowHeight: CGFloat = 18
    static let cornerRadius: CGFloat = 20

    var arrowOnTrailingEdge: Bool
    var arrowCenterY: CGFloat

    func path(in rect: CGRect) -> Path {
        let inset = Self.arrowWidth
        let body = CGRect(
            x: arrowOnTrailingEdge ? rect.minX : rect.minX + inset,
            y: rect.minY,
            width: rect.width - inset,
            height: rect.height
        )
        var path = Path(roundedRect: body, cornerRadius: Self.cornerRadius, style: .continuous)
        let limit = Self.cornerRadius + Self.arrowHeight / 2
        let y = min(max(arrowCenterY, limit), rect.height - limit)
        let baseX = arrowOnTrailingEdge ? body.maxX - 1 : body.minX + 1
        let tipX = arrowOnTrailingEdge ? rect.maxX : rect.minX
        var arrow = Path()
        arrow.move(to: CGPoint(x: baseX, y: y - Self.arrowHeight / 2))
        arrow.addLine(to: CGPoint(x: tipX, y: y))
        arrow.addLine(to: CGPoint(x: baseX, y: y + Self.arrowHeight / 2))
        arrow.closeSubpath()
        path.addPath(arrow)
        return path
    }
}

/// 预览的正文与底部工具栏;外框(气泡轮廓、阴影)由 `PreviewBubbleView` 负责。
struct PreviewDetailView: View {
    static let contentWidth: CGFloat = 400
    static let maxContentHeight: CGFloat = 420
    /// 预览里的图片最多占这么大(点);解码以它为界,Retina 屏上也是清晰的。
    static let imageBox = CGSize(width: contentWidth, height: maxContentHeight)
    /// 正文与卡片边缘之间的留白。
    static let padding: CGFloat = 18
    /// 窗口比卡片多出的透明边距,留给阴影。窗口的位置按卡片(而不是窗口)对齐。
    static let shadowInset: CGFloat = 18

    let payload: PreviewPayload
    var actions = PreviewActions()

    private var isCode: Bool { payload.item.kind == .code }

    /// 卡片底色:代码是深色底,其余跟随系统窗口背景。
    var fill: Color { isCode ? Theme.codeBackground : Color(nsColor: .windowBackgroundColor) }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            content
                .frame(width: Self.contentWidth, alignment: .topLeading)
                .frame(maxHeight: Self.maxContentHeight, alignment: .top)
                .clipped()
            PreviewToolbar(onDarkBackground: isCode, actions: actions)
        }
        .padding(Self.padding)
    }

    @ViewBuilder private var content: some View {
        switch payload.item.kind {
        case .code, .text, .link:
            // 文本类共用一个分支:在它们之间切换时沿用同一个正文视图,只替换内容
            PreviewTextView(text: PreviewText(string: payload.text, style: isCode ? .code : .prose))
        case .color:
            colorContent
        case .image:
            imageContent
        case .file:
            fileContent
        }
    }

    private var colorContent: some View {
        let color = ColorParser.parse(payload.text)
        return VStack(alignment: .leading, spacing: 10) {
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .fill(color?.swiftUIColor ?? .clear)
                .frame(height: 120)
            Text(payload.text.trimmingCharacters(in: .whitespacesAndNewlines))
                .font(.system(size: 15, weight: .semibold, design: .monospaced))
            if let color {
                Text(verbatim: "RGB \(Int((color.red * 255).rounded())), \(Int((color.green * 255).rounded())), \(Int((color.blue * 255).rounded()))")
                    .font(.system(size: 12))
                    .foregroundStyle(.secondary)
            }
        }
    }

    /// 以地址为身份:预览开着时切到另一张图,要整个重来,不能先露出上一张。
    private var imageContent: some View {
        PreviewImageView(url: payload.imageURL).id(payload.imageURL)
    }

    private var fileContent: some View {
        let paths = payload.text.split(separator: "\n").map(String.init)
        return VStack(alignment: .leading, spacing: 8) {
            ForEach(Array(paths.prefix(8).enumerated()), id: \.offset) { _, path in
                HStack(spacing: 8) {
                    Image(nsImage: IconCache.fileIcon(path: path)).resizable().frame(width: 24, height: 24)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(URL(fileURLWithPath: path).lastPathComponent).font(.system(size: 13, weight: .medium))
                        Text(path).font(.system(size: 10)).foregroundStyle(.secondary).lineLimit(1).truncationMode(.middle)
                    }
                }
            }
            if paths.count > 8 {
                Text("+\(paths.count - 8) more").font(.system(size: 11)).foregroundStyle(.secondary)
            }
        }
    }
}

/// 预览里的大图。缓存里没有清晰版本时,先用卡片缩略图占位(宽高比相同,气泡尺寸不变),
/// 后台解码完成后换成清晰版本:首次预览一张大图时不会卡住主线程。
private struct PreviewImageView: View {
    let url: URL?
    @State private var image: NSImage?

    init(url: URL?) {
        self.url = url
        _image = State(initialValue: url.flatMap {
            IconCache.cachedThumbnail(at: $0, fitting: PreviewDetailView.imageBox)
                ?? IconCache.thumbnail(at: $0, fitting: ThumbnailView.box)
        })
    }

    var body: some View {
        if let shown = image {
            Image(nsImage: shown).resizable().scaledToFit()
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                .task {
                    guard let url, let sharp = await IconCache.loadThumbnail(at: url, fitting: PreviewDetailView.imageBox) else { return }
                    image = sharp
                }
        } else {
            Label("Image unavailable", systemImage: "photo").foregroundStyle(.secondary)
        }
    }
}

/// 空格预览的气泡:带箭头指向被选中的卡片。
struct PreviewBubbleView: View {
    let payload: PreviewPayload
    let arrowOnTrailingEdge: Bool
    let arrowCenterY: CGFloat
    var actions = PreviewActions()

    var body: some View {
        let detail = PreviewDetailView(payload: payload, actions: actions)
        detail
            .padding(arrowOnTrailingEdge ? .trailing : .leading, BubbleShape.arrowWidth)
            .background(
                BubbleShape(arrowOnTrailingEdge: arrowOnTrailingEdge, arrowCenterY: arrowCenterY)
                    .fill(detail.fill)
                    .shadow(color: .black.opacity(0.28), radius: 14, y: 4)
            )
            .padding(PreviewDetailView.shadowInset)
    }
}
