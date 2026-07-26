using System.Data.Common;
using KeyDeckStudio.Community.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Api;

/// <summary>Generic non-sensitive state of the reviewed Identity schema.</summary>
public enum CommunityIdentitySchemaReadinessState
{
    /// <summary>The repository could not be inspected within the bound.</summary>
    Unavailable = 0,
    /// <summary>The repository responded but its exact migration set is not current.</summary>
    Stale = 1,
    /// <summary>The exact reviewed migration set is applied in order.</summary>
    Current = 2,
}

/// <summary>A generic schema-readiness result containing no connection detail.</summary>
/// <param name="State">The closed readiness state.</param>
public sealed record CommunityIdentitySchemaReadiness(
    CommunityIdentitySchemaReadinessState State)
{
    /// <summary>Whether the repository answered the bounded migration query.</summary>
    public bool RepositoryReady => State is not CommunityIdentitySchemaReadinessState.Unavailable;

    /// <summary>Whether the exact reviewed migration set is applied.</summary>
    public bool MigrationsCurrent => State is CommunityIdentitySchemaReadinessState.Current;
}

/// <summary>Performs one bounded, unregistered exact-migration readiness read.</summary>
public static class CommunityIdentitySchemaReadinessProbe
{
    /// <summary>The longest permitted probe.</summary>
    public static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Reads exact applied migrations without mutating the database.</summary>
    public static async ValueTask<CommunityIdentitySchemaReadiness> ReadAsync(
        IDbContextFactory<CommunityIdentityDbContext> contextFactory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        if (timeout <= TimeSpan.Zero || timeout > MaximumTimeout)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "Probe timeout must be positive and no longer than five seconds.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var linkedCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCancellation.CancelAfter(timeout);
        try
        {
            return await ReadCoreAsync(contextFactory, linkedCancellation.Token)
                .AsTask()
                .WaitAsync(linkedCancellation.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable();
        }
        catch (Exception exception) when (
            exception is DbException or InvalidOperationException or TimeoutException)
        {
            return Unavailable();
        }
    }

    private static async ValueTask<CommunityIdentitySchemaReadiness> ReadCoreAsync(
        IDbContextFactory<CommunityIdentityDbContext> contextFactory,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var expected = context.Database.GetMigrations().ToArray();
        var applied = (await context.Database
            .GetAppliedMigrationsAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToArray();
        var state = expected.SequenceEqual(applied, StringComparer.Ordinal)
            ? CommunityIdentitySchemaReadinessState.Current
            : CommunityIdentitySchemaReadinessState.Stale;
        return new CommunityIdentitySchemaReadiness(state);
    }

    private static CommunityIdentitySchemaReadiness Unavailable() =>
        new(CommunityIdentitySchemaReadinessState.Unavailable);
}
