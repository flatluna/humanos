using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Configurations;

public sealed class ProjectActionItemConfiguration : IEntityTypeConfiguration<ProjectActionItem>
{
    public void Configure(EntityTypeBuilder<ProjectActionItem> builder)
    {
        builder.ToTable("ProjectActionItem", "cm");

        builder.HasKey(x => x.ProjectActionItemId)
            .HasName("PK_ProjectActionItem");

        builder.Property(x => x.ProjectActionItemId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.MilestoneId)
            .IsRequired();

        builder.Property(x => x.SourceTypeCode)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.RelatedTargetBehaviorId);

        builder.Property(x => x.RelatedChangeImpactId);

        builder.Property(x => x.ActionStatement)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(x => x.OwnerPersonId);

        builder.Property(x => x.OwnerRoleCode)
            .HasMaxLength(50);

        builder.Property(x => x.ExpectedResult)
            .HasMaxLength(1000);

        builder.Property(x => x.IsCapabilityEnablement)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.PhaseCode)
            .HasMaxLength(20)
            .HasDefaultValue(ProjectActionItemPhaseCode.Design)
            .IsRequired();

        builder.Property(x => x.StatusCode)
            .HasMaxLength(20)
            .HasDefaultValue(ProjectActionItemStatusCode.Draft)
            .IsRequired();

        builder.Property(x => x.ExecutionNotes)
            .HasMaxLength(2000);

        builder.Property(x => x.ExecutedByPersonId);

        builder.Property(x => x.ExecutedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.ApprovedByPersonId);

        builder.Property(x => x.ApprovedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.ApprovalNotes)
            .HasMaxLength(2000);

        builder.Property(x => x.IsLateWarning)
            .HasDefaultValue(false)
            .IsRequired();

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

        builder.HasOne(x => x.Milestone)
            .WithMany(x => x.ActionItems)
            .HasForeignKey(x => x.MilestoneId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_Milestone");

        builder.HasOne(x => x.RelatedTargetBehavior)
            .WithMany()
            .HasForeignKey(x => x.RelatedTargetBehaviorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_RelatedTargetBehavior");

        builder.HasOne(x => x.RelatedChangeImpact)
            .WithMany()
            .HasForeignKey(x => x.RelatedChangeImpactId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_RelatedChangeImpact");

        builder.HasOne(x => x.OwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.OwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_OwnerPerson");

        builder.HasOne(x => x.ExecutedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ExecutedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_ExecutedByPerson");

        builder.HasOne(x => x.ApprovedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ApprovedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_ApprovedByPerson");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItem_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.MilestoneId)
            .HasDatabaseName("IX_ProjectActionItem_MilestoneId");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ProjectActionItem_TenantId");

        builder.HasIndex(x => x.RelatedTargetBehaviorId)
            .HasDatabaseName("IX_ProjectActionItem_RelatedTargetBehaviorId");

        builder.HasIndex(x => x.RelatedChangeImpactId)
            .HasDatabaseName("IX_ProjectActionItem_RelatedChangeImpactId");

        builder.HasIndex(x => x.OwnerPersonId)
            .HasDatabaseName("IX_ProjectActionItem_OwnerPersonId");

        builder.HasIndex(x => x.ExecutedByPersonId)
            .HasDatabaseName("IX_ProjectActionItem_ExecutedByPersonId");

        builder.HasIndex(x => x.ApprovedByPersonId)
            .HasDatabaseName("IX_ProjectActionItem_ApprovedByPersonId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ProjectActionItem_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ProjectActionItem_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ProjectActionItem_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ProjectActionItem_SourceTypeCode",
                "[SourceTypeCode] IN ('BehaviorReadiness', 'ImpactRemediation')");

            table.HasCheckConstraint(
                "CK_ProjectActionItem_SourceTypeExclusive",
                "([SourceTypeCode] = 'BehaviorReadiness' AND [RelatedTargetBehaviorId] IS NOT NULL AND [RelatedChangeImpactId] IS NULL) " +
                "OR ([SourceTypeCode] = 'ImpactRemediation' AND [RelatedChangeImpactId] IS NOT NULL AND [RelatedTargetBehaviorId] IS NULL)");

            table.HasCheckConstraint(
                "CK_ProjectActionItem_StatusCode",
                "[StatusCode] IN ('Draft', 'Open', 'InProgress', 'Completed')");

            table.HasCheckConstraint(
                "CK_ProjectActionItem_PhaseCode",
                "[PhaseCode] IN ('Initiate', 'Design', 'Develop', 'Deploy', 'Stabilize')");

            table.HasCheckConstraint(
                "CK_ProjectActionItem_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
