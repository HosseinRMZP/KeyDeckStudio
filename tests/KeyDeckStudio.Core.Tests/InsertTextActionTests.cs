using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class InsertTextActionTests
{
    [Fact]
    public void ConstructorPreservesApprovedUnicodeText()
    {
        const string text = "سلام، این متن با کیبورد اضافی نوشته شد.";

        var action = new InsertTextAction(text);

        Assert.Equal(text, action.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("line one\nline two")]
    [InlineData("text\tvalue")]
    public void ConstructorRejectsEmptyOrControlCharacterText(string text)
    {
        Assert.ThrowsAny<ArgumentException>(() => new InsertTextAction(text));
    }

    [Fact]
    public void ConstructorRejectsTextBeyondMaximumLength()
    {
        var text = new string('x', InsertTextAction.MaximumTextLength + 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => new InsertTextAction(text));
    }

    [Theory]
    [InlineData(0x41, true)]
    [InlineData(0x64, true)]
    [InlineData(0x20, true)]
    [InlineData(0x70, false)]
    [InlineData(0x25, false)]
    public void CharacterProducingVirtualKeysAreClassified(ushort virtualKey, bool expected)
    {
        Assert.Equal(expected, InsertTextAction.IsCharacterProducingVirtualKey(virtualKey));
    }
}
