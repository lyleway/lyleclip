import Foundation
import Testing

/// 内置的忽略规则随版本增长。设置里存的是用户自己的完整列表,新增的默认项必须靠修订号补进老用户的列表,
/// 而且只补一次:用户删掉的项,下次启动不能再回来。
@MainActor
@Suite struct ExclusionDefaultsTests {
    private static let passwords = "com.apple.Passwords"

    private func decode(_ json: String) throws -> ExclusionRules {
        try JSONDecoder().decode(ExclusionRules.self, from: Data(json.utf8))
    }

    @Test func theSystemPasswordsAppIsIgnoredByDefault() {
        let policy = ExclusionPolicy(rules: ExclusionRules())
        #expect(policy.shouldIgnore(sourceBundleID: Self.passwords, types: [], text: "secret"))
        #expect(ExclusionRules.defaultAppNames[Self.passwords] == "Passwords")
    }

    @Test func everyDefaultAppHasANameForTheSettingsList() {
        #expect(Set(ExclusionRules.defaultAppNames.keys) == Set(ExclusionRules.defaultBundleIDs))
    }

    @Test func newRulesStartAtTheLatestRevision() {
        #expect(ExclusionRules().defaultsRevision == ExclusionRules.currentDefaultsRevision)
    }

    @Test func settingsSavedBeforeTheRevisionGainTheNewDefaultAndKeepEverythingElse() throws {
        // 升级前保存的设置:只留了 1Password、另加了一个自己的应用,其余默认项都被用户删掉了
        let rules = try decode(#"{"bundleIDs": ["com.1password.1password", "com.example.mine"], "regexPatterns": ["^a$"]}"#)
        #expect(rules.bundleIDs == ["com.1password.1password", "com.example.mine", Self.passwords])
        #expect(rules.regexPatterns == ["^a$"])
        #expect(rules.defaultsRevision == ExclusionRules.currentDefaultsRevision)
    }

    @Test func aDefaultTheUserRemovedDoesNotComeBack() throws {
        var rules = ExclusionRules()
        rules.bundleIDs.removeAll { $0 == Self.passwords }
        let reloaded = try JSONDecoder().decode(ExclusionRules.self, from: JSONEncoder().encode(rules))
        #expect(!reloaded.bundleIDs.contains(Self.passwords))
        #expect(reloaded == rules)
    }

    @Test func aDefaultAlreadyInTheListIsNotAddedTwice() throws {
        #expect(try decode(#"{"bundleIDs": ["com.apple.Passwords"]}"#).bundleIDs == [Self.passwords])
    }

    @Test func aNewerRevisionIsNeverLowered() throws {
        let rules = try decode(#"{"defaultsRevision": 99, "bundleIDs": []}"#)
        #expect(rules.bundleIDs.isEmpty)
        #expect(rules.defaultsRevision == 99)
    }

    @Test func onlyEntriesNewerThanTheStoredRevisionAreAdded() {
        let defaults = [(value: "a", since: 1), (value: "b", since: 2), (value: "c", since: 3)]
        #expect(ExclusionRules.addingDefaults(defaults, to: ["x"], after: 1) == ["x", "b", "c"])
        #expect(ExclusionRules.addingDefaults(defaults, to: ["x", "c"], after: 1) == ["x", "c", "b"])
        #expect(ExclusionRules.addingDefaults(defaults, to: [], after: 3).isEmpty)
    }

    /// 真实路径:UserDefaults 里躺着旧版本存下的设置。
    @Test func theUpgradeReachesStoredSettingsAndARemovalAfterwardsSticks() {
        let defaults = makeIsolatedDefaults()
        defaults.set(Data(#"{"maxItems": 42, "exclusion": {"bundleIDs": ["com.1password.1password"]}}"#.utf8), forKey: "lyleclip.settings.v1")

        let upgraded = SettingsStore(defaults: defaults)
        #expect(upgraded.settings.exclusion.bundleIDs == ["com.1password.1password", Self.passwords])
        #expect(upgraded.settings.maxItems == 42)

        upgraded.settings.exclusion.bundleIDs.removeAll { $0 == Self.passwords }
        #expect(SettingsStore(defaults: defaults).settings.exclusion.bundleIDs == ["com.1password.1password"], "用户删掉之后,下次启动不能再补回来")
    }

    @Test func restoringTheDefaultRulesBringsBackEveryDefault() {
        let store = SettingsStore(defaults: makeIsolatedDefaults())
        store.settings.exclusion.bundleIDs = []
        store.settings.exclusion = ExclusionRules()
        #expect(store.settings.exclusion.bundleIDs == ExclusionRules.defaultBundleIDs)
    }
}
