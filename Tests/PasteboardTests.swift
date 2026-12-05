import AppKit
import Foundation
import Testing

@MainActor
@Suite struct PasteboardTests {
    private func readSnapshot(_ pasteboard: NSPasteboard) -> PasteboardSnapshot? {
        PasteboardReader(pasteboard: pasteboard).snapshot(sourceBundleID: "com.example.source", sourceName: "Source")
    }

    private func savedItem(_ store: ClipStore, _ draft: ClipDraft) throws -> ClipItem {
        try #require(try store.item(id: store.save(draft)))
    }

    private func temporaryFile(named name: String) throws -> URL {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("\(UUID().uuidString)-\(name)")
        try Data("x".utf8).write(to: url)
        return url
    }

    private func fileNames(on pasteboard: NSPasteboard) -> [String]? {
        let urls = pasteboard.readObjects(forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true]) as? [URL]
        return urls?.map(\.lastPathComponent)
    }

    // MARK: - Reader

    @Test func readerCapturesTextWithRichFormatsAndSource() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.replace(with: "Hello")
        pasteboard.setData(makeRTFData("Hello"), forType: .rtf)

        let snapshot = try #require(readSnapshot(pasteboard))
        #expect(snapshot.string == "Hello")
        #expect(snapshot.rtf != nil)
        #expect(snapshot.sourceBundleID == "com.example.source")
        #expect(snapshot.types.contains(NSPasteboard.PasteboardType.string.rawValue))
    }

    @Test func readerSkipsContentWrittenByThisApp() {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.replace(with: "pasted by LyleClip", extraTypes: [PasteboardReader.internalMarker])
        #expect(readSnapshot(pasteboard) == nil)
    }

    @Test func readerReadsImagesOnlyWhenThereIsNoText() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let png = makePNGData()

        pasteboard.clearContents()
        pasteboard.setData(png, forType: .png)
        let imageOnly = try #require(readSnapshot(pasteboard))
        #expect(imageOnly.imageData == png)
        #expect(imageOnly.imageExtension == "png")

        // 表格、网页会同时提供文本与渲染图:文本才是用户想要的,不必再读大图
        pasteboard.setString("cell text", forType: .string)
        let withText = try #require(readSnapshot(pasteboard))
        #expect(withText.imageData == nil)
    }

    @Test func readerCapturesImagesThatOnlyComeAsJPEG() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let jpeg = makeJPEGData()

        pasteboard.clearContents()
        pasteboard.setData(jpeg, forType: NSPasteboard.PasteboardType(ImageFormat.jpeg.typeIdentifier))
        let jpegOnly = try #require(readSnapshot(pasteboard))
        // 系统会替 JPEG 自动转换出一份大得多的 TIFF,存的必须是来源提供的原始 JPEG
        #expect(jpegOnly.imageData == jpeg)
        #expect(jpegOnly.imageExtension == "jpg")

        pasteboard.setData(makePNGData(), forType: .png)
        #expect(try #require(readSnapshot(pasteboard)).imageExtension == "png", "来源同时提供 PNG 时取 PNG")
    }

    @Test func readerReportsCopiedFiles() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let file = try temporaryFile(named: "report.pdf")
        defer { try? FileManager.default.removeItem(at: file) }

        pasteboard.clearContents()
        pasteboard.writeObjects([file as NSURL])
        let snapshot = try #require(readSnapshot(pasteboard))
        #expect(snapshot.fileURLs.map(\.lastPathComponent) == [file.lastPathComponent])
        #expect(snapshot.imageData == nil)
    }

    // MARK: - Writer

    @Test func writerHonoursPasteModeForRichText() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        var draft = makeDraft("Rich text")
        draft.rtf = makeRTFData("Rich text")
        let item = try savedItem(store, draft)
        let writer = PasteboardWriter(pasteboard: pasteboard, store: store)

        try writer.write([item], mode: .original)
        #expect(pasteboard.string(forType: .string) == "Rich text")
        #expect(pasteboard.data(forType: .rtf) != nil)
        #expect(pasteboard.types?.contains(PasteboardReader.internalMarker) == true)

        try writer.write([item], mode: .plainText)
        #expect(pasteboard.string(forType: .string) == "Rich text")
        #expect(pasteboard.data(forType: .rtf) == nil)
        #expect(pasteboard.types?.contains(PasteboardReader.internalMarker) == true)
    }

    @Test func writerPutsFreeTextOnThePasteboardAsPlainTextWithTheInternalMarker() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.setString("what was there before", forType: .string)

        PasteboardWriter(pasteboard: pasteboard, store: try makeStore()).write(text: "https://example.com\nsecond line")

        #expect(pasteboard.string(forType: .string) == "https://example.com\nsecond line")
        #expect(pasteboard.types?.contains(PasteboardReader.internalMarker) == true, "采集端据此跳过,复制出来的文字不会再存成一条记录")
        #expect(readSnapshot(pasteboard) == nil)
    }

    @Test func writerRestoresImages() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let png = makePNGData(red: 0.5)
        var draft = makeDraft("", kind: .image)
        draft.hash = ClipBuilder.hash(kind: .image, content: "image-fixture")
        draft.imageData = png
        draft.imageExtension = "png"
        let item = try savedItem(store, draft)

        try PasteboardWriter(pasteboard: pasteboard, store: store).write([item], mode: .original)
        #expect(pasteboard.data(forType: .png) == png)
        #expect(pasteboard.types?.contains(PasteboardReader.internalMarker) == true)
    }

    @Test func writerRestoresJPEGImagesAsJPEG() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let jpeg = makeJPEGData()
        var draft = makeDraft("", kind: .image)
        draft.hash = ClipBuilder.hash(kind: .image, content: "jpeg-fixture")
        draft.imageData = jpeg
        draft.imageExtension = ImageFormat.jpeg.fileExtension
        let item = try savedItem(store, draft)

        try PasteboardWriter(pasteboard: pasteboard, store: store).write([item], mode: .original)
        #expect(pasteboard.data(forType: NSPasteboard.PasteboardType(ImageFormat.jpeg.typeIdentifier)) == jpeg)
        #expect(pasteboard.data(forType: .png) == nil, "写回的是原来的格式,不会悄悄转成 PNG")
    }

    @Test func writerRestoresFileReferences() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let first = try temporaryFile(named: "a.txt")
        let second = try temporaryFile(named: "b.txt")
        defer { [first, second].forEach { try? FileManager.default.removeItem(at: $0) } }
        let item = try savedItem(store, makeDraft("\(first.path)\n\(second.path)", kind: .file))

        try PasteboardWriter(pasteboard: pasteboard, store: store).write([item], mode: .original)
        // 写入端带了内部标记,采集端会跳过;这里直接读取剪贴板验证文件引用
        #expect(readSnapshot(pasteboard) == nil)
        #expect(fileNames(on: pasteboard) == [first.lastPathComponent, second.lastPathComponent])
    }

    // MARK: - Writer:多条

    @Test func writerJoinsSeveralTextsWithTheChosenListMarker() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let items = [try savedItem(store, makeDraft("one")), try savedItem(store, makeDraft("two\nlines"))]
        let writer = PasteboardWriter(pasteboard: pasteboard, store: store)

        try writer.write(items, mode: .list(.numbered))
        #expect(pasteboard.string(forType: .string) == "1. one\n2. two\n   lines")
        #expect(readSnapshot(pasteboard) == nil, "写入端的标记必须在整批内容上生效")

        try writer.write(items, mode: .original)
        #expect(pasteboard.string(forType: .string) == "one\ntwo\nlines")
    }

    @Test func writerKeepsRichFormatsOnlyForASingleItem() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        var first = makeDraft("first")
        first.rtf = makeRTFData("first")
        var second = makeDraft("second")
        second.rtf = makeRTFData("second")
        let items = [try savedItem(store, first), try savedItem(store, second)]

        try PasteboardWriter(pasteboard: pasteboard, store: store).write(items, mode: .original)
        #expect(pasteboard.string(forType: .string) == "first\nsecond")
        #expect(pasteboard.data(forType: .rtf) == nil, "合并后的文本不能带着其中一条的富文本格式")
    }

    @Test func writerPutsFilesAndImagesNextToTheText() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        let file = try temporaryFile(named: "mixed.txt")
        defer { try? FileManager.default.removeItem(at: file) }
        let png = makePNGData(red: 0.25)
        var imageDraft = makeDraft("", kind: .image)
        imageDraft.hash = ClipBuilder.hash(kind: .image, content: "mixed-image")
        imageDraft.imageData = png
        imageDraft.imageExtension = "png"
        let items = [
            try savedItem(store, imageDraft),
            try savedItem(store, makeDraft(file.path, kind: .file)),
            try savedItem(store, makeDraft("some text")),
        ]

        try PasteboardWriter(pasteboard: pasteboard, store: store).write(items, mode: .plainText)
        #expect(pasteboard.string(forType: .string) == "some text")
        #expect(fileNames(on: pasteboard) == [file.lastPathComponent])
        let embeddedImages = pasteboard.pasteboardItems?.compactMap { $0.data(forType: .png) }
        #expect(embeddedImages == [png])
        #expect(readSnapshot(pasteboard) == nil, "混合内容同样带有写入端标记")
    }

    @Test func writerLeavesTheClipboardUntouchedWhenContentCannotBeRead() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        var imageDraft = makeDraft("", kind: .image)
        imageDraft.hash = ClipBuilder.hash(kind: .image, content: "vanishing-image")
        imageDraft.imageData = makePNGData()
        imageDraft.imageExtension = "png"
        let image = try savedItem(store, imageDraft)
        let text = try savedItem(store, makeDraft("text"))
        let imageFile = try #require(store.imageURL(for: image))
        try FileManager.default.removeItem(at: imageFile)
        pasteboard.replace(with: "the user's clipboard")

        #expect(throws: (any Error).self) {
            try PasteboardWriter(pasteboard: pasteboard, store: store).write([text, image], mode: .original)
        }
        #expect(pasteboard.string(forType: .string) == "the user's clipboard")
    }

    @Test func writerIgnoresAnEmptyBatch() throws {
        let store = try makeStore()
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.replace(with: "keep me")

        try PasteboardWriter(pasteboard: pasteboard, store: store).write([], mode: .original)
        #expect(pasteboard.string(forType: .string) == "keep me")
    }

    // MARK: - Inspector

    @Test func inspectorListsEveryTypeWithPreviewAndImages() throws {
        let pasteboard = makePasteboard()
        defer { pasteboard.releaseGlobally() }
        pasteboard.replace(with: "inspect me")
        pasteboard.setData(makePNGData(), forType: .png)

        let entries = PasteboardInspector(pasteboard: pasteboard).entries()
        let text = try #require(entries.first { $0.type == NSPasteboard.PasteboardType.string.rawValue })
        #expect(text.preview == "inspect me")
        #expect(text.byteCount == "inspect me".utf8.count)
        let image = try #require(entries.first { $0.type == NSPasteboard.PasteboardType.png.rawValue })
        #expect(image.image != nil)
        #expect(image.preview == nil)
    }
}
