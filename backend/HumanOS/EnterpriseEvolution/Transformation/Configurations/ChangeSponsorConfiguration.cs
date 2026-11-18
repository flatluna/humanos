using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class ChangeSponsorConfiguration : IEntityTypeConfiguration<ChangeSponsor>
{
    public void Configure(EntityTypeBuilder<ChangeSponsor> builder)
    {
        builder.ToTable("ChangeSponsor", "cm");

        builder.HasKey(x => x.ChangeSponsorId)
            .HasName("PK_ChangeSponsor");

        builder.Property(x => x.ChangeSponsorId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.InitiativeId)
            .IsRequired();

        builder.Property(x => x.PersonId)
            .IsRequired();

        builder.Property(x => x.SponsorshipRoleTypeId)
            .IsRequired();

        builder.Property(x => x.EngagementStatusTypeId)
            .HasDefaultValue((short)3) // NOT_ENGAGED
            .IsRequired();

        builder.Property(x => x.VisibilityScore);

        builder.Property(x => x.SponsorshipScore);

        builder.Property(x => x.LastAssessedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.Notes)
            .HasMaxLength(1000);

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
            .WithMany(x => x.ChangeSponsors)
            .HasForeignKey(x => x.InitiativeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_Initiative");

        builder.HasOne(x => x.Person)
            .WithMany()
            .HasForeignKey(x => x.PersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_Person");

        builder.HasOne(x => x.SponsorshipRoleType)
            .WithMany(x => x.ChangeSponsors)
            .HasForeignKey(x => x.SponsorshipRoleTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_SponsorshipRoleType");

        builder.HasOne(x => x.EngagementStatusType)
            .WithMany(x => x.ChangeSponsors)
            .HasForeignKey(x => x.EngagementStatusTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_EngagementStatusType");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeSponsor_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeSponsor_TenantId");

        builder.HasIndex(x => x.InitiativeId)
            .HasDatabaseName("IX_ChangeSponsor_InitiativeId");

        // One coalition row per person per initiative.
        builder.HasIndex(x => new { x.InitiativeId, x.PersonId })
            .IsUnique()
            .HasDatabaseName("UX_ChangeSponsor_Initiative_Person");

        builder.HasIndex(x => x.SponsorshipRoleTypeId)
            .HasDatabaseName("IX_ChangeSponsor_SponsorshipRoleTypeId");

        builder.HasIndex(x => x.EngagementStatusTypeId)
            .HasDatabaseName("IX_ChangeSponsor_EngagementStatusTypeId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeSponsor_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeSponsor_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeSponsor_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeSponsor_VisibilityScore_Range",
                "[VisibilityScore] IS NULL OR [VisibilityScore] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_ChangeSponsor_SponsorshipScore_Range",
                "[SponsorshipScore] IS NULL OR [SponsorshipScore] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_ChangeSponsor_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
