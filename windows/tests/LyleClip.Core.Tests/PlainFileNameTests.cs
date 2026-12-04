using LyleClip.Core.Storage;

namespace LyleClip.Core.Tests;

public sealed class PlainFileNameTests
{
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef.png")]
    [InlineData("a_b-c.jpeg")]
    [InlineData("x")]
    [InlineData("a.b.c")]
    [InlineData("a..b")]
    [InlineData("CON1.png")]
    [InlineData("COM10.png")]
    [InlineData("console.png")]
    public void OrdinaryNamesAreAccepted(string name) => Assert.True(PlainFileName.IsValid(name));

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("name.")]
    [InlineData("name.png.")]
    [InlineData("../escape.png")]
    [InlineData("..\\escape.png")]
    [InlineData("sub/file.png")]
    [InlineData("sub\\file.png")]
    [InlineData("C:file.png")]
    [InlineData("C:\\file.png")]
    [InlineData("file.png:stream")]
    [InlineData("a b.png")]
    [InlineData("tab\t.png")]
    [InlineData("nul\0.png")]
    [InlineData("é.png")]
    [InlineData("a*b")]
    [InlineData("a?b")]
    [InlineData("a\"b")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a|b")]
    [InlineData("~tmp")]
    [InlineData("CLOCK$")]
    public void NamesThatCouldLeaveTheDirectoryOrHitTheFileSystemSpecially(string name) => Assert.False(PlainFileName.IsValid(name));

    /// <summary>Windows 把这些名字当设备,无论带不带扩展名、大小写如何。</summary>
    [Theory]
    [InlineData("CON")]
    [InlineData("con")]
    [InlineData("Con.png")]
    [InlineData("PRN")]
    [InlineData("AUX.txt")]
    [InlineData("NUL")]
    [InlineData("nul.tar.gz")]
    [InlineData("COM1")]
    [InlineData("com9.png")]
    [InlineData("LPT1")]
    [InlineData("lpt9.png")]
    public void ReservedDeviceNamesAreRejected(string name) => Assert.False(PlainFileName.IsValid(name));
}
