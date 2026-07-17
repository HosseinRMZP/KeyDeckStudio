using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Applies repository-owned migrations before the Agent accepts requests.</summary>
public sealed class DatabaseInitializer(IDbContextFactory<KeyDeckDbContext> contextFactory)
{
    /// <summary>Creates or upgrades the local database.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }
}
