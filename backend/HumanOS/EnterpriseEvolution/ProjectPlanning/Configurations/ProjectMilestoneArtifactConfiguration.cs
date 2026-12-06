using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Configurations;

public sealed class ProjectMilestoneArtifactConfiguration : IEntityTypeConfiguration<ProjectMilestoneArtifact>
{
    public void Configure(EntityTypeBuilder<ProjectMilestoneArtifact> builder)
    {
        builder.ToTable("ProjectMilestoneArtifact", "cm");

        builder.HasKey(x => x.ProjectMilestoneArtifactId)
            .HasName("PK_ProjectMilestoneArtifact");

        builder.Property(x => x.ProjectMilestoneArtifactId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.ProjectMilestoneId)
            .IsRequired();

        builder.Property(x => x.Label)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.ArtifactTypeCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.FileName)
            .HasMaxLength(260)
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.StoragePath)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.UploadedByPersonId)
            .IsRequired();

        builder.Property(x => x.UploadedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.DeletedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.DeletedByPersonId);

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.ProjectMilestone)
            .WithMany(x => x.Artifacts)
            .HasForeignKey(x => x.ProjectMilestoneId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestoneArtifact_ProjectMilestone");

        builder.HasOne(x => x.UploadedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UploadedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestoneArtifact_UploadedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestoneArtifact_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.ProjectMilestoneId, x.UploadedAtUtc })
            .HasDatabaseName("IX_ProjectMilestoneArtifact_Milestone_UploadedAtUtc");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ProjectMilestoneArtifact_TenantId");

        builder.HasIndex(x => x.UploadedByPersonId)
            .HasDatabaseName("IX_ProjectMilestoneArtifact_UploadedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ProjectMilestoneArtifact_DeletedByPersonId");

        // Prevents duplicate auto-attached artifacts (e.g. "Documento original: X") when
        // concurrent requests race the ensure-artifact-exists check in ProjectPlanningService —
        // each label must be unique per milestone among non-deleted rows; a manually added
        // artifact that happens to collide with an auto-attach label is the one edge case this
        // blocks, which is acceptable since the user can simply pick a different Label.
        builder.HasIndex(x => new { x.ProjectMilestoneId, x.Label })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("UX_ProjectMilestoneArtifact_Milestone_Label_WhenNotDeleted");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ProjectMilestoneArtifact_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
