import AppKit

@main
@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private var context: AppContext?

    static func main() {
        // 命令行与图片文字识别子进程都是本程序自身:按启动方式分流,不启动界面
        if CLITool.isInvoked() { exit(MainActor.assumeIsolated { CLITool.run() }) }
        if CommandLine.arguments.contains(RecognitionWorker.launchArgument) { RecognitionWorker.runChildProcess() }
        MainActor.assumeIsolated {
            let application = NSApplication.shared
            let delegate = AppDelegate()
            application.delegate = delegate
            application.setActivationPolicy(.accessory)
            application.run()
        }
    }

    // 必须在 willFinishLaunching 里装配:被 URL 冷启动时,打开 URL 的回调先于 didFinishLaunching 到达
    func applicationWillFinishLaunching(_ notification: Notification) {
        guard let store = openStore() else {
            NSApp.terminate(nil)
            return
        }
        let context = AppContext(store: store)
        self.context = context
        context.start()
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    func application(_ application: NSApplication, open urls: [URL]) {
        urls.forEach { context?.handle($0) }
    }

    /// 从访达或聚焦再次打开已在运行的 LyleClip:菜单栏图标被隐藏时,这是回到设置的入口。
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        context?.showSettings()
        return false
    }

    private func openStore() -> ClipStore? {
        do {
            return try ClipStore.open(directory: DataDirectory.url())
        } catch {
            Log.error("open store failed: \(error)")
            let alert = NSAlert()
            alert.messageText = String(localized: "LyleClip can't open your clipboard history")
            alert.informativeText = String(localized: "Make sure your disk has free space and no other copy of LyleClip is running, then open LyleClip again.")
            alert.runModal()
            return nil
        }
    }
}
