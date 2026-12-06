import Foundation
import Observation

/// 全局快捷键,存 Carbon 的虚拟键码与修饰键掩码,Core 层因此无需依赖 Carbon。
struct HotKeySpec: Codable, Equatable {
    var keyCode: UInt32
    var modifiers: UInt32

    static let command: UInt32 = 1 << 8
    static let shift: UInt32 = 1 << 9
    static let option: UInt32 = 1 << 11
    static let control: UInt32 = 1 << 12

    /// 默认唤出面板的快捷键:⇧⌘V。
    static let defaultPanel = HotKeySpec(keyCode: 9, modifiers: command | shift)
    /// ⌃⌘V:在鼠标位置唤出面板。
    static let defaultCursor = HotKeySpec(keyCode: 9, modifiers: control | command)
}

enum PanelPlacement: String, CaseIterable, Codable {
    case right, left
}

/// 列表样式:卡片 / 紧凑单行 / 双列网格。
enum ListStyle: String, CaseIterable, Codable {
    case cards, compact, grid
}

enum AppLanguage: String, CaseIterable, Codable {
    case system, english = "en", simplifiedChinese = "zh-Hans"
}

struct AppSettings: Codable, Equatable {
    var placement: PanelPlacement = .right
    var listStyle: ListStyle = .cards
    var showsMenuBarIcon = true
    var hotKey: HotKeySpec = .defaultPanel
    var cursorHotKey: HotKeySpec = .defaultCursor
    /// 不借助面板,直接把最新一条以纯文本粘贴到当前应用。默认不设置:全局组合键是对系统的一次占用,由用户决定要不要。
    var pasteLatestPlainTextHotKey: HotKeySpec?
    /// 暂停 / 继续记录剪贴板。
    var pauseHotKey: HotKeySpec?
    var autoPaste = true
    var plainTextByDefault = false
    /// 粘贴后把条目提到最前;关闭后条目留在它被复制时的位置。
    var moveToTopAfterPasting = true
    var playsSoundOnCopy = false
    /// 历史最多保留的条目数,0 表示不限。
    var maxItems = 1000
    /// 历史保留的天数,0 表示不限。
    var retentionDays = 0
    var exclusion = ExclusionRules()
    var language: AppLanguage = .system
    /// 每天向 GitHub 问一次有没有新版本。默认开启:这个应用不会自己更新,不主动告知,用户永远不会知道有新版。
    var checksForUpdates = true

    /// 已分配出去的全局快捷键,录入新组合键时据此避免两个功能共用同一个。
    var assignedHotKeys: [HotKeySpec] {
        [hotKey, cursorHotKey] + [pasteLatestPlainTextHotKey, pauseHotKey].compactMap { $0 }
    }

    /// 暂停记录时图标始终显示:否则隐藏图标的用户按下暂停快捷键后,没有任何地方能看出现在没在记录。
    func isMenuBarIconVisible(whileRecordingPaused paused: Bool) -> Bool {
        showsMenuBarIcon || paused
    }

    /// 设置里"最多保留"提供的档位;另有"不限",即 0。
    static let historyLimitChoices = [100, 500, 1000, 5000, 10000]

    /// 要完整容纳 `count` 条历史,"最多保留"至少要设成多少:当前上限够用就不变,档位都不够时为不限(0)。
    func historyLimit(toHold count: Int) -> Int {
        guard maxItems > 0, count > maxItems else { return maxItems }
        return Self.historyLimitChoices.first { $0 >= count } ?? 0
    }

    init() {}

    /// 设置在 UserDefaults 里的键:整个结构体编码成一个值。
    static let storageKey = "lyleclip.settings.v1"

    /// 从持久化的数据还原;没有或读不出来就是默认设置。
    init(storedData: Data?) {
        self = storedData.flatMap { try? JSONDecoder().decode(AppSettings.self, from: $0) } ?? AppSettings()
    }

    /// 逐字段容错:合成的 Codable 遇到缺失字段会整体失败,升级后新增的字段会让用户的全部设置被重置。
    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        func value<T: Decodable>(_ key: CodingKeys, _ fallback: T) -> T {
            (try? container.decodeIfPresent(T.self, forKey: key)) ?? fallback
        }
        placement = value(.placement, placement)
        listStyle = value(.listStyle, listStyle)
        showsMenuBarIcon = value(.showsMenuBarIcon, showsMenuBarIcon)
        hotKey = value(.hotKey, hotKey)
        cursorHotKey = value(.cursorHotKey, cursorHotKey)
        pasteLatestPlainTextHotKey = value(.pasteLatestPlainTextHotKey, pasteLatestPlainTextHotKey)
        pauseHotKey = value(.pauseHotKey, pauseHotKey)
        autoPaste = value(.autoPaste, autoPaste)
        plainTextByDefault = value(.plainTextByDefault, plainTextByDefault)
        moveToTopAfterPasting = value(.moveToTopAfterPasting, moveToTopAfterPasting)
        playsSoundOnCopy = value(.playsSoundOnCopy, playsSoundOnCopy)
        maxItems = value(.maxItems, maxItems)
        retentionDays = value(.retentionDays, retentionDays)
        exclusion = value(.exclusion, exclusion)
        language = value(.language, language)
        checksForUpdates = value(.checksForUpdates, checksForUpdates)
    }
}

/// 设置的内存副本 + UserDefaults 持久化(整个结构体编码成一个键)。
@MainActor @Observable
final class SettingsStore {
    var settings: AppSettings {
        didSet {
            guard settings != oldValue else { return }
            persist()
            if settings.language != oldValue.language { applyLanguage() }
        }
    }

    @ObservationIgnored private let defaults: UserDefaults

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        settings = AppSettings(storedData: defaults.data(forKey: AppSettings.storageKey))
    }

    private func persist() {
        defaults.set(try? JSONEncoder().encode(settings), forKey: AppSettings.storageKey)
    }

    /// AppleLanguages 是系统在下次启动时选择界面语言的依据;`.system` 时删除覆盖,回到系统语言。
    private func applyLanguage() {
        if settings.language == .system {
            defaults.removeObject(forKey: "AppleLanguages")
        } else {
            defaults.set([settings.language.rawValue], forKey: "AppleLanguages")
        }
    }
}
