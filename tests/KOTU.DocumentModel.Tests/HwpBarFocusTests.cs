using KOTU.Module.Document;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class HwpBarFocusTests
{
    private sealed record Node(Node? Parent = null, bool Interactive = false);

    private static bool IsBackground(Node? source, Node bar) =>
        HwpBarFocus.IsBackground(source, bar, node => node.Parent, node => node.Interactive);

    [Fact]
    public void InitialKeyboardFocusOnThePageHostBelongsToItsViewerOnly()
    {
        var pageHost = new Node();
        Assert.True(HwpBarFocus.IsNeutral(pageHost, pageHost, keyboard: true, shellOrOwner: false));
        Assert.False(HwpBarFocus.IsNeutral(new Node(), pageHost, keyboard: true, shellOrOwner: false));
        Assert.False(HwpBarFocus.IsNeutral(new Node(), pageHost, keyboard: false, shellOrOwner: false));
    }

    [Fact]
    public void InitialFocusAcceptsAnIdleShellButRespectsTabNavigation()
    {
        var pageHost = new Node();
        var shellButton = new Node();
        Assert.True(HwpBarFocus.IsNeutral(null, pageHost, keyboard: false, shellOrOwner: false));
        Assert.True(HwpBarFocus.IsNeutral(shellButton, pageHost, keyboard: false, shellOrOwner: true));
        Assert.False(HwpBarFocus.IsNeutral(shellButton, pageHost, keyboard: true, shellOrOwner: true));
    }

    [Fact]
    public void ShellAndNestedDocumentLabelsShareTheSameBar()
    {
        var shell = new Node();
        var background = new Node(shell);
        var allReadable = new Node(shell);
        var document = new Node(allReadable);
        var fileName = new Node(document);
        var position = new Node(new Node(document));
        Assert.True(IsBackground(shell, shell));
        Assert.True(IsBackground(background, shell));
        Assert.True(IsBackground(fileName, shell));
        Assert.True(IsBackground(position, shell));
    }

    [Fact]
    public void AControlOwnsItsEntireTemplateEvenWhenAnInnerLabelOrIconWasTapped()
    {
        var shell = new Node();
        var document = new Node(shell);
        var searchBox = new Node(document, Interactive: true);
        var button = new Node(document, Interactive: true);
        Assert.False(IsBackground(searchBox, shell));
        Assert.False(IsBackground(new Node(new Node(searchBox)), shell));
        Assert.False(IsBackground(new Node(button), shell));
    }

    [Fact]
    public void PopupDetachedContentAndAnIdenticalBarInAnotherWindowCannotTakeFocus()
    {
        var shell = new Node();
        Assert.False(IsBackground(null, shell));
        Assert.False(IsBackground(new Node(), shell));
        Assert.False(IsBackground(new Node(new Node()), shell));
    }
}
