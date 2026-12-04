using System.Globalization;
using System.Text.RegularExpressions;

namespace LyleClip.Core.Clips;

public readonly record struct RgbaColor(double Red, double Green, double Blue, double Alpha = 1)
{
    /// <summary>在该颜色上叠放文字时选用黑色还是白色:按感知亮度判断,半透明的颜色按白底合成。</summary>
    public bool PrefersDarkText => (0.299 * Red + 0.587 * Green + 0.114 * Blue) * Alpha + (1 - Alpha) > 0.6;
}

/// <summary>
/// 识别文本里的颜色值:<c>#RGB</c>、<c>#RGBA</c>、<c>#RRGGBB</c>、<c>#RRGGBBAA</c>、<c>rgb()</c>、<c>rgba()</c>。
/// 十六进制必须带 <c>#</c>,否则 "123456" 这类纯数字会被误判为颜色。
/// </summary>
public static partial class ColorParser
{
    public static RgbaColor? Parse(string text)
    {
        var value = text.Trim();
        if (value.StartsWith('#')) return ParseHex(value.AsSpan(1));
        var lowered = value.ToLowerInvariant();
        return lowered.StartsWith("rgb", StringComparison.Ordinal) ? ParseFunctional(lowered) : null;
    }

    private static RgbaColor? ParseHex(ReadOnlySpan<char> digits)
    {
        if (digits.Length is not (3 or 4 or 6 or 8)) return null;
        foreach (var digit in digits)
        {
            if (!char.IsAsciiHexDigit(digit)) return null;
        }
        var width = digits.Length <= 4 ? 1 : 2;
        Span<double> channels = stackalloc double[4];
        var count = digits.Length / width;
        for (var index = 0; index < count; index++)
        {
            var part = digits.Slice(index * width, width);
            var value = byte.Parse(part, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            // 短写法 #abc 的每一位重复一次:0xA 即 0xAA
            channels[index] = (width == 1 ? value * 17 : value) / 255.0;
        }
        return new RgbaColor(channels[0], channels[1], channels[2], count == 4 ? channels[3] : 1);
    }

    [GeneratedRegex(@"^rgba?\(\s*([0-9]{1,3})\s*[, ]\s*([0-9]{1,3})\s*[, ]\s*([0-9]{1,3})\s*(?:[,/]\s*([0-9]*\.?[0-9]+)\s*)?\)$", RegexOptions.CultureInvariant)]
    private static partial Regex FunctionalPattern();

    private static RgbaColor? ParseFunctional(string text)
    {
        var match = FunctionalPattern().Match(text);
        if (!match.Success) return null;
        double Number(int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        double red = Number(1), green = Number(2), blue = Number(3);
        if (red > 255 || green > 255 || blue > 255) return null;
        var alpha = match.Groups[4].Success ? Number(4) : 1;
        return alpha > 1 ? null : new RgbaColor(red / 255, green / 255, blue / 255, alpha);
    }
}
