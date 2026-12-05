import Foundation
import Testing

@MainActor @Suite struct CLIWriteCommandTests {
    // MARK: - add

    @Test func addSavesTheTextAndPrintsTheNewId() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("add", "buy", "oat milk")
        #expect(result == CLIResult(output: "8\n"))
        #expect(try rig.store.fullContent(of: 8) == "buy oat milk")
        #expect(try rig.currentIDs().first == 8, "新条目在最前面")
        #expect(try rig.store.item(id: 8)?.kind == .text)
        #expect(try rig.store.item(id: 8)?.date == rig.now)
    }

    @Test func addClassifiesTheTextLikeTheClipboardDoes() throws {
        let rig = try CLIRig()
        #expect(rig.run("add", "https://example.com/a").output == "1\n")
        #expect(rig.run("add", "#336699").output == "2\n")
        #expect(try rig.store.item(id: 1)?.kind == .link)
        #expect(try rig.store.item(id: 2)?.kind == .color)
    }

    @Test func addReadsStandardInputWhenThereIsNoTextAndKeepsItAsIs() throws {
        let rig = try CLIRig()
        rig.input = Data("from a pipe\n".utf8)
        #expect(rig.run("add").output == "1\n")
        #expect(try rig.store.fullContent(of: 1) == "from a pipe\n", "不增不减:内容就是管道里送来的")
        rig.input = Data("with a dash".utf8)
        #expect(rig.run("add", "-").output == "2\n")
        #expect(try rig.store.fullContent(of: 2) == "with a dash")
    }

    @Test func anArgumentTakesPrecedenceOverStandardInput() throws {
        let rig = try CLIRig()
        rig.input = Data("ignored".utf8)
        _ = rig.run("add", "wins")
        #expect(try rig.store.fullContent(of: 1) == "wins")
    }

    @Test func addingKnownContentOnlyMovesItToTheFront() throws {
        let rig = try CLIRig().seed()
        #expect(rig.run("add", "quarterly planning notes\nsecond line").output == "1\n", "与应用一样,相同内容不会出现第二条")
        #expect(try rig.store.clipCount() == 7)
        #expect(try rig.currentIDs().first == 1)
        // 首尾的空白不算内容的一部分
        #expect(rig.run("add", "  deploy checklist \n").output == "\(rig.id("checklist"))\n")
        #expect(try rig.store.clipCount() == 7)
    }

    @Test func addKeepsTheHistoryWithinTheAppsLimits() throws {
        let rig = try CLIRig().seed()
        rig.settings.maxItems = 5
        _ = rig.run("add", "the newest")
        #expect(try rig.currentIDs() == [8, 7, 6, 5, 4], "只留最新的 5 条")

        let aged = try CLIRig().seed()
        aged.settings.retentionDays = 5
        _ = aged.run("add", "the newest")
        #expect(try aged.currentIDs() == [8, 7, 6, 5, 4, 3], "三十天与十天前的两条超出保留天数")
    }

    @Test func addNeverTrimsWhenTheAppKeepsEverything() throws {
        let rig = try CLIRig().seed()
        rig.settings.maxItems = 0
        rig.settings.retentionDays = 0
        _ = rig.run("add", "one more")
        #expect(try rig.store.clipCount() == 8)
    }

    @Test func addRefusesContentThatCannotBeSaved() throws {
        let rig = try CLIRig()
        rig.limits.maxTextBytes = 10

        let blank = rig.run("add", "  ")
        #expect(blank == CLIResult(errorOutput: "lyleclip: Nothing to add: the text is empty.\n", exitCode: 2))
        let large = rig.run("add", "this is longer than ten bytes")
        #expect(large.exitCode == 2)
        #expect(large.errorOutput == "lyleclip: The text is too large to save (the limit is 10 bytes).\n")

        rig.input = Data(repeating: 0x61, count: 11)
        #expect(rig.run("add").exitCode == 2, "标准输入太大")
        rig.input = Data([0xFF, 0xFE, 0x41])
        let invalid = rig.run("add", "--json")
        #expect(invalid.errorOutput == #"{"error":{"code":"invalid_input","message":"The input is not valid UTF-8 text."}}"# + "\n")
        #expect(invalid.exitCode == 2)
        #expect(try rig.store.clipCount() == 0, "被拒绝的内容一条也没有存")
    }

    @Test func addWithoutTextOnATerminalIsAUsageError() throws {
        let rig = try CLIRig()
        rig.input = nil
        let result = rig.run("add")
        #expect(result.exitCode == 2)
        #expect(result.errorOutput.hasPrefix("lyleclip: Nothing to add. Give the text as an argument, or pipe it in"))
        #expect(result.errorOutput.hasSuffix("Try 'lyleclip --help' for usage.\n"))
        #expect(rig.storeOpenCount == 0, "没有可存的文本时不碰数据库")
    }

    @Test func addJSONGivesTheSavedClip() throws {
        let rig = try CLIRig()
        let result = rig.run("add", "hello", "--json")
        #expect(result.output == #"{"date":"\#(rig.iso(secondsAgo: 0))","id":1,"kind":"text","preview":"hello"}"# + "\n")
    }

    // MARK: - copy

    @Test func copyPutsTheClipOnTheClipboardAndMovesItToTheFront() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("copy", "\(rig.id("code"))")
        #expect(result == CLIResult(), "成功时什么也不输出")
        #expect(rig.copied == [rig.id("code")])
        #expect(try rig.currentIDs().first == rig.id("code"), "与面板里拷贝一样,用过的条目提到最前")
    }

    @Test func copyLeavesTheOrderAloneWhenTheAppIsSetNotToMoveItems() throws {
        let rig = try CLIRig().seed()
        rig.settings.moveToTopAfterPasting = false
        _ = rig.run("copy", "\(rig.id("code"))")
        #expect(rig.copied == [rig.id("code")])
        #expect(try rig.currentIDs().first == rig.id("checklist"))
    }

    @Test func copyJSONGivesTheClip() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("copy", "3", "--json")
        #expect(result.output == #"{"date":"\#(rig.iso(secondsAgo: 0))","id":3,"kind":"code","preview":"func deploy() {}","source":"Xcode"}"# + "\n", "给出的是提到最前之后的样子")
    }

    @Test func aFailedCopyChangesNothingAndExitsWithOne() throws {
        let rig = try CLIRig().seed()
        rig.copyFails = true
        let result = rig.run("copy", "\(rig.id("code"))")
        #expect(result == CLIResult(errorOutput: "lyleclip: Couldn't put clip 3 on the clipboard.\n", exitCode: 1))
        #expect(try rig.currentIDs().first == rig.id("checklist"), "没写成功就不整理历史")
    }

    @Test func copyOfAMissingClipIsNotFound() throws {
        let rig = try CLIRig().seed()
        #expect(rig.run("copy", "42") == CLIResult(errorOutput: "lyleclip: No clip with id 42.\n", exitCode: 3))
        #expect(rig.copied.isEmpty)
    }

    // MARK: - 帮助、版本与出错

    @Test func helpVersionAndUsageErrorsNeverOpenTheStore() throws {
        let rig = try CLIRig()
        #expect(rig.run("--help") == CLIResult(output: CLIHelp.text))
        #expect(rig.run("search", "--help") == CLIResult(output: CLIHelp.text))
        #expect(rig.run("--version") == CLIResult(output: "lyleclip 9.9 (1)\n"))
        #expect(rig.run("fetch").exitCode == 2)
        #expect(rig.run("get").exitCode == 2)
        #expect(rig.storeOpenCount == 0)
    }

    @Test func usageErrorsGoToStandardErrorWithAHint() throws {
        let rig = try CLIRig()
        let plain = rig.run("fetch")
        #expect(plain == CLIResult(errorOutput: "lyleclip: Unknown command 'fetch'.\nTry 'lyleclip --help' for usage.\n", exitCode: 2))
        let json = rig.run("fetch", "--json")
        #expect(json == CLIResult(errorOutput: #"{"error":{"code":"usage","message":"Unknown command 'fetch'."}}"# + "\n", exitCode: 2))
    }

    @Test func aHistoryThatCannotBeOpenedHasItsOwnExitCode() throws {
        let rig = try CLIRig()
        let unavailable = rig.runner { throw CLIError.databaseUnavailable("No LyleClip history found.") }.run(["search", "--json"])
        #expect(unavailable == CLIResult(
            errorOutput: #"{"error":{"code":"database_unavailable","message":"No LyleClip history found."}}"# + "\n", exitCode: 4
        ))
        struct Unexpected: Error {}
        let failed = rig.runner { throw Unexpected() }.run(["get", "1"])
        #expect(failed.exitCode == 1)
        #expect(failed.errorOutput.hasPrefix("lyleclip: Something went wrong: "))
    }

    @Test func theHelpTextDocumentsEveryCommandAndOption() {
        for word in ["search", "get", "add", "copy", "--type", "--since", "--limit", "--latest", "--json", "--help", "--version"] {
            #expect(CLIHelp.text.contains(word), "帮助里没有提到 \(word)")
        }
        for kind in ClipKind.allCases { #expect(CLIHelp.text.contains(kind.rawValue)) }
        for exitCode in 0...4 { #expect(CLIHelp.text.contains("\(exitCode) ")) }
    }
}
