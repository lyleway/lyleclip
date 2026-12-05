import Foundation

/// 一次命令的结果:要写到标准输出与标准错误的内容,以及退出码。
struct CLIResult: Equatable {
    var output = ""
    var errorOutput = ""
    var exitCode: Int32 = 0
}

/// 执行命令行命令。它自己不碰进程的输入输出,只返回要输出的内容与退出码,每个命令因此都能脱离终端测试。
@MainActor
struct CLIRunner {
    /// 库按需打开:帮助、版本与用法错误不该碰数据库。
    var openStore: () throws -> ClipStore
    /// 应用里的设置,只在要裁剪历史或决定是否提到最前时才读取。
    var settings: () -> AppSettings
    /// 读标准输入,读够 `limit` 字节就停(超出的部分不必读);标准输入是终端时返回 nil。
    var readInput: (_ limit: Int) throws -> Data?
    var copyToPasteboard: (ClipItem, ClipStore) throws -> Void
    var version: String
    var limits = CaptureLimits()
    var now = Date.now
    var timeZone = TimeZone.current

    func run(_ arguments: [String]) -> CLIResult {
        do {
            return try execute(try CLIParser.parse(arguments))
        } catch {
            return failure(Self.cliError(for: error), json: CLIParser.wantsJSON(arguments))
        }
    }

    /// 以访客身份打开应用的库(见 `ClipStore.Access`),打不开时说明该怎么办。
    static func openSharedStore(in directory: URL) throws -> ClipStore {
        guard FileManager.default.fileExists(atPath: directory.appendingPathComponent("clips.sqlite").path) else {
            throw CLIError.databaseUnavailable("No LyleClip history found. Open LyleClip once, then try again.")
        }
        do {
            return try ClipStore.open(directory: directory, access: .guest)
        } catch let mismatch as ClipStore.SchemaMismatch {
            throw CLIError.databaseUnavailable(
                mismatch.isNewerThanThisVersion
                    ? "The history was saved by a newer version of LyleClip. Update LyleClip, then try again."
                    : "The history needs to be upgraded. Open LyleClip once, then try again."
            )
        } catch {
            throw Self.cliError(for: error, whenOpening: true)
        }
    }

    /// 内部错误换成给用户看的说明:数据库的语句与错误码不是用户该读的东西。
    /// `whenOpening` 为真时,打不开库一律算"历史不可用"。
    static func cliError(for error: Error, whenOpening: Bool = false) -> CLIError {
        switch error {
        case let error as CLIError:
            return error
        case let error as SQLiteError where error.isBusy:
            return .databaseUnavailable("LyleClip is busy with the history. Try again in a moment.")
        default:
            let reason = (error as? SQLiteError)?.message ?? "\(error)"
            return whenOpening
                ? .databaseUnavailable("The history can't be opened: \(reason).")
                : .failed("Something went wrong: \(reason).")
        }
    }

    // MARK: - 命令

    private func execute(_ invocation: CLIInvocation) throws -> CLIResult {
        switch invocation.command {
        case .help: CLIResult(output: CLIHelp.text)
        case .version: CLIResult(output: "lyleclip \(version)\n")
        case .search(let search): try runSearch(search, json: invocation.json)
        case .get(let target): try runGet(target, json: invocation.json)
        case .add(let text): try runAdd(text, json: invocation.json)
        case .copy(let id): try runCopy(id, json: invocation.json)
        }
    }

    private func runSearch(_ search: CLISearch, json: Bool) throws -> CLIResult {
        let store = try openStore()
        let query = ItemQuery(
            search: search.query, kind: search.kind, since: search.within.map { now.addingTimeInterval(-$0) }, limit: search.limit
        )
        let clips = try store.items(matching: query, now: now).map { try summary(of: $0, in: store) }
        let total = try store.count(matching: query, now: now)
        if json { return CLIResult(output: CLIRender.json(CLISearchPayload(total: total, items: clips))) }
        // 提示走标准错误:管道里的下一个程序只看到结果行
        let truncated = total > clips.count ? "Showing \(clips.count) of \(total). Use --limit to see more.\n" : ""
        return CLIResult(output: CLIRender.lines(clips, timeZone: timeZone), errorOutput: truncated)
    }

