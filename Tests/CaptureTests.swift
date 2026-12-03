import Foundation
import Testing

@Suite struct CaptureTests {
    private let defaultPolicy = ExclusionPolicy(rules: ExclusionRules())

    // MARK: ExclusionPolicy

    @Test func ignoresPasswordManagersByDefault() {
        #expect(defaultPolicy.shouldIgnore(sourceBundleID: "com.1password.1password", types: [], text: "x"))
        #expect(defaultPolicy.shouldIgnore(sourceBundleID: "org.keepassxc.keepassxc", types: [], text: "x"))
        #expect(!defaultPolicy.shouldIgnore(sourceBundleID: "com.apple.Safari", types: [], text: "x"))
    }

    @Test func ignoresConcealedAndTransientPasteboardTypes() {
        #expect(defaultPolicy.shouldIgnore(sourceBundleID: nil, types: ["public.utf8-plain-text", "org.nspasteboard.ConcealedType"], text: nil))
        #expect(defaultPolicy.shouldIgnore(sourceBundleID: nil, types: ["org.nspasteboard.TransientType"], text: nil))
        #expect(!defaultPolicy.shouldIgnore(sourceBundleID: nil, types: ["public.utf8-plain-text"], text: nil))
    }

    @Test func otherDeviceContentIsCapturedUnlessTheRuleIsOn() {
        let remoteTypes = ["public.utf8-plain-text", "com.apple.is-remote-clipboard"]
        #expect(!defaultPolicy.shouldIgnore(sourceBundleID: nil, types: remoteTypes, text: "from my iPhone"))

        var rules = ExclusionRules()
        rules.ignoresOtherDevices = true
        let policy = ExclusionPolicy(rules: rules)
        #expect(policy.shouldIgnore(sourceBundleID: nil, types: remoteTypes, text: "from my iPhone"))
        #expect(!policy.shouldIgnore(sourceBundleID: nil, types: ["public.utf8-plain-text"], text: "from this Mac"))
    }

    @Test func ignoresTextMatchingRegex() {
        var rules = ExclusionRules()
        rules.regexPatterns = [#"^sk-[A-Za-z0-9]{8,}$"#, "(unterminated"]
        let policy = ExclusionPolicy(rules: rules)
        #expect(policy.shouldIgnore(sourceBundleID: nil, types: [], text: "sk-abcdefgh1234"))
        #expect(!policy.shouldIgnore(sourceBundleID: nil, types: [], text: "hello"))
    }

    @Test func validatesRegexSyntax() {
        #expect(ExclusionPolicy.isValidPattern("^a+$"))
        #expect(!ExclusionPolicy.isValidPattern("(unterminated"))
    }

    // MARK: ClipBuilder

    @Test func buildsClassifiedTextDraft() throws {
        let snapshot = PasteboardSnapshot(string: "https://example.com", sourceBundleID: "com.apple.Safari", sourceName: "Safari")
        let draft = try #require(ClipBuilder.draft(from: snapshot, policy: defaultPolicy))
        #expect(draft.kind == .link)
        #expect(draft.content == "https://example.com")
        #expect(draft.sourceName == "Safari")
    }

    @Test func handWrittenTextIsClassifiedAndSizeLimitedButNeverFilteredByRules() throws {
        let link = try #require(ClipBuilder.draft(text: "https://example.com"))
        #expect(link.kind == .link)
        #expect(link.sourceBundleID == nil)
        #expect(link.hash == ClipBuilder.hash(kind: .link, content: "https://example.com"))

        // 手写内容里恰好出现被忽略规则命中的字样也要保存:规则只用于过滤"别处复制来的"内容
        #expect(ClipBuilder.draft(text: "sk-abcdefgh1234") != nil)
        #expect(ClipBuilder.draft(text: " \n\t ") == nil)
        #expect(ClipBuilder.draft(text: "too long", limits: CaptureLimits(maxTextBytes: 4)) == nil)
    }

    @Test func hashIsStableAndSensitiveToKindAndContent() {
        #expect(ClipBuilder.hash(kind: .text, content: "a") == ClipBuilder.hash(kind: .text, content: "a"))
        #expect(ClipBuilder.hash(kind: .text, content: "a") != ClipBuilder.hash(kind: .text, content: "b"))
        #expect(ClipBuilder.hash(kind: .text, content: "a") != ClipBuilder.hash(kind: .code, content: "a"))
    }

    @Test func filesBeatTextAndTextBeatsImage() throws {
        let files = PasteboardSnapshot(
            string: "report.pdf",
            imageData: Data([1]),
            fileURLs: [URL(fileURLWithPath: "/tmp/a.pdf"), URL(fileURLWithPath: "/tmp/b.png")]
        )
        let fileDraft = try #require(ClipBuilder.draft(from: files, policy: defaultPolicy))
        #expect(fileDraft.kind == .file)
        #expect(fileDraft.content == "/tmp/a.pdf\n/tmp/b.png")

        let mixed = PasteboardSnapshot(string: "cell value", imageData: Data([1, 2, 3]))
        #expect(try #require(ClipBuilder.draft(from: mixed, policy: defaultPolicy)).kind == .text)
    }

    @Test func buildsImageDraftWhenThereIsNoText() throws {
        let snapshot = PasteboardSnapshot(imageData: Data([1, 2, 3]), imageExtension: "tiff")
        let draft = try #require(ClipBuilder.draft(from: snapshot, policy: defaultPolicy))
        #expect(draft.kind == .image)
        #expect(draft.imageExtension == "tiff")
        #expect(draft.imageData == Data([1, 2, 3]))
    }

    @Test func rejectsEmptyExcludedAndOversizedContent() {
        #expect(ClipBuilder.draft(from: PasteboardSnapshot(string: " \n\t "), policy: defaultPolicy) == nil)
        #expect(ClipBuilder.draft(from: PasteboardSnapshot(), policy: defaultPolicy) == nil)
        #expect(ClipBuilder.draft(from: PasteboardSnapshot(string: "x", sourceBundleID: "com.1password.1password"), policy: defaultPolicy) == nil)

        let limits = CaptureLimits(maxTextBytes: 4, maxImageBytes: 2, maxRichBytes: 1)
        #expect(ClipBuilder.draft(from: PasteboardSnapshot(string: "too long"), policy: defaultPolicy, limits: limits) == nil)
        #expect(ClipBuilder.draft(from: PasteboardSnapshot(imageData: Data([1, 2, 3])), policy: defaultPolicy, limits: limits) == nil)
    }

    @Test func dropsOversizedRichPayloadButKeepsText() throws {
        let limits = CaptureLimits(maxTextBytes: 100, maxImageBytes: 100, maxRichBytes: 2)
        let snapshot = PasteboardSnapshot(string: "hi", rtf: Data([1, 2, 3]), html: Data([1]))
        let draft = try #require(ClipBuilder.draft(from: snapshot, policy: defaultPolicy, limits: limits))
        #expect(draft.rtf == nil)
        #expect(draft.html == Data([1]))
    }
}
