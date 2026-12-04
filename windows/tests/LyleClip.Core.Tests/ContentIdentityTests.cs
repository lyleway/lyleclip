using System.Security.Cryptography;
using System.Text;
using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

/// <summary>"同一内容"的判定:类型相同,去掉首尾空白与换行后的文字相同。</summary>
public class ContentIdentityTests
{
    [Theory]
    [InlineData("hello world\n")]
    [InlineData("\n  hello world")]
    [InlineData("\t hello world \r\n")]
    [InlineData("\u00A0hello world\u3000")]
    [InlineData("hello world   ")]
    public void SurroundingWhitespaceDoesNotChangeTheIdentity(string variant) =>
        Assert.Equal(ClipBuilder.Hash(ClipKind.Text, "hello world"), ClipBuilder.Hash(ClipKind.Text, variant));

    [Theory]
    [InlineData("hello  world")]
    [InlineData("hello\nworld")]
    [InlineData("hello world!")]
    [InlineData("Hello world")]
    public void WhitespaceInsideTheContentStillDistinguishes(string different) =>
        Assert.NotEqual(ClipBuilder.Hash(ClipKind.Text, "hello world"), ClipBuilder.Hash(ClipKind.Text, different));

    [Fact]
    public void TheKindIsPartOfTheIdentity() =>
        Assert.NotEqual(ClipBuilder.Hash(ClipKind.Text, "hello world"), ClipBuilder.Hash(ClipKind.Code, "hello world"));

    /// <summary>已存的哈希必须仍然有效,否则升级会把整个库的哈希都改写一遍。公式:SHA-256(类型 + NUL + 去首尾空白的原文) 的前 16 字节。</summary>
    [Theory]
    [InlineData(ClipKind.Text, "hello")]
    [InlineData(ClipKind.Link, "https://example.com/a?b=c")]
    [InlineData(ClipKind.Code, "let x = 1\n  return x")]
    [InlineData(ClipKind.File, "/a/b\n/c/d")]
    [InlineData(ClipKind.Text, "中文  内容")]
    public void ContentWithoutSurroundingWhitespaceKeepsTheDocumentedFormula(ClipKind kind, string content)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(kind.RawValue() + "\0" + content));
        Assert.Equal(Convert.ToHexStringLower(digest.AsSpan(0, 16)), ClipBuilder.Hash(kind, content));
    }

    [Fact]
    public void LongTextIsHashedLikeTheWholeEncodedString()
    {
        // 超过一个编码块,且含有 4 字节字符,确认分块编码不会在块边界上改变结果
        var content = string.Concat(Enumerable.Repeat("a😀中", 5_000));
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes("text\0" + content));
        Assert.Equal(Convert.ToHexStringLower(digest.AsSpan(0, 16)), ClipBuilder.Hash(ClipKind.Text, content));
    }

    /// <summary>身份含类型:首尾空白不同的两份必须被判成同一类型,才会并成一条。</summary>
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("#ff8800")]
    [InlineData("let value = compute()\nreturn value")]
    [InlineData("plain words")]
    [InlineData("/tmp/report.pdf")]
    public void WhitespaceVariantsAreClassifiedAlike(string text) =>
        Assert.Equal(ContentClassifier.Classify(text), ContentClassifier.Classify($"\n {text} \t\n"));
}
