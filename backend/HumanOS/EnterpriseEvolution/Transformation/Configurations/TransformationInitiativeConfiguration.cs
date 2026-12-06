using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class TransformationInitiativeConfiguration : IEntityTypeConfiguration<TransformationInitiative>
{
    public void Configure(EntityTypeBuilder<TransformationInitiative> builder)
    {
        builder.ToTable("TransformationInitiative", "cm");

        builder.HasKey(x => x.InitiativeId)
            .HasName("PK_TransformationInitiative");

        builder.Property(x => x.InitiativeId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.InitiativeNumber)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.InitiativeName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Summary)
            .HasMaxLength(1000);

        builder.Property(x => x.StatusTypeId)
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(x => x.LifecycleStageTypeId)
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(x => x.PriorityTypeId);

        builder.Property(x => x.SponsorPersonId);

        builder.Property(x => x.TransformationLeadPersonId);

        builder.Property(x => x.RequestingDepartmentId);

        builder.Property(x => x.ProposedStartDate)
            .HasColumnType("date");

        builder.Property(x => x.TargetEffectiveDate)
            .HasColumnType("date");

        builder.Property(x => x.BenefitRealizationDate)
            .HasColumnType("date");

        builder.Property(x => x.DeliveryApproachCode)
            .HasMaxLength(20);

        builder.Property(x => x.ProjectOwnerPersonId);

        builder.Property(x => x.SourceSystemTypeId)
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(x => x.SourceRecordKey)
            .HasMaxLength(200);

        builder.Property(x => x.CurrentDraftNarrativeVersionId);

        builder.Property(x => x.CurrentApprovedNarrativeVersionId);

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

        builder.HasOne(x => x.Tenant)
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_Tenant");

        builder.HasOne(x => x.StatusType)
            .WithMany(x => x.Initiatives)
            .HasForeignKey(x => x.StatusTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_StatusType");

        builder.HasOne(x => x.LifecycleStageType)
            .WithMany(x => x.Initiatives)
            .HasForeignKey(x => x.LifecycleStageTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_LifecycleStageType");

        builder.HasOne(x => x.PriorityType)
            .WithMany(x => x.Initiatives)
            .HasForeignKey(x => x.PriorityTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_PriorityType");

        builder.HasOne(x => x.SourceSystemType)
            .WithMany(x => x.Initiatives)
            .HasForeignKey(x => x.SourceSystemTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_SourceSystemType");

        builder.HasOne(x => x.SponsorPerson)
            .WithMany()
            .HasForeignKey(x => x.SponsorPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_SponsorPerson");

        builder.HasOne(x => x.TransformationLeadPerson)
            .WithMany()
            .HasForeignKey(x => x.TransformationLeadPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_TransformationLeadPerson");

        builder.HasOne(x => x.ProjectOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.ProjectOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_ProjectOwnerPerson");

        builder.HasOne(x => x.RequestingDepartment)
            .WithMany()
            .HasForeignKey(x => x.RequestingDepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_RequestingDepartment");

        // Nullable, circular-by-design: Initiative -> current version, and the
        // version points back to this same initiative via InitiativeId. Restrict
        // avoids multiple cascade paths; the application clears these pointers
        // before a version can be deleted/superseded.
        builder.HasOne(x => x.CurrentDraftNarrativeVersion)
            .WithMany()
            .HasForeignKey(x => x.CurrentDraftNarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_CurrentDraftNarrativeVersion");

        builder.HasOne(x => x.CurrentApprovedNarrativeVersion)
            .WithMany()
            .HasForeignKey(x => x.CurrentApprovedNarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_CurrentApprovedNarrativeVersion");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_TransformationInitiative_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.TenantId, x.InitiativeNumber })
            .IsUnique()
            .HasDatabaseName("UX_TransformationInitiative_Tenant_InitiativeNumber");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_TransformationInitiative_TenantId");

        builder.HasIndex(x => x.StatusTypeId)
            .HasDatabaseName("IX_TransformationInitiative_StatusTypeId");

        builder.HasIndex(x => x.LifecycleStageTypeId)
            .HasDatabaseName("IX_TransformationInitiative_LifecycleStageTypeId");

        builder.HasIndex(x => x.PriorityTypeId)
            .HasDatabaseName("IX_TransformationInitiative_PriorityTypeId");

        builder.HasIndex(x => x.SourceSystemTypeId)
            .HasDatabaseName("IX_TransformationInitiative_SourceSystemTypeId");

        builder.HasIndex(x => x.SponsorPersonId)
            .HasDatabaseName("IX_TransformationInitiative_SponsorPersonId");

        builder.HasIndex(x => x.TransformationLeadPersonId)
            .HasDatabaseName("IX_TransformationInitiative_TransformationLeadPersonId");

        builder.HasIndex(x => x.ProjectOwnerPersonId)
            .HasDatabaseName("IX_TransformationInitiative_ProjectOwnerPersonId");

        builder.HasIndex(x => x.RequestingDepartmentId)
            .HasDatabaseName("IX_TransformationInitiative_RequestingDepartmentId");

        builder.HasIndex(x => x.CurrentDraftNarrativeVersionId)
            .HasDatabaseName("IX_TransformationInitiative_CurrentDraftNarrativeVersionId");

        builder.HasIndex(x => x.CurrentApprovedNarrativeVersionId)
            .HasDatabaseName("IX_TransformationInitiative_CurrentApprovedNarrativeVersionId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_TransformationInitiative_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_TransformationInitiative_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_TransformationInitiative_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_TransformationInitiative_InitiativeNumber_NotEmpty",
                "LEN(TRIM([InitiativeNumber])) > 0");

            table.HasCheckConstraint(
                "CK_TransformationInitiative_InitiativeName_Length",
                "LEN(TRIM([InitiativeName])) >= 5");

            table.HasCheckConstraint(
                "CK_TransformationInitiative_DateOrder",
                "([TargetEffectiveDate] IS NULL OR [ProposedStartDate] IS NULL OR [TargetEffectiveDate] >= [ProposedStartDate]) " +
                "AND ([BenefitRealizationDate] IS NULL OR [TargetEffectiveDate] IS NULL OR [BenefitRealizationDate] >= [TargetEffectiveDate])");

            table.HasCheckConstraint(
                "CK_TransformationInitiative_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");

            table.HasCheckConstraint(
                "CK_TransformationInitiative_DeliveryApproachCode",
                "[DeliveryApproachCode] IS NULL OR [DeliveryApproachCode] IN ('Sequential', 'Iterative', 'Hybrid')");
        });
    }
}
