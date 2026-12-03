import Foundation
import Testing

/// 脱离 SwiftPM / Xcode 运行 Swift Testing 的入口。
/// 同时兼任图片文字识别的子进程:`RecognitionWorker` 默认启动当前可执行文件,测试因此能走完整的子进程链路。
@main
struct Runner {
    static func main() {
        if CommandLine.arguments.contains(RecognitionWorker.launchArgument) { RecognitionWorker.runChildProcess() }
        // 入口函数结束时直接 exit,清理只能挂在退出钩子上
        atexit { TestArtifacts.removeAll() }
        Task { await Testing.__swiftPMEntryPoint() as Never }
        runMainRunLoopForever()
    }

    /// 界面测试向事件队列投递合成事件时,系统会"停止"主线程的运行循环,好唤醒等待事件的一方。
    /// 并发运行时自带的主线程驱动只转一次,被停掉就整个进程以状态 0 退出:测试只跑了一半,命令行却显示成功。
    /// 这里被停就再转,进程只会随测试入口的 exit 结束。
    private static func runMainRunLoopForever() -> Never {
        while true { RunLoop.main.run(mode: .default, before: .distantFuture) }
    }
}
