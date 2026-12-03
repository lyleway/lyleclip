import os

enum Log {
    private static let logger = Logger(subsystem: "io.github.lyleway.lyleclip", category: "app")

    static func error(_ message: String) {
        logger.error("\(message, privacy: .public)")
    }
}
