import AppKit
import SwiftUI

extension AppContext {
    private static let welcomedKey = "lyleclip.welcomed"

    /// 全新安装后的第一次启动弹出欢迎页;已经有历史的用户(包括从旧版升级上来的)不会被打扰。
    /// 必须在开始监听剪贴板之前调用:否则新用户启动瞬间复制的内容会让历史变成非空,欢迎页就被跳过了。
    func welcomeIfNewInstall() {
        let defaults = UserDefaults.standard
        guard !defaults.bool(forKey: Self.welcomedKey) else { return }
        defaults.set(true, forKey: Self.welcomedKey)
        guard (try? store.clipCount()) == 0 else { return }

        let offers = ExternalApp.allCases.filter(\.isInstalled).map { app in
            WelcomeView.ImportOffer(
                id: app.displayName,
                title: app.importTitle,
                model: DataTransferModel { [weak self] progress in try await self?.importHistory(of: app, progress: progress) },
                failureMessage: app.failureMessage
            )
        }
        let shortcut = settings.settings.hotKey.displayString
        windows.presentTransient(title: "LyleClip") { close in
            WelcomeView(icon: .appIcon, shortcut: shortcut, offers: offers, close: close)
        }
    }
}

private extension ExternalApp {
    var importTitle: LocalizedStringKey {
        switch self {
        case .pasteNow: "Import from PasteNow…"
        case .maccy: "Import from Maccy…"
        }
    }

    var failureMessage: (DataTransferModel.Failure) -> LocalizedStringKey {
        switch self {
        case .pasteNow: ImportFailureMessages.pasteNow
        case .maccy: ImportFailureMessages.maccy
        }
    }
}
