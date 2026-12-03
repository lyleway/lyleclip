import SwiftUI

/// 首次启动的欢迎页:告诉用户怎么唤出面板;这台 Mac 上装有其他剪贴板应用时,当场给出导入入口。
struct WelcomeView: View {
    /// 一个可以迁移历史的来源。每个来源自带状态,进度与结果直接显示在它所在的行里。
    struct ImportOffer: Identifiable {
        let id: String
        let title: LocalizedStringKey
        let model: DataTransferModel
        let failureMessage: (DataTransferModel.Failure) -> LocalizedStringKey
    }

    let icon: NSImage
    let shortcut: String
    let offers: [ImportOffer]
    let close: () -> Void

    var body: some View {
        VStack(spacing: 14) {
            Image(nsImage: icon)
                .resizable()
                .frame(width: 84, height: 84)
            Text("Welcome to LyleClip")
                .font(.title.weight(.semibold))
            Text("Copy as usual. Press \(shortcut) or click the menu bar icon any time to see everything you've copied.")
                .multilineTextAlignment(.center)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            if !offers.isEmpty { importSection }
            Button("Get Started", action: close)
                .keyboardShortcut(.defaultAction)
                .controlSize(.large)
                .padding(.top, 4)
        }
        .padding(28)
        .frame(width: 520)
    }

    private var importSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Switching from another clipboard app? Bring your history along.")
                .font(.footnote)
                .foregroundStyle(.secondary)
            ForEach(offers) { offer in
                TransferRow(title: offer.title, runningTitle: "Importing…", model: offer.model, failureMessage: offer.failureMessage)
            }
        }
        .padding(14)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(.quaternary.opacity(0.6), in: RoundedRectangle(cornerRadius: 10))
    }
}
