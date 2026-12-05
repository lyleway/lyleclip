import Foundation
import Testing

@Suite struct CLIParserTests {
    private func parse(_ arguments: String...) throws -> CLIInvocation {
        try CLIParser.parse(arguments)
    }

    private func search(_ arguments: String...) throws -> CLISearch {
        guard case .search(let search) = try CLIParser.parse(["search"] + arguments).command else {
            Issue.record("不是 search 命令")
            return CLISearch()
        }
        return search
    }

    /// 解析失败时的错误信息;解析成功返回 nil。
    private func usageError(_ arguments: String...) -> String? {
        do {
            _ = try CLIParser.parse(arguments)
            return nil
        } catch let CLIError.usage(message) {
            return message
        } catch {
            Issue.record("应当是用法错误,实际是 \(error)")
            return nil
        }
    }

    // MARK: - search

    @Test func searchTakesAQueryAndEveryOption() throws {
        let invocation = try parse("search", "invoice", "--type", "image", "--since", "7d", "-n", "5", "--json")
        #expect(invocation.json)
        #expect(invocation.command == .search(CLISearch(query: "invoice", kind: .image, within: 7 * 86_400, limit: 5)))
    }

    @Test func searchWithoutArgumentsListsTheLatestClips() throws {
        #expect(try search() == CLISearch())
        #expect(try search().limit == 20)
        #expect(try parse("search").json == false)
    }

    @Test func severalWordsFormOneQueryWhereverTheOptionsAre() throws {
        #expect(try search("deploy", "checklist").query == "deploy checklist")
        #expect(try search("deploy", "-n", "3", "checklist").query == "deploy checklist")
    }

    @Test func optionsAcceptShortFormsAndEqualsSigns() throws {
        #expect(try search("-t", "link").kind == .link)
        #expect(try search("--type=code").kind == .code)
        #expect(try search("--limit=3").limit == 3)
        #expect(try search("--since=2w").within == 14 * 86_400)
    }

