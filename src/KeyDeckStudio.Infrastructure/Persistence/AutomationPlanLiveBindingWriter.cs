using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeckStudio.Application.AutomationPlans;
using KeyDeckStudio.Core.Bindings;
using KeyDeckStudio.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KeyDeckStudio.Infrastructure.Persistence;

/// <summary>Unregistered durable writer for reviewed Phase 1-compatible promotions.</summary>
public sealed class AutomationPlanLiveBindingWriter(
    IDbContextFactory<KeyDeckDbContext> contextFactory) : IAutomationPlanLiveBindingWriter
{
    internal const int MaximumReceiptsPerBinding = 128;

    /// <inheritdoc />
    public async Task<AutomationPlanLiveBindingWriteResult> WriteAsync(
        KeyBinding binding,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("A promotion operation ID is required.", nameof(operationId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (AutomationPlanBindingCompatibilityPolicy.Classify(binding) !=
            AutomationPlanBindingCompatibility.LivePhase1Compatible)
        {
            return new AutomationPlanLiveBindingWriteResult(
                AutomationPlanLiveBindingWriteStatus.Rejected);
        }

        var fingerprint = CreateFingerprint(binding);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var existing = await context.AutomationPlanBindingPromotionReceipts
            .AsNoTracking()
            .SingleOrDefaultAsync(receipt => receipt.OperationId == operationId, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Evaluate(existing, binding.Id, fingerprint);
        }

        await BindingRepository.UpsertInContextAsync(context, binding, cancellationToken)
            .ConfigureAwait(false);
        var expiredReceiptIds = await context.AutomationPlanBindingPromotionReceipts
            .Where(receipt => receipt.BindingId == binding.Id)
            .OrderByDescending(receipt => receipt.CompletedAtUtcTicks)
            .ThenByDescending(receipt => receipt.OperationId)
            .Skip(MaximumReceiptsPerBinding - 1)
            .Select(receipt => receipt.OperationId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (expiredReceiptIds.Length > 0)
        {
            _ = await context.AutomationPlanBindingPromotionReceipts
                .Where(receipt => expiredReceiptIds.Contains(receipt.OperationId))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        context.AutomationPlanBindingPromotionReceipts.Add(
            new AutomationPlanBindingPromotionReceiptEntity
            {
                OperationId = operationId,
                BindingId = binding.Id,
                BindingFingerprint = fingerprint,
                CompletedAtUtcTicks = DateTimeOffset.UtcNow.UtcTicks,
            });
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new AutomationPlanLiveBindingWriteResult(AutomationPlanLiveBindingWriteStatus.Applied);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return await ReevaluateAsync(operationId, binding.Id, fingerprint, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<AutomationPlanLiveBindingWriteResult> ReevaluateAsync(
        Guid operationId,
        Guid bindingId,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var receipt = await context.AutomationPlanBindingPromotionReceipts
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.OperationId == operationId, cancellationToken)
            .ConfigureAwait(false);
        return receipt is null
            ? new AutomationPlanLiveBindingWriteResult(AutomationPlanLiveBindingWriteStatus.Conflict)
            : Evaluate(receipt, bindingId, fingerprint);
    }

    private static AutomationPlanLiveBindingWriteResult Evaluate(
        AutomationPlanBindingPromotionReceiptEntity receipt,
        Guid bindingId,
        string fingerprint)
    {
        if (receipt.OperationId == Guid.Empty || receipt.BindingId == Guid.Empty ||
            receipt.BindingFingerprint.Length != 64 ||
            receipt.BindingFingerprint.Any(character =>
                character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')) ||
            receipt.CompletedAtUtcTicks <= 0)
        {
            throw new InvalidDataException("Stored promotion receipt is invalid.");
        }

        var exact = receipt.BindingId == bindingId &&
            string.Equals(receipt.BindingFingerprint, fingerprint, StringComparison.Ordinal);
        return new AutomationPlanLiveBindingWriteResult(
            exact
                ? AutomationPlanLiveBindingWriteStatus.ExactReplay
                : AutomationPlanLiveBindingWriteStatus.Conflict);
    }

    private static string CreateFingerprint(KeyBinding binding)
    {
        var persistedAction = BindingRepository.NormalizeActionPath(binding.Action);
        var payload = JsonSerializer.Serialize(new FingerprintPayload(
            binding.Id,
            binding.DeviceId,
            binding.Trigger.ScanCode,
            binding.Trigger.VirtualKey,
            binding.Trigger.IsExtended,
            (int)binding.Trigger.Transition,
            (int)binding.Trigger.Modifiers,
            binding.IsEnabled,
            binding.AllowRepeat,
            persistedAction));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)))
            .ToLowerInvariant();
    }

    private sealed record FingerprintPayload(
        Guid BindingId,
        string DeviceId,
        ushort ScanCode,
        ushort VirtualKey,
        bool IsExtended,
        int Transition,
        int Modifiers,
        bool IsEnabled,
        bool AllowRepeat,
        string PersistedAction);
}
