import AppKit

/// 应用运行时的对象图。数据库打开成功后才会创建,因此成员都是非可选的。
@MainActor
final class AppContext {
    private enum HotKeyID {
        static let panel: UInt32 = 1
        static let cursor: UInt32 = 2
        static let pasteLatestPlainText: UInt32 = 3
        static let pause: UInt32 = 4
    }

    let store: ClipStore
    let settings = SettingsStore()
    let model: PanelViewModel
    let panelController: PanelController
    let monitor: PasteboardMonitor
    let imageIndexer: ImageTextIndexer
    let windows = WindowCoordinator()
    private let pasteService: PasteService
    private let hotKeys = HotKeyCenter()
    private lazy var statusItem = makeStatusItem()
    /// 设置里改了快捷键后重新注册。
    private lazy var hotKeySettingsObservation = ObservationLoop(
        track: { [settings] in _ = settings.settings.assignedHotKeys },
        onChange: { [weak self] in self?.registerHotKeys() }
    )
    /// 设置里切换"显示菜单栏图标"后立即生效。
    private lazy var menuBarIconObservation = ObservationLoop(
        track: { [settings] in _ = settings.settings.showsMenuBarIcon },
        onChange: { [weak self] in self?.statusItem.refresh() }
    )

    static var dataDirectory: URL {
        if let override = ProcessInfo.processInfo.environment["LYLECLIP_DATA_DIR"] {
            return URL(fileURLWithPath: override, isDirectory: true)
        }
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return support.appendingPathComponent("LyleClip", isDirectory: true)
    }

    init(store: ClipStore) {
        self.store = store
        let model = PanelViewModel(store: store, settings: settings)
        let panelController = PanelController(model: model, settings: settings)
        self.model = model
        self.panelController = panelController
        monitor = PasteboardMonitor(store: store, settings: settings)
        let recognitionWorker = RecognitionWorker()
        imageIndexer = ImageTextIndexer(store: store) { await recognitionWorker.recognize($0) }
        // 粘贴时面板必须立刻交出键盘焦点,合成的 ⌘V 才会交给原应用
        pasteService = PasteService(store: store, settings: settings) { [panelController] in panelController.dismiss(animated: false) }
        let captureSound = CaptureSound()
        monitor.didCapture = { [imageIndexer, settings] draft in
            if settings.settings.playsSoundOnCopy { captureSound.play() }
            if draft.kind == .image { imageIndexer.start() }
        }
    }

    func start() {
        welcomeIfNewInstall()
        MainMenu.install()
        wirePanelActions()
        _ = statusItem
        registerHotKeys()
        hotKeySettingsObservation.start()
        menuBarIconObservation.start()
        monitor.start()
        // 补齐升级前已经入库的图片
        imageIndexer.requeueLargeImagesOnce()
        imageIndexer.start()
    }

    /// `lyleclip://show` 等 URL,方便从快捷指令、Alfred 或终端触发。
    func handle(_ url: URL) {
        guard let command = AppCommand(url: url) else {
            Log.error("unknown URL command: \(url)")
            return
        }
        switch command {
        case .show: panelController.show(atCursor: false)
        case .showCursor: panelController.show(atCursor: true)
        case .toggle: panelController.toggle(atCursor: false)
        case .settings: showSettings()
        case .viewer: showPasteboardViewer()
        case .pause: setPaused(true)
        case .resume: setPaused(false)
        }
    }

    func togglePause() {
        setPaused(!monitor.isPaused)
    }

    private func setPaused(_ paused: Bool) {
        monitor.setPaused(paused)
        model.isRecordingPaused = paused
        statusItem.refresh()
    }

    // MARK: - 装配

    private func wirePanelActions() {
        model.actions = PanelActions(
            paste: { [weak self] items, mode in self?.pasteService.paste(items, mode: mode) },
            copy: { [weak self] items, mode in self?.pasteService.copy(items, mode: mode) ?? false },
            performItemAction: { [weak self] action, item in self?.perform(action, on: item) },
            dismiss: { [weak self] in self?.panelController.dismiss() },
            openSettings: { [weak self] in self?.showSettings() },
            editText: { [weak self] item in self?.editText(of: item) },
            editTitle: { [weak self] item in self?.editTitle(of: item) },
            newTextClip: { [weak self] in self?.newTextClip() },
            newList: { [weak self] in self?.editList(nil) },
            newSmartList: { [weak self] in self?.editSmartList(nil) },
            editList: { [weak self] list in list.isSmart ? self?.editSmartList(list) : self?.editList(list) },
            togglePause: { [weak self] in self?.togglePause() },
            openPasteboardViewer: { [weak self] in self?.showPasteboardViewer() },
            quit: { NSApp.terminate(nil) },
            confirmClearHistory: { [weak self] proceed in self?.confirmClearHistory(proceed) },
            captureClipboard: { [weak self] in self?.monitor.poll() },
            isAccessibilityGranted: { AccessibilityPermission.isTrusted },
            requestAccessibility: { [weak self] in self?.requestAccessibility() }
        )
    }

    private func makeStatusItem() -> StatusItemController {
        let controller = StatusItemController(
            actions: .init(
                togglePanel: { [weak self] in self?.panelController.toggle(atCursor: false) },
                showPanel: { [weak self] in self?.panelController.show(atCursor: false) },
                togglePause: { [weak self] in self?.togglePause() },
                openViewer: { [weak self] in self?.showPasteboardViewer() },
                openSettings: { [weak self] in self?.showSettings() },
                quit: { NSApp.terminate(nil) }
            ),
            isPaused: { [weak self] in self?.monitor.isPaused ?? false },
            isIconVisible: { [weak self] in
                guard let self else { return true }
                return settings.settings.isMenuBarIconVisible(whileRecordingPaused: monitor.isPaused)
            }
        )
        // 用户在系统设置里隐藏过图标:沿用这个选择,而不是每次启动都把它重新显示出来
        if controller.restoredAsHidden { settings.settings.showsMenuBarIcon = false }
        controller.refresh()
        return controller
    }

    // MARK: - 全局快捷键

    /// 未设置的快捷键要注销,否则用户清除快捷键后旧组合键仍然生效。
    private func registerHotKeys() {
        let current = settings.settings
        let bindings: [(id: UInt32, spec: HotKeySpec?, action: () -> Void)] = [
            (HotKeyID.panel, current.hotKey, { [weak self] in self?.panelController.toggle(atCursor: false) }),
            (HotKeyID.cursor, current.cursorHotKey, { [weak self] in self?.panelController.toggle(atCursor: true) }),
            (HotKeyID.pasteLatestPlainText, current.pasteLatestPlainTextHotKey, { [weak self] in self?.pasteLatestAsPlainText() }),
            (HotKeyID.pause, current.pauseHotKey, { [weak self] in self?.togglePause() }),
        ]
        for binding in bindings {
            if let spec = binding.spec {
                hotKeys.register(id: binding.id, spec: spec, action: binding.action)
            } else {
                hotKeys.unregister(id: binding.id)
            }
        }
    }

    /// 不唤出面板,把最新一条以纯文本粘贴到当前应用。
    private func pasteLatestAsPlainText() {
        // 刚复制的内容可能还没等到下一个轮询周期
        monitor.poll()
        guard let latest = try? store.items(matching: ItemQuery(limit: 1)).first else { return }
        pasteService.paste([latest], mode: .plainText)
    }
}
