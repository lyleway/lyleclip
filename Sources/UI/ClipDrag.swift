import SwiftUI
import UniformTypeIdentifiers

/// 卡片拖拽:对外提供真实内容(文本 / 文件 / 图片),对内附带仅本进程可见的条目 ID,用于拖到列表标签。
enum ClipDrag {
    static let typeIdentifier = "io.github.lyleway.lyleclip.clip-id"
    static var type: UTType { UTType(exportedAs: typeIdentifier, conformingTo: .data) }

    @MainActor
    static func provider(for item: ClipItem, store: ClipStore) -> NSItemProvider {
        let provider: NSItemProvider
        switch item.kind {
        case .image:
            provider = store.imageURL(for: item).flatMap { NSItemProvider(contentsOf: $0) } ?? NSItemProvider()
        case .file:
            // SwiftUI 的 onDrag 一次只能提供一个 provider,多文件时拖出第一个
            let path = (try? store.fullContent(of: item.id))?.split(separator: "\n").first.map(String.init)
            provider = path.flatMap { NSItemProvider(contentsOf: URL(fileURLWithPath: $0)) } ?? NSItemProvider()
        case .text, .link, .code, .color:
            let text = (try? store.fullContent(of: item.id)) ?? item.preview
            provider = NSItemProvider(object: text as NSString)
        }
        let payload = Data(String(item.id).utf8)
        provider.registerDataRepresentation(forTypeIdentifier: typeIdentifier, visibility: .ownProcess) { completion in
            completion(payload, nil)
            return nil
        }
        return provider
    }

    /// 从拖放的 providers 中读出条目 ID;没有本应用的类型时返回 false 让系统继续寻找其他接收者。
    @MainActor
    static func loadClipID(from providers: [NSItemProvider], completion: @escaping @MainActor (Int64) -> Void) -> Bool {
        guard let provider = providers.first(where: { $0.hasItemConformingToTypeIdentifier(typeIdentifier) }) else { return false }
        provider.loadDataRepresentation(forTypeIdentifier: typeIdentifier) { data, _ in
            guard let data, let id = String(data: data, encoding: .utf8).flatMap({ Int64($0) }) else { return }
            Task { @MainActor in completion(id) }
        }
        return true
    }
}

/// 拖拽时跟随光标的预览:白色圆角卡片 + 蓝色描边,与官方演示一致。
struct DragPreviewCard: View {
    let item: ClipItem

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            if let title = item.title, !title.isEmpty {
                Text(title).font(.system(size: 12.5, weight: .semibold)).lineLimit(1)
            }
            Text(item.kind == .image ? "Image" : item.preview)
                .font(.system(size: 12))
                .foregroundStyle(.secondary)
                .lineLimit(1)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 12)
        .frame(width: 250, alignment: .leading)
        .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(Color(nsColor: .textBackgroundColor)))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Color.accentColor, lineWidth: 1.5))
    }
}
