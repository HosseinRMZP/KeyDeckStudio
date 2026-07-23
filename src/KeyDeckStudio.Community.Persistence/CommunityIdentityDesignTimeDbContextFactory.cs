using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Creates provider metadata for offline migration tooling without a connection string.</summary>
public sealed class CommunityIdentityDesignTimeDbContextFactory :
    IDesignTimeDbContextFactory<CommunityIdentityDbContext>
{
    /// <inheritdoc />
    public CommunityIdentityDbContext CreateDbContext(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseNpgsql()
            .Options;
        return new CommunityIdentityDbContext(options);
    }
}
