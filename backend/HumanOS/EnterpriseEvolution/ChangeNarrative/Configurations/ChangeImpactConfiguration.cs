using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeImpactConfiguration : IEntityTypeConfiguration<ChangeImpact>
{
    public void Configure(EntityTypeBuilder<ChangeImpact> builder)
    {
        builder.ToTable("ChangeImpact", "cm");

        builder.HasKey(x => x.ChangeImpactId)
            .HasName("PK_ChangeImpact");

        builder.Property(x => x.ChangeImpactId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.ChangeScopeId)
            .IsRequired();

        builder.Property(x => x.ImpactTypeId)
            .IsRequired();

        builder.Property(x => x.ImpactStatement)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(x => x.SourceNarrativeElement)
            .HasMaxLength(1000);

        builder.Property(x => x.ContributorRoleTypeId);

        builder.Property(x => x.ConfidenceLevel)
            .HasMaxLength(10);

        builder.Property(x => x.ReasoningStatement)
            .HasMaxLength(500);

        builder.Property(x => x.ReviewStatus)
            .HasMaxLength(10)
            .HasDefaultValue(ChangeImpactReviewStatus.Accepted)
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

        builder.HasOne(x => x.NarrativeVersion)
            .WithMany(x => x.ImpactRows)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_NarrativeVersion");

        builder.HasOne(x => x.ChangeScope)
            .WithMany(x => x.Impacts)
            .HasForeignKey(x => x.ChangeScopeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_ChangeScope");

        builder.HasOne(x => x.ImpactType)
            .WithMany(x => x.Impacts)
            .HasForeignKey(x => x.ImpactTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_ImpactType");

        builder.HasOne(x => x.ContributorRoleType)
            .WithMany()
            .HasForeignKey(x => x.ContributorRoleTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_ContributorRoleType");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeImpact_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeImpact_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_ChangeImpact_NarrativeVersionId");

        builder.HasIndex(x => x.ChangeScopeId)
            .HasDatabaseName("IX_ChangeImpact_ChangeScopeId");

        builder.HasIndex(x => x.ImpactTypeId)
            .HasDatabaseName("IX_ChangeImpact_ImpactTypeId");

        builder.HasIndex(x => x.ContributorRoleTypeId)
            .HasDatabaseName("IX_ChangeImpact_ContributorRoleTypeId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeImpact_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeImpact_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeImpact_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeImpact_ImpactStatement_NotEmpty",
                "LEN(TRIM([ImpactStatement])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeImpact_ConfidenceLevel",
                "[ConfidenceLevel] IS NULL OR [ConfidenceLevel] IN ('HIGH', 'MEDIUM', 'LOW')");

            table.HasCheckConstraint(
                "CK_ChangeImpact_ReviewStatus",
                "[ReviewStatus] IN ('Proposed', 'Accepted', 'Rejected')");

            table.HasCheckConstraint(
                "CK_ChangeImpact_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
