import Foundation
import SQLite3

/// 绑定到预编译语句的参数。用枚举而不是 Any,编译期保证类型安全。
enum SQLValue: Equatable {
    case int(Int64)
    case double(Double)
    case text(String)
    case blob(Data)
    case null

    init(_ value: String?) { self = value.map(SQLValue.text) ?? .null }
    init(_ value: Data?) { self = value.map(SQLValue.blob) ?? .null }
}

struct SQLiteError: Error, CustomStringConvertible {
    let message: String
    let sql: String

    var description: String { "SQLite: \(message) [\(sql)]" }
}

/// 结果集中的一行,按列下标读取。仅在 query 的 map 闭包内有效。
struct SQLRow {
    fileprivate let statement: OpaquePointer

    func int(_ column: Int32) -> Int64 { sqlite3_column_int64(statement, column) }
    func double(_ column: Int32) -> Double { sqlite3_column_double(statement, column) }

    func text(_ column: Int32) -> String? {
        guard let cString = sqlite3_column_text(statement, column) else { return nil }
        return String(cString: cString)
    }

    func blob(_ column: Int32) -> Data? {
        guard let bytes = sqlite3_column_blob(statement, column) else { return nil }
        return Data(bytes: bytes, count: Int(sqlite3_column_bytes(statement, column)))
    }
}

/// 单连接 SQLite 封装。不做内部加锁:调用方(ClipStore)保证在同一线程串行使用。
final class SQLiteDatabase {
    private var handle: OpaquePointer?

    /// path 传 ":memory:" 得到内存数据库(测试用)。
    init(path: String) throws {
        guard sqlite3_open_v2(path, &handle, SQLITE_OPEN_READWRITE | SQLITE_OPEN_CREATE, nil) == SQLITE_OK else {
            throw SQLiteError(message: String(cString: sqlite3_errmsg(handle)), sql: "open \(path)")
        }
    }

    deinit { sqlite3_close_v2(handle) }

    var lastInsertRowID: Int64 { sqlite3_last_insert_rowid(handle) }
    var changes: Int { Int(sqlite3_changes(handle)) }

    func execute(_ sql: String, _ params: [SQLValue] = []) throws {
        try withStatement(sql, params) { statement in
            while try step(statement, sql) {}
        }
    }

    func query<T>(_ sql: String, _ params: [SQLValue] = [], map: (SQLRow) -> T) throws -> [T] {
        try withStatement(sql, params) { statement in
            var rows: [T] = []
            while try step(statement, sql) { rows.append(map(SQLRow(statement: statement))) }
            return rows
        }
    }

    func scalarInt(_ sql: String, _ params: [SQLValue] = []) throws -> Int64 {
        try query(sql, params) { $0.int(0) }.first ?? 0
    }

    func transaction<T>(_ body: () throws -> T) throws -> T {
        try execute("BEGIN IMMEDIATE")
        do {
            let result = try body()
            try execute("COMMIT")
            return result
        } catch {
            try? execute("ROLLBACK")
            throw error
        }
    }

    // MARK: - Private

    private func withStatement<T>(_ sql: String, _ params: [SQLValue], _ body: (OpaquePointer) throws -> T) throws -> T {
        var statement: OpaquePointer?
        guard sqlite3_prepare_v2(handle, sql, -1, &statement, nil) == SQLITE_OK, let statement else {
            throw SQLiteError(message: String(cString: sqlite3_errmsg(handle)), sql: sql)
        }
        defer { sqlite3_finalize(statement) }
        for (index, value) in params.enumerated() { try bind(value, at: Int32(index + 1), in: statement, sql: sql) }
        return try body(statement)
    }

    /// 返回 true 表示还有下一行。
    private func step(_ statement: OpaquePointer, _ sql: String) throws -> Bool {
        switch sqlite3_step(statement) {
        case SQLITE_ROW: return true
        case SQLITE_DONE: return false
        default: throw SQLiteError(message: String(cString: sqlite3_errmsg(handle)), sql: sql)
        }
    }

    private func bind(_ value: SQLValue, at index: Int32, in statement: OpaquePointer, sql: String) throws {
        // SQLITE_TRANSIENT:让 SQLite 立即复制数据,避免 Swift 临时缓冲区被释放后悬空
        let transient = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
        let code: Int32
        switch value {
        case .int(let number): code = sqlite3_bind_int64(statement, index, number)
        case .double(let number): code = sqlite3_bind_double(statement, index, number)
        case .text(let text): code = sqlite3_bind_text(statement, index, text, -1, transient)
        case .blob(let data):
            code = data.withUnsafeBytes { sqlite3_bind_blob(statement, index, $0.baseAddress, Int32(data.count), transient) }
        case .null: code = sqlite3_bind_null(statement, index)
        }
        guard code == SQLITE_OK else {
            throw SQLiteError(message: String(cString: sqlite3_errmsg(handle)), sql: sql)
        }
    }
}
