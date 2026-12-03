import AppKit

/// 采集到新内容时的提示音。用系统自带的轻声 "Pop",不需要随应用分发音频文件。
@MainActor
final class CaptureSound {
    private let sound = NSSound(named: NSSound.Name("Pop"))

    func play() {
        // 连续复制时从头再响一次,而不是等上一声播完
        sound?.stop()
        sound?.play()
    }
}
