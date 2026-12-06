import SwiftUI

/// 卡片内部:来源图标 + 按内容类型渲染的正文。三种列表样式只改变排布与行数。
struct CardContentView: View {
    let item: ClipItem
    let style: ListStyle
    let palette: CardPalette
    let imageURL: URL?

    private var hasTitle: Bool { item.title?.isEmpty == false }

    var body: some View {
        switch style {
        case .cards:
            HStack(spacing: 12) {
                SourceIconView(item: item, size: 28, tint: palette.secondary)
                column(lines: 2, fontSize: 12.5).padding(.trailing, 12)
            }
        case .compact:
            HStack(spacing: 10) {
                SourceIconView(item: item, size: 18, tint: palette.secondary)
                column(lines: 1, fontSize: 12).padding(.trailing, 28)
            }
        case .grid:
            VStack(alignment: .leading, spacing: 6) {
                SourceIconView(item: item, size: 16, tint: palette.secondary)
                column(lines: 3, fontSize: 11).padding(.bottom, 12)
            }
        }
    }

    private func column(lines: Int, fontSize: CGFloat) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            if let title = item.title, !title.isEmpty {
                Text(title)
                    .font(.system(size: fontSize + 0.5, weight: .semibold))
                    .foregroundStyle(palette.primary)
                    .lineLimit(1)
            }
            kindBody(lines: lines, fontSize: fontSize)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    @ViewBuilder
    private func kindBody(lines: Int, fontSize: CGFloat) -> some View {
        let bodyColor = hasTitle ? palette.secondary : palette.primary
        switch item.kind {
        case .text, .link:
            Text(item.preview)
                .font(.system(size: fontSize))
                .foregroundStyle(bodyColor)
                .lineLimit(lines)
                .truncationMode(item.kind == .link ? .middle : .tail)
        case .code:
            Text(SyntaxHighlighter.highlight(String(item.preview.prefix(400))))
                .font(.system(size: fontSize - 1.5, design: .monospaced))
                .lineLimit(lines)
        case .color:
            Text(item.preview.trimmingCharacters(in: .whitespacesAndNewlines))
                .font(.system(size: fontSize + 0.5, weight: .medium))
                .foregroundStyle(palette.secondary)
                .lineLimit(1)
        case .image:
            if lines > 1 {
                ThumbnailView(url: imageURL, maxHeight: style == .grid ? ThumbnailView.gridMaxHeight : ThumbnailView.listMaxHeight)
                    .frame(maxWidth: .infinity, alignment: .leading)
            } else {
                Label("Image", systemImage: "photo").font(.system(size: fontSize)).foregroundStyle(bodyColor)
            }
        case .file:
            Text(fileSummary)
                .font(.system(size: fontSize))
                .foregroundStyle(bodyColor)
                .lineLimit(lines)
                .truncationMode(.middle)
        }
    }

    private var fileSummary: String {
        let names = item.preview.split(separator: "\n").map { URL(fileURLWithPath: String($0)).lastPathComponent }
        guard let first = names.first else { return "" }
        return names.count > 1 ? "\(first) +\(names.count - 1)" : first
    }
}

struct SourceIconView: View {
    let item: ClipItem
    let size: CGFloat
    /// 没有应用图标时的备用符号颜色,需要适配深色 / 彩色卡片底色。
    let tint: Color

    var body: some View {
        icon.frame(width: size, height: size)
    }

    @ViewBuilder
    private var icon: some View {
        if item.kind == .file, let path = item.preview.split(separator: "\n").first {
            appKitImage(IconCache.fileIcon(path: String(path)))
        } else if let bundleID = item.sourceBundleID, let image = IconCache.appIcon(bundleID: bundleID) {
            appKitImage(image)
        } else {
            Image(systemName: item.kind.symbolName)
                .font(.system(size: size * 0.62))
                .foregroundStyle(tint)
        }
    }

    private func appKitImage(_ image: NSImage) -> some View {
        Image(nsImage: image).resizable().interpolation(.high).aspectRatio(contentMode: .fit)
    }
}

/// 图片缩略图:先读缓存,未命中时在后台解码,避免滚动卡顿。
struct ThumbnailView: View {
    static let listMaxHeight: CGFloat = 84
    static let gridMaxHeight: CGFloat = 52
    /// 缩略图能占的最大范围(点):高度取各列表样式里最高的一档,宽度不会超过面板。
    /// 解码以它为界,各样式因此共用同一份缓存,也不会解出比屏幕能显示的更多的像素。
    static let box = CGSize(width: Theme.panelWidth, height: max(listMaxHeight, gridMaxHeight))

    let url: URL?
    let maxHeight: CGFloat
    @State private var image: NSImage?

    init(url: URL?, maxHeight: CGFloat) {
        self.url = url
        self.maxHeight = maxHeight
        _image = State(initialValue: url.flatMap { IconCache.cachedThumbnail(at: $0, fitting: Self.box) })
    }

    var body: some View {
        Group {
            if let image {
                Image(nsImage: image).resizable().scaledToFit()
            } else {
                Image(systemName: "photo").font(.system(size: 18)).foregroundStyle(.secondary)
            }
        }
        .frame(maxHeight: maxHeight)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
        .accessibilityLabel("Image")
        .task(id: url) {
            guard let url, image == nil else { return }
            image = await IconCache.loadThumbnail(at: url, fitting: Self.box)
        }
    }
}
