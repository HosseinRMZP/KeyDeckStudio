using System.Data;
using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>
/// Unregistered atomic persistence adapter for one authenticated session and
/// its first pre-hashed refresh record.
/// </summary>
internal sealed class CommunityIdentitySessionBootstrapWriter(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory) :
    IAuthenticatedSessionBootstrapWriter
{
    private const int MaximumSessionsPerAccount = 64;

    public async ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateAsync(
        AuthenticatedSessionBootstrapCommand command,
        CancellationToken cancellationToken)
    {
        AuthenticatedSessionBootstrapPolicy.Validate(command);
        cancellationToken.ThrowIfCancellationRequested();

        return await CommunityPostgreSqlSerializableRetryExecutor.ExecuteAsync(
            token => CreateOnceAsync(command, token),
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<AuthenticatedSessionBootstrapWriteStatus> CreateOnceAsync(
        AuthenticatedSessionBootstrapCommand command,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);

        var accountEntity = await context.UserAccounts
            .SingleOrDefaultAsync(
                value => value.Id == command.ExpectedAccount.Id,
                cancellationToken)
            .ConfigureAwait(false);
        if (accountEntity is null)
        {
            return AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable;
        }

        var account = CommunityIdentityEntityMapper.ToAccount(accountEntity);
        if (account != command.ExpectedAccount ||
            account.Status != UserAccountStatus.Active)
        {
            return AuthenticatedSessionBootstrapWriteStatus.AccountUnavailable;
        }

        var proposedSession = command.ProposedSession;
        var proposedToken = command.ProposedRefreshToken;
        var sessionEntities = await context.UserSessions
            .Where(value =>
                value.Id == proposedSession.Id ||
                value.TokenFamilyId == proposedSession.TokenFamilyId)
            .Take(2)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        var tokenEntities = await context.RefreshTokens
            .Where(value =>
                value.Id == proposedToken.Id ||
                value.TokenHash == proposedToken.TokenHash)
            .Take(2)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        if (sessionEntities.Length != 0 || tokenEntities.Length != 0)
        {
            if (sessionEntities.Length == 1 &&
                tokenEntities.Length == 1 &&
                CommunityIdentityEntityMapper.ToSession(sessionEntities[0]) ==
                    proposedSession &&
                CommunityIdentityEntityMapper.ToToken(tokenEntities[0]) ==
                    proposedToken)
            {
                return AuthenticatedSessionBootstrapWriteStatus.AlreadyApplied;
            }

            return AuthenticatedSessionBootstrapWriteStatus.Conflict;
        }

        var sessionCount = await context.UserSessions
            .CountAsync(
                value => value.UserAccountId == account.Id,
                cancellationToken)
            .ConfigureAwait(false);
        if (sessionCount >= MaximumSessionsPerAccount)
        {
            return AuthenticatedSessionBootstrapWriteStatus.Conflict;
        }

        context.UserSessions.Add(
            CommunityIdentityEntityMapper.ToEntity(proposedSession));
        context.RefreshTokens.Add(
            CommunityIdentityEntityMapper.ToEntity(proposedToken));
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return AuthenticatedSessionBootstrapWriteStatus.Created;
    }
}
