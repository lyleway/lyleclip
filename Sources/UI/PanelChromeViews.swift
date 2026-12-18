import SwiftUI
import UniformTypeIdentifiers

struct PanelHeaderView: View {
    /// 右侧图标按钮的边长与间距。点击测试据此推算按钮的位置。
    static let iconButtonSize: CGFloat = 22
    static let iconButtonSpacing: CGFloat = 2

    @Bindable var model: PanelViewModel
    @FocusState private var searchFocused: Bool

    var body: some View {
        HStack(spacing: 10) {
            ListStyleSwitcher(store: model.settings)
            HStack(spacing: 6) {
                Image(systemName: "magnifyingglass").font(.system(size: 11, weight: .medium)).foregroundStyle(.secondary)
                TextField("Type to Search...", text: $model.searchText)
                    .textFieldStyle(.plain)
                    .font(.system(size: 12))
                    .focused($searchFocused)
                // 搜索词占用了空格,提示可以改用 ⇧空格 预览;没有搜索词时空格本身就能预览,无须提示
                if !model.searchText.isEmpty {
                    HStack(spacing: 4) {
                        Text(verbatim: "⇧Space").font(.system(size: 10, design: .monospaced))
                        Text("Preview").font(.system(size: 10))
                    }
                    .foregroundStyle(.tertiary)
                    .fixedSize()
                    .help("Preview the selected item")
                    .accessibilityLabel("Shift Space previews the selected item")
                }
            }
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
            .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(Color.primary.opacity(0.07)))
            // 两枚图标按钮靠得近些,搜索框才容得下完整的提示文字
            HStack(spacing: Self.iconButtonSpacing) {
                HeaderIconButton(systemName: model.isPinned ? "pin.fill" : "pin", help: "Keep on Top", isSelected: model.isPinned) {
                    model.togglePin()
                }
                HeaderIconButton(systemName: "gearshape", help: "Settings") { model.actions.openSettings() }
            }
        }
        .padding(.horizontal, Theme.listInset)
        .padding(.top, 12)
        .padding(.bottom, 8)
        .onAppear { searchFocused = true }
        .onChange(of: model.focusToken) { searchFocused = true }
    }
}

private struct HeaderIconButton: View {
    let systemName: String
    let help: LocalizedStringKey
    /// 开关类按钮处于打开状态:图标用强调色,读屏也会报为已选中。
    var isSelected = false
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Image(systemName: systemName)
                .font(.system(size: 13, weight: .regular))
                .foregroundStyle(isSelected ? Color.accentColor : Color.secondary)
                .frame(width: PanelHeaderView.iconButtonSize, height: PanelHeaderView.iconButtonSize)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .help(help)
        .accessibilityLabel(help)
        .accessibilityAddTraits(isSelected ? .isSelected : [])
    }
}

/// 自动粘贴需要辅助功能权限;缺权限时在列表上方提示,点击直接拉起系统授权。
struct AccessibilityHintBar: View {
    var model: PanelViewModel

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(.orange)
            Text("Auto-paste needs Accessibility access")
                .font(.system(size: 11))
                .foregroundStyle(.secondary)
                .lineLimit(2)
            Spacer(minLength: 4)
            Button("Grant Access…") { model.actions.requestAccessibility() }
                .controlSize(.small)
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Color.orange.opacity(0.14)))
        .padding(.horizontal, Theme.listInset)
        .padding(.bottom, 6)
    }
}

/// 「全部」+ 用户列表的胶囊标签栏,末尾的 + 用于新建列表。
struct ListTabsView: View {
    var model: PanelViewModel
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        HStack(spacing: 4) {
            // 键盘切换(⌃⇥)可能选中滚出视野的标签,选中后把它带回视野中央
            ScrollViewReader { proxy in
                ScrollView(.horizontal) {
                    HStack(spacing: 2) {
                        ListChip(title: Text("All"), color: .blue, isSelected: model.scope == .all) { model.showScope(.all) }
                            .id(ListScope.all)
                        ForEach(model.lists) { list in
                            ListChip(title: Text(verbatim: list.name), color: list.color, isSelected: model.scope == .list(list)) {
                                model.showScope(.list(list))
                            }
                            .id(ListScope.list(list))
                            .listDropTarget(model: model, list: list)
                            .contextMenu {
                                Button("Edit List…") { model.actions.editList(list) }
                                Button("Move Left") { model.moveList(list, by: -1) }
                                    .disabled(!model.canMoveList(list, by: -1))
                                Button("Move Right") { model.moveList(list, by: 1) }
                                    .disabled(!model.canMoveList(list, by: 1))
                                if !list.isSmart { Button("Sort by Time") { model.sortListByDate(list) } }
                                Divider()
                                Button("Delete List", role: .destructive) { model.deleteList(list) }
                            }
                        }
                    }
                    .padding(.leading, Theme.listInset - 4)
                }
                .scrollIndicators(.hidden)
                .mask(LinearGradient(stops: [.init(color: .black, location: 0.92), .init(color: .clear, location: 1)], startPoint: .leading, endPoint: .trailing))
                .onChange(of: model.scope) { _, scope in
                    withAnimation(reduceMotion ? nil : .easeOut(duration: 0.15)) { proxy.scrollTo(scope, anchor: .center) }
                }
            }

            Menu {
                Button("New List…") { model.actions.newList() }
                Button("New Smart List…") { model.actions.newSmartList() }
            } label: {
                Image(systemName: "plus").font(.system(size: 12, weight: .medium)).foregroundStyle(.secondary)
            }
            .menuStyle(.button)
            .buttonStyle(.plain)
            .menuIndicator(.hidden)
            .fixedSize()
            .help("New List")
            .accessibilityLabel("New List")
            .padding(.trailing, Theme.listInset)
        }
        .frame(height: 28)
        .padding(.bottom, 6)
    }
}

