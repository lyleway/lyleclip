using System.Media;

namespace LyleClip.Platform.Shell;

/// <summary>采集到新内容时的提示音。用系统声音方案里的"星号",不需要随应用分发音频文件,也跟随用户的系统音效设置。</summary>
public static class CaptureSound
{
    public static void Play() => SystemSounds.Asterisk.Play();
}
