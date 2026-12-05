import SwiftUI

/// 卡片的右键菜单。在多选范围内右键作用于全部选中项,否则只作用于被点的这一条。
struct ClipContextMenu: View {
    var model: PanelViewModel
    let item: ClipItem

    var body: some View {
        let targets = model.contextTargets(for: item)
        if targets.count > 1 {
            multipleItems(targets)
        } else {
            singleItem
        }
    }

    // MARK: - 单条

    @ViewBuilder private var singleItem: some View {
        Button(item.title == nil ? "Add Title" : "Edit Title") { model.actions.editTitle(item) }
        if item.kind != .image && item.kind != .file {
            Button("Edit Text") { model.actions.editText(item) }
        }
        addToListMenu(for: [item])
        Divider()
        Button("Paste") { model.paste(item, mode: .original) }
        if item.kind != .image && item.kind != .file {
            Button("Paste as Plain Text") { model.paste(item, mode: .plainText) }
        }
        Button("Copy") { model.copy([item], mode: .original) }
        let itemActions = ClipItemAction.available(for: item.kind, imageText: model.recognizedText(of: item))
        if !itemActions.isEmpty {
            Divider()
            ForEach(itemActions, id: \.self) { action in
                Button(action.title) { model.actions.performItemAction(action, item) }
            }
        }
        Divider()
        Button("Delete", role: .destructive) { model.delete(item) }
    }

    // MARK: - 多条

    @ViewBuilder private func multipleItems(_ targets: [ClipItem]) -> some View {
        addToListMenu(for: targets)
        Divider()
        Button("Paste \(targets.count) Items") { model.paste(targets, mode: .original) }
        Button("Paste as Plain Text") { model.paste(targets, mode: .plainText) }
        Button("Copy \(targets.count) Items") { model.copy(targets, mode: .original) }
        Menu("Paste as List") {
            Button("- Dash") { model.paste(targets, mode: .list(.dash)) }
            Button("* Star") { model.paste(targets, mode: .list(.star)) }
            Button("1. 2. 3. Numbered") { model.paste(targets, mode: .list(.numbered)) }
        }
        Divider()
        Button("Delete \(targets.count) Items", role: .destructive) { model.delete(targets) }
    }

    // MARK: - 共用

    private func addToListMenu(for targets: [ClipItem]) -> some View {
        Menu("Add to List") {
            let manualLists = model.lists.filter { !$0.isSmart }
            ForEach(manualLists) { list in
                Toggle(isOn: Binding(
                    get: { model.isMember(targets, of: list) },
                    set: { model.setMembership($0, of: targets, in: list) }
                )) { Text(verbatim: list.name) }
            }
            if !manualLists.isEmpty { Divider() }
            Button("New List…") { model.actions.newList() }
        }
    }
}
