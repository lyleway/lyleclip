import AppKit
import Foundation

/// 面板截图用的样例数据:链接、文本、代码、颜色、图片、邮件文本各一条。
@MainActor
func makeSampleModel(style: ListStyle = .cards, selectFirst: Bool = false) throws -> PanelViewModel {
    let store = try makeStore()
    let calendar = Calendar.current
    func today(_ hour: Int, _ minute: Int) -> Date {
        calendar.date(bySettingHour: hour, minute: minute, second: 0, of: .now)!
    }
    func daysAgo(_ days: Int, hour: Int = 10) -> Date {
        let day = calendar.date(byAdding: .day, value: -days, to: .now)!
        return calendar.date(bySettingHour: hour, minute: 0, second: 0, of: day)!
    }

    var ids: [Int64] = []
    func add(_ content: String, source: String, date: Date) throws {
        ids.append(try store.save(makeDraft(content, source: source, date: date)))
    }
    try add("https://example.com/docs/getting-started", source: "com.apple.Safari", date: today(14, 43))
    try add("Let's ship the beta on Friday and collect feedback over the weekend.", source: "com.apple.Notes", date: today(14, 36))
    try add("def hello_world():\n    print(\"Hello, World!\")", source: "com.apple.Safari", date: today(14, 34))
    try add("#5F2EEA", source: "com.apple.dt.Xcode", date: daysAgo(3))
    ids.append(try store.save(ClipDraft(
        kind: .image, content: "", hash: "sample-image", sourceBundleID: "com.apple.Preview",
        imageData: samplePNG(), imageExtension: "png", date: daysAgo(3, hour: 9)
    )))
    try add("Thanks for reaching out! I'll get back to you within one business day.", source: "com.apple.mail", date: daysAgo(5))
    try store.setTitle("Release plan", for: ids[1])

    let settings = SettingsStore(defaults: makeIsolatedDefaults())
    settings.settings.listStyle = style

    let favorites = try store.createList(name: "Favorites", color: .blue)
    try store.createList(name: "Code", color: .purple)
    try store.createList(name: "Replies", color: .cyan)
    for id in ids { try store.setMembership(clipID: id, listID: favorites.id, isMember: true) }

    // 预热缩略图缓存:离屏渲染不等待异步加载
    for item in try store.items(matching: ItemQuery()) where item.kind == .image {
        guard let url = store.imageURL(for: item) else { continue }
        IconCache.thumbnail(at: url, fitting: ThumbnailView.box)
        IconCache.thumbnail(at: url, fitting: PreviewDetailView.imageBox)
    }

    let model = PanelViewModel(store: store, settings: settings)
    model.showScope(.list(favorites))
    model.selectedID = selectFirst ? ids.first : nil
    return model
}

/// 大量纯文本条目("item 0" 最旧 … "item N-1" 最新),用于分页与滚动测试。
@MainActor
func makeBulkModel(count: Int) throws -> PanelViewModel {
    let store = try makeStore()
    let base = Date(timeIntervalSince1970: 1_700_000_000)
    try store.db.transaction {
        for index in 0..<count { try store.save(makeDraft("item \(index)", date: base + Double(index))) }
    }
    return PanelViewModel(store: store, settings: SettingsStore(defaults: makeIsolatedDefaults()))
}

private func samplePNG() -> Data {
    let image = NSImage(size: NSSize(width: 320, height: 200), flipped: false) { rect in
        NSGradient(colors: [.systemTeal, .systemIndigo])?.draw(in: rect, angle: 35)
        NSColor.white.withAlphaComponent(0.9).setFill()
        NSBezierPath(ovalIn: NSRect(x: 214, y: 112, width: 58, height: 58)).fill()
        return true
    }
    let tiff = image.tiffRepresentation!
    return NSBitmapImageRep(data: tiff)!.representation(using: .png, properties: [:])!
}
