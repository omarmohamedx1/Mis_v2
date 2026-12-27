using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Persistence.Configurations;

public sealed class CollectionFinancialTargetConfiguration : IEntityTypeConfiguration<CollectionFinancialTarget>
{
    public void Configure(EntityTypeBuilder<CollectionFinancialTarget> b)
    {
        b.ToTable("CollectionFinancialTargets");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.OrganizationId, x.PortfolioId, x.PortfolioType, x.ReportingPeriod }).IsUnique();
        b.Property(x => x.PortfolioType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.PercentagesJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.LastReason).HasMaxLength(500).IsRequired();
        b.HasOne<ClientOrganization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CollectionPortfolio>().WithMany().HasForeignKey(x => new { x.PortfolioId, x.OrganizationId })
            .HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ClosedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CollectionFinancialTargetAuditConfiguration : IEntityTypeConfiguration<CollectionFinancialTargetAudit>
{
    public void Configure(EntityTypeBuilder<CollectionFinancialTargetAudit> b)
    {
        b.ToTable("CollectionFinancialTargetAudits");
        b.HasKey(x => x.Id);
        b.Property(x => x.Action).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.BeforeJson).HasColumnType("jsonb");
        b.Property(x => x.AfterJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.ConfigurationId, x.OccurredAt });
        b.HasOne<CollectionFinancialTarget>().WithMany().HasForeignKey(x => x.ConfigurationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}
