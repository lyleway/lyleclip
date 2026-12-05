import Foundation

/// 把命令行参数解析成 `CLIInvocation`。选项只有寥寥几个,自己解析比引入依赖更直接。
enum CLIParser {
    /// `arguments` 不含程序名。
    static func parse(_ arguments: [String]) throws -> CLIInvocation {
        guard let name = arguments.first else { throw CLIError.usage("Missing command.") }
        let rest = arguments.dropFirst()
        switch name {
        case "-h", "--help", "help": return CLIInvocation(command: .help)
        case "-V", "--version": return CLIInvocation(command: .version)
        case "search": return try parseSearch(rest)
        case "get": return try parseGet(rest)
        case "add": return try parseAdd(rest)
        case "copy": return try parseCopy(rest)
        default: throw CLIError.usage("Unknown command '\(name)'.")
        }
    }

    /// 出错时也要按调用者要的格式报错,而 `--json` 可能写在出错的参数后面,所以不能等解析成功才知道。
    static func wantsJSON(_ arguments: [String]) -> Bool {
        arguments.prefix { $0 != "--" }.contains("--json")
    }

    // MARK: - 命令

    private static let help = CLIInvocation(command: .help)

    private static func parseSearch(_ tokens: ArraySlice<String>) throws -> CLIInvocation {
        var options = Options()
        options.valued = ["--type": "type", "-t": "type", "--since": "since", "--limit": "limit", "-n": "limit"]
        let scanned = try scan(tokens, options: options)
        guard !scanned.wantsHelp else { return help }
        var search = CLISearch(query: scanned.positionals.joined(separator: " "))
        if let value = scanned.values["type"] { search.kind = try kind(from: value) }
        if let value = scanned.values["since"] { search.within = try duration(from: value) }
        if let value = scanned.values["limit"] { search.limit = try limit(from: value) }
        return CLIInvocation(command: .search(search), json: scanned.wantsJSON)
    }

    private static func parseGet(_ tokens: ArraySlice<String>) throws -> CLIInvocation {
        var options = Options()
        options.switches["--latest"] = "latest"
        let scanned = try scan(tokens, options: options)
        guard !scanned.wantsHelp else { return help }
        let target: CLIGetTarget
        switch (scanned.switches.contains("latest"), scanned.positionals.count) {
        case (true, 0): target = .latest
        case (false, 1): target = .id(try clipID(from: scanned.positionals[0]))
        case (true, _): throw CLIError.usage("Give either a clip id or --latest, not both.")
        case (false, 0): throw CLIError.usage("Missing clip id. Give an id, or --latest for the newest clip.")
        case (false, _): throw CLIError.usage("Give only one clip id.")
        }
        return CLIInvocation(command: .get(target), json: scanned.wantsJSON)
    }

    private static func parseAdd(_ tokens: ArraySlice<String>) throws -> CLIInvocation {
        let scanned = try scan(tokens, options: Options())
        guard !scanned.wantsHelp else { return help }
        // 没有参数,或只有一个 "-"(Unix 习惯里"读标准输入"的写法):文本从标准输入来。
        // 写在 "--" 之后的 "-" 是用户明确要存的那个字符
        let readsInput = scanned.positionals.isEmpty || (scanned.positionals == ["-"] && scanned.hasStandaloneDash)
        let text = readsInput ? nil : scanned.positionals.joined(separator: " ")
        return CLIInvocation(command: .add(text: text), json: scanned.wantsJSON)
    }

    private static func parseCopy(_ tokens: ArraySlice<String>) throws -> CLIInvocation {
        let scanned = try scan(tokens, options: Options())
        guard !scanned.wantsHelp else { return help }
        guard scanned.positionals.count == 1 else { throw CLIError.usage("Give the id of the one clip to copy.") }
        return CLIInvocation(command: .copy(id: try clipID(from: scanned.positionals[0])), json: scanned.wantsJSON)
    }

    // MARK: - 选项的值

    private static func clipID(from text: String) throws -> Int64 {
        guard let id = Int64(text), id > 0 else { throw CLIError.usage("'\(text)' is not a clip id.") }
        return id
    }

    private static func kind(from text: String) throws -> ClipKind {
        guard let kind = ClipKind(rawValue: text.lowercased()) else {
            let choices = ClipKind.allCases.map(\.rawValue).joined(separator: ", ")
            throw CLIError.usage("Unknown type '\(text)'. Use one of: \(choices).")
        }
        return kind
    }

    /// 数字加单位:`30m`、`12h`、`7d`、`2w`。
    private static func duration(from text: String) throws -> TimeInterval {
        let seconds: [Character: TimeInterval] = ["m": 60, "h": 3_600, "d": 86_400, "w": 604_800]
        guard let unit = text.last.flatMap({ seconds[$0] }), let count = Int(text.dropLast()), (1...100_000).contains(count) else {
            throw CLIError.usage("Invalid --since value '\(text)'. Use a number and a unit, such as 30m, 12h, 7d or 2w.")
        }
        return TimeInterval(count) * unit
    }

    private static func limit(from text: String) throws -> Int {
        guard let count = Int(text), (1...CLISearch.maxLimit).contains(count) else {
            throw CLIError.usage("Invalid --limit value '\(text)'. Use a number from 1 to \(CLISearch.maxLimit).")
        }
        return count
    }

    // MARK: - 扫描

    /// 一条命令认识的选项。键是命令行里的写法(`-n`、`--limit`),值是统一的名字。
    private struct Options {
        var switches = ["--json": "json", "--help": "help", "-h": "help"]
        var valued: [String: String] = [:]
    }

    private struct Scanned {
        var positionals: [String] = []
        var switches: Set<String> = []
        var values: [String: String] = [:]
        /// "--" 之前出现过单独的 "-"。
        var hasStandaloneDash = false

        var wantsHelp: Bool { switches.contains("help") }
        var wantsJSON: Bool { switches.contains("json") }
    }

    private static func scan(_ tokens: ArraySlice<String>, options: Options) throws -> Scanned {
        var scanned = Scanned()
        var remaining = tokens
        var optionsEnded = false
        while let token = remaining.popFirst() {
            // 单独的 "-" 不是选项;"--" 之后的一切都是正文
            guard !optionsEnded, token.hasPrefix("-"), token != "-" else {
                scanned.positionals.append(token)
                if token == "-", !optionsEnded { scanned.hasStandaloneDash = true }
                continue
            }
            if token == "--" {
                optionsEnded = true
                continue
            }
            let (spelling, attached) = split(token)
            if let name = options.switches[spelling] {
                guard attached == nil else { throw CLIError.usage("\(spelling) doesn't take a value.") }
                scanned.switches.insert(name)
            } else if let name = options.valued[spelling] {
                guard let value = attached ?? remaining.popFirst() else { throw CLIError.usage("\(spelling) needs a value.") }
                scanned.values[name] = value
            } else {
                throw CLIError.usage("Unknown option \(spelling). Put -- before text that starts with a dash.")
            }
        }
        return scanned
    }

    /// `--limit=5` 拆成 ("--limit", "5");只有长选项可以用等号。
    private static func split(_ token: String) -> (spelling: String, attached: String?) {
        guard token.hasPrefix("--"), let equals = token.firstIndex(of: "=") else { return (token, nil) }
        return (String(token[..<equals]), String(token[token.index(after: equals)...]))
    }
}
