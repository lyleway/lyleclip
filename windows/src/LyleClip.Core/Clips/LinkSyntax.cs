using System.Buffers;
using System.Globalization;
using System.Text;

namespace LyleClip.Core.Clips;

/// <summary>
/// 判断文本是否是链接。规则与 macOS 版(URLComponents)一致,而不是 System.Uri:
/// Uri 对主机名套用 DNS 规则(拒绝 <c>a..b</c>、<c>a_b</c> 一类),国际化域名的处理还随平台与 ICU 而变,
/// 同一段文字在两端会得到不同的分类。这里按 RFC 3986 的通用语法逐段校验,不分配内存,结果与平台无关。
/// </summary>
internal static class LinkSyntax
{
    private const string SubDelimiters = "!$&'()*+,;=";

    private const string Unreserved = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~";

    private static readonly SearchValues<char> RegisteredNameChars = SearchValues.Create(Unreserved + SubDelimiters);

    // 方括号里的内容不校验 IPv6 语法,只限定字符集;"%" 后不要求十六进制(区域标识符)
    private static readonly SearchValues<char> IpLiteralChars = SearchValues.Create(Unreserved + SubDelimiters + ":%");

    private static readonly SearchValues<char> AuthorityEnd = SearchValues.Create("/?#");

    public static bool IsLink(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || ContainsWhiteSpace(text)) return false;
        var colon = text.IndexOf(':');
        if (colon <= 0) return false;
        var scheme = text[..colon];
        var isMailto = scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase);
        if (!isMailto && !IsHierarchicalScheme(scheme)) return false;

        var rest = text[(colon + 1)..];
        // 没有 "//" 就没有主机部分:mailto 之外的协议不算链接
        if (!rest.StartsWith("//", StringComparison.Ordinal)) return isMailto;
        var authority = rest[2..];
        var end = authority.IndexOfAny(AuthorityEnd);
        if (end >= 0) authority = authority[..end];
        return TryParseAuthority(authority, out var hostLength) && (isMailto || hostLength > 0);
    }

    private static bool IsHierarchicalScheme(ReadOnlySpan<char> scheme) =>
        scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
        || scheme.Equals("https", StringComparison.OrdinalIgnoreCase)
        || scheme.Equals("ftp", StringComparison.OrdinalIgnoreCase)
        || scheme.Equals("ftps", StringComparison.OrdinalIgnoreCase)
        || scheme.Equals("ssh", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsWhiteSpace(ReadOnlySpan<char> text)
    {
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character)) return true;
        }
        return false;
    }

    /// <summary>校验 <c>[用户信息@]主机[:端口]</c>。用户信息允许任意字符,以最后一个 "@" 为界。</summary>
    private static bool TryParseAuthority(ReadOnlySpan<char> authority, out int hostLength)
    {
        var hostAndPort = authority[(authority.LastIndexOf('@') + 1)..];
        ReadOnlySpan<char> port;
        if (hostAndPort.StartsWith("[", StringComparison.Ordinal))
        {
            var close = hostAndPort.IndexOf(']');
            hostLength = close + 1;
            if (close < 0 || hostAndPort[1..close].ContainsAnyExcept(IpLiteralChars)) return false;
            var tail = hostAndPort[(close + 1)..];
            if (tail.IsEmpty) return true;
            if (tail[0] != ':') return false;
            port = tail[1..];
        }
        else
        {
            var colon = hostAndPort.IndexOf(':');
            var host = colon < 0 ? hostAndPort : hostAndPort[..colon];
            hostLength = host.Length;
            if (!IsRegisteredName(host)) return false;
            port = colon < 0 ? default : hostAndPort[(colon + 1)..];
        }
        return !port.ContainsAnyExceptInRange('0', '9');
    }

    private static bool IsRegisteredName(ReadOnlySpan<char> host)
    {
        for (var index = 0; index < host.Length;)
        {
            var character = host[index];
            if (character == '%')
            {
                // 百分号编码必须是 "%" 加两位十六进制
                if (index + 2 >= host.Length || !char.IsAsciiHexDigit(host[index + 1]) || !char.IsAsciiHexDigit(host[index + 2])) return false;
                index += 3;
            }
            else if (RegisteredNameChars.Contains(character))
            {
                index++;
            }
            else if (character >= 0x80 && Rune.DecodeFromUtf16(host[index..], out var rune, out var consumed) == OperationStatus.Done && IsAllowedHostRune(rune))
            {
                index += consumed;
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 国际化域名里的非 ASCII 字符:只排除明显无效的类别(控制符、私用区、未分配、非字符、双向控制符),
    /// 不复刻 IDNA 的完整有效字符表。
    /// </summary>
    private static bool IsAllowedHostRune(Rune rune)
    {
        var value = rune.Value;
        if (value == 0xFFFD || value is >= 0xFDD0 and <= 0xFDEF || (value & 0xFFFE) == 0xFFFE) return false;
        if (value is 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069)) return false;
        return Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.Surrogate);
    }
}
