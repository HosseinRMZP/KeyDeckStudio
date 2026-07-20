namespace KeyDeckStudio.Identity.Tests;

public sealed class IdentityWorkflowRepositoryTests
{
    private const string Hash1 = "abcdefghijklmnopqrstuvwxyzABCDE_0123456789";
    private const string Hash2 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcde_0123456789";
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 14, 0, 0, TimeSpan.Zero);
    private static readonly ExternalIdentityKey IdentityKey =
        new(1, new Uri("https://accounts.example.test"), "shared-subject");

    [Fact]
    public async Task ConcurrentCreateOrLinkHasOneWinnerAndNoOrphanAccounts()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        var commands = Enumerable.Range(0, 24).Select(_ => CreateCommand(Guid.NewGuid())).ToArray();

        var results = await Task.WhenAll(commands.Select(command => Task.Run(async () =>
            await repository.CreateOrLinkAsync(command, CancellationToken.None))));

        Assert.Single(results, result => result.Decision == AccountLinkDecision.Allowed && result.AccountCreated);
        Assert.Equal(23, results.Count(result => result.Decision == AccountLinkDecision.LinkedToDifferentAccount));
        Assert.Equal(1, repository.AccountCount);
        Assert.Equal(1, repository.IdentityLinkCount);
    }

    [Fact]
    public async Task ConcurrentRefreshRotationHasOneWinner()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        var account = CreateAccount(Guid.NewGuid());
        var familyId = Guid.NewGuid();
        var session = CreateSession(account.Id, familyId);
        var current = CreateToken(session.Id, familyId, Hash1, Now.AddHours(-1));
        repository.Seed(
            account,
            new AccountSecurityState(1, account.Id, 0, account.CreatedAt),
            accountSessions: [session],
            refreshTokens: [current]);
        var commands = Enumerable.Range(0, 16)
            .Select(index => new RotateRefreshTokenCommand(
                1,
                current.Id,
                CreateToken(session.Id, familyId, new string((char)('A' + index), 42), Now),
                Now))
            .ToArray();

        var results = await Task.WhenAll(commands.Select(command => Task.Run(async () =>
            await repository.RotateRefreshTokenAsync(command, CancellationToken.None))));

        Assert.Single(results, result => result?.Status == RefreshTokenRotationStatus.Rotated);
        Assert.Equal(15, results.Count(result => result?.Status == RefreshTokenRotationStatus.AlreadyRotated));
        Assert.Equal(2, (await repository.GetTokenFamilyAsync(familyId, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task CancelledCreateLeavesNoState()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await repository.CreateOrLinkAsync(CreateCommand(Guid.NewGuid()), cancellation.Token));

        Assert.Equal(0, repository.AccountCount);
        Assert.Equal(0, repository.IdentityLinkCount);
    }

    [Fact]
    public async Task InjectedFailureRollsBackWholeCreateTransaction()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        var command = CreateCommand(Guid.NewGuid());
        repository.FailNextMutation();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.CreateOrLinkAsync(command, CancellationToken.None));

        Assert.Equal(0, repository.AccountCount);
        Assert.Equal(0, repository.IdentityLinkCount);
        var retry = await repository.CreateOrLinkAsync(command, CancellationToken.None);
        Assert.True(retry.AccountCreated);
    }

    [Fact]
    public async Task InjectedFailureRollsBackRefreshRotation()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        var account = CreateAccount(Guid.NewGuid());
        var familyId = Guid.NewGuid();
        var session = CreateSession(account.Id, familyId);
        var current = CreateToken(session.Id, familyId, Hash1, Now.AddHours(-1));
        var successor = CreateToken(session.Id, familyId, Hash2, Now);
        repository.Seed(
            account,
            new AccountSecurityState(1, account.Id, 0, account.CreatedAt),
            accountSessions: [session],
            refreshTokens: [current]);
        repository.FailNextMutation();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.RotateRefreshTokenAsync(
                new RotateRefreshTokenCommand(1, current.Id, successor, Now),
                CancellationToken.None));

        var family = await repository.GetTokenFamilyAsync(familyId, CancellationToken.None);
        Assert.Single(family);
        Assert.Null(family[0].RotatedToTokenId);
    }

    [Fact]
    public async Task UnlinkAndLogoutAllCommitCompleteStateChanges()
    {
        var repository = new InMemoryIdentityWorkflowRepository();
        var account = CreateAccount(Guid.NewGuid());
        var firstLink = CreateLink(account.Id, IdentityKey);
        var secondKey = new ExternalIdentityKey(1, new Uri("https://login.example.test"), "other-subject");
        var secondLink = CreateLink(account.Id, secondKey);
        var firstFamily = Guid.NewGuid();
        var secondFamily = Guid.NewGuid();
        var firstSession = CreateSession(account.Id, firstFamily);
        var secondSession = CreateSession(account.Id, secondFamily);
        var firstToken = CreateToken(firstSession.Id, firstFamily, Hash1, Now.AddHours(-1));
        var secondToken = CreateToken(secondSession.Id, secondFamily, Hash2, Now.AddHours(-1));
        repository.Seed(
            account,
            new AccountSecurityState(1, account.Id, 0, account.CreatedAt),
            [firstLink, secondLink],
            [firstSession, secondSession],
            [firstToken, secondToken]);

        var unlink = await repository.UnlinkAsync(
            new AccountUnlinkRequest(1, account.Id, firstLink.Id, Now.AddMinutes(-1), Now),
            CancellationToken.None);
        var logoutAll = await repository.LogoutAllAsync(
            new LogoutAllSessionsCommand(1, account.Id, Now),
            CancellationToken.None);

        Assert.Equal(AccountUnlinkDecision.Allowed, unlink);
        Assert.Null(await repository.FindIdentityLinkAsync(IdentityKey, CancellationToken.None));
        Assert.NotNull(logoutAll);
        Assert.All(await repository.GetSessionsAsync(account.Id, CancellationToken.None),
            session => Assert.Equal(Now, session.RevokedAt));
        Assert.All(await repository.GetTokenFamilyAsync(firstFamily, CancellationToken.None),
            token => Assert.Equal(Now, token.RevokedAt));
        Assert.All(await repository.GetTokenFamilyAsync(secondFamily, CancellationToken.None),
            token => Assert.Equal(Now, token.RevokedAt));
    }

    [Fact]
    public void RepositoryContractsDoNotExposePlaintextCredentialFields()
    {
        var propertyNames = new[]
        {
            typeof(CreateOrLinkIdentityCommand),
            typeof(RotateRefreshTokenCommand),
            typeof(LogoutSessionCommand),
            typeof(LogoutAllSessionsCommand),
        }.SelectMany(type => type.GetProperties()).Select(property => property.Name).ToArray();

        Assert.DoesNotContain("Password", propertyNames);
        Assert.DoesNotContain("AccessToken", propertyNames);
        Assert.DoesNotContain("RefreshToken", propertyNames);
        Assert.DoesNotContain("AuthorizationCode", propertyNames);
    }

    private static CreateOrLinkIdentityCommand CreateCommand(Guid accountId)
    {
        var account = CreateAccount(accountId);
        return new CreateOrLinkIdentityCommand(
            1,
            account,
            CreateLink(accountId, IdentityKey) with { CreatedAt = Now },
            new AccountLinkRequest(1, accountId, IdentityKey, Now.AddMinutes(-1), Now));
    }

    private static UserAccount CreateAccount(Guid accountId) =>
        new(1, accountId, UserAccountStatus.Active, Now.AddMinutes(-1), Now.AddMinutes(-1));

    private static AccountIdentityLink CreateLink(Guid accountId, ExternalIdentityKey key) =>
        new(1, Guid.NewGuid(), accountId, key, Now.AddMinutes(-1));

    private static UserSession CreateSession(Guid accountId, Guid familyId) =>
        new(1, Guid.NewGuid(), accountId, familyId, Now.AddHours(-1), Now.AddDays(30), null);

    private static RefreshTokenRecord CreateToken(
        Guid sessionId,
        Guid familyId,
        string hash,
        DateTimeOffset createdAt) =>
        new(1, Guid.NewGuid(), sessionId, familyId, hash, createdAt, createdAt.AddDays(30), null, null, null);
}
