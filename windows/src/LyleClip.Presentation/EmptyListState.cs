namespace LyleClip.Presentation;

/// <summary>条目列表为空的几种情形:原因不同,该给用户的提示也不同。</summary>
public enum EmptyListState
{
    /// <summary>历史里一条都没有。</summary>
    NothingCopied,

    /// <summary>搜索没有命中。</summary>
    NoResults,

    /// <summary>手动列表里还没有加入条目。</summary>
    EmptyList,

    /// <summary>智能列表里没有条目满足条件。</summary>
    NoMatches,
}
