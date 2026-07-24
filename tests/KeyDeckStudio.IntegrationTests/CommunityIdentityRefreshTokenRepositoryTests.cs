using System.Globalization;
using KeyDeckStudio.Community.Persistence;
using KeyDeckStudio.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityRefreshTokenRepositoryTests
{
    [Fact]
    public async Task RotateAsyncCommitsCurrentAndSuccessorAtomically()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var command = CreateCommand(setup);

        var result = await harness.Repository.RotateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(RefreshTokenRotationStatus.Rotated, result.Status);
        Assert.Equal(command.Successor.Id, result.CurrentToken.RotatedToTokenId);
        Assert.Equal(command.Successor, result.SuccessorToken);
        Assert.Equal(2, await harness.TokenCountAsync());
        Assert.Equal(command.Successor.Id, await harness.CurrentSuccessorIdAsync(setup.Current.Id));
        Assert.Equal(1, await harness.TokenRevisionAsync(setup.Current.Id));
        Assert.Equal(0, await harness.TokenRevisionAsync(command.Successor.Id));
    }

    [Fact]
    public async Task RotateAsyncReturnsNullForMissingCurrentWithoutWritingSuccessor()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var command = CreateCommand(setup) with { CurrentTokenId = Guid.NewGuid() };

        var result = await harness.Repository.RotateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal(1, await harness.TokenCountAsync());
    }

    [Fact]
    public async Task RotateAsyncRejectsFamilyMismatchWithoutWrites()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var command = CreateCommand(setup);
        command = command with
        {
            Successor = command.Successor with { TokenFamilyId = Guid.NewGuid() },
        };

        var result = await harness.Repository.RotateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(RefreshTokenRotationStatus.FamilyMismatch, result?.Status);
        Assert.Equal(1, await harness.TokenCountAsync());
        Assert.Null(await harness.CurrentSuccessorIdAsync(setup.Current.Id));
    }

    [Fact]
    public async Task RotateAsyncIsIdempotentlyAlreadyRotated()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var command = CreateCommand(setup);
        await harness.Repository.RotateAsync(command, TestContext.Current.CancellationToken);

        var result = await harness.Repository.RotateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(RefreshTokenRotationStatus.AlreadyRotated, result?.Status);
        Assert.Equal(2, await harness.TokenCountAsync());
        Assert.Equal(1, await harness.TokenRevisionAsync(setup.Current.Id));
    }

    [Fact]
    public async Task RotateAsyncRejectsExpiredCurrentWithoutWrites()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var rotatedAt = setup.Current.ExpiresAt;
        var command = CreateCommand(setup, rotatedAt);

        var result = await harness.Repository.RotateAsync(
            command,
            TestContext.Current.CancellationToken);

        Assert.Equal(RefreshTokenRotationStatus.Expired, result?.Status);
        Assert.Equal(1, await harness.TokenCountAsync());
    }

    [Fact]
    public async Task RotateAsyncRejectsNonUniqueSuccessorWithoutPartialUpdate()
    {
        await using var harness = await RotationHarness.CreateAsync();
        var setup = await harness.SeedCurrentAsync();
        var command = CreateCommand(setup);
        await harness.InsertTokenAsync(
            command.Successor with
            {
                Id = Guid.NewGuid(),
                SessionId = setup.Current.SessionId,
                TokenFamilyId = setup.Current.TokenFamilyId,
            });

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await harness.Repository.RotateAsync(
                command,
                TestContext.Current.CancellationToken));

        Assert.Equal(2, await harness.TokenCountAsync());
        Assert.Null(await harness.CurrentSuccessorIdAsync(setup.Current.Id));
        Assert.Equal(0, await harness.TokenRevisionAsync(setup.Current.Id));
    }

    [Fact]
    public async Task RotateAsyncValidatesBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityRefreshTokenRepository(factory);
        var invalid = new RotateRefreshTokenCommand(
            2,
            Guid.NewGuid(),
            CreateToken(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, 'b'),
            DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await repository.RotateAsync(
                invalid,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, factory.CallCount);
    }

    [Fact]
    public async Task RotateAsyncHonorsCancellationBeforeCreatingContext()
    {
        var factory = new RejectingDbContextFactory();
        var repository = new CommunityIdentityRefreshTokenRepository(factory);
        var now = DateTimeOffset.UtcNow;
        var command = new RotateRefreshTokenCommand(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            CreateToken(Guid.NewGuid(), Guid.NewGuid(), now, 'b'),
            now);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.RotateAsync(command, cancellation.Token));

        Assert.Equal(0, factory.CallCount);
    }

    private static RotateRefreshTokenCommand CreateCommand(
        RotationSetup setup,
        DateTimeOffset? rotatedAt = null)
    {
        var timestamp = rotatedAt ?? setup.Current.CreatedAt.AddMinutes(1);
        return new RotateRefreshTokenCommand(
            IdentityContractValidator.CurrentVersion,
            setup.Current.Id,
            CreateToken(
                setup.Current.SessionId,
                setup.Current.TokenFamilyId,
                timestamp,
                'b'),
            timestamp);
    }

    private static RefreshTokenRecord CreateToken(
        Guid sessionId,
        Guid familyId,
        DateTimeOffset createdAt,
        char hashCharacter) =>
        new(
            IdentityContractValidator.CurrentVersion,
            Guid.NewGuid(),
            sessionId,
            familyId,
            new string(hashCharacter, 48),
            createdAt,
            createdAt.AddDays(7),
            null,
            null,
            null);

    private sealed record RotationSetup(RefreshTokenRecord Current);

    private sealed class RotationHarness(
        SqliteConnection connection,
        IDbContextFactory<CommunityIdentityDbContext> factory) : IAsyncDisposable
    {
        public CommunityIdentityRefreshTokenRepository Repository { get; } = new(factory);

        public static async Task<RotationHarness> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            var options = new DbContextOptionsBuilder<CommunityIdentityDbContext>()
                .UseSqlite(connection)
                .Options;
            var factory = new TestDbContextFactory(options);
            await using var context = factory.CreateDbContext();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            return new RotationHarness(connection, factory);
        }

        public async Task<RotationSetup> SeedCurrentAsync()
        {
            var now = DateTimeOffset.UtcNow.AddMinutes(-2);
            var accountId = Guid.NewGuid();
            var sessionId = Guid.NewGuid();
            var familyId = Guid.NewGuid();
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserAccounts"
                    ("Id", "SchemaVersion", "Status", "SecurityVersion", "CreatedAt", "UpdatedAt", "Revision")
                VALUES ($id, 1, 0, 0, $created, $updated, 0)
                """,
                ("$id", accountId),
                ("$created", now),
                ("$updated", now));
            await ExecuteAsync(
                """
                INSERT INTO "IdentityUserSessions"
                    ("Id", "SchemaVersion", "UserAccountId", "TokenFamilyId", "CreatedAt", "ExpiresAt", "RevokedAt", "Revision")
                VALUES ($id, 1, $account, $family, $created, $expires, NULL, 0)
                """,
                ("$id", sessionId),
                ("$account", accountId),
                ("$family", familyId),
                ("$created", now),
                ("$expires", now.AddDays(8)));
            var current = CreateToken(sessionId, familyId, now, 'a');
            await InsertTokenAsync(current);
            return new RotationSetup(current);
        }

        public async Task InsertTokenAsync(RefreshTokenRecord token) =>
            await ExecuteAsync(
                """
                INSERT INTO "IdentityRefreshTokens"
                    ("Id", "SchemaVersion", "SessionId", "TokenFamilyId", "TokenHash", "CreatedAt", "ExpiresAt",
                     "RotatedToTokenId", "RevokedAt", "ReuseDetectedAt", "Revision")
                VALUES ($id, 1, $session, $family, $hash, $created, $expires, NULL, NULL, NULL, 0)
                """,
                ("$id", token.Id),
                ("$session", token.SessionId),
                ("$family", token.TokenFamilyId),
                ("$hash", token.TokenHash),
                ("$created", token.CreatedAt),
                ("$expires", token.ExpiresAt));

        public async Task<long> TokenCountAsync() =>
            await ScalarInt64Async("SELECT COUNT(*) FROM \"IdentityRefreshTokens\"");

        public async Task<long> TokenRevisionAsync(Guid tokenId) =>
            await ScalarInt64Async(
                """SELECT "Revision" FROM "IdentityRefreshTokens" WHERE "Id" = $id""",
                ("$id", tokenId));

        public async Task<Guid?> CurrentSuccessorIdAsync(Guid tokenId)
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """SELECT "RotatedToTokenId" FROM "IdentityRefreshTokens" WHERE "Id" = $id""";
            command.Parameters.AddWithValue("$id", tokenId);
            var result = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
            return result is null or DBNull
                ? null
                : Guid.Parse(Convert.ToString(result, CultureInfo.InvariantCulture)!);
        }

        public async ValueTask DisposeAsync() => await connection.DisposeAsync();

        private async Task<long> ScalarInt64Async(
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

    private sealed class TestDbContextFactory(
        DbContextOptions<CommunityIdentityDbContext> options) :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public CommunityIdentityDbContext CreateDbContext() => new(options);
    }

    private sealed class RejectingDbContextFactory :
        IDbContextFactory<CommunityIdentityDbContext>
    {
        public int CallCount { get; private set; }

        public CommunityIdentityDbContext CreateDbContext()
        {
            CallCount++;
            throw new InvalidOperationException("The context must not be created.");
        }
    }
}
