using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>预览里要显示的内容:文本是完整的,不像列表里的 <see cref="ClipItem.Preview"/> 那样被截短。</summary>
public sealed record PreviewPayload(ClipItem Item, string Text, string? ImagePath);
