namespace LyleClip.TestKit;

/// <summary>在真实环境里抓到的剪贴板内容,用来核对解析逻辑面对真实数据时的行为。</summary>
public static class ClipboardSamples
{
    /// <summary>
    /// 在 Windows 上抓到的 CF_DIBV5:WPF 的 <c>Clipboard.SetImage</c> 放出的 4×2 图片,上下两行都是 红 红 蓝 蓝。
    /// 信息头之后先有一份掩码的副本(12 字节),再是 32 字节像素。
    /// </summary>
    public static byte[] WpfImageDibV5 => Convert.FromHexString(
            "7C0000000400000002000000010020000300000020000000000000000000000000000000000000000000FF0000FF0000FF00000000000000"
            + "4247527300000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000004000000"
            + "0000000000000000000000000000FF0000FF0000FF0000000000FFFF0000FFFFFF0000FFFF0000FF0000FFFF0000FFFFFF0000FFFF0000FF");
}
