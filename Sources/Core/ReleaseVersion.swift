import Foundation

/// 发布版本号:以点分隔的数字,如 `1.1.1`。逐段按数值比较(`1.10` 比 `1.9` 新),缺的段按 0 算(`1.2` 与 `1.2.0` 相同)。
struct ReleaseVersion: Comparable {
    /// 版本号原文,界面照它显示。
    let text: String
    private let numbers: [Int]

    /// 只接受纯数字的段:`1.2-beta`、`1..2`、空串都不是正式发布的版本号。
    init?(_ text: String) {
        let segments = text.split(separator: ".", omittingEmptySubsequences: false)
        let numbers = segments.compactMap { segment in
            segment.allSatisfy { $0.isASCII && $0.isNumber } ? Int(segment) : nil
        }
        guard numbers.count == segments.count else { return nil }
        self.text = text
        self.numbers = numbers
    }

    static func == (lhs: Self, rhs: Self) -> Bool { lhs.compare(to: rhs) == 0 }

    static func < (lhs: Self, rhs: Self) -> Bool { lhs.compare(to: rhs) < 0 }

    private func compare(to other: Self) -> Int {
        for index in 0..<max(numbers.count, other.numbers.count) {
            let mine = index < numbers.count ? numbers[index] : 0
            let theirs = index < other.numbers.count ? other.numbers[index] : 0
            if mine != theirs { return mine < theirs ? -1 : 1 }
        }
        return 0
    }
}
