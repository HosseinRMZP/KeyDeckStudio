using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>Closed same-site policy understood by a future host adapter.</summary>
internal enum CommunityCallbackCookieSameSite
{
    Lax = 0,
}

/// <summary>
/// Framework-neutral metadata for writing or deleting the callback correlation cookie.
/// It intentionally contains no cookie value.
/// </summary>
internal sealed record CommunityGoogleCallbackCookieDescriptor(
    int Version,
    string Name,
    string Path,
    bool Secure,
    bool HttpOnly,
    CommunityCallbackCookieSameSite SameSite,
    TimeSpan MaxAge,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    bool IsDeletion)
{
    public override string ToString() =>
        $"{nameof(CommunityGoogleCallbackCookieDescriptor)} {{ Version = {Version}, " +
        $"Name = [FIXED], Path = [FIXED], Secure = {Secure}, HttpOnly = {HttpOnly}, " +
        $"SameSite = {SameSite}, MaxAge = [BOUNDED], CreatedAt = [REDACTED], " +
        $"ExpiresAt = [REDACTED], " +
        $"IsDeletion = {IsDeletion} }}";
}

/// <summary>Exact fail-closed cookie metadata policy with no HTTP behavior.</summary>
internal static class CommunityGoogleCallbackCookiePolicy
{
    internal const string Name = "__Secure-KeyDeckGoogleCorrelation";
    internal const string Path = CommunityGoogleAuthorizationRequestBuilder.CallbackPath;

    internal static CommunityGoogleCallbackCookieDescriptor CreateWrite(
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt)
    {
        ValidateUtc(createdAt, nameof(createdAt));
        ValidateUtc(expiresAt, nameof(expiresAt));
        var maxAge = expiresAt - createdAt;
        if (maxAge <= TimeSpan.Zero ||
            maxAge > CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expiresAt),
                "Callback cookie lifetime must be positive and bounded by the attempt.");
        }

        var descriptor = Exact(maxAge, createdAt, expiresAt, isDeletion: false);
        Validate(descriptor);
        return descriptor;
    }

    internal static CommunityGoogleCallbackCookieDescriptor CreateDeletion()
    {
        var descriptor = Exact(
            TimeSpan.Zero,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            isDeletion: true);
        Validate(descriptor);
        return descriptor;
    }

    internal static void Validate(CommunityGoogleCallbackCookieDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (descriptor.Version != IdentityContractValidator.CurrentVersion ||
            !string.Equals(descriptor.Name, Name, StringComparison.Ordinal) ||
            !string.Equals(descriptor.Path, Path, StringComparison.Ordinal) ||
            !descriptor.Secure ||
            !descriptor.HttpOnly ||
            descriptor.SameSite != CommunityCallbackCookieSameSite.Lax ||
            descriptor.CreatedAt.Offset != TimeSpan.Zero ||
            descriptor.ExpiresAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Callback cookie metadata is not the exact reviewed policy.",
                nameof(descriptor));
        }

        if (descriptor.IsDeletion)
        {
            if (descriptor.MaxAge != TimeSpan.Zero ||
                descriptor.CreatedAt != DateTimeOffset.UnixEpoch ||
                descriptor.ExpiresAt != DateTimeOffset.UnixEpoch)
            {
                throw new ArgumentException(
                    "Callback cookie deletion metadata is invalid.",
                    nameof(descriptor));
            }

            return;
        }

        if (descriptor.MaxAge <= TimeSpan.Zero ||
            descriptor.MaxAge >
                CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime ||
            descriptor.CreatedAt <= DateTimeOffset.UnixEpoch ||
            descriptor.ExpiresAt <= descriptor.CreatedAt ||
            descriptor.ExpiresAt - descriptor.CreatedAt != descriptor.MaxAge)
        {
            throw new ArgumentException(
                "Callback cookie write metadata is invalid.",
                nameof(descriptor));
        }
    }

    private static CommunityGoogleCallbackCookieDescriptor Exact(
        TimeSpan maxAge,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        bool isDeletion) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Name,
            Path,
            Secure: true,
            HttpOnly: true,
            CommunityCallbackCookieSameSite.Lax,
            maxAge,
            createdAt,
            expiresAt,
            isDeletion);

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException(
                "Timestamp must be represented in UTC.",
                parameterName);
        }
    }
}
