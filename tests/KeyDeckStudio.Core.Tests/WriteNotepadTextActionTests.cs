using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class WriteNotepadTextActionTests
{
    [Fact]
    public void ExplicitSingleLineTextIsRetained()
    {
        var action = new WriteNotepadTextAction("سلام دنیا");

        Assert.Equal("سلام دنیا", action.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("line one\nline two")]
    public void InvalidTextIsRejected(string text)
    {
        Assert.ThrowsAny<ArgumentException>(() => new WriteNotepadTextAction(text));
    }

    [Fact]
    public void OversizedTextIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WriteNotepadTextAction(new string('x', InsertTextAction.MaximumTextLength + 1)));
    }
}
