import AppKit
import ServiceManagement

/// 通过 Bundle ID / 路径查询应用的显示名与图标。
@MainActor
enum AppInfo {
    static func name(for bundleID: String) -> String {
        guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else {
            return ExclusionRules.defaultAppNames[bundleID] ?? bundleID
        }
        let name = FileManager.default.displayName(atPath: url.path)
        // 用户在访达里选择显示扩展名时 displayName 会带 ".app";只去掉结尾,避免误伤名称中间的同样字符
        return name.hasSuffix(".app") ? String(name.dropLast(4)) : name
    }

    static func bundleID(at url: URL) -> String? {
        Bundle(url: url)?.bundleIdentifier
    }

    /// 当前正在运行、出现在 Dock 的应用(排除自己),供"添加忽略应用"快速选择。
    static func runningApps() -> [SourceApp] {
        let ownID = Bundle.main.bundleIdentifier
        return NSWorkspace.shared.runningApplications
            .filter { $0.activationPolicy == .regular && $0.bundleIdentifier != ownID }
            .compactMap { app in
                guard let id = app.bundleIdentifier else { return nil }
                return SourceApp(bundleID: id, name: app.localizedName ?? id)
            }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }
}

/// 开机自启:SMAppService 要求应用已签名;ad-hoc 签名在系统设置里可见并可开关。
enum LoginItem {
    static var isEnabled: Bool { SMAppService.mainApp.status == .enabled }

    static func setEnabled(_ enabled: Bool) throws {
        if enabled {
            try SMAppService.mainApp.register()
        } else {
            try SMAppService.mainApp.unregister()
        }
    }
}
