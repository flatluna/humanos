using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeDecisionConfiguration : IEntityTypeConfiguration<ChangeDecision>
{
    public void Configure(EntityTypeBuilder<ChangeDecision> builder)
    {
        builder.ToTable("ChangeDecision", "cm");

        builder.HasKey(x => x.ChangeDecisionId)
            .HasName("PK_ChangeDecision");

        builder.Property(x => x.ChangeDecisionId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.DecisionTypeId);

        builder.Property(x => x.DecisionMakerTenantUserPersonId)
            .IsRequired();

        builder.Property(x => x.DecisionMakerPersonId);

        builder.Property(x => x.DecisionAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.DecisionReason)
            .HasMaxLength(2000);

        builder.Property(x => x.Conditions)
            .HasMaxLength(3000);

        builder.Property(x => x.ConditionsDueDate);

        builder.Property(x => x.ReadinessStatusAtDecisionCode)
            .HasMaxLength(30);

        builder.Property(x => x.ResubmissionAllowed);

        builder.Property(x => x.IsDraft)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.SupersedesDecisionId);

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
            .WithMany(x => x.ChangeDecisions)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_NarrativeVersion");

        builder.HasOne(x => x.DecisionType)
            .WithMany(x => x.ChangeDecisions)
            .HasForeignKey(x => x.DecisionTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_DecisionType");

        builder.HasOne(x => x.DecisionMakerTenantUserPerson)
            .WithMany()
            .HasForeignKey(x => x.DecisionMakerTenantUserPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_DecisionMakerTenantUserPerson");

        builder.HasOne(x => x.DecisionMakerPerson)
            .WithMany()
            .HasForeignKey(x => x.DecisionMakerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_DecisionMakerPerson");

        builder.HasOne(x => x.SupersedesDecision)
            .WithMany()
            .HasForeignKey(x => x.SupersedesDecisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_SupersedesDecision");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecision_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeDecision_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_ChangeDecision_NarrativeVersionId");

        builder.HasIndex(x => x.DecisionTypeId)
            .HasDatabaseName("IX_ChangeDecision_DecisionTypeId");

        builder.HasIndex(x => x.DecisionMakerTenantUserPersonId)
            .HasDatabaseName("IX_ChangeDecision_DecisionMakerTenantUserPersonId");

        builder.HasIndex(x => x.DecisionMakerPersonId)
            .HasDatabaseName("IX_ChangeDecision_DecisionMakerPersonId");

        builder.HasIndex(x => x.SupersedesDecisionId)
            .HasDatabaseName("IX_ChangeDecision_SupersedesDecisionId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeDecision_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeDecision_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeDecision_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeDecision_DecisionReason_NotEmpty",
                "[IsDraft] = 1 OR ([DecisionReason] IS NOT NULL AND LEN(TRIM([DecisionReason])) > 0)");

            table.HasCheckConstraint(
                "CK_ChangeDecision_DecisionType_RequiredWhenRecorded",
                "[IsDraft] = 1 OR [DecisionTypeId] IS NOT NULL");

            // "Required for conditional approval" (doc) — DecisionTypeId 2 is
            // seeded as CONDITIONALLY_APPROVE in ChangeDecisionTypeConfiguration.
            table.HasCheckConstraint(
                "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                "[IsDraft] = 1 OR [DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");

            table.HasCheckConstraint(
                "CK_ChangeDecision_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
