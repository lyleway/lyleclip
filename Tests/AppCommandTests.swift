import Foundation
import Testing

@Suite struct AppCommandTests {
    private func parse(_ url: String) -> AppCommand? {
        URL(string: url).flatMap(AppCommand.init(url:))
    }

    @Test func commandNamesAreThePublicContract() {
        // 用户的快捷指令与脚本里写死了这些名字:改名等于破坏他们的自动化
        let names = Set(AppCommand.allCases.map(\.rawValue))
        #expect(names == ["show", "show-cursor", "toggle", "settings", "viewer", "pause", "resume"])
    }

    @Test func everyCommandIsReachableByItsURL() {
        for command in AppCommand.allCases {
            #expect(parse("lyleclip://\(command.rawValue)") == command)
        }
    }

    @Test func schemeAndCommandIgnoreCase() {
        #expect(parse("LYLECLIP://Show-Cursor") == .showCursor)
    }

    @Test func pathAndQueryDoNotChangeTheCommand() {
        #expect(parse("lyleclip://pause/") == .pause)
        #expect(parse("lyleclip://resume?source=shortcuts") == .resume)
    }

    @Test func foreignSchemesUnknownCommandsAndMissingCommandsAreRejected() {
        #expect(parse("https://show") == nil)
        #expect(parse("lyleclip://launch-missiles") == nil)
        #expect(parse("lyleclip:///pause") == nil, "命令必须写在主机位置")
        #expect(parse("lyleclip:") == nil)
    }
}
