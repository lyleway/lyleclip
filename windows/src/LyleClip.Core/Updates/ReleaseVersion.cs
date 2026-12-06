using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace LyleClip.Core.Updates;

/// <summary>
/// 发布的版本号:用点分隔的数字,如 1.1.1。缺少的段按 0 比较,所以 1.2 与 1.2.0 是同一个版本;
/// 带字母的预览版号(1.2-beta)不是正式发布,不接受。界面照原文显示,不做规整。
/// </summary>
public sealed class ReleaseVersion : IEquatable<ReleaseVersion>
{
    private readonly int[] _numbers;

    private ReleaseVersion(string text, int[] numbers)
    {
        Text = text;
        _numbers = numbers;
    }

    public string Text { get; }

    /// <summary>不是合法的版本号(空段、符号、空白、字母、别种文字的数字、超出范围)时返回 false。</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out ReleaseVersion? version)
    {
        var numbers = new List<int>();
        foreach (var segment in text.Split('.'))
        {
            // NumberStyles.None 只认 ASCII 数字
            if (!int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                version = null;
                return false;
            }
            numbers.Add(number);
        }
        version = new ReleaseVersion(text, [.. numbers]);
        return true;
    }

    public bool IsNewerThan(ReleaseVersion other) => Compare(other) > 0;

    public bool Equals(ReleaseVersion? other) => other is not null && Compare(other) == 0;

    public override bool Equals(object? obj) => Equals(obj as ReleaseVersion);

    /// <summary>结尾的 0 不参与:1.2 与 1.2.0 相等,散列值也必须相等。</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        var significant = _numbers.Length;
        while (significant > 0 && _numbers[significant - 1] == 0) significant--;
        for (var index = 0; index < significant; index++) hash.Add(_numbers[index]);
        return hash.ToHashCode();
    }

    public override string ToString() => Text;

    private int Compare(ReleaseVersion other)
    {
        for (var index = 0; index < Math.Max(_numbers.Length, other._numbers.Length); index++)
        {
            var order = NumberAt(index).CompareTo(other.NumberAt(index));
            if (order != 0) return order;
        }
        return 0;
    }

    private int NumberAt(int index) => index < _numbers.Length ? _numbers[index] : 0;
}
