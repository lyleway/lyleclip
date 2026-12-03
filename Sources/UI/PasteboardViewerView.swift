import SwiftUI

/// 查看系统剪贴板上每一种数据表示(UTI)的大小与内容,用来理解"复制"实际放了什么。
struct PasteboardViewerView: View {
    let inspector: PasteboardInspector
    @State private var entries: [PasteboardEntry] = []
    @State private var selection: PasteboardEntry.ID?
    @State private var lastChangeCount = -1

    var body: some View {
        HSplitView {
            List(entries, selection: $selection) { entry in
                VStack(alignment: .leading, spacing: 2) {
                    Text(verbatim: entry.type).font(.system(size: 12, design: .monospaced)).lineLimit(1).truncationMode(.middle)
                    Text(ByteCountFormatter.string(fromByteCount: Int64(entry.byteCount), countStyle: .file))
                        .font(.system(size: 11)).foregroundStyle(.secondary)
                }
                .tag(entry.id)
            }
            .frame(minWidth: 220, idealWidth: 260)

            detail.frame(minWidth: 300, maxWidth: .infinity, maxHeight: .infinity)
        }
        .frame(minWidth: 640, minHeight: 360)
        .onAppear(perform: refresh)
        // 剪贴板内容随时会变,轮询 changeCount(一个整数)比反复读取全部数据便宜得多
        .onReceive(Timer.publish(every: 0.5, on: .main, in: .common).autoconnect()) { _ in refresh() }
    }

    @ViewBuilder private var detail: some View {
        if let entry = entries.first(where: { $0.id == selection }) ?? entries.first {
            if let image = entry.image {
                Image(nsImage: image).resizable().scaledToFit().padding(16)
            } else if let preview = entry.preview {
                ScrollView {
                    Text(verbatim: preview)
                        .font(.system(size: 12, design: .monospaced))
                        .textSelection(.enabled)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(12)
                }
            } else {
                Text("Binary data").foregroundStyle(.secondary).frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        } else {
            Text("The pasteboard is empty").foregroundStyle(.secondary).frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    private func refresh() {
        let count = inspector.pasteboard.changeCount
        guard count != lastChangeCount else { return }
        lastChangeCount = count
        entries = inspector.entries()
        if !entries.contains(where: { $0.id == selection }) { selection = entries.first?.id }
    }
}
