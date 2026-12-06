using HumanOS.EnterpriseEvolution.Organization.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Organization.Configurations;

public sealed class RoleCardConfiguration : IEntityTypeConfiguration<RoleCard>
{
    public void Configure(EntityTypeBuilder<RoleCard> builder)
    {
        builder.ToTable("RoleCard", "dbo");

        builder.HasKey(x => x.RoleCardId)
            .HasName("PK_RoleCard");

        builder.Property(x => x.RoleCardId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.JobRoleId)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .HasDefaultValue(RoleCardStatus.Draft)
            .IsRequired();

        builder.Property(x => x.Version)
            .HasDefaultValue(1)
            .IsRequired();

        builder.Property(x => x.RoleChangeSummary)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AiDraftJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AiDraftGeneratedAtUtc)
            .HasColumnType("datetime2(7)");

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
            .WithMany()
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_NarrativeVersion");

        builder.HasOne(x => x.JobRole)
            .WithMany()
            .HasForeignKey(x => x.JobRoleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_JobRole");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_DeletedByPerson");

        builder.HasOne(x => x.AiDraftGeneratedByPerson)
            .WithMany()
            .HasForeignKey(x => x.AiDraftGeneratedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCard_AiDraftGeneratedByPerson");

        /*
         * Indexes
         */

        // One active (non-deleted) card per impacted role per initiative version.
        // Filtered so a soft-deleted RoleCard doesn't block creating a new one for the same role.
        builder.HasIndex(x => new { x.NarrativeVersionId, x.JobRoleId })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("UX_RoleCard_NarrativeVersion_JobRole");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_RoleCard_TenantId");

        builder.HasIndex(x => x.JobRoleId)
            .HasDatabaseName("IX_RoleCard_JobRoleId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_RoleCard_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_RoleCard_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_RoleCard_DeletedByPersonId");

        builder.HasIndex(x => x.AiDraftGeneratedByPersonId)
            .HasDatabaseName("IX_RoleCard_AiDraftGeneratedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_RoleCard_Status",
                "[Status] IN ('Draft', 'Published', 'Retired')");

            table.HasCheckConstraint(
                "CK_RoleCard_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
