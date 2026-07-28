using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Owns one unopened hardened data source and its unregistered Identity repository.
/// </summary>
public sealed class CommunityIdentityRepositoryComposition : IAsyncDisposable
{
    private readonly CompositionLifetime lifetime;
    private readonly CommunityIdentityWorkflowRepository repository;
    private readonly CommunityIdentitySessionBootstrapWriter sessionBootstrapWriter;
    private readonly CommunityIdentityAccountSecurityStateReader securityStateReader;

    private CommunityIdentityRepositoryComposition(
        CommunityPostgreSqlDataSourceHandle dataSourceHandle)
    {
        lifetime = new CompositionLifetime(dataSourceHandle);
        var contextFactory = new OwnedDbContextFactory(lifetime);
        repository = new CommunityIdentityWorkflowRepository(contextFactory);
        sessionBootstrapWriter =
            new CommunityIdentitySessionBootstrapWriter(contextFactory);
        securityStateReader =
            new CommunityIdentityAccountSecurityStateReader(contextFactory);
    }

    /// <summary>Gets the repository while this composition owns a live data source.</summary>
    public IIdentityWorkflowRepository Repository
    {
        get
        {
            lifetime.ThrowIfDisposed();
            return repository;
        }
    }

    internal IAuthenticatedSessionBootstrapWriter SessionBootstrapWriter
    {
        get
        {
            lifetime.ThrowIfDisposed();
            return sessionBootstrapWriter;
        }
    }

    internal IAuthenticatedAccountSecurityStateReader AccountSecurityStateReader
    {
        get
        {
            lifetime.ThrowIfDisposed();
            return securityStateReader;
        }
    }

    /// <summary>Gets whether the full owned composition has been released.</summary>
    public bool IsDisposed => lifetime.IsDisposed;

    /// <summary>Takes ownership of a configured but unopened data-source handle.</summary>
    public static CommunityIdentityRepositoryComposition Create(
        CommunityPostgreSqlDataSourceHandle dataSourceHandle)
    {
        ArgumentNullException.ThrowIfNull(dataSourceHandle);
        ObjectDisposedException.ThrowIf(
            dataSourceHandle.IsDisposed,
            dataSourceHandle);

        return new CommunityIdentityRepositoryComposition(dataSourceHandle);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => lifetime.DisposeAsync();

    /// <inheritdoc />
    public override string ToString() =>
        $"{nameof(CommunityIdentityRepositoryComposition)} {{ DataSource = [REDACTED], " +
        $"Disposed = {IsDisposed} }}";

    private sealed class OwnedDbContextFactory(CompositionLifetime lifetime) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() =>
            lifetime.CreateDbContext();
    }

    private sealed class CompositionLifetime(
        CommunityPostgreSqlDataSourceHandle dataSourceHandle) : IAsyncDisposable
    {
        private CommunityPostgreSqlDataSourceHandle? ownedHandle = dataSourceHandle;

        public bool IsDisposed => Volatile.Read(ref ownedHandle) is null;

        public CommunityIdentityDbContext CreateDbContext()
        {
            var handle = Volatile.Read(ref ownedHandle) ??
                throw new ObjectDisposedException(
                    nameof(CommunityIdentityRepositoryComposition));
            return new CommunityIdentityDbContext(handle.CreateDbContextOptions());
        }

        public void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(
                IsDisposed,
                nameof(CommunityIdentityRepositoryComposition));
        }

        public async ValueTask DisposeAsync()
        {
            var handle = Interlocked.Exchange(ref ownedHandle, null);
            if (handle is not null)
            {
                await handle.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
