using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Creates short-lived database contexts for concurrent Agent operations.</summary>
public sealed class KeyDeckDbContextFactory(DataPathResolver pathResolver) : IDbContextFactory<KeyDeckDbContext>
{
    /// <inheritdoc />
    public KeyDeckDbContext CreateDbContext()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = pathResolver.GetDatabasePath(),
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
        }.ToString();
        var builder = new DbContextOptionsBuilder<KeyDeckDbContext>();
        builder.UseSqlite(connectionString);
        return new KeyDeckDbContext(builder.Options);
    }

    /// <inheritdoc />
    public Task<KeyDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateDbContext());
}
