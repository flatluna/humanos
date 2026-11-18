using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Evidence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Evidence.Configurations;

public sealed class EvidenceItemConfiguration : IEntityTypeConfiguration<EvidenceItem>
{
    public void Configure(EntityTypeBuilder<EvidenceItem> builder)
    {
        builder.ToTable("EvidenceItem", "evidence");

        builder.HasKey(x => x.EvidenceItemId)
            .HasName("PK_EvidenceItem");

        builder.Property(x => x.EvidenceItemId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.InitiativeId)
            .IsRequired();

        builder.Property(x => x.TargetEntityType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.TargetEntityId)
            .IsRequired();

        builder.Property(x => x.EvidenceTypeId)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.Property(x => x.SourceSystemTypeId)
            .IsRequired();

        builder.Property(x => x.SourceRecordKey)
            .HasMaxLength(500);

        builder.Property(x => x.BlobUri)
            .HasMaxLength(1000);

        builder.Property(x => x.ContentHash)
            .HasMaxLength(128);

        builder.Property(x => x.CapturedAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.Property(x => x.ContributorRoleTypeId);

        builder.Property(x => x.IsValidated)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.ValidatedByPersonId);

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

        builder.HasOne(x => x.Initiative)
            .WithMany(x => x.EvidenceItems)
            .HasForeignKey(x => x.InitiativeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_Initiative");

        builder.HasOne(x => x.EvidenceType)
            .WithMany(x => x.EvidenceItems)
            .HasForeignKey(x => x.EvidenceTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_EvidenceType");

        builder.HasOne(x => x.SourceSystemType)
            .WithMany()
            .HasForeignKey(x => x.SourceSystemTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_SourceSystemType");

        builder.HasOne(x => x.ContributorRoleType)
            .WithMany(x => x.EvidenceItems)
            .HasForeignKey(x => x.ContributorRoleTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_ContributorRoleType");

        builder.HasOne(x => x.ValidatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ValidatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_ValidatedByPerson");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EvidenceItem_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_EvidenceItem_TenantId");

        builder.HasIndex(x => x.InitiativeId)
            .HasDatabaseName("IX_EvidenceItem_InitiativeId");

        // Lets the platform query "all evidence for this target" directly,
        // which is the table's core purpose per the doc.
        builder.HasIndex(x => new { x.TargetEntityType, x.TargetEntityId })
            .HasDatabaseName("IX_EvidenceItem_TargetEntityType_TargetEntityId");

        builder.HasIndex(x => x.EvidenceTypeId)
            .HasDatabaseName("IX_EvidenceItem_EvidenceTypeId");

        builder.HasIndex(x => x.SourceSystemTypeId)
            .HasDatabaseName("IX_EvidenceItem_SourceSystemTypeId");

        builder.HasIndex(x => x.ContributorRoleTypeId)
            .HasDatabaseName("IX_EvidenceItem_ContributorRoleTypeId");

        builder.HasIndex(x => x.ValidatedByPersonId)
            .HasDatabaseName("IX_EvidenceItem_ValidatedByPersonId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_EvidenceItem_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_EvidenceItem_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_EvidenceItem_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_EvidenceItem_Title_NotEmpty",
                "LEN(TRIM([Title])) > 0");

            table.HasCheckConstraint(
                "CK_EvidenceItem_TargetEntityType_Allowed",
                "[TargetEntityType] IN ('NARRATIVE_VERSION', 'SCOPE', 'BEHAVIOR', 'OUTCOME_METRIC', 'DECISION')");

            // "Required when validated" (doc).
            table.HasCheckConstraint(
                "CK_EvidenceItem_ValidatedByPerson_RequiredWhenValidated",
                "([IsValidated] = 0 AND [ValidatedByPersonId] IS NULL) " +
                "OR ([IsValidated] = 1 AND [ValidatedByPersonId] IS NOT NULL)");

            table.HasCheckConstraint(
                "CK_EvidenceItem_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
