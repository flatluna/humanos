using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class AdoptionPlanConfiguration : IEntityTypeConfiguration<AdoptionPlan>
{
    public void Configure(EntityTypeBuilder<AdoptionPlan> builder)
    {
        builder.ToTable("AdoptionPlan", "cm");

        builder.HasKey(x => x.AdoptionPlanId)
            .HasName("PK_AdoptionPlan");

        builder.Property(x => x.AdoptionPlanId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.TargetBehaviorId)
            .IsRequired();

        builder.Property(x => x.AdoptionMetricId);

        builder.Property(x => x.SupportTypeCode)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.SupportSummary)
            .HasMaxLength(1000);

        builder.Property(x => x.ResponseOwnerPersonId);

        builder.Property(x => x.ResponseOwnerRoleCode)
            .HasMaxLength(40);

        builder.Property(x => x.ReadinessStatusCode)
            .HasMaxLength(20)
            .HasDefaultValue(AdoptionPlanReadinessStatusCode.Incomplete)
            .IsRequired();

        builder.Property(x => x.Notes)
            .HasMaxLength(2000);

        builder.Property(x => x.PlannedCapabilitySignal)
            .HasMaxLength(1000);

        builder.Property(x => x.PlannedMotivationSignal)
            .HasMaxLength(1000);

        builder.Property(x => x.PlannedBarrierSource)
            .HasMaxLength(1000);

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.CreatedByPersonId)
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.UpdatedByPersonId)
            .IsRequired();

        builder.Property(x => x.CorrelationId)
            .HasDefaultValueSql("NEWID()")
            .IsRequired();

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.DeletedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.DeletedByPersonId);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.NarrativeVersion)
            .WithMany(x => x.AdoptionPlans)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_NarrativeVersion");

        builder.HasOne(x => x.TargetBehavior)
            .WithMany()
            .HasForeignKey(x => x.TargetBehaviorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_TargetBehavior");

        builder.HasOne(x => x.AdoptionMetric)
            .WithMany()
            .HasForeignKey(x => x.AdoptionMetricId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_AdoptionMetric");

        builder.HasOne(x => x.ResponseOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.ResponseOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_ResponseOwnerPerson");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AdoptionPlan_DeletedByPerson");

        /*
         * Indexes
         */

        // One plan per Target Behavior (within the same narrative version).
        builder.HasIndex(x => x.TargetBehaviorId)
            .IsUnique()
            .HasDatabaseName("UX_AdoptionPlan_TargetBehaviorId");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_AdoptionPlan_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_AdoptionPlan_NarrativeVersionId");

        builder.HasIndex(x => x.AdoptionMetricId)
            .HasDatabaseName("IX_AdoptionPlan_AdoptionMetricId");

        builder.HasIndex(x => x.ResponseOwnerPersonId)
            .HasDatabaseName("IX_AdoptionPlan_ResponseOwnerPersonId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_AdoptionPlan_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_AdoptionPlan_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_AdoptionPlan_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_AdoptionPlan_SupportTypeCode_NotEmpty",
                "LEN(TRIM([SupportTypeCode])) > 0");

            table.HasCheckConstraint(
                "CK_AdoptionPlan_ReadinessStatusCode_NotEmpty",
                "LEN(TRIM([ReadinessStatusCode])) > 0");

            table.HasCheckConstraint(
                "CK_AdoptionPlan_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
