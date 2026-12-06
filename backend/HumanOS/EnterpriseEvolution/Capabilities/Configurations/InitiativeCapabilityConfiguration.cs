using HumanOS.EnterpriseEvolution.Capabilities.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Capabilities.Configurations;

public sealed class InitiativeCapabilityConfiguration : IEntityTypeConfiguration<InitiativeCapability>
{
    public void Configure(EntityTypeBuilder<InitiativeCapability> builder)
    {
        builder.ToTable("InitiativeCapability", "dbo");
        builder.HasKey(x => x.InitiativeCapabilityId).HasName("PK_InitiativeCapability");
        builder.Property(x => x.InitiativeCapabilityId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).HasDefaultValue(CapabilityStatus.Draft).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ArchivedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CorrelationId).HasDefaultValueSql("NEWID()").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.Initiative)
            .WithMany()
            .HasForeignKey(x => x.InitiativeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ArchivedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ArchivedByPersonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InitiativeId, x.Status }).HasDatabaseName("IX_InitiativeCapability_Initiative_Status");
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_InitiativeCapability_TenantId");
        builder.HasIndex(x => x.CreatedByPersonId).HasDatabaseName("IX_InitiativeCapability_CreatedByPersonId");
        builder.HasIndex(x => x.UpdatedByPersonId).HasDatabaseName("IX_InitiativeCapability_UpdatedByPersonId");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_InitiativeCapability_Status",
                "[Status] IN ('Draft', 'Active', 'Archived')");
            table.HasCheckConstraint(
                "CK_InitiativeCapability_Name",
                "LEN(TRIM([Name])) > 0");
            table.HasCheckConstraint(
                "CK_InitiativeCapability_Description",
                "LEN(TRIM([Description])) > 0");
            table.HasCheckConstraint(
                "CK_InitiativeCapability_ArchivedState",
                "([Status] = 'Archived' AND [ArchivedAtUtc] IS NOT NULL AND [ArchivedByPersonId] IS NOT NULL) " +
                "OR ([Status] <> 'Archived' AND [ArchivedAtUtc] IS NULL AND [ArchivedByPersonId] IS NULL)");
        });
    }
}
