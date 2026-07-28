using System.Security.Cryptography;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityRefreshCredentialLeaseFactoryTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreatesIndependentIdsAndExactKeyedHash()
    {
        var keyBytes = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
        using var key = Key(keyBytes);
        var factory = new CommunityRefreshCredentialLeaseFactory(key);

        await using var lease = await factory.CreateAsync(
            Guid.NewGuid(),
            Now,
            CancellationToken.None);

        Assert.NotNull(lease);
        var credential = new byte[lease.Credential.Length];
        lease.Credential.CopyTo(credential);
        var expectedHash = HMACSHA256.HashData(keyBytes, credential);
        Assert.Equal(
            Convert.ToHexString(expectedHash),
            lease.Material.RefreshTokenHash);
        Assert.Equal(48, credential.Length);
        Assert.Equal(Now.AddDays(30), lease.Material.SessionExpiresAt);
        Assert.Equal(Now.AddDays(29), lease.Material.RefreshTokenExpiresAt);
        Assert.Equal(3, new[]
        {
            lease.Material.SessionId,
            lease.Material.TokenFamilyId,
            lease.Material.RefreshTokenRecordId,
        }.Distinct().Count());
        CryptographicOperations.ZeroMemory(credential);
        CryptographicOperations.ZeroMemory(expectedHash);
        CryptographicOperations.ZeroMemory(keyBytes);
    }

    [Fact]
    public async Task ConsecutiveLeasesHaveDifferentCredentialsAndIds()
    {
        using var key = Key(new byte[32]);
        var factory = new CommunityRefreshCredentialLeaseFactory(key);
        await using var first = await factory.CreateAsync(
            Guid.NewGuid(), Now, CancellationToken.None);
        await using var second = await factory.CreateAsync(
            Guid.NewGuid(), Now, CancellationToken.None);
        Assert.NotNull(first);
        Assert.NotNull(second);
        var firstBytes = new byte[first.Credential.Length];
        var secondBytes = new byte[second.Credential.Length];
        first.Credential.CopyTo(firstBytes);
        second.Credential.CopyTo(secondBytes);

        Assert.NotEqual(firstBytes, secondBytes);
        Assert.NotEqual(first.Material.SessionId, second.Material.SessionId);
        Assert.NotEqual(first.Material.RefreshTokenHash, second.Material.RefreshTokenHash);
        CryptographicOperations.ZeroMemory(firstBytes);
        CryptographicOperations.ZeroMemory(secondBytes);
    }

    [Fact]
    public async Task LeaseDisposalClearsCredential()
    {
        using var key = Key(new byte[32]);
        var lease = await new CommunityRefreshCredentialLeaseFactory(key).CreateAsync(
            Guid.NewGuid(), Now, CancellationToken.None);
        Assert.NotNull(lease);

        await lease.DisposeAsync();

        Assert.Equal(0, lease.Credential.Length);
        Assert.Throws<ObjectDisposedException>(
            () => lease.Credential.CopyTo(new byte[48]));
    }

    [Fact]
    public async Task DisposedHashKeyReturnsNoLease()
    {
        using var key = Key(new byte[32]);
        var factory = new CommunityRefreshCredentialLeaseFactory(key);
        key.Dispose();

        Assert.Null(await factory.CreateAsync(
            Guid.NewGuid(), Now, CancellationToken.None));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    [InlineData(64)]
    public void RejectsWrongHashKeyLength(int length)
    {
        using var secret = ProtectedConfigurationSecret.Create(new byte[length]);
        var built = CommunityRefreshTokenHashKeyHandle.Create(secret);

        Assert.False(built.IsValid);
        Assert.Equal(CommunityRefreshHashKeyBuildFailure.InvalidPayload, built.Failure);
        Assert.Null(built.Handle);
    }

    [Fact]
    public async Task InvalidInputAndCancellationDoNotGenerateLease()
    {
        using var key = Key(new byte[32]);
        var factory = new CommunityRefreshCredentialLeaseFactory(key);
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await factory.CreateAsync(
                Guid.Empty, Now, CancellationToken.None));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await factory.CreateAsync(
                Guid.NewGuid(), Now, cancellation.Token));
    }

    [Fact]
    public void DiagnosticsNeverExposeKey()
    {
        var keyBytes = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
        using var key = Key(keyBytes);

        var text = key.ToString();

        Assert.Contains("Key = [REDACTED]", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToHexString(keyBytes), text, StringComparison.Ordinal);
        CryptographicOperations.ZeroMemory(keyBytes);
    }

    private static CommunityRefreshTokenHashKeyHandle Key(byte[] bytes)
    {
        using var secret = ProtectedConfigurationSecret.Create(bytes);
        return CommunityRefreshTokenHashKeyHandle.Create(secret).Handle!;
    }
}
