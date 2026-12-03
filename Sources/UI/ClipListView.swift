import AppKit
import SwiftUI

/// 面板中部的条目列表:卡片 / 紧凑 / 网格三种样式共用同一套交互。
struct ClipListView: View {
    @Bindable var model: PanelViewModel

    private var style: ListStyle { model.settings.settings.listStyle }

    var body: some View {
        if model.items.isEmpty {
            emptyState
        } else {
            ScrollViewReader { proxy in
                ScrollView {
                    layout
                        .padding(.horizontal, Theme.listInset)
                        .padding(.vertical, 4)
                }
                .scrollIndicators(.hidden)
                .onChange(of: model.selectedID) { _, id in
                    if let id { proxy.scrollTo(id) }
                }
                // 换样式后行高与列数都变了,原来的滚动位置对着的是另一批条目;把选中项带回视野中央
                .onChange(of: style) {
                    if let id = model.selectedID { proxy.scrollTo(id, anchor: .center) }
                }
            }
        }
    }

    @ViewBuilder private var layout: some View {
        if style == .grid {
            let columns = Array(repeating: GridItem(.flexible(), spacing: Theme.cardSpacing), count: model.columns)
            LazyVGrid(columns: columns, spacing: Theme.cardSpacing) { cards }
        } else {
            LazyVStack(spacing: Theme.cardSpacing) { cards }
        }
    }

    private var cards: some View {
        ForEach(Array(model.items.enumerated()), id: \.element.id) { index, item in
            let isSelected = model.isSelected(item)
            HoverReader { isHovering in
                ClipCardView(
                    item: item,
                    shortcut: index < 9 ? index + 1 : nil,
                    style: style,
                    isSelected: isSelected,
                    isHovering: isHovering,
                    imageURL: model.store.imageURL(for: item)
                )
            }
            // 多选时只有光标项上报位置,预览气泡才有确定的锚点
            .background(SelectedFrameReporter(isSelected: item.id == model.selectedID))
            .id(item.id)
            .onAppear { model.loadMoreIfNeeded(visibleIndex: index) }
            .onTapGesture { handleClick(on: item) }
            .onDrag {
                ClipDrag.provider(for: item, store: model.store)
            } preview: {
                DragPreviewCard(item: item)
            }
            .modifier(ClipReorderDrop(model: model, item: item))
            .contextMenu { ClipContextMenu(model: model, item: item) }
        }
    }

    /// 点击次数与修饰键取自触发这次点击的鼠标事件。不用 SwiftUI 的 `count: 2` 手势:
    /// 它要等满一个双击间隔才确认单击(实测约 0.35 秒),选中会明显迟钝。
    private func handleClick(on item: ClipItem) {
        // 辅助功能等途径触发的点击没有鼠标事件,而对非鼠标事件读取点击次数会抛异常
        let event = NSApp.currentEvent.flatMap { $0.type == .leftMouseUp ? $0 : nil }
        let modifiers = event?.modifierFlags ?? []
        model.click(item, count: event?.clickCount ?? 1, shift: modifiers.contains(.shift), command: modifiers.contains(.command))
    }

    /// 列表为空时的提示:说明它为什么是空的,以及能做什么。
    @ViewBuilder private var emptyState: some View {
        switch model.emptyState {
        case .nothingCopied:
            EmptyListMessage(icon: "doc.on.clipboard", title: Text("Nothing copied yet"))
        case .noResults:
            EmptyListMessage(icon: "magnifyingglass", title: Text("No results"))
        case .emptyList:
            EmptyListMessage(
                icon: "tray", title: Text("This list is empty"),
                hint: Text("From All, right-click a clip and choose Add to List, or drag it onto this list's name.")
            )
        case .noMatches:
            EmptyListMessage(
                icon: "line.3.horizontal.decrease.circle", title: Text("Nothing matches this smart list"),
                hint: Text("Clips that match its conditions appear here automatically.")
            )
        }
    }
}

private struct EmptyListMessage: View {
    let icon: String
    let title: Text
    var hint: Text?

    var body: some View {
        VStack(spacing: 8) {
            Image(systemName: icon)
                .font(.system(size: 28))
                .foregroundStyle(.tertiary)
            title
                .font(.system(size: 12))
                .foregroundStyle(.secondary)
            if let hint {
                hint
                    .font(.system(size: 11))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
            }
        }
        .padding(.horizontal, 32)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

/// 把选中卡片在面板坐标系中的位置上报给预览窗口,让预览气泡的箭头对准该卡片。
struct SelectedFramePreferenceKey: PreferenceKey {
    static let defaultValue: CGRect? = nil
    static func reduce(value: inout CGRect?, nextValue: () -> CGRect?) {
        value = value ?? nextValue()
    }
}

private struct SelectedFrameReporter: View {
    let isSelected: Bool

    var body: some View {
        GeometryReader { geometry in
            Color.clear.preference(
                key: SelectedFramePreferenceKey.self,
                value: isSelected ? geometry.frame(in: .named(PanelView.coordinateSpace)) : nil
            )
        }
    }
}
