using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class OutcomeMetricConfiguration : IEntityTypeConfiguration<OutcomeMetric>
{
    public void Configure(EntityTypeBuilder<OutcomeMetric> builder)
    {
        builder.ToTable("OutcomeMetric", "cm");

        builder.HasKey(x => x.OutcomeMetricId)
            .HasName("PK_OutcomeMetric");

        builder.Property(x => x.OutcomeMetricId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.OutcomeCode)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.CategoryCode)
            .HasColumnType("varchar(20)")
            .HasDefaultValue("BUSINESS")
            .IsRequired();

        builder.Property(x => x.OutcomeName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.OutcomeStatement)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.MetricName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Formula)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.UnitOfMeasure)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.DirectionCode)
            .HasColumnType("varchar(20)")
            .IsRequired();

        builder.Property(x => x.BaselineStatusTypeId)
            .IsRequired();

        builder.Property(x => x.BaselineNumericValue)
            .HasColumnType("decimal(19,6)");

        builder.Property(x => x.BaselineTextValue)
            .HasMaxLength(500);

        builder.Property(x => x.BaselinePeriodStart);

        builder.Property(x => x.BaselinePeriodEnd);

        builder.Property(x => x.PopulationDescription)
            .HasMaxLength(1000);

        builder.Property(x => x.MeasurementTiming)
            .HasMaxLength(500);

        builder.Property(x => x.AdoptionDimensionCode)
            .HasColumnType("varchar(20)");

        builder.Property(x => x.TargetNumericValue)
            .HasColumnType("decimal(19,6)");

        builder.Property(x => x.TargetTextValue)
            .HasMaxLength(500);

        builder.Property(x => x.TargetDate);

        builder.Property(x => x.FrequencyCode)
            .HasColumnType("varchar(30)")
            .IsRequired();

        builder.Property(x => x.AggregationCode)
            .HasColumnType("varchar(30)")
            .IsRequired();

        builder.Property(x => x.SourceSystemTypeId)
            .IsRequired();

        builder.Property(x => x.SourceRecordKey)
            .HasMaxLength(200);

        builder.Property(x => x.DataOwnerPersonId)
            .IsRequired();

        builder.Property(x => x.MetricOwnerPersonId);

        builder.Property(x => x.ValidationOwnerPersonId);

        builder.Property(x => x.IsGuardrail)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.GuardrailMinValue)
            .HasMaxLength(100);

        builder.Property(x => x.GuardrailMaxValue)
            .HasMaxLength(100);

        builder.Property(x => x.InformationConfidenceTypeId)
            .HasDefaultValue((short)1) // PRELIMINARY
            .IsRequired();

        builder.Property(x => x.ApprovalStatusCode)
            .HasMaxLength(20)
            .HasDefaultValue(OutcomeMetricApprovalStatusCode.Draft)
            .IsRequired();

        builder.Property(x => x.RelatedChangeImpactId);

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
            .WithMany(x => x.OutcomeMetrics)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_NarrativeVersion");

        builder.HasOne(x => x.BaselineStatusType)
            .WithMany(x => x.OutcomeMetrics)
            .HasForeignKey(x => x.BaselineStatusTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_BaselineStatusType");

        builder.HasOne(x => x.SourceSystemType)
            .WithMany()
            .HasForeignKey(x => x.SourceSystemTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_SourceSystemType");

        builder.HasOne(x => x.DataOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.DataOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_DataOwnerPerson");

        builder.HasOne(x => x.MetricOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.MetricOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_MetricOwnerPerson");

        builder.HasOne(x => x.ValidationOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.ValidationOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_ValidationOwnerPerson");

        builder.HasOne(x => x.InformationConfidenceType)
            .WithMany()
            .HasForeignKey(x => x.InformationConfidenceTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_InformationConfidenceType");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_OutcomeMetric_DeletedByPerson");

        builder.HasOne(x => x.RelatedChangeImpact)
            .WithMany()
            .HasForeignKey(x => x.RelatedChangeImpactId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("FK_OutcomeMetric_RelatedChangeImpact");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.NarrativeVersionId, x.OutcomeCode })
            .IsUnique()
            .HasDatabaseName("UX_OutcomeMetric_NarrativeVersion_OutcomeCode");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_OutcomeMetric_TenantId");

        builder.HasIndex(x => x.BaselineStatusTypeId)
            .HasDatabaseName("IX_OutcomeMetric_BaselineStatusTypeId");

        builder.HasIndex(x => x.SourceSystemTypeId)
            .HasDatabaseName("IX_OutcomeMetric_SourceSystemTypeId");

        builder.HasIndex(x => x.DataOwnerPersonId)
            .HasDatabaseName("IX_OutcomeMetric_DataOwnerPersonId");

        builder.HasIndex(x => x.InformationConfidenceTypeId)
            .HasDatabaseName("IX_OutcomeMetric_InformationConfidenceTypeId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_OutcomeMetric_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_OutcomeMetric_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_OutcomeMetric_DeletedByPersonId");

        builder.HasIndex(x => x.RelatedChangeImpactId)
            .HasDatabaseName("IX_OutcomeMetric_RelatedChangeImpactId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_OutcomeMetric_OutcomeCode_NotEmpty",
                "LEN(TRIM([OutcomeCode])) > 0");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_OutcomeName_NotEmpty",
                "LEN(TRIM([OutcomeName])) > 0");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_CategoryCode_Allowed",
                "[CategoryCode] IN ('BUSINESS', 'ADOPTION')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_AdoptionDimensionCode_Allowed",
                "[AdoptionDimensionCode] IS NULL OR [AdoptionDimensionCode] IN ('SPEED', 'UTILIZATION', 'PROFICIENCY')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_ApprovalStatusCode_Allowed",
                "[ApprovalStatusCode] IN ('DRAFT', 'APPROVED')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_DirectionCode_Allowed",
                "[DirectionCode] IN ('INCREASE', 'DECREASE', 'MAINTAIN', 'RANGE')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_FrequencyCode_Allowed",
                "[FrequencyCode] IN ('DAILY', 'WEEKLY', 'MONTHLY', 'QUARTERLY', 'MILESTONE')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_AggregationCode_Allowed",
                "[AggregationCode] IN ('AVG', 'MEDIAN', 'SUM', 'RATE', 'PERCENTILE', 'OTHER')");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_BaselinePeriod_Order",
                "[BaselinePeriodStart] IS NULL OR [BaselinePeriodEnd] IS NULL OR [BaselinePeriodEnd] >= [BaselinePeriodStart]");

            table.HasCheckConstraint(
                "CK_OutcomeMetric_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
