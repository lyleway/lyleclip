namespace LyleClip.Core.Storage;

/// <summary>一次导入的结果。</summary>
/// <param name="Imported">实际并入历史的条目数。</param>
/// <param name="Skipped">没有导入的条目:已在历史里、被设置排除(历史保留的数量与期限),或内容不被支持。</param>
/// <param name="LeftOutByLimits"><paramref name="Skipped"/> 中因为历史保留的数量上限或期限没有留下的条目。调高上限再导入一次就能补回来,单独统计以便给出提示。</param>
public sealed record ImportSummary(int Imported = 0, int Skipped = 0, int LeftOutByLimits = 0);

/// <summary>导入失败的原因。界面据此给出对用户有意义的提示;其他错误一律按"失败"处理并写日志。</summary>
public enum DataTransferFailure
{
    /// <summary>文件不是预期的格式:不是 LyleClip 的备份。</summary>
    WrongFormat,

    /// <summary>文件读不出来:不存在、权限不足或已损坏。</summary>
    Unreadable,

    /// <summary>备份由更新版本的 LyleClip 写出,当前版本无法理解。</summary>
    NewerVersion,
}

public sealed class DataTransferException(DataTransferFailure failure) : Exception($"Data transfer failed: {failure}")
{
    public DataTransferFailure Failure { get; } = failure;
}

/// <summary>导入导出过程中处理到第几个、一共几个。</summary>
public readonly record struct ArchiveProgress(int Done, int Total);
