import AppKit
import Testing

@MainActor
@Suite struct TextCompositionTests {
    @Test func detectsInputMethodMarkedText() {
        let textView = NSTextView()
        #expect(!textView.isComposingText)

        textView.setMarkedText("ni", selectedRange: NSRange(location: 2, length: 0), replacementRange: NSRange(location: NSNotFound, length: 0))
        #expect(textView.isComposingText)

        textView.unmarkText()
        #expect(!textView.isComposingText)
    }

    @Test func respondersWithoutTextInputAreNeverComposing() {
        #expect(!NSResponder().isComposingText)
    }
}
