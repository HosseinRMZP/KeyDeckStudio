namespace KeyDeckStudio.Identity.Tests;

internal sealed class InMemoryIdentityWorkflowRepository : IIdentityWorkflowRepository
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, UserAccount> accounts = [];
    private readonly Dictionary<string, AccountIdentityLink> links = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AuthorizationCodeRecord> authorizationCodes = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, UserSession> sessions = [];
    private readonly Dictionary<Guid, RefreshTokenRecord> tokens = [];
    private readonly Dictionary<Guid, AccountSecurityState> securityStates = [];
    private bool failNextMutation;

    public int AccountCount
    {
        get
        {
            lock (gate)
            {
                return accounts.Count;
            }
        }
    }

    public int IdentityLinkCount
    {
        get
        {
            lock (gate)
            {
                return links.Count;
            }
        }
    }

    public void FailNextMutation()
    {
        lock (gate)
        {
            failNextMutation = true;
        }
    }

    public void Seed(
        UserAccount account,
        AccountSecurityState securityState,
        IReadOnlyList<AccountIdentityLink>? identityLinks = null,
        IReadOnlyList<UserSession>? accountSessions = null,
        IReadOnlyList<RefreshTokenRecord>? refreshTokens = null,
        IReadOnlyList<AuthorizationCodeRecord>? codes = null)
    {
        IdentityContractValidator.Validate(account);
        AccountSessionContractValidator.Validate(securityState);
        lock (gate)
        {
            accounts.Add(account.Id, account);
            securityStates.Add(account.Id, securityState);
            foreach (var link in identityLinks ?? [])
            {
                AccountSessionContractValidator.Validate(link);
                links.Add(GetIdentityKey(link.IdentityKey), link);
            }

            foreach (var session in accountSessions ?? [])
            {
                IdentityContractValidator.Validate(session);
                sessions.Add(session.Id, session);
            }

            foreach (var token in refreshTokens ?? [])
            {
                IdentityContractValidator.Validate(token);
                tokens.Add(token.Id, token);
            }

            foreach (var code in codes ?? [])
            {
                AuthorizationContractValidator.Validate(code);
                authorizationCodes.Add(code.CodeHash, code);
            }
        }
    }

    public ValueTask<UserAccount?> GetAccountAsync(Guid userAccountId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            accounts.TryGetValue(userAccountId, out var account);
            return ValueTask.FromResult(account);
        }
    }

    public ValueTask<AccountIdentityLink?> FindIdentityLinkAsync(
        ExternalIdentityKey identityKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AccountSessionContractValidator.Validate(identityKey);
        lock (gate)
        {
            links.TryGetValue(GetIdentityKey(identityKey), out var link);
            return ValueTask.FromResult(link);
        }
    }

    public ValueTask<IReadOnlyList<UserSession>> GetSessionsAsync(
        Guid userAccountId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<UserSession> result = sessions.Values
                .Where(session => session.UserAccountId == userAccountId)
                .OrderBy(session => session.Id)
                .ToArray();
            return ValueTask.FromResult(result);
        }
    }

    public ValueTask<IReadOnlyList<RefreshTokenRecord>> GetTokenFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<RefreshTokenRecord> result = tokens.Values
                .Where(token => token.TokenFamilyId == tokenFamilyId)
                .OrderBy(token => token.CreatedAt)
                .ToArray();
            return ValueTask.FromResult(result);
        }
    }

    public ValueTask<CreateOrLinkIdentityResult> CreateOrLinkAsync(
        CreateOrLinkIdentityCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IdentityRepositoryContractValidator.Validate(command);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            accounts.TryGetValue(command.ProposedAccount.Id, out var existingAccount);
            links.TryGetValue(GetIdentityKey(command.LinkRequest.IdentityKey), out var existingLink);
            var account = existingAccount ?? command.ProposedAccount;
            var decision = AccountLinkingPolicies.EvaluateLink(account, command.LinkRequest, existingLink);

            if (decision != AccountLinkDecision.Allowed)
            {
                return ValueTask.FromResult(new CreateOrLinkIdentityResult(
                    decision,
                    false,
                    decision == AccountLinkDecision.AlreadyLinked ? account : null,
                    decision == AccountLinkDecision.AlreadyLinked ? existingLink : null));
            }

            if (links.Values.Count(link => link.UserAccountId == account.Id) >= 16)
            {
                throw new InvalidOperationException("Test repository identity-link limit reached.");
            }

            if (links.Values.Any(link => link.Id == command.ProposedLink.Id))
            {
                throw new InvalidOperationException("Test repository identity-link ID must be unique.");
            }

            ThrowIfFailureInjected();
            var accountCreated = existingAccount is null;
            if (accountCreated)
            {
                accounts.Add(account.Id, account);
                securityStates.Add(account.Id, new AccountSecurityState(1, account.Id, 0, command.LinkRequest.RequestedAt));
            }

            links.Add(GetIdentityKey(command.ProposedLink.IdentityKey), command.ProposedLink);
            return ValueTask.FromResult(new CreateOrLinkIdentityResult(
                AccountLinkDecision.Allowed,
                accountCreated,
                account,
                command.ProposedLink));
        }
    }

    public ValueTask<AccountUnlinkDecision> UnlinkAsync(
        AccountUnlinkRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AccountSessionContractValidator.Validate(request);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!accounts.TryGetValue(request.UserAccountId, out var account))
            {
                return ValueTask.FromResult(AccountUnlinkDecision.AccountUnavailable);
            }

            var accountLinks = links.Values.Where(link => link.UserAccountId == request.UserAccountId).ToArray();
            var decision = AccountLinkingPolicies.EvaluateUnlink(account, request, accountLinks);
            if (decision == AccountUnlinkDecision.Allowed)
            {
                var link = accountLinks.Single(value => value.Id == request.IdentityLinkId);
                ThrowIfFailureInjected();
                links.Remove(GetIdentityKey(link.IdentityKey));
            }

            return ValueTask.FromResult(decision);
        }
    }

    public ValueTask<RefreshTokenRotationResult?> RotateRefreshTokenAsync(
        RotateRefreshTokenCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IdentityRepositoryContractValidator.Validate(command);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!tokens.TryGetValue(command.CurrentTokenId, out var current))
            {
                return ValueTask.FromResult<RefreshTokenRotationResult?>(null);
            }

            if (tokens.ContainsKey(command.Successor.Id) ||
                tokens.Values.Any(token => string.Equals(
                    token.TokenHash,
                    command.Successor.TokenHash,
                    StringComparison.Ordinal)))
            {
                return ValueTask.FromResult<RefreshTokenRotationResult?>(new RefreshTokenRotationResult(
                    RefreshTokenRotationStatus.InvalidSuccessor,
                    current,
                    null));
            }

            var result = SessionLifecycleTransitions.RotateRefreshToken(current, command.Successor, command.RotatedAt);
            if (result.Status == RefreshTokenRotationStatus.Rotated)
            {
                ThrowIfFailureInjected();
                tokens[current.Id] = result.CurrentToken;
                tokens.Add(command.Successor.Id, command.Successor);
            }

            return ValueTask.FromResult<RefreshTokenRotationResult?>(result);
        }
    }

    public ValueTask<SessionLogoutResult?> LogoutAsync(
        LogoutSessionCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IdentityRepositoryContractValidator.Validate(command);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!sessions.TryGetValue(command.SessionId, out var session))
            {
                return ValueTask.FromResult<SessionLogoutResult?>(null);
            }

            var result = SessionLifecycleTransitions.Logout(session, command.LoggedOutAt);
            var family = tokens.Values.Where(token => token.TokenFamilyId == session.TokenFamilyId).ToArray();
            var revoked = SessionLifecycleTransitions.RevokeFamily([session], family, result.FamilyRevocation);
            ThrowIfFailureInjected();
            sessions[session.Id] = revoked.Sessions.Single();
            foreach (var token in revoked.Tokens)
            {
                tokens[token.Id] = token;
            }

            return ValueTask.FromResult<SessionLogoutResult?>(result);
        }
    }

    public ValueTask<LogoutAllResult?> LogoutAllAsync(
        LogoutAllSessionsCommand command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IdentityRepositoryContractValidator.Validate(command);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!accounts.TryGetValue(command.UserAccountId, out var account) ||
                !securityStates.TryGetValue(command.UserAccountId, out var securityState))
            {
                return ValueTask.FromResult<LogoutAllResult?>(null);
            }

            var accountSessions = sessions.Values.Where(session => session.UserAccountId == account.Id).ToArray();
            var result = SessionLifecycleTransitions.LogoutAll(account, securityState, accountSessions, command.LoggedOutAt);
            var updatedSessions = result.Sessions;
            IReadOnlyList<RefreshTokenRecord> updatedTokens = tokens.Values.ToArray();
            foreach (var revocation in result.FamilyRevocations)
            {
                var revoked = SessionLifecycleTransitions.RevokeFamily(updatedSessions, updatedTokens, revocation);
                updatedSessions = revoked.Sessions;
                updatedTokens = revoked.Tokens;
            }

            ThrowIfFailureInjected();
            securityStates[account.Id] = result.SecurityState;
            foreach (var session in updatedSessions)
            {
                sessions[session.Id] = session;
            }

            foreach (var token in updatedTokens)
            {
                tokens[token.Id] = token;
            }

            return ValueTask.FromResult<LogoutAllResult?>(result);
        }
    }

    public ValueTask<AuthorizationCodeConsumeResult> TryConsumeAsync(
        AuthorizationCodeRedemption request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AuthorizationContractValidator.Validate(request);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!authorizationCodes.TryGetValue(request.CodeHash, out var code))
            {
                return ValueTask.FromResult(new AuthorizationCodeConsumeResult(
                    AuthorizationCodeConsumeStatus.NotFound,
                    null));
            }

            var result = AuthorizationStateTransitions.TryConsume(code, request);
            if (result.ConsumedRecord is not null)
            {
                ThrowIfFailureInjected();
                authorizationCodes[request.CodeHash] = result.ConsumedRecord;
            }

            return ValueTask.FromResult(result);
        }
    }

    public ValueTask RevokeAsync(TokenFamilyRevocation request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AuthorizationContractValidator.Validate(request);
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = SessionLifecycleTransitions.RevokeFamily(
                sessions.Values.ToArray(),
                tokens.Values.ToArray(),
                request);
            ThrowIfFailureInjected();
            foreach (var session in result.Sessions)
            {
                sessions[session.Id] = session;
            }

            foreach (var token in result.Tokens)
            {
                tokens[token.Id] = token;
            }

            return ValueTask.CompletedTask;
        }
    }

    private static string GetIdentityKey(ExternalIdentityKey identityKey) =>
        $"{identityKey.Issuer.OriginalString}\u001f{identityKey.Subject}";

    private void ThrowIfFailureInjected()
    {
        if (!failNextMutation)
        {
            return;
        }

        failNextMutation = false;
        throw new InvalidOperationException("Injected test transaction failure.");
    }
}
