using KeyDeckStudio.Community.Api;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleAuthorizationCallbackQueryParserTests
{
    private static readonly string State = Encode(0x31);

    [Fact]
    public void ExactCodeQueryProducesOnlyNormalizedCallback()
    {
        var attemptId = Guid.NewGuid();
        var parsed = CommunityGoogleAuthorizationCallbackQueryParser.TryParse(
            attemptId,
            [
                Pair("code", "4/provider+code"),
                Pair("state", State),
            ],
            out var callback);

        Assert.True(parsed);
        Assert.Equal(attemptId, callback!.AuthorizationAttemptId);
        Assert.Equal(State, callback.State);
        Assert.Equal("4/provider+code", callback.AuthorizationCode);
        Assert.Null(callback.Error);
        Assert.DoesNotContain(State, callback.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("4/provider+code", callback.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("access_denied", CommunityGoogleAuthorizationError.AccessDenied)]
    [InlineData("server_error", CommunityGoogleAuthorizationError.ServerError)]
    [InlineData(
        "temporarily_unavailable",
        CommunityGoogleAuthorizationError.TemporarilyUnavailable)]
    public void ExactClosedErrorIsMappedWithoutRetainingProviderText(
        string value,
        CommunityGoogleAuthorizationError expected)
    {
        var parsed = CommunityGoogleAuthorizationCallbackQueryParser.TryParse(
            Guid.NewGuid(),
            [
                Pair("state", State),
                Pair("error", value),
            ],
            out var callback);

        Assert.True(parsed);
        Assert.Equal(expected, callback!.Error);
        Assert.Null(callback.AuthorizationCode);
        Assert.DoesNotContain(value, callback.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(InvalidQuery.EmptyAttemptId)]
    [InlineData(InvalidQuery.MissingState)]
    [InlineData(InvalidQuery.MissingOutcome)]
    [InlineData(InvalidQuery.CodeAndError)]
    [InlineData(InvalidQuery.DuplicateState)]
    [InlineData(InvalidQuery.DuplicateCode)]
    [InlineData(InvalidQuery.DuplicateError)]
    [InlineData(InvalidQuery.UnknownField)]
    [InlineData(InvalidQuery.AttemptIdInQuery)]
    [InlineData(InvalidQuery.WrongCase)]
    [InlineData(InvalidQuery.EmptyValue)]
    [InlineData(InvalidQuery.NullValue)]
    [InlineData(InvalidQuery.OversizedCode)]
    [InlineData(InvalidQuery.ControlInCode)]
    [InlineData(InvalidQuery.InvalidState)]
    [InlineData(InvalidQuery.UnknownError)]
    public void AmbiguousOrInvalidDecodedQueryFailsClosed(InvalidQuery invalid)
    {
        var attemptId = invalid == InvalidQuery.EmptyAttemptId
            ? Guid.Empty
            : Guid.NewGuid();
        var parameters = InvalidParameters(invalid);

        var parsed = CommunityGoogleAuthorizationCallbackQueryParser.TryParse(
            attemptId,
            parameters,
            out var callback);

        Assert.False(parsed);
        Assert.Null(callback);
    }

    [Fact]
    public void NullParameterCollectionIsAProgrammerError()
    {
        Assert.Throws<ArgumentNullException>(
            () => CommunityGoogleAuthorizationCallbackQueryParser.TryParse(
                Guid.NewGuid(),
                null!,
                out _));
    }

    private static IReadOnlyList<KeyValuePair<string, string?>> InvalidParameters(
        InvalidQuery invalid) =>
        invalid switch
        {
            InvalidQuery.MissingState =>
                [Pair("code", "4/provider-code")],
            InvalidQuery.MissingOutcome =>
                [Pair("state", State)],
            InvalidQuery.CodeAndError =>
                [
                    Pair("state", State),
                    Pair("code", "4/provider-code"),
                    Pair("error", "access_denied"),
                ],
            InvalidQuery.DuplicateState =>
                [Pair("state", State), Pair("state", State)],
            InvalidQuery.DuplicateCode =>
                [Pair("code", "first"), Pair("code", "second")],
            InvalidQuery.DuplicateError =>
                [Pair("error", "server_error"), Pair("error", "access_denied")],
            InvalidQuery.UnknownField =>
                [Pair("state", State), Pair("scope", "openid")],
            InvalidQuery.AttemptIdInQuery =>
                [
                    Pair("state", State),
                    Pair("code", "4/provider-code"),
                    Pair("attempt_id", Guid.NewGuid().ToString("D")),
                ],
            InvalidQuery.WrongCase =>
                [Pair("State", State), Pair("code", "4/provider-code")],
            InvalidQuery.EmptyValue =>
                [Pair("state", State), Pair("code", string.Empty)],
            InvalidQuery.NullValue =>
                [Pair("state", State), Pair("code", null)],
            InvalidQuery.OversizedCode =>
                [Pair("state", State), Pair("code", new string('a', 2049))],
            InvalidQuery.ControlInCode =>
                [Pair("state", State), Pair("code", "code\ninjection")],
            InvalidQuery.InvalidState =>
                [Pair("state", new string('a', 42)), Pair("code", "4/provider-code")],
            InvalidQuery.UnknownError =>
                [Pair("state", State), Pair("error", "invalid_request")],
            _ =>
                [Pair("state", State), Pair("code", "4/provider-code")],
        };

    private static KeyValuePair<string, string?> Pair(string name, string? value) =>
        new(name, value);

    private static string Encode(byte value) =>
        Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public enum InvalidQuery
    {
        EmptyAttemptId,
        MissingState,
        MissingOutcome,
        CodeAndError,
        DuplicateState,
        DuplicateCode,
        DuplicateError,
        UnknownField,
        AttemptIdInQuery,
        WrongCase,
        EmptyValue,
        NullValue,
        OversizedCode,
        ControlInCode,
        InvalidState,
        UnknownError,
    }
}
