using LyleClip.Core.Clips;

namespace LyleClip.Presentation.Tests;

public sealed class ClipItemActionTests
{
    [Fact]
    public void MenuActionsFollowTheContentKind()
    {
        Assert.Equal([ClipItemAction.OpenLink], ClipItemActions.Available(ClipKind.Link));
        Assert.Equal([ClipItemAction.ShowInFileExplorer], ClipItemActions.Available(ClipKind.File));
        foreach (var kind in new[] { ClipKind.Text, ClipKind.Code, ClipKind.Image })
        {
            Assert.Equal([ClipItemAction.SaveToFile], ClipItemActions.Available(kind));
        }
        Assert.Empty(ClipItemActions.Available(ClipKind.Color));
    }
}
