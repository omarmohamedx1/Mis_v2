namespace MIS.Domain.Entities;

// Extensions to the accounting commission register; legacy collector/supervisor
// records remain in their original tables and are included through the service.
public sealed class CommissionRateVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FamilyId { get; set; }
    public int Version { get; set; } = 1;
    public string Kind { get; set; } = "DISTRIBUTION";
    public Guid? BankId { get; set; }
    public string Bucket { get; set; } = "";
    public decimal Company { get; set; }
    public decimal Collector { get; set; }
    public decimal Supervisor { get; set; }
    public decimal Owner { get; set; }
    public decimal Manager { get; set; }
    public decimal? FlatTarget { get; set; }
    public decimal Tax { get; set; } = 2;
    public DateOnly From { get; set; }
    public DateOnly? To { get; set; }
    public bool Active { get; set; } = true;
    public bool Superseded { get; set; }
}

public sealed class CommissionRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid BankId { get; set; }
    public ClientOrganization Bank { get; set; } = null!;
    public string EmployeeName { get; set; } = "";
    public string EmployeeCode { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string BankName { get; set; } = "";
    public string Category { get; set; } = "COLLECTOR";
    public DateOnly Date { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public string Status { get; set; } = "DRAFT";
    public string SnapshotJson { get; set; } = "{}";
    public decimal CollectionAmount { get; set; }
    public decimal Gross { get; set; }
    public decimal Bonus { get; set; }
    public decimal Advances { get; set; }
    public decimal Deduction { get; set; }
    public decimal TaxRate { get; set; }
    public decimal Tax { get; set; }
    public decimal Net { get; set; }
    public Guid CreatedById { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateOnly? PaidOn { get; set; }
    public Guid? JournalId { get; set; }
    public string? ImportKey { get; set; }
    public int Revision { get; set; } = 1;
    public List<CommissionSourceUse> Sources { get; set; } = [];
    public List<CommissionAdvanceUse> AdvanceUses { get; set; } = [];
}

public sealed class CommissionSourceUse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordId { get; set; }
    public CommissionRecord Record { get; set; } = null!;
    public Guid PaymentId { get; set; }
    public Guid EmployeeId { get; set; }
    public string Category { get; set; } = "";
    public int Year { get; set; }
    public int Month { get; set; }
}

public sealed class CommissionAdvanceUse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecordId { get; set; }
    public CommissionRecord Record { get; set; } = null!;
    public Guid AdvanceId { get; set; }
    public AccountingBookEntry Advance { get; set; } = null!;
    public decimal Amount { get; set; }
}

// Explicit, dated recipients for automatic calculations. Job titles are never
// interpreted as Owner/Manager relationships.
public sealed class CommissionRecipient
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BankId { get; set; }
    public Guid CollectorUserId { get; set; }
    public Guid EmployeeId { get; set; }
    public string Category { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly? To { get; set; }
    public bool Active { get; set; } = true;
}
