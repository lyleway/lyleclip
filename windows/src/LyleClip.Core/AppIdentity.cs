namespace LyleClip.Core;

/// <summary>应用在界面上的身份:忽略规则与智能列表按小写的可执行文件名匹配,界面显示文件说明里的友好名称。</summary>
public sealed record AppIdentity(string Id, string Name);
