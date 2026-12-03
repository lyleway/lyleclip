import Foundation
import Testing

@MainActor
private final class ChangeCounter { var count = 0 }

@MainActor
@Suite struct SettingsTests {
    @Test func missingFieldsFallBackWithoutResettingOthers() throws {
        let json = #"{"maxItems": 42, "listStyle": "grid", "exclusion": {"regexPatterns": ["^a$"]}, "unknownFutureKey": 1}"#
        let settings = try JSONDecoder().decode(AppSettings.self, from: Data(json.utf8))
        #expect(settings.maxItems == 42)
        #expect(settings.listStyle == .grid)
        #expect(settings.exclusion.regexPatterns == ["^a$"])
        #expect(settings.exclusion.bundleIDs == ExclusionRules.defaultBundleIDs)
        #expect(settings.hotKey == .defaultPanel)
        #expect(settings.autoPaste)
    }

    @Test func otherDeviceRuleDefaultsOffAndRoundTrips() throws {
        let legacy = try JSONDecoder().decode(ExclusionRules.self, from: Data(#"{"regexPatterns": ["^a$"]}"#.utf8))
        #expect(!legacy.ignoresOtherDevices)
        let invalid = try JSONDecoder().decode(ExclusionRules.self, from: Data(#"{"ignoresOtherDevices": "yes"}"#.utf8))
        #expect(!invalid.ignoresOtherDevices)

        var rules = ExclusionRules()
        rules.ignoresOtherDevices = true
        let decoded = try JSONDecoder().decode(ExclusionRules.self, from: try JSONEncoder().encode(rules))
        #expect(decoded.ignoresOtherDevices)
    }

    @Test func invalidFieldValuesFallBackIndividually() throws {
        let json = #"{"maxItems": "many", "placement": "left", "listStyle": "hologram"}"#
        let settings = try JSONDecoder().decode(AppSettings.self, from: Data(json.utf8))
        #expect(settings.maxItems == 1000)
        #expect(settings.placement == .left)
        #expect(settings.listStyle == .cards)
    }

    @Test func historyLimitGrowsToTheSmallestChoiceThatHoldsEverything() {
        var settings = AppSettings()
        settings.maxItems = 1000
        #expect(settings.historyLimit(toHold: 900) == 1000, "够用就不动")
        #expect(settings.historyLimit(toHold: 1000) == 1000)
        #expect(settings.historyLimit(toHold: 1001) == 5000)
        #expect(settings.historyLimit(toHold: 4524) == 5000)
        #expect(settings.historyLimit(toHold: 5001) == 10000)
        #expect(settings.historyLimit(toHold: 10001) == 0, "档位都不够就不限")

        settings.maxItems = 0
        #expect(settings.historyLimit(toHold: 1_000_000) == 0, "本来就不限的不受影响")
    }

    @Test func historyLimitChoicesAreAscendingSoTheSmallestFittingOneIsFirst() {
        #expect(AppSettings.historyLimitChoices == AppSettings.historyLimitChoices.sorted())
    }

    @Test func persistsAcrossStoreInstances() {
        let defaults = makeIsolatedDefaults()
        let first = SettingsStore(defaults: defaults)
        first.settings.placement = .left
        first.settings.hotKey = HotKeySpec(keyCode: 8, modifiers: HotKeySpec.command | HotKeySpec.option)

        let second = SettingsStore(defaults: defaults)
        #expect(second.settings == first.settings)
        #expect(second.settings.placement == .left)
    }

    @Test func languageOverrideIsWrittenForNextLaunchAndRemovedForSystem() {
        let domain = TestArtifacts.makeDefaultsDomain()
        let defaults = makeIsolatedDefaults(name: domain)
        let store = SettingsStore(defaults: defaults)

        store.settings.language = .simplifiedChinese
        #expect(defaults.persistentDomain(forName: domain)?["AppleLanguages"] as? [String] == ["zh-Hans"])

        // 只看本域:读取 defaults.object 会回落到系统全局域,恒为非 nil
        store.settings.language = .system
        #expect(defaults.persistentDomain(forName: domain)?["AppleLanguages"] == nil)
    }

    @Test func settingsSavedBeforeTheNewOptionsExistedKeepEverythingAndGainDefaults() throws {
        let settings = try JSONDecoder().decode(AppSettings.self, from: Data(#"{"maxItems": 7, "autoPaste": false}"#.utf8))
        #expect(settings.maxItems == 7)
        #expect(!settings.autoPaste)
        #expect(settings.moveToTopAfterPasting, "粘贴后置顶是原有行为,默认保持开启")
        #expect(!settings.playsSoundOnCopy)
        #expect(settings.pasteLatestPlainTextHotKey == nil, "可选的全局快捷键默认不占用任何组合键")
        #expect(settings.pauseHotKey == nil)
        #expect(settings.showsMenuBarIcon, "升级前的用户菜单栏图标照常显示")
    }

    @Test func hiddenMenuBarIconPersists() {
        #expect(AppSettings().showsMenuBarIcon)
        let defaults = makeIsolatedDefaults()
        SettingsStore(defaults: defaults).settings.showsMenuBarIcon = false
        #expect(!SettingsStore(defaults: defaults).settings.showsMenuBarIcon)
    }

    @Test func togglingTheMenuBarIconIsObservedAsAChange() async {
        // AppContext 用同样的写法观察这个开关来即时更新菜单栏:嵌套字段的修改也必须触发回调
        let store = SettingsStore(defaults: makeIsolatedDefaults())
        let changes = ChangeCounter()
        let loop = ObservationLoop(track: { _ = store.settings.showsMenuBarIcon }, onChange: { changes.count += 1 })
        loop.start()

        store.settings.showsMenuBarIcon = false
        try? await Task.sleep(for: .milliseconds(20))
        #expect(changes.count == 1)
        loop.stop()
    }

    @Test func menuBarIconStaysVisibleWhileRecordingIsPausedEvenWhenHidden() {
        var settings = AppSettings()
        #expect(settings.isMenuBarIconVisible(whileRecordingPaused: false))
        #expect(settings.isMenuBarIconVisible(whileRecordingPaused: true))

        settings.showsMenuBarIcon = false
        #expect(!settings.isMenuBarIconVisible(whileRecordingPaused: false))
        #expect(settings.isMenuBarIconVisible(whileRecordingPaused: true), "暂停时必须看得到图标,否则看不出现在没在记录")
    }

    @Test func optionalHotKeysAndTogglesPersistAndCanBeCleared() {
        let defaults = makeIsolatedDefaults()
        let first = SettingsStore(defaults: defaults)
        let plainText = HotKeySpec(keyCode: 35, modifiers: HotKeySpec.control | HotKeySpec.option)
        let pause = HotKeySpec(keyCode: 1, modifiers: HotKeySpec.control | HotKeySpec.option)
        first.settings.pasteLatestPlainTextHotKey = plainText
        first.settings.pauseHotKey = pause
        first.settings.moveToTopAfterPasting = false
        first.settings.playsSoundOnCopy = true

        let second = SettingsStore(defaults: defaults)
        #expect(second.settings == first.settings)

        second.settings.pauseHotKey = nil
        let third = SettingsStore(defaults: defaults)
        #expect(third.settings.pauseHotKey == nil)
        #expect(third.settings.pasteLatestPlainTextHotKey == plainText)
        #expect(!third.settings.moveToTopAfterPasting)
    }

    @Test func assignedHotKeysListsOnlyTheShortcutsThatAreSet() {
        var settings = AppSettings()
        #expect(settings.assignedHotKeys == [.defaultPanel, .defaultCursor])

        let pause = HotKeySpec(keyCode: 1, modifiers: HotKeySpec.control | HotKeySpec.option)
        settings.pauseHotKey = pause
        #expect(settings.assignedHotKeys == [.defaultPanel, .defaultCursor, pause])
    }

    @Test func defaultHotKeysMatchDocumentedShortcuts() {
        // 键码 9 = V;⇧⌘ 与 ⌃⌘ 的 Carbon 掩码
        #expect(HotKeySpec.defaultPanel == HotKeySpec(keyCode: 9, modifiers: 256 | 512))
        #expect(HotKeySpec.defaultCursor == HotKeySpec(keyCode: 9, modifiers: 4096 | 256))
    }
}
