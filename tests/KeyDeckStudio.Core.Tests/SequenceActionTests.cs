using KeyDeckStudio.Core.Actions;

namespace KeyDeckStudio.Core.Tests;

public sealed class SequenceActionTests
{
    [Theory]
    [InlineData(49)]
    [InlineData(10_001)]
    public void DelayOutsideSafetyBoundaryIsRejected(int milliseconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DelayAction(milliseconds));
    }

    [Fact]
    public void CombinedDelayOutsideSequenceBoundaryIsRejected()
    {
        var actions = Enumerable.Range(0, 4)
            .Select(_ => (BindingAction)new DelayAction(10_000));

        Assert.Throws<ArgumentException>(() => new SequenceAction(actions));
    }

    [Fact]
    public void ConstructorPreservesBoundedLeafOrder()
    {
        BindingAction[] actions =
        [
            LaunchApplicationAction.CreateNotepad(),
            new PlayAudioAction(Path.Combine(AppContext.BaseDirectory, "voice.wav")),
        ];

        var sequence = new SequenceAction(actions);

        Assert.Equal(actions, sequence.Actions);
        Assert.False(sequence.StartsWithText);
    }

    [Fact]
    public void TextMayBeTheFirstStepOnly()
    {
        var sequence = new SequenceAction(
            [new InsertTextAction("approved"), LaunchApplicationAction.CreateNotepad()]);

        Assert.True(sequence.StartsWithText);
        Assert.Throws<ArgumentException>(() => new SequenceAction(
            [LaunchApplicationAction.CreateNotepad(), new InsertTextAction("unsafe position")]));
    }

    [Fact]
    public void NestedSequenceIsRejected()
    {
        var nested = new SequenceAction(
            [LaunchApplicationAction.CreateNotepad(), LaunchApplicationAction.CreateNotepad()]);

        Assert.Throws<ArgumentException>(() => new SequenceAction(
            [nested, LaunchApplicationAction.CreateNotepad()]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void ActionCountIsBounded(int count)
    {
        var actions = Enumerable.Range(0, count)
            .Select(_ => (BindingAction)LaunchApplicationAction.CreateNotepad());

        Assert.Throws<ArgumentOutOfRangeException>(() => new SequenceAction(actions));
    }
}
