namespace MIS.Domain.Entities;

public sealed class CollectionFinancialTarget
{
    private CollectionFinancialTarget() { }

    public CollectionFinancialTarget(Guid organizationId, Guid portfolioId, string portfolioType, DateOnly period,
        string percentagesJson, Guid actor, string reason, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); OrganizationId = organizationId; PortfolioId = portfolioId; PortfolioType = portfolioType;
        ReportingPeriod = period; PercentagesJson = percentagesJson; CreatedBy = actor; CreatedAt = now;
        UpdatedBy = actor; UpdatedAt = now; Version = Guid.NewGuid();
        EnsureReason(reason); LastReason = reason.Trim();
    }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid PortfolioId { get; private set; }
    public string PortfolioType { get; private set; } = string.Empty;
    public DateOnly ReportingPeriod { get; private set; }
    public string PercentagesJson { get; private set; } = "{}";
    public string Status { get; private set; } = "DRAFT";
    public Guid Version { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid UpdatedBy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public Guid? ClosedBy { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public string LastReason { get; private set; } = string.Empty;

    public void Edit(string json, Guid actor, string reason, DateTimeOffset now)
    {
        RequireEditable(); EnsureReason(reason);
        PercentagesJson = json; Status = "DRAFT"; ReviewedBy = null; ReviewedAt = null;
        Touch(actor, reason, now);
    }

    public void Review(Guid actor, string reason, DateTimeOffset now)
    {
        RequireEditable(); EnsureReason(reason);
        Status = "REVIEWED"; ReviewedBy = actor; ReviewedAt = now; Touch(actor, reason, now);
    }

    public void Approve(Guid actor, string reason, DateTimeOffset now)
    {
        RequireEditable(); EnsureReason(reason);
        if (Status != "REVIEWED") throw new InvalidOperationException("Review is required before approval.");
        Status = "APPROVED"; ApprovedBy = actor; ApprovedAt = now; Touch(actor, reason, now);
    }

    public void Close(Guid actor, string reason, DateTimeOffset now)
    {
        EnsureReason(reason);
        if (Status != "APPROVED") throw new InvalidOperationException("Only approved targets can be closed.");
        Status = "CLOSED"; ClosedBy = actor; ClosedAt = now; Touch(actor, reason, now);
    }

    private void RequireEditable()
    {
        if (Status is "APPROVED" or "CLOSED") throw new InvalidOperationException("Approved targets are immutable.");
    }

    private void Touch(Guid actor, string reason, DateTimeOffset now)
    {
        UpdatedBy = actor; UpdatedAt = now; Version = Guid.NewGuid(); LastReason = reason.Trim();
    }

    private static void EnsureReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ArgumentException("A change reason of 1–500 characters is required.", nameof(reason));
    }
}

public sealed class CollectionFinancialTargetAudit
{
    private CollectionFinancialTargetAudit() { }
    public CollectionFinancialTargetAudit(CollectionFinancialTarget target, string action, string? beforeJson,
        Guid actor, string reason, DateTimeOffset now)
    {
        Id = Guid.NewGuid(); ConfigurationId = target.Id; Action = action; BeforeJson = beforeJson;
        AfterJson = target.PercentagesJson; Status = target.Status; Version = target.Version;
        ActorId = actor; Reason = reason.Trim(); OccurredAt = now;
    }
    public Guid Id { get; private set; }
    public Guid ConfigurationId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public Guid Version { get; private set; }
    public string? BeforeJson { get; private set; }
    public string AfterJson { get; private set; } = "{}";
    public Guid ActorId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
}