    @Test func aTypeIsMatchedWithoutRegardToCase() throws {
        #expect(try search("--type", "IMAGE").kind == .image)
        for kind in ClipKind.allCases { #expect(try search("--type", kind.rawValue).kind == kind) }
    }

    @Test func anUnknownTypeNamesTheChoices() throws {
        let message = try #require(usageError("search", "--type", "video"))
        #expect(message.contains("'video'"))
        for kind in ClipKind.allCases { #expect(message.contains(kind.rawValue)) }
    }

    @Test func sinceTakesANumberAndAUnit() throws {
        #expect(try search("--since", "30m").within == 1_800)
        #expect(try search("--since", "12h").within == 43_200)
        #expect(try search("--since", "7d").within == 604_800)
        #expect(try search("--since", "2w").within == 1_209_600)
        for invalid in ["7", "d", "0d", "-1d", "7x", "1.5d", "7 d", "", "100001d"] {
            #expect(usageError("search", "--since", invalid) != nil, "\(invalid) 不是有效的时间跨度")
        }
    }

    @Test func limitMustBeBetweenOneAndTheMaximum() throws {
        #expect(try search("-n", "1").limit == 1)
        #expect(try search("-n", "\(CLISearch.maxLimit)").limit == CLISearch.maxLimit)
        for invalid in ["0", "-3", "abc", "\(CLISearch.maxLimit + 1)", "2.5", ""] {
            #expect(usageError("search", "-n", invalid) != nil, "\(invalid) 不是有效的条数")
        }
    }

    @Test func anOptionThatNeedsAValueSaysSo() {
        #expect(usageError("search", "--type")?.contains("needs a value") == true)
        #expect(usageError("search", "foo", "-n")?.contains("needs a value") == true)
        #expect(usageError("get", "--latest=1")?.contains("doesn't take a value") == true)
    }

    @Test func anUnknownOptionIsRejectedWithAHintForTextThatStartsWithADash() {
        let message = usageError("search", "--bogus")
        #expect(message?.contains("--bogus") == true)
        #expect(message?.contains("Put -- before text that starts with a dash") == true)
        #expect(usageError("search", "--latest") != nil, "--latest 只属于 get")
        #expect(usageError("add", "--type", "text") != nil, "--type 只属于 search")
    }

    @Test func dashesAfterDoubleDashAreTextNotOptions() throws {
        #expect(try search("--", "-n", "--json").query == "-n --json")
        #expect(try parse("search", "--", "--json").json == false)
    }

    // MARK: - get

    @Test func getTakesAnIdOrLatest() throws {
        #expect(try parse("get", "42").command == .get(.id(42)))
        #expect(try parse("get", "--latest").command == .get(.latest))
        #expect(try parse("get", "7", "--json") == CLIInvocation(command: .get(.id(7)), json: true))
    }

    @Test func getRejectsAMissingAmbiguousOrMalformedTarget() {
        #expect(usageError("get")?.contains("Missing clip id") == true)
        #expect(usageError("get", "--latest", "3")?.contains("not both") == true)
        #expect(usageError("get", "1", "2")?.contains("only one") == true)
        for invalid in ["abc", "0", "-5", "1.5", "#4", "9223372036854775808"] {
            #expect(usageError("get", invalid) != nil, "\(invalid) 不是编号")
        }
    }

    // MARK: - add

    @Test func addJoinsItsArgumentsIntoOneText() throws {
        #expect(try parse("add", "hello").command == .add(text: "hello"))
        #expect(try parse("add", "hello", "big", "world").command == .add(text: "hello big world"))
        #expect(try parse("add", "hi", "--json") == CLIInvocation(command: .add(text: "hi"), json: true))
    }

    @Test func addReadsStandardInputWithoutTextOrWithADash() throws {
        #expect(try parse("add").command == .add(text: nil))
        #expect(try parse("add", "-").command == .add(text: nil))
        #expect(try parse("add", "--json").command == .add(text: nil))
    }

    @Test func addNeedsDoubleDashForTextThatStartsWithADash() throws {
        #expect(usageError("add", "-rf") != nil)
        #expect(try parse("add", "--", "-rf").command == .add(text: "-rf"))
        #expect(try parse("add", "--", "-").command == .add(text: "-"), "双横线之后的 - 就是文本本身")
        #expect(try parse("add", "hello", "-").command == .add(text: "hello -"), "夹在文字之间的 - 也只是文字")
    }

    // MARK: - copy

    @Test func copyTakesExactlyOneId() throws {
        #expect(try parse("copy", "9").command == .copy(id: 9))
        #expect(usageError("copy") != nil)
        #expect(usageError("copy", "1", "2") != nil)
        #expect(usageError("copy", "x") != nil)
    }

    // MARK: - 帮助、版本与出错

    @Test func helpAndVersionAreStandalone() throws {
        for spelling in ["--help", "-h", "help"] { #expect(try parse(spelling).command == .help) }
        for command in ["search", "get", "add", "copy"] {
            #expect(try parse(command, "--help").command == .help, "\(command) --help 显示帮助")
            #expect(try parse(command, "-h").command == .help)
        }
        #expect(try parse("--version").command == .version)
        #expect(try parse("-V").command == .version)
    }

    @Test func helpWinsOverOtherMistakes() throws {
        #expect(try parse("get", "--help", "abc").command == .help)
    }

    @Test func aMissingOrUnknownCommandIsAUsageError() {
        #expect(usageError()?.contains("Missing command") == true)
        #expect(usageError("fetch")?.contains("'fetch'") == true)
        #expect(usageError("--json") != nil, "选项不能代替命令")
    }

    @Test func jsonIsRecognizedEvenWhenAnEarlierArgumentIsWrong() {
        #expect(CLIParser.wantsJSON(["search", "--bogus", "--json"]))
        #expect(CLIParser.wantsJSON(["--json"]))
        #expect(!CLIParser.wantsJSON(["search", "foo"]))
        #expect(!CLIParser.wantsJSON(["add", "--", "--json"]), "双横线之后是文本")
    }

    @Test func everyErrorKindHasItsOwnCodeAndExitCode() {
        let errors: [CLIError] = [.failed("a"), .usage("b"), .invalidInput("c"), .notFound("d"), .databaseUnavailable("e")]
        #expect(Set(errors.map(\.code)).count == errors.count)
        // 退出码是对外契约:脚本靠它们区分失败的原因
        #expect(errors.map(\.exitCode) == [1, 2, 2, 3, 4])
        #expect(errors.map(\.code) == ["failed", "usage", "invalid_input", "not_found", "database_unavailable"])
        #expect(errors.map(\.message) == ["a", "b", "c", "d", "e"])
    }
}
