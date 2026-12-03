import Foundation

/// 一次导入的结果。
struct ImportSummary: Equatable {
    var imported = 0
    /// 没有导入的条目:已在历史里、被设置排除(忽略规则、历史保留的数量与期限),或内容 LyleClip 不支持。
    var skipped = 0
    /// `skipped` 中因为历史保留的数量上限或期限没有留下的条目。调高上限再导入一次就能补回来,单独统计以便给出提示。
    var leftOutByLimits = 0
}

/// 导入或导出失败的原因。界面据此给出对用户有意义的提示;其他错误一律按"失败"处理并写日志。
enum DataTransferError: Error, Equatable {
    /// 文件不是预期的格式:不是所选应用的历史库,或不是 LyleClip 的备份。
    case wrongFormat
    /// 文件读不出来:不存在、权限不足、已损坏,或原应用正在写入导致副本不完整。
    case unreadable
    /// 备份由更新版本的 LyleClip 写出,当前版本无法理解。
    case newerVersion
}
