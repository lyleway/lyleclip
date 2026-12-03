import Foundation
import Testing

@MainActor
@Suite struct DataTransferModelTests {
    private struct Unexpected: Error {}

    @Test func successfulImportShowsTheSummary() async {
        var seen: [DataTransferModel.State] = []
        var model: DataTransferModel?
        model = DataTransferModel { progress in
            progress(1, 4)
            if let state = model?.state { seen.append(state) }
            progress(4, 4)
            if let state = model?.state { seen.append(state) }
            return .imported(ImportSummary(imported: 4, skipped: 1))
        }

        await model?.start()
        #expect(seen == [.running(done: 1, total: 4), .running(done: 4, total: 4)])
        #expect(model?.state == .finished(.imported(ImportSummary(imported: 4, skipped: 1))))
        #expect(model?.isRunning == false)
    }

    @Test func exportReportsHowManyItemsWereWritten() async {
        let model = DataTransferModel { _ in .exported(items: 12) }
        await model.start()
        #expect(model.state == .finished(.exported(items: 12)))
    }

    @Test func cancellingTheFilePickerKeepsTheEarlierResult() async {
        var answers: [DataTransferModel.Outcome?] = [.imported(ImportSummary(imported: 2, skipped: 0)), nil]
        let model = DataTransferModel { _ in answers.removeFirst() }

        await model.start()
        await model.start()
        #expect(model.state == .finished(.imported(ImportSummary(imported: 2, skipped: 0))))
    }

    @Test func cancellingTheFirstTimeLeavesTheModelIdle() async {
        let model = DataTransferModel { _ in nil }
        await model.start()
        #expect(model.state == .idle)
    }

    @Test func failuresAreTranslatedForTheUser() async {
        var errors: [Error] = [
            DataTransferError.wrongFormat, DataTransferError.unreadable, DataTransferError.newerVersion, Unexpected(),
        ]
        let model = DataTransferModel { _ in throw errors.removeFirst() }

        await model.start()
        #expect(model.state == .failed(.wrongFormat))
        await model.start()
        #expect(model.state == .failed(.unreadable))
        await model.start()
        #expect(model.state == .failed(.newerVersion))
        await model.start()
        #expect(model.state == .failed(.other))
    }

    @Test func aSecondStartWhileRunningIsIgnored() async {
        var calls = 0
        var model: DataTransferModel?
        model = DataTransferModel { _ in
            calls += 1
            await model?.start()
            return .imported(ImportSummary(imported: 1, skipped: 0))
        }

        await model?.start()
        #expect(calls == 1)
    }
}
