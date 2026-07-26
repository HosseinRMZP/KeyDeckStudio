using System.Text;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

namespace KeyDeckStudio.IntegrationTests;

public sealed class WindowsCredentialManagerProtectedReferenceResolverTests
{
    [Fact]
    public async Task ManagedReferenceUsesExactNamespacedTargetAndClearsTemporaryCopy()
    {
        var temporary = Encoding.UTF8.GetBytes("temporary-secret");
        var reader = new FakeReader(temporary);
        var resolver = new WindowsCredentialManagerProtectedReferenceResolver(reader);

        using var secret = await resolver.ResolveAsync(
            Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore),
            TestContext.Current.CancellationToken);

        Assert.Equal("KeyDeckStudio/identity/signing/current", reader.LastTarget);
        Assert.NotNull(secret);
        Assert.All(temporary, value => Assert.Equal(0, value));
        var copied = new byte[secret.Length];
        secret.CopyTo(copied);
        Assert.Equal("temporary-secret", Encoding.UTF8.GetString(copied));
        copied.AsSpan().Clear();
    }

    [Fact]
    public async Task DeploymentEnvironmentReferenceNeverReachesCredentialManager()
    {
        var reader = new FakeReader(Encoding.UTF8.GetBytes("must-not-be-read"));
        var resolver = new WindowsCredentialManagerProtectedReferenceResolver(reader);

        var secret = await resolver.ResolveAsync(
            Reference(ProtectedConfigurationReferenceKind.DeploymentEnvironment),
            TestContext.Current.CancellationToken);

        Assert.Null(secret);
        Assert.Null(reader.LastTarget);
    }

    [Fact]
    public async Task MissingCredentialReturnsUnavailable()
    {
        var reader = new FakeReader(null);

        var secret = await new WindowsCredentialManagerProtectedReferenceResolver(reader)
            .ResolveAsync(
                Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore),
                TestContext.Current.CancellationToken);

        Assert.Null(secret);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4097)]
    public async Task InvalidNativePayloadFailsClosedAndIsCleared(int length)
    {
        var temporary = new byte[length];
        var reader = new FakeReader(temporary);

        var secret = await new WindowsCredentialManagerProtectedReferenceResolver(reader)
            .ResolveAsync(
                Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore),
                TestContext.Current.CancellationToken);

        Assert.Null(secret);
        Assert.All(temporary, value => Assert.Equal(0, value));
    }

    [Fact]
    public async Task CallerCancellationPreventsCredentialRead()
    {
        var reader = new FakeReader(Encoding.UTF8.GetBytes("unused"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new WindowsCredentialManagerProtectedReferenceResolver(reader)
                .ResolveAsync(
                    Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore),
                    cancellation.Token));

        Assert.Null(reader.LastTarget);
    }

    [Fact]
    public async Task MalformedReferenceIsRejectedBeforeCredentialRead()
    {
        var reader = new FakeReader(Encoding.UTF8.GetBytes("unused"));
        var malformed = Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore) with
        {
            ReferenceId = "contains spaces",
        };

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await new WindowsCredentialManagerProtectedReferenceResolver(reader)
                .ResolveAsync(malformed, TestContext.Current.CancellationToken));

        Assert.Null(reader.LastTarget);
    }

    [Fact]
    public async Task RealReaderReturnsUnavailableForUniqueMissingTarget()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var reference = Reference(ProtectedConfigurationReferenceKind.ManagedSecretStore) with
        {
            ReferenceId = $"tests/missing/{Guid.NewGuid():N}",
        };

        var secret = await new WindowsCredentialManagerProtectedReferenceResolver()
            .ResolveAsync(reference, TestContext.Current.CancellationToken);

        Assert.Null(secret);
    }

    private static ProtectedConfigurationReference Reference(
        ProtectedConfigurationReferenceKind kind) =>
        new(IdentityContractValidator.CurrentVersion, kind, "identity/signing/current");

    private sealed class FakeReader(byte[]? value) : IWindowsCredentialSecretReader
    {
        public string? LastTarget { get; private set; }

        public byte[]? ReadGenericCredential(string targetName)
        {
            LastTarget = targetName;
            return value;
        }
    }
}
