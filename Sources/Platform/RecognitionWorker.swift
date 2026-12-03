import Foundation

/// 在独立的子进程里识别图片文字,空闲一阵就让进程退出。
///
/// Vision 的识别模型一旦加载就常驻进程内存:实测空进程识别完第一张图后占用从 2 MB 升到 109 MB,
/// 识别 9 张后到 165 MB,而且不会自己释放。识别只在后台偶尔运行,放进子进程,
/// 常驻的主程序才能保持轻量;Vision 崩溃或卡死时,受影响的也只是子进程。
///
/// 子进程就是本程序自身:带 `launchArgument` 启动后只做识别、不启动界面(入口见 `runChildProcess()`)。
/// 通信是按行的 JSON:主程序发一行请求,子进程回一行结果。
/// 子进程在第一次请求时启动,连续的请求共用它(模型只加载一次),空闲 `idleTimeout` 后自动退出。
final class RecognitionWorker: @unchecked Sendable {
    static let launchArgument = "--lyleclip-recognition-worker"

    private struct Request: Codable {
        let path: String
    }

    /// `text` 为 nil 表示这张图识别失败。
    private struct Response: Codable {
        let text: String?
    }

    private struct Session {
        let process: Process
        let input: FileHandle
        let output: FileHandle
    }

    private static let newline: UInt8 = 0x0A

    private let executable: URL
    private let requestTimeout: TimeInterval
    private let idleTimeout: TimeInterval
    /// 子进程与管道只在这条串行队列上读写:阻塞式读取不会占用 Swift 并发的线程池。
    private let queue = DispatchQueue(label: "lyleclip.recognition-worker", qos: .utility)
    private var session: Session?
    private var idleStop: DispatchWorkItem?
    private var unreadOutput = Data()

    /// `requestTimeout`:一张图超过这个时间没有结果,就当子进程卡死并终止它。
    /// `idleTimeout`:最后一次请求之后过这么久,子进程自动退出。
    init(
        executable: URL = Bundle.main.executableURL ?? URL(fileURLWithPath: CommandLine.arguments[0]),
        requestTimeout: TimeInterval = 120,
        idleTimeout: TimeInterval = 30
    ) {
        self.executable = executable
        self.requestTimeout = requestTimeout
        self.idleTimeout = idleTimeout
    }

    /// 当前子进程的编号,没有则为 nil,供测试确认子进程的生命周期。
    var runningProcessID: Int32? {
        queue.sync { session?.process.processIdentifier }
    }

    /// 识别一张图;图里没有文字返回空串,读不了、子进程崩溃或超时返回 nil。
    func recognize(_ url: URL) async -> String? {
        await withCheckedContinuation { continuation in
            queue.async { continuation.resume(returning: self.roundTrip(for: url)) }
        }
    }

    /// 立即结束子进程。之后再有请求会重新启动。
    func shutdown() async {
        await withCheckedContinuation { continuation in
            queue.async {
                self.stopSession()
                continuation.resume()
            }
        }
    }

    // MARK: - 子进程入口

    /// 逐行读取请求并回复,标准输入关闭后退出。
    static func runChildProcess() -> Never {
        // 回复走复制出来的描述符,标准输出改接到空设备:框架万一往标准输出打印,也不会混进回复行
        let replies = FileHandle(fileDescriptor: dup(STDOUT_FILENO), closeOnDealloc: true)
        let nullDevice = open("/dev/null", O_WRONLY)
        dup2(nullDevice, STDOUT_FILENO)
        close(nullDevice)

        let decoder = JSONDecoder()
        let encoder = JSONEncoder()
        while let line = readLine() {
            // 每张图一个自动释放池:这个线程没有运行循环,Vision 产生的临时对象不会自己释放
            let text = autoreleasepool {
                (try? decoder.decode(Request.self, from: Data(line.utf8)))
                    .flatMap { ImageTextRecognizer.recognizeText(at: URL(fileURLWithPath: $0.path)) }
            }
            // 无论识别是否成功都要回复,否则主程序会一直等下去
            guard var reply = try? encoder.encode(Response(text: text)) else { break }
            reply.append(newline)
            guard (try? replies.write(contentsOf: reply)) != nil else { break }
        }
        exit(0)
    }

