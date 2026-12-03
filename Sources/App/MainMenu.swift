import AppKit

/// 代理应用没有可见菜单栏,但窗口里的文本框仍依赖主菜单上的 ⌘C / ⌘V / ⌘A / ⌘Z 等快捷键才能工作。
@MainActor
enum MainMenu {
    static func install() {
        let main = NSMenu()
        main.addItem(submenuItem(title: "LyleClip", items: [
            NSMenuItem(title: String(localized: "Quit LyleClip"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"),
        ]))
        main.addItem(submenuItem(title: String(localized: "Edit"), items: [
            NSMenuItem(title: String(localized: "Undo"), action: Selector(("undo:")), keyEquivalent: "z"),
            NSMenuItem(title: String(localized: "Redo"), action: Selector(("redo:")), keyEquivalent: "Z"),
            .separator(),
            NSMenuItem(title: String(localized: "Cut"), action: #selector(NSText.cut(_:)), keyEquivalent: "x"),
            NSMenuItem(title: String(localized: "Copy"), action: #selector(NSText.copy(_:)), keyEquivalent: "c"),
            NSMenuItem(title: String(localized: "Paste"), action: #selector(NSText.paste(_:)), keyEquivalent: "v"),
            NSMenuItem(title: String(localized: "Select All"), action: #selector(NSText.selectAll(_:)), keyEquivalent: "a"),
        ]))
        main.addItem(submenuItem(title: String(localized: "Window"), items: [
            NSMenuItem(title: String(localized: "Close"), action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w"),
        ]))
        NSApp.mainMenu = main
    }

    private static func submenuItem(title: String, items: [NSMenuItem]) -> NSMenuItem {
        let menu = NSMenu(title: title)
        items.forEach(menu.addItem)
        let item = NSMenuItem(title: title, action: nil, keyEquivalent: "")
        item.submenu = menu
        return item
    }
}
