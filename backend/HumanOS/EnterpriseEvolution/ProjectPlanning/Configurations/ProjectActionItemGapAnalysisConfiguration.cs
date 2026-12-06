using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Configurations;

public sealed class ProjectActionItemGapAnalysisConfiguration : IEntityTypeConfiguration<ProjectActionItemGapAnalysis>
{
    public void Configure(EntityTypeBuilder<ProjectActionItemGapAnalysis> builder)
    {
        builder.ToTable("ProjectActionItemGapAnalysis", "cm");

        builder.HasKey(x => x.ProjectActionItemGapAnalysisId)
            .HasName("PK_ProjectActionItemGapAnalysis");

        builder.Property(x => x.ProjectActionItemGapAnalysisId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.ProjectActionItemId)
            .IsRequired();

        builder.Property(x => x.BeforeArtifactId)
            .IsRequired();

        builder.Property(x => x.AfterArtifactId)
            .IsRequired();

        builder.Property(x => x.SummaryText)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.ChangesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.ImpactedRolesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.GeneratedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.GeneratedByPersonId)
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

        builder.HasOne(x => x.ProjectActionItem)
            .WithMany()
            .HasForeignKey(x => x.ProjectActionItemId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItemGapAnalysis_ProjectActionItem");

        builder.HasOne(x => x.BeforeArtifact)
            .WithMany()
            .HasForeignKey(x => x.BeforeArtifactId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItemGapAnalysis_BeforeArtifact");

        builder.HasOne(x => x.AfterArtifact)
            .WithMany()
            .HasForeignKey(x => x.AfterArtifactId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItemGapAnalysis_AfterArtifact");

        builder.HasOne(x => x.GeneratedByPerson)
            .WithMany()
            .HasForeignKey(x => x.GeneratedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItemGapAnalysis_GeneratedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectActionItemGapAnalysis_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.ProjectActionItemId, x.IsDeleted })
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_ActionItem_IsDeleted");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_TenantId");

        builder.HasIndex(x => x.BeforeArtifactId)
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_BeforeArtifactId");

        builder.HasIndex(x => x.AfterArtifactId)
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_AfterArtifactId");

        builder.HasIndex(x => x.GeneratedByPersonId)
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_GeneratedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ProjectActionItemGapAnalysis_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ProjectActionItemGapAnalysis_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
