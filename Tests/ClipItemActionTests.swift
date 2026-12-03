import Testing

@Suite struct ClipItemActionTests {
    @Test func menuActionsFollowTheContentKind() {
        #expect(ClipItemAction.available(for: .link) == [.openLink])
        #expect(ClipItemAction.available(for: .file) == [.showInFinder])
        for kind in [ClipKind.text, .code, .image] {
            #expect(ClipItemAction.available(for: kind) == [.saveToFile])
        }
        #expect(ClipItemAction.available(for: .color).isEmpty)
    }
}
