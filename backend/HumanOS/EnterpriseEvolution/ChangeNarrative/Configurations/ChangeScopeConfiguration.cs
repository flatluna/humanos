using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeScopeConfiguration : IEntityTypeConfiguration<ChangeScope>
{
    public void Configure(EntityTypeBuilder<ChangeScope> builder)
    {
        builder.ToTable("ChangeScope", "cm");

        builder.HasKey(x => x.ChangeScopeId)
            .HasName("PK_ChangeScope");

        builder.Property(x => x.ChangeScopeId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.ScopeTypeId)
            .IsRequired();

        builder.Property(x => x.InclusionTypeId)
            .HasDefaultValue((short)3) // TO_BE_CONFIRMED
            .IsRequired();

        builder.Property(x => x.ChangeTypeId);

        builder.Property(x => x.ScopeStatement)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(x => x.CurrentStateStatement)
            .HasMaxLength(2000);

        builder.Property(x => x.InformationConfidenceTypeId)
            .HasDefaultValue((short)1) // PRELIMINARY
            .IsRequired();

        builder.Property(x => x.ContributorRoleTypeId);

        builder.Property(x => x.ChangeItemId);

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
            .IsRequired();

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.DeletedAtUtc);

        builder.Property(x => x.DeletedByPersonId);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.NarrativeVersion)
            .WithMany(x => x.ScopeRows)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_NarrativeVersion");

        builder.HasOne(x => x.ScopeType)
            .WithMany(x => x.ScopeRows)
            .HasForeignKey(x => x.ScopeTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_ScopeType");

        builder.HasOne(x => x.InclusionType)
            .WithMany(x => x.ScopeRows)
            .HasForeignKey(x => x.InclusionTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_InclusionType");

        builder.HasOne(x => x.ChangeType)
            .WithMany(x => x.ScopeRows)
            .HasForeignKey(x => x.ChangeTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_ScopeChangeType");

        builder.HasOne(x => x.InformationConfidenceType)
            .WithMany()
            .HasForeignKey(x => x.InformationConfidenceTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_InformationConfidenceType");

        builder.HasOne(x => x.ContributorRoleType)
            .WithMany(x => x.ScopeRows)
            .HasForeignKey(x => x.ContributorRoleTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_ContributorRoleType");

        builder.HasOne(x => x.ChangeItem)
            .WithMany()
            .HasForeignKey(x => x.ChangeItemId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_ChangeItem");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeScope_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeScope_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_ChangeScope_NarrativeVersionId");

        builder.HasIndex(x => x.ScopeTypeId)
            .HasDatabaseName("IX_ChangeScope_ScopeTypeId");

        builder.HasIndex(x => x.ReferenceId)
            .HasDatabaseName("IX_ChangeScope_ReferenceId");

        builder.HasIndex(x => x.InclusionTypeId)
            .HasDatabaseName("IX_ChangeScope_InclusionTypeId");

        builder.HasIndex(x => x.ChangeTypeId)
            .HasDatabaseName("IX_ChangeScope_ChangeTypeId");

        builder.HasIndex(x => x.InformationConfidenceTypeId)
            .HasDatabaseName("IX_ChangeScope_InformationConfidenceTypeId");

        builder.HasIndex(x => x.ContributorRoleTypeId)
            .HasDatabaseName("IX_ChangeScope_ContributorRoleTypeId");

        builder.HasIndex(x => x.ChangeItemId)
            .HasDatabaseName("IX_ChangeScope_ChangeItemId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeScope_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeScope_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeScope_DeletedByPersonId");

        // Supports "which initiatives/scopes touch reference X" impact queries
        // across changes, scoped by type (a ReferenceId is only unique within
        // its ScopeTypeId, e.g. a Department Guid vs a Person Guid).
        builder.HasIndex(x => new { x.ScopeTypeId, x.ReferenceId })
            .HasDatabaseName("IX_ChangeScope_ScopeTypeId_ReferenceId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeScope_ScopeStatement_NotEmpty",
                "LEN(TRIM([ScopeStatement])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeScope_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
