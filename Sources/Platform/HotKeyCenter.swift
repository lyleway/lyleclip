import Carbon.HIToolbox

/// 基于 Carbon RegisterEventHotKey 的全局快捷键:系统级回调,不需要辅助功能权限。
@MainActor
final class HotKeyCenter {
    private struct Registration {
        let reference: EventHotKeyRef
        let action: () -> Void
    }

    private static let signature: OSType = 0x434C_5053 // 'CLPS'

    private var registrations: [UInt32: Registration] = [:]
    private var handlerReference: EventHandlerRef?

    // 事件回调持有的是 self 的非保留指针,必须在释放前移除,否则之后的按键会访问悬空指针
    deinit {
        registrations.values.forEach { UnregisterEventHotKey($0.reference) }
        if let handlerReference { RemoveEventHandler(handlerReference) }
    }

    /// 返回是否注册成功;失败通常因为组合键已被系统或其他应用占用。
    @discardableResult
    func register(id: UInt32, spec: HotKeySpec, action: @escaping () -> Void) -> Bool {
        unregister(id: id)
        installHandlerIfNeeded()
        var reference: EventHotKeyRef?
        let status = RegisterEventHotKey(
            spec.keyCode, spec.modifiers, EventHotKeyID(signature: Self.signature, id: id),
            GetApplicationEventTarget(), 0, &reference
        )
        guard status == noErr, let reference else {
            Log.error("register hotkey \(id) failed: \(status)")
            return false
        }
        registrations[id] = Registration(reference: reference, action: action)
        return true
    }

    func unregister(id: UInt32) {
        guard let registration = registrations.removeValue(forKey: id) else { return }
        UnregisterEventHotKey(registration.reference)
    }

    private func fire(id: UInt32) {
        registrations[id]?.action()
    }

    private func installHandlerIfNeeded() {
        guard handlerReference == nil else { return }
        var eventType = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        // C 回调不能捕获上下文,通过 userData 把 self 传进去
        let callback: EventHandlerUPP = { _, event, userData in
            guard let event, let userData else { return OSStatus(eventNotHandledErr) }
            var hotKeyID = EventHotKeyID()
            let status = GetEventParameter(
                event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                nil, MemoryLayout<EventHotKeyID>.size, nil, &hotKeyID
            )
            guard status == noErr else { return status }
            let center = Unmanaged<HotKeyCenter>.fromOpaque(userData).takeUnretainedValue()
            // 应用事件目标的回调在主线程触发
            MainActor.assumeIsolated { center.fire(id: hotKeyID.id) }
            return noErr
        }
        InstallEventHandler(GetApplicationEventTarget(), callback, 1, &eventType, Unmanaged.passUnretained(self).toOpaque(), &handlerReference)
    }
}
