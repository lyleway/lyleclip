import Foundation

enum DatePeriod: String, CaseIterable, Codable {
    case today, yesterday, last7Days, last30Days
}

/// 智能列表的单个条件,对应编辑器里的一行。
enum SmartCondition: Codable, Equatable, Hashable {
    case creationDate(DatePeriod)
    case sourceApp(bundleID: String)
    case contentType(ClipKind)
    case textContains(String)
    case fileExtension(String)
}

/// 智能列表规则:All = 全部条件同时满足,Any = 满足任意一条。
struct SmartListRules: Codable, Equatable, Hashable {
    enum Match: String, CaseIterable, Codable {
        case all, any
    }

    var match: Match = .all
    var conditions: [SmartCondition] = []
}

struct SQLPredicate: Equatable {
    var clause: String
    var params: [SQLValue]
}

extension SmartListRules {
    /// 把规则编译成作用于 `clips` 表的 WHERE 片段,让过滤在 SQLite 内完成而不是把全表读进内存。
    /// 没有有效条件时返回 nil,表示不过滤。
    func predicate(now: Date = .now, calendar: Calendar = .current) -> SQLPredicate? {
        let parts = conditions.compactMap { $0.predicate(now: now, calendar: calendar) }
        guard !parts.isEmpty else { return nil }
        let joiner = match == .all ? " AND " : " OR "
        let clause = "(" + parts.map { "(\($0.clause))" }.joined(separator: joiner) + ")"
        return SQLPredicate(clause: clause, params: parts.flatMap(\.params))
    }
}

extension SmartCondition {
    fileprivate func predicate(now: Date, calendar: Calendar) -> SQLPredicate? {
        switch self {
        case .creationDate(let period):
            return Self.datePredicate(period, now: now, calendar: calendar)
        case .sourceApp(let bundleID):
            return SQLPredicate(clause: "source_bundle_id = ?", params: [.text(bundleID)])
        case .contentType(let kind):
            return SQLPredicate(clause: "kind = ?", params: [.text(kind.rawValue)])
        case .textContains(let text):
            let needle = text.lowercased()
            guard !needle.isEmpty else { return nil }
            return SQLPredicate(clause: "instr(search_text, ?) > 0", params: [.text(needle)])
        case .fileExtension(let ext):
            return Self.fileExtensionPredicate(ext)
        }
    }

    private static func datePredicate(_ period: DatePeriod, now: Date, calendar: Calendar) -> SQLPredicate {
        let startOfToday = calendar.startOfDay(for: now)
        func epoch(_ date: Date) -> SQLValue { .double(date.timeIntervalSince1970) }
        switch period {
        case .today:
            return SQLPredicate(clause: "date >= ?", params: [epoch(startOfToday)])
        case .yesterday:
            let startOfYesterday = calendar.date(byAdding: .day, value: -1, to: startOfToday) ?? startOfToday
            return SQLPredicate(clause: "date >= ? AND date < ?", params: [epoch(startOfYesterday), epoch(startOfToday)])
        case .last7Days:
            return SQLPredicate(clause: "date >= ?", params: [epoch(now.addingTimeInterval(-7 * 86_400))])
        case .last30Days:
            return SQLPredicate(clause: "date >= ?", params: [epoch(now.addingTimeInterval(-30 * 86_400))])
        }
    }

    /// 文件条目的 content 是换行分隔的路径列表,扩展名要匹配其中任意一行的结尾。
    /// SQLite 的 LIKE 对 ASCII 默认不区分大小写,正好满足扩展名匹配。
    private static func fileExtensionPredicate(_ ext: String) -> SQLPredicate? {
        let normalized = ext.trimmingCharacters(in: CharacterSet(charactersIn: ". "))
        guard !normalized.isEmpty else { return nil }
        let escaped = normalized
            .replacingOccurrences(of: "\\", with: "\\\\")
            .replacingOccurrences(of: "%", with: "\\%")
            .replacingOccurrences(of: "_", with: "\\_")
        return SQLPredicate(
            clause: "kind = 'file' AND (content LIKE ? ESCAPE '\\' OR content LIKE ? ESCAPE '\\')",
            params: [.text("%.\(escaped)"), .text("%.\(escaped)\n%")]
        )
    }
}
