import Foundation

/// 把其他剪贴板应用的历史导入 LyleClip。每条记录还原成剪贴板快照,走与实时采集完全相同的构建管线,
/// 因此分类、大小限制与用户的忽略规则一视同仁(密码管理器的内容不会因为导入而回到历史里)。
@MainActor
struct HistoryImporter {
    private static let chunkSize = 25
    /// 导入时新建的列表统一用这个颜色,用户之后可以在列表编辑里改。
    private static let listColor = ListColor.orange

    let store: ClipStore
    let policy: ExclusionPolicy
    var limits = CaptureLimits()
    /// 沿用用户的历史保留设置(0 表示不限):超出的内容不会留在历史里,
    /// 而不是导入之后在下一次复制时被悄悄清掉。属于列表的条目不受限。
    var maxItems = 0
    var retentionDays = 0
    var now = Date.now
    var appName: (String) -> String = { $0 }

    /// 分批写入并在批与批之间让出主线程,大型历史库导入时界面保持响应。
    /// 事务不跨越让出点:否则期间其他代码对同一连接的写入会被卷进这个事务。
    func importHistory(
        from library: any ExternalHistory,
        progress: (_ done: Int, _ total: Int) -> Void = { _, _ in }
    ) async throws -> ImportSummary {
        let headers = try library.headers()
        let lastID = try store.newestClipID()
        var run = Run()
        for start in stride(from: 0, to: headers.count, by: Self.chunkSize) {
            let end = min(start + Self.chunkSize, headers.count)
            try store.batch {
                for header in headers[start..<end] {
                    try importRecord(header, from: library, run: &run)
                }
            }
            progress(end, headers.count)
            await Task.yield()
        }
        // 与实时采集用同一套裁剪规则;"已导入"以裁剪之后真正留下的为准
        try store.trim(maxItems: maxItems, retentionDays: retentionDays, now: now)
        let remaining = Set(try store.clipIDs(after: lastID))
        let kept = run.insertedIDs.intersection(remaining).count
        let trimmed = run.insertedIDs.count - kept
        var summary = run.summary
        summary.imported = kept
        summary.skipped += trimmed
        summary.leftOutByLimits += trimmed
        return summary
    }

    // MARK: - Private

    /// 一次导入过程中累积的状态。
    private struct Run {
        var summary = ImportSummary()
        /// 这次新建的条目。"留下多少"以它为准:导入期间用户自己复制的内容不是导入的。
        var insertedIDs: Set<Int64> = []
        var listIDs: [String: Int64] = [:]
    }

    private func importRecord(_ header: ExternalClipHeader, from library: any ExternalHistory, run: inout Run) throws {
        // 早于保留期限的不必读取内容:导入了也会被立刻清掉
        if retentionDays > 0, header.listName == nil,
           header.copiedAt < now.addingTimeInterval(-Double(retentionDays) * 86_400) {
            run.summary.skipped += 1
            run.summary.leftOutByLimits += 1
            return
        }
        let snapshot = Self.snapshot(of: header, contents: try library.contents(of: header.id), appName: appName)
        guard let draft = ClipBuilder.draft(from: snapshot, policy: policy, limits: limits, now: header.copiedAt) else {
            run.summary.skipped += 1
            return
        }
        let clipID: Int64
        if let inserted = try store.insertIfAbsent(draft) {
            clipID = inserted
            run.insertedIDs.insert(inserted)
            if let title = header.title { try store.setTitle(title, for: inserted) }
        } else {
            run.summary.skipped += 1
            // 已在历史里的条目保持原样,只补上它在原应用里所属的列表
            guard header.listName != nil, let existing = try store.clipID(hash: draft.hash) else { return }
            clipID = existing
        }
        guard let listName = header.listName else { return }
        let listID = try run.listIDs[listName] ?? findOrCreateList(named: listName)
        run.listIDs[listName] = listID
        try store.setMembership(clipID: clipID, listID: listID, isMember: true)
    }

    private func findOrCreateList(named name: String) throws -> Int64 {
        if let existing = try store.lists().first(where: { $0.name == name && !$0.isSmart }) { return existing.id }
        return try store.createList(name: name, color: Self.listColor).id
    }

    // MARK: - Snapshot

    private enum PasteboardType {
        static let utf8Text = "public.utf8-plain-text"
        /// 带 BOM 的 UTF-16。
        static let utf16ExternalText = "public.utf16-external-plain-text"
        /// 无 BOM 的 UTF-16,Maccy 库里实际出现的是小端(Qt 等应用写入)。
        static let utf16Text = "public.utf16-plain-text"
        static let rtf = "public.rtf"
        static let html = "public.html"
        static let fileURL = "public.file-url"
    }

    /// 把一条记录的各格式数据还原成与实时采集一致的剪贴板快照。
    static func snapshot(
        of header: ExternalClipHeader,
        contents: [ExternalClipContent],
        appName: (String) -> String
    ) -> PasteboardSnapshot {
        var snapshot = PasteboardSnapshot(
            types: contents.map(\.type),
            sourceBundleID: header.bundleID,
            sourceName: header.bundleID.map(appName)
        )
        let data = { (type: String) in contents.first { $0.type == type && !$0.data.isEmpty }?.data }
        snapshot.string = data(PasteboardType.utf8Text).flatMap { String(data: $0, encoding: .utf8) }
            ?? data(PasteboardType.utf16ExternalText).flatMap { String(data: $0, encoding: .utf16) }
            ?? data(PasteboardType.utf16Text).flatMap { String(data: $0, encoding: .utf16LittleEndian) }
        snapshot.rtf = data(PasteboardType.rtf)
        snapshot.html = data(PasteboardType.html)
        // 与 PasteboardReader 一致,只取 ImageFormat 里的格式;其他图片格式 LyleClip 无法原样写回,不导入
        let image = ImageFormat.firstAvailable(from: data)
        (snapshot.imageData, snapshot.imageExtension) = (image?.data, image?.format.fileExtension)
        snapshot.fileURLs = contents.filter { $0.type == PasteboardType.fileURL }.compactMap {
            String(data: $0.data, encoding: .utf8).flatMap(URL.init(string:)).flatMap { $0.isFileURL ? $0 : nil }
        }
        return snapshot
    }
}
