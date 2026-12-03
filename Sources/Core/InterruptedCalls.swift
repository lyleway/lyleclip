import Foundation

/// 执行 `body`;它因系统调用被信号打断(EINTR)而失败时重试,一共最多尝试 `attempts` 次。
///
/// Foundation 的文件读取、复制遇到 EINTR 不会自己重试,而是直接抛错。读取其他应用容器里的文件时,
/// 每次打开都要等系统的访问检查,机器繁忙时实测每 150 到 1500 次读取就有 1 次这样失败
/// (自己的文件与临时目录里的文件 6000 次读取一次都没有)。不重试,对应的记录就会被当成"数据缺失"悄悄漏掉。
func retryingInterruptedCalls<Value>(attempts: Int = 5, _ body: () throws -> Value) throws -> Value {
    for _ in 1..<max(attempts, 1) {
        do { return try body() } catch where error.isInterruptedSystemCall { continue }
    }
    return try body()
}

extension Error {
    /// Foundation 把 errno 包在 `NSUnderlyingErrorKey` 里,外层只是笼统的"文件无法打开"。
    var isInterruptedSystemCall: Bool {
        let error = self as NSError
        let cause = (error.userInfo[NSUnderlyingErrorKey] as? NSError) ?? error
        return cause.domain == NSPOSIXErrorDomain && cause.code == Int(EINTR)
    }
}