    private func runGet(_ target: CLIGetTarget, json: Bool) throws -> CLIResult {
        let store = try openStore()
        let item: ClipItem?
        switch target {
        case .id(let id): item = try store.item(id: id)
        case .latest: item = try store.items(matching: ItemQuery(limit: 1), now: now).first
        }
        guard let item else { throw CLIError.notFound(Self.missing(target)) }
        let clip = try detail(of: item, in: store)
        if json { return CLIResult(output: CLIRender.json(clip)) }
        // 图片没有文字形式的"内容",给出文件路径,和 `copy` 配合使用
        guard item.kind != .image else {
            guard let path = clip.imagePath else { throw CLIError.failed("The image of clip \(item.id) is unavailable.") }
            return CLIResult(output: path + "\n")
        }
        return CLIResult(output: clip.content ?? "")
    }

    private func runAdd(_ argument: String?, json: Bool) throws -> CLIResult {
        let text = try inputText(argument)
        guard let draft = ClipBuilder.draft(text: text, limits: limits, now: now) else {
            throw CLIError.invalidInput(
                text.allSatisfy(\.isWhitespace)
                    ? "Nothing to add: the text is empty."
                    : tooLarge
            )
        }
        let store = try openStore()
        let history = settings()
        // 查重、写入与裁剪放进同一个事务:与应用同时写同一份内容时,不会各插一条
        let id = try store.batch {
            let id = try store.save(draft)
            try store.trim(maxItems: history.maxItems, retentionDays: history.retentionDays, now: now)
            return id
        }
        guard json else { return CLIResult(output: "\(id)\n") }
        guard let item = try store.item(id: id) else { throw CLIError.failed("The clip was saved but can't be read back.") }
        return CLIResult(output: CLIRender.json(try summary(of: item, in: store)))
    }

    private func runCopy(_ id: Int64, json: Bool) throws -> CLIResult {
        let store = try openStore()
        guard let item = try store.item(id: id) else { throw CLIError.notFound(Self.missing(.id(id))) }
        do {
            try copyToPasteboard(item, store)
        } catch {
            Log.error("cli copy failed: \(error)")
            throw CLIError.failed("Couldn't put clip \(id) on the clipboard.")
        }
        // 提到最前只是整理历史,失败不能连累已经写好的剪贴板
        if settings().moveToTopAfterPasting { try? store.touch(ids: [id], at: now) }
        guard json else { return CLIResult() }
        return CLIResult(output: CLIRender.json(try summary(of: try store.item(id: id) ?? item, in: store)))
    }

    // MARK: - 取数

    /// 正文来自参数,或标准输入。
    private func inputText(_ argument: String?) throws -> String {
        if let argument { return argument }
        guard let data = try readInput(limits.maxTextBytes + 1) else {
            throw CLIError.usage("Nothing to add. Give the text as an argument, or pipe it in: echo hello | lyleclip add")
        }
        guard data.count <= limits.maxTextBytes else {
            throw CLIError.invalidInput(tooLarge)
        }
        guard let text = String(data: data, encoding: .utf8) else { throw CLIError.invalidInput("The input is not valid UTF-8 text.") }
        return text
    }

    private var tooLarge: String {
        let limit = limits.maxTextBytes % 1_000_000 == 0 ? "\(limits.maxTextBytes / 1_000_000) MB" : "\(limits.maxTextBytes) bytes"
        return "The text is too large to save (the limit is \(limit))."
    }

    /// 列表用的一条:摘要有长度上限。
    private func summary(of item: ClipItem, in store: ClipStore) throws -> CLIClip {
        var clip = CLIClip(item: item, imagePath: store.imageURL(for: item)?.path)
        let text = item.kind == .image ? try store.recognizedText(of: item.id) ?? "" : item.preview
        clip.preview = CLIRender.preview(text)
        return clip
    }

    /// `get` 用的一条:完整内容;图片给识别出的文字。
    private func detail(of item: ClipItem, in store: ClipStore) throws -> CLIClip {
        var clip = CLIClip(item: item, imagePath: store.imageURL(for: item)?.path)
        if item.kind == .image {
            clip.recognizedText = try store.recognizedText(of: item.id)
        } else {
            clip.content = try store.fullContent(of: item.id)
        }
        return clip
    }

    private static func missing(_ target: CLIGetTarget) -> String {
        switch target {
        case .id(let id): "No clip with id \(id)."
        case .latest: "The history is empty."
        }
    }

    private func failure(_ error: CLIError, json: Bool) -> CLIResult {
        CLIResult(errorOutput: json ? CLIRender.json(CLIErrorPayload(error)) : CLIRender.errorLine(error), exitCode: error.exitCode)
    }
}
