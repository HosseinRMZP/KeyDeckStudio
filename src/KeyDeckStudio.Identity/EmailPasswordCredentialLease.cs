namespace KeyDeckStudio.Identity;

/// <summary>
/// A staged opaque password reference that rolls back unless ownership is committed.
/// </summary>
internal interface IEmailPasswordCredentialLease : IAsyncDisposable
{
    EmailPasswordCredentialReference Reference { get; }

    /// <summary>
    /// Transfers ownership after the consuming domain mutation succeeds.
    /// Implementations must make this local edge idempotent and non-throwing.
    /// </summary>
    void Commit();
}

internal interface IEmailPasswordCredentialLeaseFactory
{
    ValueTask<IEmailPasswordCredentialLease?> CreateAsync(
        IEmailPasswordSecret password,
        CancellationToken cancellationToken);
}

internal static class EmailPasswordCredentialLeasePolicy
{
    internal static EmailPasswordCredentialReference Validate(
        IEmailPasswordCredentialLease lease)
    {
        ArgumentNullException.ThrowIfNull(lease);
        EmailAuthenticationContractPolicy.Validate(lease.Reference);
        return lease.Reference;
    }
}
