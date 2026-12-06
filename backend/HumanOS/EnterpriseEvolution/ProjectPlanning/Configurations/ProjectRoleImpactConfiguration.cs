using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Configurations;

public sealed class ProjectRoleImpactConfiguration : IEntityTypeConfiguration<ProjectRoleImpact>
{
    public void Configure(EntityTypeBuilder<ProjectRoleImpact> builder)
    {
        builder.ToTable("ProjectRoleImpact", "cm");

        builder.HasKey(x => x.ProjectRoleImpactId).HasName("PK_ProjectRoleImpact");
        builder.Property(x => x.ProjectRoleImpactId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.RoleName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ImpactSummary).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.RelatedChangeTopicsJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.WhyItMatters).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.StatusCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ValidationNotes).HasColumnType("nvarchar(max)");
        builder.Property(x => x.ApprovalNotes).HasColumnType("nvarchar(max)");
        builder.Property(x => x.ConsolidatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ValidatedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ApprovedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();

        builder.HasOne(x => x.GapAnalysis)
            .WithMany()
            .HasForeignKey(x => x.ProjectActionItemGapAnalysisId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_GapAnalysis");
        builder.HasOne(x => x.JobRole)
            .WithMany()
            .HasForeignKey(x => x.JobRoleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_JobRole");
        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_CreatedByPerson");
        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_UpdatedByPerson");
        builder.HasOne(x => x.ConsolidatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ConsolidatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_ConsolidatedByPerson");
        builder.HasOne(x => x.ValidatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ValidatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_ValidatedByPerson");
        builder.HasOne(x => x.ApprovedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ApprovedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectRoleImpact_ApprovedByPerson");

        builder.HasIndex(x => new { x.ProjectActionItemGapAnalysisId, x.JobRoleId, x.RoleName })
            .IsUnique()
            .HasDatabaseName("UX_ProjectRoleImpact_GapAnalysis_Role");
        builder.HasIndex(x => new { x.JobRoleId, x.StatusCode })
            .HasDatabaseName("IX_ProjectRoleImpact_JobRole_Status");
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_ProjectRoleImpact_TenantId");

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_ProjectRoleImpact_StatusCode",
            "([StatusCode] IN ('Proposed','UnderReview','Validated','Approved','Rejected'))"));
    }
}
