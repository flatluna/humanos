using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class MetricEvidencePlanConfiguration : IEntityTypeConfiguration<MetricEvidencePlan>
{
    public void Configure(EntityTypeBuilder<MetricEvidencePlan> builder)
    {
        builder.ToTable("MetricEvidencePlan", "cm");

        builder.HasKey(x => x.MetricEvidencePlanId)
            .HasName("PK_MetricEvidencePlan");

        builder.Property(x => x.MetricEvidencePlanId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.OutcomeMetricId)
            .IsRequired();

        builder.Property(x => x.CollectionMethodCode)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.CollectionMethodNotes)
            .HasMaxLength(1000);

        builder.Property(x => x.ExpectedEvidence)
            .HasMaxLength(1000);

        builder.Property(x => x.ReadinessStatusCode)
            .HasMaxLength(30)
            .HasDefaultValue(MetricEvidencePlanReadinessStatusCode.NeedsSetup)
            .IsRequired();

        builder.Property(x => x.ReadinessNotes)
            .HasMaxLength(2000);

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
            .WithMany(x => x.MetricEvidencePlans)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MetricEvidencePlan_NarrativeVersion");

        builder.HasOne(x => x.OutcomeMetric)
            .WithMany()
            .HasForeignKey(x => x.OutcomeMetricId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MetricEvidencePlan_OutcomeMetric");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MetricEvidencePlan_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MetricEvidencePlan_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MetricEvidencePlan_DeletedByPerson");

        /*
         * Indexes
         */

        // One plan per Outcome Metric.
        builder.HasIndex(x => x.OutcomeMetricId)
            .IsUnique()
            .HasDatabaseName("UX_MetricEvidencePlan_OutcomeMetricId");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_MetricEvidencePlan_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_MetricEvidencePlan_NarrativeVersionId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_MetricEvidencePlan_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_MetricEvidencePlan_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_MetricEvidencePlan_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_MetricEvidencePlan_CollectionMethodCode_NotEmpty",
                "LEN(TRIM([CollectionMethodCode])) > 0");

            table.HasCheckConstraint(
                "CK_MetricEvidencePlan_ReadinessStatusCode_NotEmpty",
                "LEN(TRIM([ReadinessStatusCode])) > 0");

            table.HasCheckConstraint(
                "CK_MetricEvidencePlan_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
