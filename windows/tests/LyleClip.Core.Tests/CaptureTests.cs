using LyleClip.Core.Clips;
using LyleClip.Core.Settings;

namespace LyleClip.Core.Tests;

public class CaptureTests
{
    private static readonly ExclusionPolicy DefaultPolicy = new(new ExclusionRules());

    // MARK: ExclusionPolicy

    [Fact]
    public void IgnoresPasswordManagersByDefault()
    {
        Assert.True(DefaultPolicy.ShouldIgnore("1password.exe", [], "x"));
        Assert.True(DefaultPolicy.ShouldIgnore("keepassxc.exe", [], "x"));
        Assert.False(DefaultPolicy.ShouldIgnore("chrome.exe", [], "x"));
    }

    [Fact]
    public void ApplicationNamesAreMatchedWithoutRegardToCase() => Assert.True(DefaultPolicy.ShouldIgnore("KeePassXC.EXE", [], "x"));

    [Theory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    [InlineData("CanIncludeInClipboardHistory=0")]
    public void IgnoresContentThatDeclaresItselfPrivate(string format)
    {
        Assert.True(DefaultPolicy.ShouldIgnore(null, ["CF_UNICODETEXT", format], null));
        Assert.True(DefaultPolicy.ShouldIgnore(null, [format.ToUpperInvariant()], null));
    }

    [Fact]
    public void OrdinaryFormatsAreNotIgnored() => Assert.False(DefaultPolicy.ShouldIgnore(null, ["CF_UNICODETEXT", "HTML Format"], null));

    [Fact]
    public void IgnoresTextMatchingRegex()
    {
        var policy = new ExclusionPolicy(new ExclusionRules { RegexPatterns = [@"^sk-[A-Za-z0-9]{8,}$", "(unterminated"] });
        Assert.True(policy.ShouldIgnore(null, [], "sk-abcdefgh1234"));
        Assert.False(policy.ShouldIgnore(null, [], "hello"));
    }

    [Fact]
    public void ARegexThatRunsAwayIsTreatedAsNoMatchInsteadOfFreezingCapture()
    {
        var policy = new ExclusionPolicy(new ExclusionRules { RegexPatterns = ["^(a+)+$"] });
        var hostile = new string('a', 60) + "!";
        var cost = CpuTime.Of(() => Assert.False(policy.ShouldIgnore(null, [], hostile)));
        Assert.True(cost < 2, $"matching took {cost:F2}s of CPU");
    }

    [Fact]
    public void ValidatesRegexSyntax()
    {
        Assert.True(ExclusionPolicy.IsValidPattern("^a+$"));
        Assert.False(ExclusionPolicy.IsValidPattern("(unterminated"));
    }

    // MARK: ClipBuilder

    [Fact]
    public void BuildsClassifiedTextDraft()
    {
        var snapshot = new ClipboardSnapshot { Text = "https://example.com", SourceAppId = "chrome.exe", SourceName = "Chrome" };
        var draft = ClipBuilder.Draft(snapshot, DefaultPolicy)!;
        Assert.Equal(ClipKind.Link, draft.Kind);
        Assert.Equal("https://example.com", draft.Content);
        Assert.Equal("Chrome", draft.SourceName);
    }

    [Fact]
    public void HandWrittenTextIsClassifiedAndSizeLimitedButNeverFilteredByRules()
    {
        var link = ClipBuilder.Draft("https://example.com")!;
        Assert.Equal(ClipKind.Link, link.Kind);
        Assert.Null(link.SourceAppId);
        Assert.Equal(ClipBuilder.Hash(ClipKind.Link, "https://example.com"), link.Hash);

        // 手写内容里恰好出现被忽略规则命中的字样也要保存:规则只用于过滤"别处复制来的"内容
        Assert.NotNull(ClipBuilder.Draft("sk-abcdefgh1234"));
        Assert.Null(ClipBuilder.Draft(" \n\t "));
        Assert.Null(ClipBuilder.Draft("too long", new CaptureLimits { MaxTextBytes = 4 }));
    }

    [Fact]
    public void HashIsStableAndSensitiveToKindAndContent()
    {
        Assert.Equal(ClipBuilder.Hash(ClipKind.Text, "a"), ClipBuilder.Hash(ClipKind.Text, "a"));
        Assert.NotEqual(ClipBuilder.Hash(ClipKind.Text, "a"), ClipBuilder.Hash(ClipKind.Text, "b"));
        Assert.NotEqual(ClipBuilder.Hash(ClipKind.Text, "a"), ClipBuilder.Hash(ClipKind.Code, "a"));
    }

    [Fact]
    public void FilesBeatTextAndTextBeatsImage()
    {
        var files = new ClipboardSnapshot { Text = "report.pdf", ImageData = [1], FilePaths = [@"C:\tmp\a.pdf", @"C:\tmp\b.png"] };
        var fileDraft = ClipBuilder.Draft(files, DefaultPolicy)!;
        Assert.Equal(ClipKind.File, fileDraft.Kind);
        Assert.Equal("C:\\tmp\\a.pdf\nC:\\tmp\\b.png", fileDraft.Content);

        var mixed = new ClipboardSnapshot { Text = "cell value", ImageData = [1, 2, 3] };
        Assert.Equal(ClipKind.Text, ClipBuilder.Draft(mixed, DefaultPolicy)!.Kind);
    }

    [Fact]
    public void BuildsImageDraftWhenThereIsNoText()
    {
        var draft = ClipBuilder.Draft(new ClipboardSnapshot { ImageData = [1, 2, 3], ImageExtension = "bmp" }, DefaultPolicy)!;
        Assert.Equal(ClipKind.Image, draft.Kind);
        Assert.Equal("bmp", draft.ImageExtension);
        Assert.Equal(new byte[] { 1, 2, 3 }, draft.ImageData);
    }

    [Fact]
    public void RejectsEmptyExcludedAndOversizedContent()
    {
        Assert.Null(ClipBuilder.Draft(new ClipboardSnapshot { Text = " \n\t " }, DefaultPolicy));
        Assert.Null(ClipBuilder.Draft(new ClipboardSnapshot(), DefaultPolicy));
        Assert.Null(ClipBuilder.Draft(new ClipboardSnapshot { Text = "x", SourceAppId = "1password.exe" }, DefaultPolicy));

        var limits = new CaptureLimits { MaxTextBytes = 4, MaxImageBytes = 2, MaxRichBytes = 1 };
        Assert.Null(ClipBuilder.Draft(new ClipboardSnapshot { Text = "too long" }, DefaultPolicy, limits));
        Assert.Null(ClipBuilder.Draft(new ClipboardSnapshot { ImageData = [1, 2, 3] }, DefaultPolicy, limits));
    }

    [Fact]
    public void DropsOversizedRichPayloadButKeepsText()
    {
        var limits = new CaptureLimits { MaxTextBytes = 100, MaxImageBytes = 100, MaxRichBytes = 2 };
        var draft = ClipBuilder.Draft(new ClipboardSnapshot { Text = "hi", Rtf = [1, 2, 3], Html = [1] }, DefaultPolicy, limits)!;
        Assert.Null(draft.Rtf);
        Assert.Equal(new byte[] { 1 }, draft.Html);
    }

    [Fact]
    public void TheCaptureTimeIsTheDraftDate()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);
        Assert.Equal(now, ClipBuilder.Draft(new ClipboardSnapshot { Text = "x" }, DefaultPolicy, now: now)!.Date);
    }
}
