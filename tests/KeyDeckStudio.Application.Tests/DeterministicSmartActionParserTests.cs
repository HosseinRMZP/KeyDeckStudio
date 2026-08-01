using KeyDeckStudio.Application.SmartActions;

namespace KeyDeckStudio.Application.Tests;

public sealed class DeterministicSmartActionParserTests
{
    [Theory]
    [InlineData("نوت پد را باز کن")]
    [InlineData("Open Notepad")]
    public void NotepadRequestProducesTypedProposal(string prompt)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.True(result.IsSuccess);
        Assert.Equal(SmartActionProposalKind.Notepad, result.Proposal!.Kind);
    }

    [Theory]
    [InlineData("یک صدای انتخابی پخش کن")]
    [InlineData("play an audio file")]
    public void AudioRequestProducesPickerProposal(string prompt)
    {
        Assert.Equal(SmartActionProposalKind.Audio, DeterministicSmartActionParser.Parse(prompt).Proposal!.Kind);
    }

    [Theory]
    [InlineData("این برنامه را باز کن")]
    [InlineData("launch an application")]
    public void ApplicationRequestProducesPickerProposal(string prompt)
    {
        Assert.Equal(SmartActionProposalKind.Application, DeterministicSmartActionParser.Parse(prompt).Proposal!.Kind);
    }

    [Theory]
    [InlineData("سایت https://example.com/path?q=1 را باز کن", "https://example.com/path?q=1")]
    [InlineData("open website https://example.com/docs", "https://example.com/docs")]
    public void WebsiteRequestPreservesOnlyExplicitNormalizedHttpsUrl(string prompt, string expected)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.True(result.IsSuccess);
        Assert.Equal(SmartActionProposalKind.Website, result.Proposal!.Kind);
        Assert.Equal(expected, result.Proposal.WebsiteUrl);
        Assert.Null(result.Proposal.TextValue);
    }

    [Theory]
    [InlineData("سایت http://example.com را باز کن")]
    [InlineData("open https://user:password@example.com")]
    [InlineData("open https://example.com and https://example.org")]
    public void UnsafeExplicitWebsiteAddressFailsClosed(string prompt)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Proposal);
        Assert.Equal(SmartActionParseStatus.InvalidWebsiteUrl, result.Status);
    }

    [Theory]
    [InlineData("نوت پد را باز کن و بعد بنویس: سلام دنیا", "سلام دنیا")]
    [InlineData("open Notepad and then type \"Hello world\"", "Hello world")]
    public void OrderedNotepadTextRequestProducesReviewedFixedSequence(string prompt, string expectedText)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.True(result.IsSuccess);
        Assert.Equal(SmartActionProposalKind.NotepadTextSequence, result.Proposal!.Kind);
        Assert.Equal(expectedText, result.Proposal.TextValue);
        Assert.Equal(DeterministicSmartActionParser.NotepadTextDelayMilliseconds, result.Proposal.DelayMilliseconds);
    }

    [Theory]
    [InlineData("بنویس: سلام و بعد نوت پد را باز کن")]
    [InlineData("type \"hello\" then open Notepad")]
    [InlineData("نوت پد بنویس: سلام")]
    public void AmbiguousOrReversedNotepadTextRequestFailsClosed(string prompt)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(SmartActionParseStatus.AmbiguousSequenceOrder, result.Status);
    }

    [Theory]
    [InlineData("وقتی کلید را زدم بنویس: سلام دنیا", "سلام دنیا")]
    [InlineData("تایپ کن «سلام، حالت چطوره؟»", "سلام، حالت چطوره؟")]
    [InlineData("type \"Hello world\"", "Hello world")]
    public void TextRequestExtractsOnlyExplicitValue(string prompt, string expected)
    {
        var result = DeterministicSmartActionParser.Parse(prompt);

        Assert.True(result.IsSuccess);
        Assert.Equal(SmartActionProposalKind.Text, result.Proposal!.Kind);
        Assert.Equal(expected, result.Proposal.TextValue);
    }

    [Fact]
    public void TextIntentWithoutValueRequiresMoreInput()
    {
        Assert.Equal(SmartActionParseStatus.TextValueRequired, DeterministicSmartActionParser.Parse("یک متن بنویس").Status);
    }

    [Fact]
    public void MultilineTextIsRejected()
    {
        Assert.Equal(
            SmartActionParseStatus.InvalidTextValue,
            DeterministicSmartActionParser.Parse("بنویس: خط اول\nخط دوم").Status);
    }

    [Fact]
    public void OversizedPromptIsRejectedBeforeParsing()
    {
        Assert.Equal(
            SmartActionParseStatus.PromptTooLong,
            DeterministicSmartActionParser.Parse(new string('x', DeterministicSmartActionParser.MaximumPromptLength + 1)).Status);
    }

    [Fact]
    public void UnsupportedRequestDoesNotProduceProposal()
    {
        var result = DeterministicSmartActionParser.Parse("نور اتاق را آبی کن");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Proposal);
        Assert.Equal(SmartActionParseStatus.MoreDetailRequired, result.Status);
    }
}
