using KeyDeckStudio.Application.Media;
using KeyDeckStudio.Core.Actions;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.Media;
using KeyDeckStudio.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class LocalMediaPlaylistPersistenceTests
{
    [Fact]
    public async Task ListingBeforeDatabaseInitializationReturnsEmpty()
    {
        var dataRoot = Path.Combine(
            AppContext.BaseDirectory,
            "test-data",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var repository = new LocalMediaPlaylistRepository(
                new KeyDeckDbContextFactory(new DataPathResolver()));

            var listed = await repository.ListAsync(TestContext.Current.CancellationToken);

            Assert.Empty(listed);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ListingRestoresValidatedPlaylistsNewestFirst()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new LocalMediaPlaylistRepository(factory);
            var olderRequest = CreateRequest(LocalMediaPlaylistKind.Audio) with
            {
                Name = "Older",
                CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2),
            };
            var newerRequest = CreateRequest(LocalMediaPlaylistKind.Mixed) with
            {
                Name = "Newer",
                CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            };
            await repository.CreateAsync(
                olderRequest,
                TestContext.Current.CancellationToken);
            await repository.CreateAsync(
                newerRequest,
                TestContext.Current.CancellationToken);

            var listed = await new LocalMediaPlaylistRepository(
                    new KeyDeckDbContextFactory(new DataPathResolver()))
                .ListAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["Newer", "Older"], listed.Select(item => item.Name));
        });
    }

    [Fact]
    public async Task PlaylistMutationsSurviveRepositoryRestartInOrder()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new LocalMediaPlaylistRepository(factory);
            var created = await repository.CreateAsync(
                CreateRequest(LocalMediaPlaylistKind.Mixed),
                TestContext.Current.CancellationToken);
            var firstId = Guid.NewGuid();
            var secondId = Guid.NewGuid();
            var first = await repository.ApplyAsync(
                created.Playlist!.PlaylistId,
                Add(created.Playlist, firstId, $"aud_{new string('a', 32)}", LocalMediaKind.Audio),
                TestContext.Current.CancellationToken);
            var second = await repository.ApplyAsync(
                created.Playlist.PlaylistId,
                Add(first.Playlist!, secondId, $"vid_{new string('b', 32)}", LocalMediaKind.Video),
                TestContext.Current.CancellationToken);
            var reordered = await repository.ApplyAsync(
                created.Playlist.PlaylistId,
                new LocalMediaPlaylistMutation(
                    Guid.NewGuid(),
                    second.Playlist!.Revision,
                    LocalMediaPlaylistMutationKind.ReorderItem,
                    ItemId: secondId,
                    DestinationIndex: 0),
                TestContext.Current.CancellationToken);

            var restarted = new LocalMediaPlaylistRepository(
                new KeyDeckDbContextFactory(new DataPathResolver()));
            var restored = await restarted.GetAsync(
                created.Playlist.PlaylistId,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPlaylistTransitionStatus.Applied, reordered.Status);
            Assert.Equal(4, restored!.Revision);
            Assert.Equal([secondId, firstId], restored.Items.Select(item => item.ItemId));
            Assert.Equal(LocalMediaPlaylistKind.Mixed, restored.Kind);
        });
    }

    [Fact]
    public async Task DeleteRequiresExactRevisionAndSurvivesRestart()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new LocalMediaPlaylistRepository(factory);
            var created = await repository.CreateAsync(
                CreateRequest(LocalMediaPlaylistKind.Mixed),
                TestContext.Current.CancellationToken);

            var conflict = await repository.DeleteAsync(
                created.Playlist!.PlaylistId,
                created.Playlist.Revision + 1,
                TestContext.Current.CancellationToken);
            var deleted = await repository.DeleteAsync(
                created.Playlist.PlaylistId,
                created.Playlist.Revision,
                TestContext.Current.CancellationToken);
            var missing = await new LocalMediaPlaylistRepository(
                    new KeyDeckDbContextFactory(new DataPathResolver()))
                .DeleteAsync(
                    created.Playlist.PlaylistId,
                    created.Playlist.Revision,
                    TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPlaylistDeleteStatus.RevisionConflict, conflict);
            Assert.Equal(LocalMediaPlaylistDeleteStatus.Deleted, deleted);
            Assert.Equal(LocalMediaPlaylistDeleteStatus.PlaylistNotFound, missing);
            Assert.Null(await repository.GetAsync(
                created.Playlist.PlaylistId,
                TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task RepositoryPreservesReplayConflictAndMissingSemantics()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new LocalMediaPlaylistRepository(factory);
            var createRequest = CreateRequest(LocalMediaPlaylistKind.Audio);
            var created = await repository.CreateAsync(createRequest, TestContext.Current.CancellationToken);
            var mutation = Add(
                created.Playlist!,
                Guid.NewGuid(),
                $"aud_{new string('c', 32)}",
                LocalMediaKind.Audio);

            var applied = await repository.ApplyAsync(
                createRequest.PlaylistId,
                mutation,
                TestContext.Current.CancellationToken);
            var replay = await repository.ApplyAsync(
                createRequest.PlaylistId,
                mutation,
                TestContext.Current.CancellationToken);
            var stale = await repository.ApplyAsync(
                createRequest.PlaylistId,
                new LocalMediaPlaylistMutation(
                    Guid.NewGuid(),
                    1,
                    LocalMediaPlaylistMutationKind.Rename,
                    Name: "Stale"),
                TestContext.Current.CancellationToken);
            var createReplay = await repository.CreateAsync(
                createRequest,
                TestContext.Current.CancellationToken);
            var missing = await repository.ApplyAsync(
                Guid.NewGuid(),
                mutation,
                TestContext.Current.CancellationToken);

            Assert.Equal(LocalMediaPlaylistTransitionStatus.Applied, applied.Status);
            Assert.Equal(LocalMediaPlaylistTransitionStatus.IdempotentReplay, replay.Status);
            Assert.Equal(LocalMediaPlaylistTransitionStatus.RevisionConflict, stale.Status);
            Assert.Equal(LocalMediaPlaylistTransitionStatus.IdempotentReplay, createReplay.Status);
            Assert.Equal(LocalMediaPlaylistTransitionStatus.PlaylistNotFound, missing.Status);
            Assert.Equal(2, replay.Playlist!.Revision);
        });
    }

    [Fact]
    public async Task CorruptPlaylistPayloadIsRejectedOnLoad()
    {
        await WithDatabaseAsync(async factory =>
        {
            var repository = new LocalMediaPlaylistRepository(factory);
            var created = await repository.CreateAsync(
                CreateRequest(LocalMediaPlaylistKind.Video),
                TestContext.Current.CancellationToken);
            await using (var context = factory.CreateDbContext())
            {
                const string corrupt = "{\"Unknown\":true}";
                _ = await context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE LocalMediaPlaylists SET PayloadJson = {corrupt} WHERE Id = {created.Playlist!.PlaylistId}");
            }

            var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
                repository.GetAsync(
                    created.Playlist!.PlaylistId,
                    TestContext.Current.CancellationToken));
            Assert.Contains("playlist", exception.Message, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task AdditivePlaylistMigrationPreservesExistingBinding()
    {
        await WithDatabaseAsync(async factory =>
        {
            var binding = new KeyBinding(
                Guid.NewGuid(),
                "kbd_playlist_migration",
                new KeyTrigger(0x4F, 0x61, false, KeyTransition.Down, KeyModifiers.None),
                LaunchApplicationAction.CreateNotepad());
            await new BindingRepository(factory).UpsertAsync(
                binding,
                TestContext.Current.CancellationToken);
            await using (var previousSchema = factory.CreateDbContext())
            {
                _ = await previousSchema.Database.ExecuteSqlRawAsync(
                    "DROP TABLE LocalMediaPlaylists; DELETE FROM __EFMigrationsHistory " +
                    "WHERE MigrationId = '202607230003_AddLocalMediaPlaylists';",
                    TestContext.Current.CancellationToken);
            }

            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);

            var restored = await new BindingRepository(factory).GetForDeviceAsync(
                binding.DeviceId,
                10,
                TestContext.Current.CancellationToken);
            Assert.Equal(binding.Id, Assert.Single(restored).Id);
            await using var current = factory.CreateDbContext();
            Assert.Contains(
                "202607230003_AddLocalMediaPlaylists",
                await current.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        });
    }

    private static LocalMediaPlaylistCreateRequest CreateRequest(LocalMediaPlaylistKind kind) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Local playlist",
            kind,
            DateTimeOffset.UtcNow.AddMinutes(-1));

    private static LocalMediaPlaylistMutation Add(
        LocalMediaPlaylist playlist,
        Guid itemId,
        string referenceId,
        LocalMediaKind kind) =>
        new(
            Guid.NewGuid(),
            playlist.Revision,
            LocalMediaPlaylistMutationKind.AddItem,
            ItemId: itemId,
            MediaReferenceId: referenceId,
            MediaKind: kind);

    private static async Task WithDatabaseAsync(Func<KeyDeckDbContextFactory, Task> test)
    {
        var dataRoot = Path.Combine(AppContext.BaseDirectory, "test-data", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataRoot);
        var original = Environment.GetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable);
        Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, dataRoot);
        try
        {
            var factory = new KeyDeckDbContextFactory(new DataPathResolver());
            await new DatabaseInitializer(factory).InitializeAsync(TestContext.Current.CancellationToken);
            await test(factory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DataPathResolver.DataRootEnvironmentVariable, original);
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataRoot, recursive: true);
        }
    }
}
