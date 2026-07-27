using System.Security.Cryptography;
using System.Text;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed completion outcomes safe above the provider boundary.</summary>
public enum CommunityGoogleCallbackCompletionStatus
{
    Verified = 0,
    Cancelled = 1,
    Failed = 2,
}

/// <summary>Redacted completion result containing identity only after verification.</summary>
public sealed record CommunityGoogleCallbackCompletionResult(
    CommunityGoogleCallbackCompletionStatus Status,
    ExternalIdentityKey? VerifiedIdentity)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleCallbackCompletionResult)} {{ Status = {Status}, " +
        $"VerifiedIdentity = {(VerifiedIdentity is null ? "[MISSING]" : "[REDACTED]")} }}";
}

/// <summary>
/// Unregistered callback coordinator over atomic state, one-use verifier and exchange ports.
/// </summary>
internal sealed class CommunityGoogleAuthorizationCallbackCoordinator
{
    private readonly IProviderAuthorizationAttemptConsumer attemptConsumer;
    private readonly ICommunityProviderPkceVerifierConsumer verifierConsumer;
    private readonly ICommunityGoogleAuthorizationCodeExchange exchange;

    internal CommunityGoogleAuthorizationCallbackCoordinator(
        IProviderAuthorizationAttemptConsumer attemptConsumer,
        ICommunityProviderPkceVerifierConsumer verifierConsumer,
        ICommunityGoogleAuthorizationCodeExchange exchange)
    {
        ArgumentNullException.ThrowIfNull(attemptConsumer);
        ArgumentNullException.ThrowIfNull(verifierConsumer);
        ArgumentNullException.ThrowIfNull(exchange);
        this.attemptConsumer = attemptConsumer;
        this.verifierConsumer = verifierConsumer;
        this.exchange = exchange;
    }

    /// <summary>Completes one normalized callback without retaining any proof value.</summary>
    internal async ValueTask<CommunityGoogleCallbackCompletionResult> CompleteAsync(
        CommunityGoogleAuthorizationCallback callback,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        try
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(callback);
            ValidateObservedAt(observedAt);
        }
        catch (ArgumentException)
        {
            return Failed();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var stateHash = HashCorrelation(callback.State);
        var consumeRequest = new ProviderAuthorizationAttemptConsumeRequest(
            IdentityContractValidator.CurrentVersion,
            callback.AuthorizationAttemptId,
            stateHash,
            observedAt);
        ProviderAuthorizationAttemptConsumeResult consumed;
        try
        {
            consumed = await attemptConsumer.TryConsumeAsync(
                consumeRequest,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Failed();
        }

        if (consumed.Status != ProviderAuthorizationAttemptConsumeStatus.Consumed ||
            consumed.ConsumedState is null)
        {
            return Failed();
        }

        CommunityTransientSecretTakeResult verifierResult;
        try
        {
            verifierResult = verifierConsumer.TryTakeProviderVerifier(
                consumed.ConsumedState.ProviderSecretLease,
                observedAt);
        }
        catch
        {
            return Failed();
        }

        using var verifier = verifierResult.Secret;
        if (verifierResult.Status != CommunityTransientSecretTakeStatus.Taken ||
            verifier is null)
        {
            return Failed();
        }

        if (callback.Error is not null)
        {
            return callback.Error == CommunityGoogleAuthorizationError.AccessDenied
                ? new CommunityGoogleCallbackCompletionResult(
                    CommunityGoogleCallbackCompletionStatus.Cancelled,
                    null)
                : Failed();
        }

        using var code = CreateSecret(callback.AuthorizationCode!);
        var exchangeRequest = new CommunityGoogleAuthorizationCodeExchangeRequest(
            IdentityContractValidator.CurrentVersion,
            consumed.ConsumedState,
            code,
            verifier);
        try
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(exchangeRequest);
            var exchanged = await exchange.ExchangeAndVerifyAsync(
                exchangeRequest,
                cancellationToken).ConfigureAwait(false);
            CommunityGoogleAuthorizationCallbackPolicy.Validate(exchanged);
            return exchanged.Status == CommunityGoogleCodeExchangeStatus.Verified
                ? new CommunityGoogleCallbackCompletionResult(
                    CommunityGoogleCallbackCompletionStatus.Verified,
                    exchanged.VerifiedIdentity)
                : Failed();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return Failed();
        }
    }

    private static string HashCorrelation(string value)
    {
        var temporary = Encoding.ASCII.GetBytes(value);
        try
        {
            Span<byte> hash = stackalloc byte[32];
            SHA256.HashData(temporary, hash);
            return Convert.ToBase64String(hash)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static ProtectedConfigurationSecret CreateSecret(string value)
    {
        var temporary = Encoding.ASCII.GetBytes(value);
        try
        {
            return ProtectedConfigurationSecret.Create(temporary);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temporary);
        }
    }

    private static void ValidateObservedAt(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Observed time must be represented in UTC.", nameof(value));
        }
    }

    private static CommunityGoogleCallbackCompletionResult Failed() =>
        new(CommunityGoogleCallbackCompletionStatus.Failed, null);
}
