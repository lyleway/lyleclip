import Foundation
import Testing

@MainActor
@Suite struct ImageFormatTests {
    private func snapshot(of contents: [String: Data]) -> PasteboardSnapshot {
        let header = ExternalClipHeader(id: 1, copiedAt: .now, bundleID: nil, title: nil, listName: nil)
        return HistoryImporter.snapshot(
            of: header, contents: contents.map { ExternalClipContent(type: $0.key, data: $0.value) }, appName: { $0 }
        )
    }

    @Test func eachFormatIsRecognisedFromItsFileExtension() {
        for format in ImageFormat.allCases {
            #expect(ImageFormat(fileExtension: format.fileExtension) == format)
            #expect(ImageFormat(fileExtension: format.fileExtension.uppercased()) == format)
        }
        #expect(ImageFormat(fileExtension: "gif") == nil)
    }

    @Test func theSystemsTIFFConversionIsTheLastResort() {
        #expect(ImageFormat.allCases == [.png, .jpeg, .tiff])
    }

    @Test func emptyDataDoesNotCountAsAnAvailableFormat() throws {
        let tiff = Data([1, 2, 3])
        let chosen = try #require(ImageFormat.firstAvailable { type in
            switch type {
            case ImageFormat.png.typeIdentifier: Data()
            case ImageFormat.tiff.typeIdentifier: tiff
            default: nil
            }
        })
        #expect(chosen.format == .tiff)
        #expect(chosen.data == tiff)
    }

    @Test func importedRecordsKeepTheOriginalJPEGInsteadOfALargerTIFF() {
        let jpeg = makeJPEGData()
        let only = snapshot(of: ["public.jpeg": jpeg])
        #expect(only.imageData == jpeg)
        #expect(only.imageExtension == "jpg")

        let withTIFF = snapshot(of: ["public.tiff": Data([1, 2, 3]), "public.jpeg": jpeg])
        #expect(withTIFF.imageData == jpeg)

        let png = makePNGData()
        let withPNG = snapshot(of: ["public.jpeg": jpeg, "public.png": png])
        #expect(withPNG.imageData == png)
        #expect(withPNG.imageExtension == "png")
    }

    @Test func formatsThatCannotBeWrittenBackAreNotCaptured() {
        #expect(snapshot(of: ["public.heic": Data([1, 2, 3])]).imageData == nil)
    }

    @Test func aJPEGImageIsStoredAndServedInItsOwnFormat() throws {
        let store = try makeStore()
        let jpeg = makeJPEGData()
        let id = try store.save(ClipDraft(kind: .image, content: "", hash: "jpeg-hash", imageData: jpeg, imageExtension: "jpg"))

        let item = try #require(try store.item(id: id))
        let url = try #require(store.imageURL(for: item))
        #expect(url.pathExtension == "jpg")
        #expect(try Data(contentsOf: url) == jpeg)
    }
}
