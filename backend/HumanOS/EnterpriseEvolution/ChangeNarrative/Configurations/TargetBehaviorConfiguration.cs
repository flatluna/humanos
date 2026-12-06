using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class TargetBehaviorConfiguration : IEntityTypeConfiguration<TargetBehavior>
{
    public void Configure(EntityTypeBuilder<TargetBehavior> builder)
    {
        builder.ToTable("TargetBehavior", "cm");

        builder.HasKey(x => x.TargetBehaviorId)
            .HasName("PK_TargetBehavior");

        builder.Property(x => x.TargetBehaviorId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.BehaviorCode)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.ActorRoleId);

        builder.Property(x => x.RelatedImpactId);

        builder.Property(x => x.TriggerStatement)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(x => x.BehaviorStatement)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.CurrentStateStatement)
            .HasMaxLength(2000);

        builder.Property(x => x.ExpectedOutput)
            .HasMaxLength(1000);

        builder.Property(x => x.StandardStatement)
            .HasMaxLength(1000);

        builder.Property(x => x.AntiBehaviorStatement)
            .HasMaxLength(1000);

        builder.Property(x => x.EvidenceRule)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.RequiredProficiencyLevel);

        builder.Property(x => x.ContributorRoleTypeId);

        builder.Property(x => x.Occurrence)
            .HasMaxLength(20);

        builder.Property(x => x.DimensionTypeCode)
            .HasMaxLength(30);

        builder.Property(x => x.SoundsLike)
            .HasMaxLength(1000);

        builder.Property(x => x.TransitionType)
            .HasMaxLength(20);

        builder.Property(x => x.IsLeftBehind)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.ReleaseMilestoneId);

        builder.Property(x => x.RelatedOutcomeMetricId);

        builder.Property(x => x.RelatedEngramSectionId);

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
            .WithMany(x => x.TargetBehaviors)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_NarrativeVersion");

        builder.HasOne(x => x.ActorRole)
            .WithMany()
            .HasForeignKey(x => x.ActorRoleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_ActorRole");

        builder.HasOne(x => x.RelatedImpact)
            .WithMany(x => x.TargetBehaviors)
            .HasForeignKey(x => x.RelatedImpactId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_RelatedImpact");

        builder.HasOne(x => x.ContributorRoleType)
            .WithMany(x => x.TargetBehaviors)
            .HasForeignKey(x => x.ContributorRoleTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_ContributorRoleType");

        builder.HasOne(x => x.ReleaseMilestone)
            .WithMany()
            .HasForeignKey(x => x.ReleaseMilestoneId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_ReleaseMilestone");

        builder.HasOne(x => x.RelatedOutcomeMetric)
            .WithMany()
            .HasForeignKey(x => x.RelatedOutcomeMetricId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_RelatedOutcomeMetric");

        builder.HasOne(x => x.RelatedEngramSection)
            .WithMany()
            .HasForeignKey(x => x.RelatedEngramSectionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_RelatedEngramSection");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TargetBehavior_DeletedByPerson");

        /*
         * Indexes
         */

        // "Unique per initiative" (doc) — enforced here per narrative version,
        // since initiative-level uniqueness across versions is an application
        // rule (each version is a new copy of the behavior set).
        builder.HasIndex(x => new { x.NarrativeVersionId, x.BehaviorCode })
            .IsUnique()
            .HasDatabaseName("UX_TargetBehavior_NarrativeVersion_BehaviorCode");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_TargetBehavior_TenantId");

        builder.HasIndex(x => x.ActorRoleId)
            .HasDatabaseName("IX_TargetBehavior_ActorRoleId");

        builder.HasIndex(x => x.RelatedImpactId)
            .HasDatabaseName("IX_TargetBehavior_RelatedImpactId");

        builder.HasIndex(x => x.ContributorRoleTypeId)
            .HasDatabaseName("IX_TargetBehavior_ContributorRoleTypeId");

        builder.HasIndex(x => x.ReleaseMilestoneId)
            .HasDatabaseName("IX_TargetBehavior_ReleaseMilestoneId");

        builder.HasIndex(x => x.RelatedOutcomeMetricId)
            .HasDatabaseName("IX_TargetBehavior_RelatedOutcomeMetricId");

        builder.HasIndex(x => x.RelatedEngramSectionId)
            .HasDatabaseName("IX_TargetBehavior_RelatedEngramSectionId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_TargetBehavior_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_TargetBehavior_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_TargetBehavior_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_TargetBehavior_BehaviorCode_NotEmpty",
                "LEN(TRIM([BehaviorCode])) > 0");

            table.HasCheckConstraint(
                "CK_TargetBehavior_TriggerStatement_NotEmpty",
                "LEN(TRIM([TriggerStatement])) > 0");

            table.HasCheckConstraint(
                "CK_TargetBehavior_BehaviorStatement_NotEmpty",
                "LEN(TRIM([BehaviorStatement])) > 0");

            table.HasCheckConstraint(
                "CK_TargetBehavior_EvidenceRule_NotEmpty",
                "LEN(TRIM([EvidenceRule])) > 0");

            table.HasCheckConstraint(
                "CK_TargetBehavior_RequiredProficiencyLevel_Range",
                "[RequiredProficiencyLevel] IS NULL OR [RequiredProficiencyLevel] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_TargetBehavior_Occurrence",
                "[Occurrence] IS NULL OR [Occurrence] IN ('Today', 'Tomorrow', 'Both')");

            table.HasCheckConstraint(
                "CK_TargetBehavior_TransitionType",
                "[TransitionType] IS NULL OR [TransitionType] IN ('Evolve', 'Redeploy', 'Emerge')");

            // TransitionType only meaningful for Tomorrow/Both rows
            table.HasCheckConstraint(
                "CK_TargetBehavior_TransitionType_Occurrence",
                "[TransitionType] IS NULL OR [Occurrence] IN ('Tomorrow', 'Both')");

            // IsLeftBehind only meaningful for Today-only rows
            table.HasCheckConstraint(
                "CK_TargetBehavior_IsLeftBehind_Occurrence",
                "[IsLeftBehind] = 0 OR [Occurrence] = 'Today'");

            table.HasCheckConstraint(
                "CK_TargetBehavior_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
