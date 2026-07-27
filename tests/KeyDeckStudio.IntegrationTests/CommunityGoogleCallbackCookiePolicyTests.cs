using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityGoogleCallbackCookiePolicyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WriteDescriptorIsExactAndAlignedWithTheAttempt()
    {
        var expiresAt =
            Now.Add(CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime);

        var descriptor =
            CommunityGoogleCallbackCookiePolicy.CreateWrite(Now, expiresAt);

        Assert.Equal(IdentityContractValidator.CurrentVersion, descriptor.Version);
        Assert.Equal("__Secure-KeyDeckGoogleCorrelation", descriptor.Name);
        Assert.Equal(
            CommunityGoogleAuthorizationRequestBuilder.CallbackPath,
            descriptor.Path);
        Assert.True(descriptor.Secure);
        Assert.True(descriptor.HttpOnly);
        Assert.Equal(CommunityCallbackCookieSameSite.Lax, descriptor.SameSite);
        Assert.Equal(
            CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime,
            descriptor.MaxAge);
        Assert.Equal(Now, descriptor.CreatedAt);
        Assert.Equal(expiresAt, descriptor.ExpiresAt);
        Assert.False(descriptor.IsDeletion);
        CommunityGoogleCallbackCookiePolicy.Validate(descriptor);
    }

    [Fact]
    public void DeletionDescriptorExpiresOnlyTheExactCookieScope()
    {
        var descriptor = CommunityGoogleCallbackCookiePolicy.CreateDeletion();

        Assert.Equal(CommunityGoogleCallbackCookiePolicy.Name, descriptor.Name);
        Assert.Equal(CommunityGoogleCallbackCookiePolicy.Path, descriptor.Path);
        Assert.True(descriptor.Secure);
        Assert.True(descriptor.HttpOnly);
        Assert.Equal(CommunityCallbackCookieSameSite.Lax, descriptor.SameSite);
        Assert.Equal(TimeSpan.Zero, descriptor.MaxAge);
        Assert.Equal(DateTimeOffset.UnixEpoch, descriptor.CreatedAt);
        Assert.Equal(DateTimeOffset.UnixEpoch, descriptor.ExpiresAt);
        Assert.True(descriptor.IsDeletion);
        CommunityGoogleCallbackCookiePolicy.Validate(descriptor);
    }

    [Fact]
    public void InvalidWriteTimesAreRejected()
    {
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now.ToOffset(TimeSpan.FromHours(3)),
                Now.AddMinutes(5)));
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now,
                Now.AddMinutes(5).ToOffset(TimeSpan.FromHours(3))));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CommunityGoogleCallbackCookiePolicy.CreateWrite(Now, Now));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CommunityGoogleCallbackCookiePolicy.CreateWrite(
                Now,
                Now.Add(
                    CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime)
                    .AddTicks(1)));
    }

    [Fact]
    public void EveryHostileMetadataMutationFailsClosed()
    {
        var valid = CommunityGoogleCallbackCookiePolicy.CreateWrite(
            Now,
            Now.Add(CommunityGoogleAuthorizationAttemptPreparer.AttemptLifetime));
        CommunityGoogleCallbackCookieDescriptor[] invalid =
        [
            valid with { Version = 2 },
            valid with { Name = "KeyDeckGoogleCorrelation" },
            valid with { Path = "/" },
            valid with { Secure = false },
            valid with { HttpOnly = false },
            valid with { SameSite = (CommunityCallbackCookieSameSite)1 },
            valid with { MaxAge = TimeSpan.Zero },
            valid with { CreatedAt = valid.CreatedAt.AddSeconds(1) },
            valid with { ExpiresAt = valid.ExpiresAt.AddSeconds(1) },
            valid with { IsDeletion = true },
        ];

        Assert.All(
            invalid,
            descriptor => Assert.Throws<ArgumentException>(
                () => CommunityGoogleCallbackCookiePolicy.Validate(descriptor)));
    }

    [Fact]
    public void HostileDeletionMutationFailsClosed()
    {
        var deletion = CommunityGoogleCallbackCookiePolicy.CreateDeletion();

        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackCookiePolicy.Validate(
                deletion with { MaxAge = TimeSpan.FromSeconds(1) }));
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackCookiePolicy.Validate(
                deletion with { ExpiresAt = Now }));
        Assert.Throws<ArgumentException>(
            () => CommunityGoogleCallbackCookiePolicy.Validate(
                deletion with { IsDeletion = false }));
    }

    [Fact]
    public void DiagnosticsDoNotRevealTimestampOrCookieScopeText()
    {
        var descriptor = CommunityGoogleCallbackCookiePolicy.CreateWrite(
            Now,
            Now.AddMinutes(5));
        var text = descriptor.ToString();

        Assert.DoesNotContain(descriptor.Name, text, StringComparison.Ordinal);
        Assert.DoesNotContain(descriptor.Path, text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            descriptor.CreatedAt.ToString("O"),
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            descriptor.ExpiresAt.ToString("O"),
            text,
            StringComparison.Ordinal);
    }
}
