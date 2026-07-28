using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentitySessionBootstrapWriterTests
{
    private const string Hash =
        "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private static readonly DateTimeOffset Now =
        new(2026, 7, 28, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreatesSessionAndHashedRefreshRecordAtomically()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        var command = Command(account);

        var result = await harness.Writer.CreateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Created, result);
        Assert.Equal(1, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(1, await harness.CountAsync("IdentityRefreshTokens"));
        Assert.Equal(0, await harness.RevisionAsync(
            "IdentityUserSessions",
            command.ProposedSession.Id));
        Assert.Equal(0, await harness.RevisionAsync(
            "IdentityRefreshTokens",
            command.ProposedRefreshToken.Id));
    }

    [Fact]
    public async Task ExactReplayIsIdempotent()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        var command = Command(account);
        await harness.Writer.CreateAsync(
            command,
            TestContext.Current.CancellationToken);

        var replay = await harness.Writer.CreateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied,
            replay);
        Assert.Equal(1, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(1, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task ChangedAccountSnapshotWritesNothing()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account with { UpdatedAt = Now });

        var result = await harness.Writer.CreateAsync(
            Command(account),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable,
            result);
        Assert.Equal(0, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(0, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task SessionIdCollisionWritesNoRefreshRecord()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        var existing = Command(account);
        await harness.Writer.CreateAsync(
            existing,
            TestContext.Current.CancellationToken);
        var conflicting = Command(account) with
        {
            ProposedSession = Command(account).ProposedSession with
            {
                Id = existing.ProposedSession.Id,
            },
        };
        conflicting = conflicting with
        {
            ProposedRefreshToken = conflicting.ProposedRefreshToken with
            {
                SessionId = conflicting.ProposedSession.Id,
                TokenFamilyId = conflicting.ProposedSession.TokenFamilyId,
            },
        };

        var result = await harness.Writer.CreateAsync(
            conflicting,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Conflict, result);
        Assert.Equal(1, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(1, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task TokenHashCollisionWritesNoSession()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        var existing = Command(account);
        await harness.Writer.CreateAsync(
            existing,
            TestContext.Current.CancellationToken);
        var conflicting = Command(account);
        conflicting = conflicting with
        {
            ProposedRefreshToken = conflicting.ProposedRefreshToken with
            {
                TokenHash = existing.ProposedRefreshToken.TokenHash,
            },
        };

        var result = await harness.Writer.CreateAsync(
            conflicting,
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Conflict, result);
        Assert.Equal(1, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(1, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task RefreshInsertFailureRollsBackSession()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        await harness.RejectRefreshInsertAsync();

        await Assert.ThrowsAsync<DbUpdateException>(
            async () => await harness.Writer.CreateAsync(
                Command(account),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(0, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task BoundedSessionLimitRejectsWithoutRefreshRecord()
    {
        await using var harness = await Harness.CreateAsync();
        var account = Account();
        await harness.InsertAccountAsync(account);
        for (var index = 0; index < 64; index++)
        {
            await harness.InsertSessionAsync(
                account.Id,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Now.AddMinutes(-index));
        }

        var result = await harness.Writer.CreateAsync(
            Command(account),
            TestContext.Current.CancellationToken);

        Assert.Equal(AuthenticatedSessionBootstrapWriteStatus.Conflict, result);
        Assert.Equal(64, await harness.CountAsync("IdentityUserSessions"));
        Assert.Equal(0, await harness.CountAsync("IdentityRefreshTokens"));
    }

    [Fact]
    public async Task InvalidCommandIsRejectedBeforeContextCreation()
    {
        var factory = new RejectingFactory();
        var writer = new CommunityIdentitySessionBootstrapWriter(factory);
        var invalid = Command(Account()) with { Version = 2 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await writer.CreateAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task PreCancellationSkipsContextCreation()
    {
        var factory = new RejectingFactory();
        var writer = new CommunityIdentitySessionBootstrapWriter(factory);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await writer.CreateAsync(
                Command(Account()),
                cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static UserAccount Account() =>
        new(
            1,
            Guid.Parse("2955563e-8424-4768-8b71-e5a83c7c4289"),
            UserAccountStatus.Active,
            Now.AddDays(-1),
            Now.AddMinutes(-1));

    private static AuthenticatedSessionBootstrapCommand Command(UserAccount account)
    {
        var session = new UserSession(
            1,
            Guid.NewGuid(),
            account.Id,
            Guid.NewGuid(),
            Now,
            Now.AddDays(30),
            null);
        return new AuthenticatedSessionBootstrapCommand(
            1,
            account,
            session,
            new RefreshTokenRecord(
                1,
                Guid.NewGuid(),
                session.Id,
                session.TokenFamilyId,
                Hash,
                Now,
                Now.AddDays(29),
                null,
                null,
                null));
    }

    private sealed class Harness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) :
        IAsyncDisposable
    {
        public CommunityIdentitySessionBootstrapWriter Writer { get; } = new(factory);

        public static async Task<Harness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new Factory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(
                TestContext.Current.CancellationToken);
            return new Harness(connection, factory);
        }

        public async Task InsertAccountAsync(UserAccount account) =>
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion",
                     "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, $status, 0, $created, $updated, 0)
                """,
                ("$id", account.Id),
                ("$status", (int)account.Status),
                ("$created", account.CreatedAt),
                ("$updated", account.UpdatedAt));

        public async Task RejectRefreshInsertAsync() =>
            await ExecuteAsync(
                """
                CREATE TRIGGER reject_refresh_insert
                BEFORE INSERT ON "IdentityRefreshTokens"
                BEGIN
                    SELECT RAISE(ABORT, 'injected refresh failure');
                END
                """);

        public async Task InsertSessionAsync(
            Guid accountId,
            Guid sessionId,
            Guid familyId,
            DateTimeOffset createdAt) =>
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserSessions"
                    ("Id", "SchemaVersion", "UserAccountId", "TokenFamilyId",
                     "CreatedAt", "ExpiresAt", "RevokedAt", "Revision")
                VALUES ($id, 1, $account, $family, $created, $expires, NULL, 0)
                """,
                ("$id", sessionId),
                ("$account", accountId),
                ("$family", familyId),
                ("$created", createdAt),
                ("$expires", createdAt.AddDays(30)));

        public async Task<long> CountAsync(string tableName)
        {
            var allowed = tableName is
                "IdentityUserSessions" or "IdentityRefreshTokens";
            if (!allowed)
            {
                throw new ArgumentException("Unexpected table.", nameof(tableName));
            }

            return await ScalarAsync($"SELECT COUNT(*) FROM \"{tableName}\"");
        }

        public async Task<long> RevisionAsync(string tableName, Guid id)
        {
            var allowed = tableName is
                "IdentityUserSessions" or "IdentityRefreshTokens";
            if (!allowed)
            {
                throw new ArgumentException("Unexpected table.", nameof(tableName));
            }

            return await ScalarAsync(
                $"SELECT \"Revision\" FROM \"{tableName}\" WHERE \"Id\" = $id",
                ("$id", id));
        }

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

        private async Task<long> ScalarAsync(
            string commandText,
            params (string Name, object Value)[] parameters)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }

            return Convert.ToInt64(
                await command.ExecuteScalarAsync(TestContext.Current.CancellationToken),
                CultureInfo.InvariantCulture);
        }

        private async Task ExecuteAsync(
            string commandText,
            params (string Name, object Value)[] parameters)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }

            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private sealed class Factory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class RejectingFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            CallCount++;
            throw new InvalidOperationException("Context must not be created.");
        }
    }
}