private struct ListChip: View {
    let title: Text
    let color: ListColor
    let isSelected: Bool
    let action: () -> Void
    @Environment(\.colorScheme) private var scheme

    var body: some View {
        Button(action: action) {
            title
                .font(.system(size: 12, weight: isSelected ? .semibold : .regular))
                .foregroundStyle(isSelected ? Theme.chipText(color, scheme: scheme) : Color.primary.opacity(0.78))
                .lineLimit(1)
                .padding(.horizontal, 10)
                .padding(.vertical, 4)
                .background(Capsule().fill(isSelected ? Theme.chipFill(color, scheme: scheme) : .clear))
                .contentShape(Capsule())
        }
        .buttonStyle(.plain)
    }
}

extension View {
    /// 把卡片拖到列表标签上即加入该列表。只接受本应用的拖拽类型,外部拖入的内容不会误触发。
    fileprivate func listDropTarget(model: PanelViewModel, list: ClipList) -> some View {
        onDrop(of: [ClipDrag.type], isTargeted: nil) { providers in
            ClipDrag.loadClipID(from: providers) { clipID in model.addToList(clipID: clipID, list: list) }
        }
    }
}

struct PanelFooterView: View {
    var model: PanelViewModel

    var body: some View {
        HStack {
            Menu {
                Button("New Text Clip…") { model.actions.newTextClip() }
                Divider()
                Button(model.isRecordingPaused ? "Resume Recording" : "Pause Recording") { model.actions.togglePause() }
                Button("Pasteboard Viewer") { model.actions.openPasteboardViewer() }
                Divider()
                Button("Clear History…", role: .destructive) { model.requestClearHistory() }
                Button("Quit LyleClip") { model.actions.quit() }
            } label: {
                Image(systemName: "list.bullet.rectangle")
                    .font(.system(size: 12))
                    .foregroundStyle(.secondary)
            }
            .menuStyle(.button)
            .buttonStyle(.plain)
            .menuIndicator(.hidden)
            .fixedSize()
            .help("More Options")
            .accessibilityLabel("More Options")

            Spacer()
            status
            Spacer()
            KindFilterMenu(model: model)
        }
        .padding(.horizontal, Theme.listInset + 2)
        .frame(height: 30)
        .background(alignment: .top) { Rectangle().fill(Color.primary.opacity(0.08)).frame(height: 0.5) }
    }

    /// 刚删除过条目时给出"撤销";多选时显示选中数量;正在按类型筛选时点明类型;其余时候显示条目总数。
    @ViewBuilder private var status: some View {
        if model.lastDeletedCount > 0 {
            HStack(spacing: 6) {
                Text(model.lastDeletedCount == 1 ? "1 item deleted" : "\(model.lastDeletedCount) items deleted")
                Button("Undo") { model.undoDelete() }
                    .buttonStyle(.link)
            }
            .font(.system(size: 10))
            .foregroundStyle(.secondary)
        } else if model.selection.isMultiple {
            Text("\(model.selection.count) selected")
                .font(.system(size: 10, weight: .medium))
                .foregroundStyle(Color.accentColor)
        } else if let kind = model.kindFilter {
            HStack(spacing: 0) {
                Text(verbatim: "\(kind.title) · ")
                itemCountText
            }
            .font(.system(size: 10, weight: .medium))
            .foregroundStyle(Color.accentColor)
        } else {
            itemCountText
                .font(.system(size: 10))
                .foregroundStyle(.secondary)
        }
    }

    private var itemCountText: Text {
        Text(model.itemCount == 1 ? "1 item" : "\(model.itemCount) items")
    }
}