    // MARK: - 请求

    private func roundTrip(for url: URL) -> String? {
        idleStop?.cancel()
        defer { scheduleIdleStop() }
        guard var request = try? JSONEncoder().encode(Request(path: url.path)) else { return nil }
        request.append(Self.newline)
        // 空闲时被外力结束的子进程:写入失败说明请求还没被处理,换一个新的重试一次
        for _ in 0..<2 {
            guard let session = session ?? startSession() else { return nil }
            guard (try? session.input.write(contentsOf: request)) != nil else {
                stopSession()
                continue
            }
            // 处理中崩溃或超时就不重试:同一张图很可能再次让它崩溃
            guard let reply = awaitReply(from: session) else {
                stopSession()
                return nil
            }
            return reply.text
        }
        return nil
    }

    /// 等子进程回复一行。超时就终止它,读取随之得到结尾。
    private func awaitReply(from session: Session) -> Response? {
        let watchdog = DispatchWorkItem { session.process.terminate() }
        DispatchQueue.global(qos: .utility).asyncAfter(deadline: .now() + requestTimeout, execute: watchdog)
        defer { watchdog.cancel() }
        guard let line = nextLine(from: session.output) else { return nil }
        return try? JSONDecoder().decode(Response.self, from: Data(line.utf8))
    }

    /// 阻塞读取一行(不含换行);管道关闭或读取出错时返回 nil。
    ///
    /// 直接用 `read(2)`:有数据就立刻返回。`FileHandle.read(upToCount:)` 在管道上会一直读到凑满字节数或管道关闭,
    /// 实测对方先写出 6 字节再沉默 6 秒,它要等到对方退出才返回,一行回复就这样永远等不到。
    private func nextLine(from handle: FileHandle) -> String? {
        var chunk = [UInt8](repeating: 0, count: 1 << 16)
        while true {
            if let end = unreadOutput.firstIndex(of: Self.newline) {
                let line = String(decoding: unreadOutput[..<end], as: UTF8.self)
                unreadOutput.removeSubrange(...end)
                return line
            }
            let count = read(handle.fileDescriptor, &chunk, chunk.count)
            if count > 0 {
                unreadOutput.append(contentsOf: chunk[..<count])
            } else if count == 0 || errno != EINTR {
                return nil
            }
        }
    }

    // MARK: - 子进程生命周期

    private func startSession() -> Session? {
        let process = Process()
        let input = Pipe()
        let output = Pipe()
        process.executableURL = executable
        process.arguments = [Self.launchArgument]
        process.standardInput = input
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        // 不抢占用户正在使用的应用;再低的优先级在系统繁忙时会被饿到迟迟没有结果
        process.qualityOfService = .utility
        do {
            try process.run()
        } catch {
            Log.error("recognition worker failed to start: \(error)")
            return nil
        }
        // 子进程已经退出时,写入默认会收到 SIGPIPE 而终止主程序;改成让写入失败
        _ = fcntl(input.fileHandleForWriting.fileDescriptor, F_SETNOSIGPIPE, 1)
        let started = Session(process: process, input: input.fileHandleForWriting, output: output.fileHandleForReading)
        session = started
        return started
    }

    /// 关闭管道即可:空闲的子进程读到结尾就退出。不等待它退出,收尾交给系统。
    private func stopSession() {
        idleStop?.cancel()
        idleStop = nil
        guard let session else { return }
        self.session = nil
        unreadOutput.removeAll()
        try? session.input.close()
        try? session.output.close()
    }

    private func scheduleIdleStop() {
        guard session != nil else { return }
        let stop = DispatchWorkItem { [weak self] in self?.stopSession() }
        idleStop = stop
        queue.asyncAfter(deadline: .now() + idleTimeout, execute: stop)
    }
}
