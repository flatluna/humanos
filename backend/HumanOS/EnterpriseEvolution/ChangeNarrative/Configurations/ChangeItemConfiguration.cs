using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeItemConfiguration : IEntityTypeConfiguration<ChangeItem>
{
    public void Configure(EntityTypeBuilder<ChangeItem> builder)
    {
        builder.ToTable("ChangeItem", "cm");

        builder.HasKey(x => x.ChangeItemId)
            .HasName("PK_ChangeItem");

        builder.Property(x => x.ChangeItemId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.ChangeTypeCode)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.ReasonStatement)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.StatusCode)
            .HasMaxLength(20)
            .HasDefaultValue(ChangeItemStatusCode.Draft)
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
            .WithMany()
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeItem_NarrativeVersion");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeItem_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeItem_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeItem_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeItem_TenantId");

        builder.HasIndex(x => x.NarrativeVersionId)
            .HasDatabaseName("IX_ChangeItem_NarrativeVersionId");

        builder.HasIndex(x => x.ChangeTypeCode)
            .HasDatabaseName("IX_ChangeItem_ChangeTypeCode");

        builder.HasIndex(x => x.StatusCode)
            .HasDatabaseName("IX_ChangeItem_StatusCode");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeItem_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeItem_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeItem_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeItem_Title_NotEmpty",
                "LEN(TRIM([Title])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeItem_ReasonStatement_NotEmpty",
                "LEN(TRIM([ReasonStatement])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeItem_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
