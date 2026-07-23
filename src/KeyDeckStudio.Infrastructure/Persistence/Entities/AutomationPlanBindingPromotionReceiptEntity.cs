namespace KeyDeckStudio.Infrastructure.Persistence.Entities;

internal sealed class AutomationPlanBindingPromotionReceiptEntity
{
    public Guid OperationId { get; set; }

    public Guid BindingId { get; set; }

    public required string BindingFingerprint { get; set; }

    public long CompletedAtUtcTicks { get; set; }
}
