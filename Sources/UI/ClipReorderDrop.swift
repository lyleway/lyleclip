import SwiftUI

/// 手动列表里,把一张卡片拖到另一张卡片上就换到它的位置。
/// 只接受本应用自己的卡片拖拽(`ClipDrag.type` 仅本进程可见),别的应用拖来的内容不会被当成排序。
struct ClipReorderDrop: ViewModifier {
    var model: PanelViewModel
    let item: ClipItem
    @State private var isTargeted = false

    func body(content: Content) -> some View {
        content
            .overlay {
                // 描边框出"放下后占据的位置",比悬停描边更醒目,与选中描边同色
                RoundedRectangle(cornerRadius: Theme.cardCornerRadius, style: .continuous)
                    .strokeBorder(Color.accentColor.opacity(0.9), style: StrokeStyle(lineWidth: 2, dash: [5, 3]))
                    .opacity(isTargeted ? 1 : 0)
                    .allowsHitTesting(false)
            }
            .onDrop(of: model.canReorderItems ? [ClipDrag.type] : [], isTargeted: $isTargeted) { providers in
                ClipDrag.loadClipID(from: providers) { clipID in model.reorder(clipID: clipID, onto: item) }
            }
    }
}
