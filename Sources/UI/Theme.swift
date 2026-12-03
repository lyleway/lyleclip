import SwiftUI

enum Theme {
    static let panelWidth: CGFloat = 300
    static let panelCornerRadius: CGFloat = 14
    static let cardCornerRadius: CGFloat = 12
    static let cardSpacing: CGFloat = 8
    static let listInset: CGFloat = 12

    static func cardFill(_ scheme: ColorScheme) -> Color {
        scheme == .dark ? Color.white.opacity(0.09) : Color.white.opacity(0.62)
    }

    static func chipFill(_ color: ListColor, scheme: ColorScheme) -> Color {
        color.swiftUIColor.opacity(scheme == .dark ? 0.30 : 0.20)
    }

    static func chipText(_ color: ListColor, scheme: ColorScheme) -> Color {
        scheme == .dark ? color.swiftUIColor.opacity(1) : color.swiftUIColor
    }

    static let codeBackground = Color(red: 0.04, green: 0.04, blue: 0.045)
    static let selectionOutline = Color.accentColor
    static let hoverOutlineOpacity = 0.35
    static let hoverFade = Animation.easeOut(duration: 0.15)
}

extension ListColor {
    var swiftUIColor: Color {
        switch self {
        case .cyan: Color(red: 0.10, green: 0.62, blue: 0.86)
        case .blue: Color(red: 0.12, green: 0.43, blue: 0.93)
        case .purple: Color(red: 0.42, green: 0.25, blue: 0.90)
        case .pink: Color(red: 0.90, green: 0.22, blue: 0.78)
        case .red: Color(red: 0.90, green: 0.25, blue: 0.25)
        case .orange: Color(red: 0.93, green: 0.52, blue: 0.10)
        case .green: Color(red: 0.16, green: 0.67, blue: 0.35)
        case .gray: Color(red: 0.45, green: 0.47, blue: 0.52)
        }
    }
}

extension RGBAColor {
    var swiftUIColor: Color { Color(.sRGB, red: red, green: green, blue: blue, opacity: alpha) }

    /// 在该颜色上叠放文字时选用黑还是白(按感知亮度判断,透明度按白底合成)。
    var prefersDarkText: Bool {
        let luminance = 0.299 * red + 0.587 * green + 0.114 * blue
        return luminance * alpha + (1 - alpha) > 0.6
    }
}

/// 卡片右上角的时间:当天显示时分,更早显示年/月/日。
enum ClipDateFormatter {
    private static let time: DateFormatter = make("HH:mm")
    private static let day: DateFormatter = make("yyyy/M/d")

    static func string(for date: Date, now: Date = .now, calendar: Calendar = .current) -> String {
        calendar.isDate(date, inSameDayAs: now) ? time.string(from: date) : day.string(from: date)
    }

    private static func make(_ format: String) -> DateFormatter {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = format
        return formatter
    }
}
