using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Unregistered strict SQLite adapter for inert local media playlists.</summary>
public sealed class LocalMediaPlaylistRepository(IDbContextFactory<KeyDeckDbContext> contextFactory)
    : ILocalMediaPlaylistRepository
{
    /// <summary>Largest playlist listing returned to one caller.</summary>
    public const int MaximumListedPlaylists = 256;

    internal const int CurrentSchemaVersion = 1;
    internal const int MaximumPayloadLength = 65_536;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 12,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <inheritdoc />
    public async Task<IReadOnlyList<LocalMediaPlaylist>> ListAsync(
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        LocalMediaPlaylistEntity[] entities;
        try
        {
            entities = await context.LocalMediaPlaylists
                .AsNoTracking()
                .OrderBy(candidate => candidate.Id)
                .Take(MaximumListedPlaylists)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (SqliteException exception)
            when (exception.SqliteErrorCode == 1 &&
                  exception.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }
        return entities
            .Select(ToPlaylist)
            .OrderByDescending(candidate => candidate.UpdatedAtUtc)
            .ThenBy(candidate => candidate.PlaylistId)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<LocalMediaPlaylist?> GetAsync(
        Guid playlistId,
        CancellationToken cancellationToken)
    {
        if (playlistId == Guid.Empty)
        {
            throw new ArgumentException("A playlist ID is required.", nameof(playlistId));
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.LocalMediaPlaylists
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == playlistId, cancellationToken)
            .ConfigureAwait(false);
        return entity is null ? null : ToPlaylist(entity);
    }

    /// <inheritdoc />
    public async Task<LocalMediaPlaylistTransitionResult> CreateAsync(
        LocalMediaPlaylistCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var proposed = LocalMediaPlaylistTransitions.Create(request);
        if (proposed.Status != LocalMediaPlaylistTransitionStatus.Applied || proposed.Playlist is null)
        {
            return proposed;
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var existing = await context.LocalMediaPlaylists
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == request.PlaylistId, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return EvaluateExistingCreate(ToPlaylist(existing), request.OperationId);
        }

        context.LocalMediaPlaylists.Add(ToEntity(proposed.Playlist));
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return proposed;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateCreateAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<LocalMediaPlaylistTransitionResult> ApplyAsync(
        Guid playlistId,
        LocalMediaPlaylistMutation mutation,
        CancellationToken cancellationToken)
    {
        if (playlistId == Guid.Empty)
        {
            throw new ArgumentException("A playlist ID is required.", nameof(playlistId));
        }

        ArgumentNullException.ThrowIfNull(mutation);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.LocalMediaPlaylists
            .SingleOrDefaultAsync(candidate => candidate.Id == playlistId, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.PlaylistNotFound);
        }

        var current = ToPlaylist(entity);
        var decision = LocalMediaPlaylistTransitions.Apply(current, mutation, DateTimeOffset.UtcNow);
        if (decision.Status != LocalMediaPlaylistTransitionStatus.Applied || decision.Playlist is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return decision;
        }

        Apply(entity, decision.Playlist);
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return decision;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateMutationAsync(playlistId, mutation, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<LocalMediaPlaylistDeleteStatus> DeleteAsync(
        Guid playlistId,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        if (playlistId == Guid.Empty)
        {
            throw new ArgumentException("A playlist ID is required.", nameof(playlistId));
        }

        if (expectedRevision < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expectedRevision),
                expectedRevision,
                "An expected positive revision is required.");
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var deleted = await context.LocalMediaPlaylists
            .Where(candidate =>
                candidate.Id == playlistId &&
                candidate.Revision == expectedRevision)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        if (deleted == 1)
        {
            return LocalMediaPlaylistDeleteStatus.Deleted;
        }

        return await context.LocalMediaPlaylists
            .AsNoTracking()
            .AnyAsync(candidate => candidate.Id == playlistId, cancellationToken)
            .ConfigureAwait(false)
            ? LocalMediaPlaylistDeleteStatus.RevisionConflict
            : LocalMediaPlaylistDeleteStatus.PlaylistNotFound;
    }

    private async Task<LocalMediaPlaylistTransitionResult> ReevaluateCreateAsync(
        LocalMediaPlaylistCreateRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await GetAsync(request.PlaylistId, cancellationToken).ConfigureAwait(false) ??
            throw new InvalidOperationException("Playlist creation failed without a competing row.");
        return EvaluateExistingCreate(existing, request.OperationId);
    }

    private async Task<LocalMediaPlaylistTransitionResult> ReevaluateMutationAsync(
        Guid playlistId,
        LocalMediaPlaylistMutation mutation,
        CancellationToken cancellationToken)
    {
        var latest = await GetAsync(playlistId, cancellationToken).ConfigureAwait(false) ??
            throw new InvalidOperationException("Playlist mutation failed without a current row.");
        return LocalMediaPlaylistTransitions.Apply(latest, mutation, DateTimeOffset.UtcNow);
    }

    private static LocalMediaPlaylistTransitionResult EvaluateExistingCreate(
        LocalMediaPlaylist current,
        Guid operationId) =>
        current.RecentOperationIds.Contains(operationId)
            ? new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.IdempotentReplay,
                current)
            : new LocalMediaPlaylistTransitionResult(
                LocalMediaPlaylistTransitionStatus.RevisionConflict,
                current);

    private static LocalMediaPlaylistEntity ToEntity(LocalMediaPlaylist playlist) => new()
    {
        Id = playlist.PlaylistId,
        SchemaVersion = CurrentSchemaVersion,
        PayloadJson = Serialize(playlist),
        Revision = playlist.Revision,
        UpdatedAtUtc = playlist.UpdatedAtUtc,
    };

    private static void Apply(LocalMediaPlaylistEntity entity, LocalMediaPlaylist playlist)
    {
        entity.SchemaVersion = CurrentSchemaVersion;
        entity.PayloadJson = Serialize(playlist);
        entity.Revision = playlist.Revision;
        entity.UpdatedAtUtc = playlist.UpdatedAtUtc;
    }

    private static string Serialize(LocalMediaPlaylist playlist)
    {
        var payload = new PlaylistPayload(
            playlist.Name,
            playlist.Kind,
            playlist.Items.Select(item => new ItemPayload(
                item.ItemId,
                item.MediaReferenceId,
                item.Kind)).ToArray(),
            playlist.RecentOperationIds.ToArray(),
            playlist.CreatedAtUtc,
            playlist.UpdatedAtUtc);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        if (json.Length is < 2 or > MaximumPayloadLength)
        {
            throw new InvalidDataException("Local playlist payload is outside the storage boundary.");
        }

        return json;
    }

    private static LocalMediaPlaylist ToPlaylist(LocalMediaPlaylistEntity entity)
    {
        try
        {
            if (entity.Id == Guid.Empty ||
                entity.SchemaVersion != CurrentSchemaVersion ||
                entity.PayloadJson.Length is < 2 or > MaximumPayloadLength ||
                entity.Revision <= 0 ||
                entity.UpdatedAtUtc == default ||
                entity.UpdatedAtUtc.Offset != TimeSpan.Zero)
            {
                throw new InvalidDataException("Stored local playlist metadata is invalid.");
            }

            using var document = JsonDocument.Parse(
                entity.PayloadJson,
                new JsonDocumentOptions { MaxDepth = JsonOptions.MaxDepth });
            EnsureNoDuplicateProperties(document.RootElement);
            var payload = JsonSerializer.Deserialize<PlaylistPayload>(entity.PayloadJson, JsonOptions) ??
                throw new InvalidDataException("Stored local playlist payload is missing.");
            if (payload.Items is null || payload.RecentOperationIds is null ||
                payload.Items.Any(item => item is null))
            {
                throw new InvalidDataException("Stored local playlist payload is incomplete.");
            }

            var playlist = new LocalMediaPlaylist(
                entity.Id,
                payload.Name!,
                payload.Kind,
                payload.Items.Select(item => new LocalMediaPlaylistItem(
                    item.ItemId,
                    item.MediaReferenceId!,
                    item.Kind)),
                entity.Revision,
                payload.RecentOperationIds,
                payload.CreatedAtUtc,
                payload.UpdatedAtUtc);
            if (playlist.UpdatedAtUtc != entity.UpdatedAtUtc)
            {
                throw new InvalidDataException("Stored local playlist timestamps do not match.");
            }

            return playlist;
        }
        catch (Exception exception) when (exception is
            JsonException or
            ArgumentException or
            InvalidOperationException or
            NullReferenceException)
        {
            throw new InvalidDataException("Stored local playlist data is invalid.", exception);
        }
    }

    private static void EnsureNoDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new InvalidDataException("Stored local playlist JSON contains duplicate properties.");
                }

                EnsureNoDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                EnsureNoDuplicateProperties(item);
            }
        }
    }

    private sealed record PlaylistPayload(
        string? Name,
        LocalMediaPlaylistKind Kind,
        ItemPayload[]? Items,
        Guid[]? RecentOperationIds,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc);

    private sealed record ItemPayload(
        Guid ItemId,
        string? MediaReferenceId,
        LocalMediaKind Kind);
}
