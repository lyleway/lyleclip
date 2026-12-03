import SwiftUI

/// 把"指针是否悬停在内容上"交给内容自己使用。悬停状态存在这一层的 @State 里:
/// 指针扫过列表时只有被扫到的那张卡片重新求值,整个列表不会因此刷新。
struct HoverReader<Content: View>: View {
    private let content: (Bool) -> Content
    @State private var isHovering = false

    init(@ViewBuilder content: @escaping (Bool) -> Content) {
        self.content = content
    }

    var body: some View {
        content(isHovering).onHover { isHovering = $0 }
    }
}
