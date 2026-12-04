using LyleClip.App.Imaging;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>卡片在绘制与响应交互时要用到的共享对象。所有卡片共用一份,图标与缩略图因此只解码一次。</summary>
internal sealed record CardServices(PanelViewModel Model, AppIconStore AppIcons, FileIcons FileIcons, ThumbnailCache Thumbnails);
