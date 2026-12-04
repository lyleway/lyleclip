using System.Runtime.InteropServices;
using LyleClip.Core;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.System.UserProfile;

namespace LyleClip.Platform.Ocr;

/// <summary>
/// 用系统自带的文字识别(Windows.Media.Ocr)读取图片里的文字。识别在本机离线完成,图片不会离开这台电脑。
/// 系统的识别引擎按语言区分,没有自动检测:每个已安装的语言各识别一遍,再合并去重,搜索才不漏。
/// </summary>
public sealed class TextRecognizer
{
    /// <summary>每张图最多用几种语言识别:每多一种,后台多花几百毫秒。</summary>
    private const int MaxLanguages = 3;

    private IReadOnlyList<OcrEngine>? _engines;

    /// <summary>系统里是否装了至少一种识别语言。没有时识别不会发生,需要用户在系统设置里添加语言功能。</summary>
    public static bool IsAvailable => OcrEngine.AvailableRecognizerLanguages.Count > 0;

    /// <summary>
    /// 识别出的文字按阅读顺序以换行连接。图里没有文字返回空串;
    /// 没有可用语言、文件读不了等识别失败返回 null。
    /// </summary>
    public async Task<string?> RecognizeAsync(string imagePath)
    {
        var engines = Engines();
        if (engines.Count == 0) return null;
        try
        {
            using var file = File.OpenRead(imagePath);
            using var stream = file.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await Decode(decoder);

            HashSet<string> seen = [];
            List<string> lines = [];
            foreach (var engine in engines)
            {
                var result = await engine.RecognizeAsync(bitmap);
                lines.AddRange(result.Lines.Select(line => line.Text).Where(seen.Add));
            }
            return string.Join('\n', lines);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException or ArgumentException or InvalidOperationException)
        {
            Log.Error("Recognizing text in an image failed", error);
            return null;
        }
    }

    /// <summary>引擎的最大边长有限制,过大的图缩小之后再识别。</summary>
    private static async Task<SoftwareBitmap> Decode(BitmapDecoder decoder)
    {
        var longest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
        var scale = longest > OcrEngine.MaxImageDimension ? (double)OcrEngine.MaxImageDimension / longest : 1;
        var transform = new BitmapTransform
        {
            ScaledWidth = (uint)(decoder.PixelWidth * scale),
            ScaledHeight = (uint)(decoder.PixelHeight * scale),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
    }

    /// <summary>用户的显示语言优先,其余已安装的识别语言补足。引擎创建一次,之后复用。</summary>
    private IReadOnlyList<OcrEngine> Engines() => _engines ??= CreateEngines();

    private static List<OcrEngine> CreateEngines()
    {
        var tags = GlobalizationPreferences.Languages
            .Concat(OcrEngine.AvailableRecognizerLanguages.Select(language => language.LanguageTag))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        List<OcrEngine> engines = [];
        foreach (var tag in tags)
        {
            var language = new Language(tag);
            if (!OcrEngine.IsLanguageSupported(language) || OcrEngine.TryCreateFromLanguage(language) is not { } engine) continue;
            engines.Add(engine);
            if (engines.Count == MaxLanguages) break;
        }
        return engines;
    }
}
