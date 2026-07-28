using KeyDeckStudio.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>Unregistered exact account-security-state relational reader.</summary>
internal sealed class CommunityIdentityAccountSecurityStateReader(
    IDbContextFactory<CommunityIdentityDbContext> contextFactory) :
    IAuthenticatedAccountSecurityStateReader
{
    public async ValueTask<AccountSecurityState?> GetAsync(
        Guid userAccountId,
        CancellationToken cancellationToken)
    {
        if (userAccountId == Guid.Empty)
        {
            throw new ArgumentException(
                "Opaque account ID cannot be empty.",
                nameof(userAccountId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        await using var context = await contextFactory
            .CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var entity = await context.UserAccounts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                value => value.Id == userAccountId,
                cancellationToken)
            .ConfigureAwait(false);
        return entity is null
            ? null
            : CommunityIdentityEntityMapper.ToSecurityState(entity);
    }
}
