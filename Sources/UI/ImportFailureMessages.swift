import SwiftUI

/// 导入失败时给用户看的原因。设置页和欢迎页共用,措辞只在这里维护。
enum ImportFailureMessages {
    static func backup(_ failure: DataTransferModel.Failure) -> LocalizedStringKey {
        switch failure {
        case .wrongFormat: "This is not a LyleClip backup."
        case .unreadable: "Couldn't read the backup file."
        case .newerVersion: "This backup was made by a newer version of LyleClip. Update LyleClip and try again."
        case .other: "The import failed."
        }
    }

    static func pasteNow(_ failure: DataTransferModel.Failure) -> LocalizedStringKey {
        switch failure {
        case .wrongFormat: "This is not a PasteNow history file."
        case .unreadable, .newerVersion: "Couldn't read PasteNow's history. Allow access if macOS asks, and quit PasteNow first."
        case .other: "The import failed."
        }
    }

    static func maccy(_ failure: DataTransferModel.Failure) -> LocalizedStringKey {
        switch failure {
        case .wrongFormat: "This is not a Maccy history file."
        case .unreadable, .newerVersion: "Couldn't read Maccy's history. Allow access if macOS asks, and quit Maccy first."
        case .other: "The import failed."
        }
    }
}
