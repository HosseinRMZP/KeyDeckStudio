using System.Diagnostics;
using Npgsql;

namespace KeyDeckStudio.Community.Persistence;

/// <summary>
/// Bounded retry execution for PostgreSQL transactions that the server
/// definitively aborted before commit.
/// </summary>
internal static class CommunityPostgreSqlSerializableRetryExecutor
{
    private const int MaximumAttempts = 3;

    public static async ValueTask<T> ExecuteAsync<T>(
        Func<CancellationToken, ValueTask<T>> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await operation(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (
                attempt < MaximumAttempts && IsRetryableAbort(exception))
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(10 * attempt),
                    cancellationToken).ConfigureAwait(false);
            }
        }

        throw new UnreachableException();
    }

    private static bool IsRetryableAbort(Exception exception)
    {
        for (var depth = 0; depth < 8 && exception is not null; depth++)
        {
            if (exception is PostgresException postgresException)
            {
                return postgresException.SqlState is
                    PostgresErrorCodes.SerializationFailure or
                    PostgresErrorCodes.DeadlockDetected;
            }

            exception = exception.InnerException!;
        }

        return false;
    }
}
