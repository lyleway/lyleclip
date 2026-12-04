using System.Globalization;
using LyleClip.Core.Settings;

namespace LyleClip.App.Hosting;

internal static class UiCulture
{
    /// <summary>
    /// 在创建任何界面之前确定界面语言:界面文字在创建时读取,运行中改语言要重启后才生效。
    /// 跟随系统时不做任何事,由系统的显示语言决定(简体中文的各地区变体回退到简体中文资源)。
    /// </summary>
    public static void Apply(AppLanguage language)
    {
        var culture = language switch
        {
            AppLanguage.English => CultureInfo.GetCultureInfo("en"),
            AppLanguage.SimplifiedChinese => CultureInfo.GetCultureInfo("zh-Hans"),
            _ => null,
        };
        if (culture is null) return;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
