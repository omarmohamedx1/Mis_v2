using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Persistence.Configurations;

public sealed class CommissionRateVersionConfiguration : IEntityTypeConfiguration<CommissionRateVersion>
{
    public void Configure(EntityTypeBuilder<CommissionRateVersion> b)
    {
        b.ToTable("CommissionRateVersions"); b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasMaxLength(30); b.Property(x => x.Bucket).HasMaxLength(80);
        foreach (var p in new[] { "Company", "Collector", "Supervisor", "Owner", "Manager", "FlatTarget", "Tax" }) b.Property(p).HasPrecision(10, 5);
        b.HasData(MIS.Infrastructure.Persistence.Seeds.CommissionWorkbookDefaults.Read());
        b.HasIndex(x => new { x.FamilyId, x.Version }).IsUnique();
        b.HasOne<ClientOrganization>().WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class CommissionRecordConfiguration : IEntityTypeConfiguration<CommissionRecord>
{
    public void Configure(EntityTypeBuilder<CommissionRecord> b)
    {
        b.ToTable("CommissionRecords"); b.HasKey(x => x.Id);
        b.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        foreach (var p in new[] { "CollectionAmount", "Gross", "Bonus", "Advances", "Deduction", "Tax", "Net" }) b.Property(p).HasPrecision(18, 2);
        b.Property(x => x.CollectionAmount).HasPrecision(20, 6);
        b.Property(x => x.TaxRate).HasPrecision(10, 5);
        b.Property(x => x.Category).HasMaxLength(30); b.Property(x => x.Status).HasMaxLength(30);
        b.Property(x => x.ImportKey).HasMaxLength(64);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasIndex(x => x.RequestId).IsUnique(); b.HasIndex(x => x.ImportKey).IsUnique();
        b.HasIndex(x => new { x.EmployeeId, x.BankId, x.Category, x.Year, x.Month }).IsUnique().HasFilter("\"Status\" <> 'CANCELLED'");
        b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class CommissionSourceUseConfiguration : IEntityTypeConfiguration<CommissionSourceUse>
{
    public void Configure(EntityTypeBuilder<CommissionSourceUse> b)
    {
        b.ToTable("CommissionSourceUses"); b.HasKey(x => x.Id);
        b.Property(x => x.Category).HasMaxLength(30);
        b.HasOne(x => x.Record).WithMany(x => x.Sources).HasForeignKey(x => x.RecordId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CollectionPayment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PaymentId, x.EmployeeId, x.Category, x.Year, x.Month }).IsUnique();
    }
}
public sealed class CommissionAdvanceUseConfiguration : IEntityTypeConfiguration<CommissionAdvanceUse>
{
    public void Configure(EntityTypeBuilder<CommissionAdvanceUse> b)
    {
        b.ToTable("CommissionAdvanceUses"); b.HasKey(x => x.Id); b.Property(x => x.Amount).HasPrecision(18, 2);
        b.HasOne(x => x.Record).WithMany(x => x.AdvanceUses).HasForeignKey(x => x.RecordId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Advance).WithMany().HasForeignKey(x => x.AdvanceId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RecordId, x.AdvanceId }).IsUnique();
    }
}
public sealed class CommissionRecipientConfiguration : IEntityTypeConfiguration<CommissionRecipient>
{
    public void Configure(EntityTypeBuilder<CommissionRecipient> b)
    {
        b.ToTable("CommissionRecipients"); b.HasKey(x => x.Id); b.Property(x => x.Category).HasMaxLength(30);
        b.HasOne<ClientOrganization>().WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CollectorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
