using HumanOS.EnterpriseEvolution.Organization.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Organization.Configurations;

public sealed class RoleCardPersonAssignmentConfiguration : IEntityTypeConfiguration<RoleCardPersonAssignment>
{
    public void Configure(EntityTypeBuilder<RoleCardPersonAssignment> builder)
    {
        builder.ToTable("RoleCardPersonAssignment", "dbo");

        builder.HasKey(x => x.RoleCardPersonAssignmentId)
            .HasName("PK_RoleCardPersonAssignment");

        builder.Property(x => x.RoleCardPersonAssignmentId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.RoleCardId)
            .IsRequired();

        builder.Property(x => x.PersonId)
            .IsRequired();

        builder.Property(x => x.TenureStartUtc)
            .HasColumnType("datetime2(3)")
            .IsRequired();

        builder.Property(x => x.EndedAtUtc)
            .HasColumnType("datetime2(3)");

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2(3)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.CreatedByPersonId);

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2(3)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.RoleCard)
            .WithMany(x => x.PersonAssignments)
            .HasForeignKey(x => x.RoleCardId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardPersonAssignment_RoleCard");

        builder.HasOne(x => x.Person)
            .WithMany()
            .HasForeignKey(x => x.PersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardPersonAssignment_Person");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardPersonAssignment_CreatedByPerson");

        /*
         * Indexes
         */

        // One active assignment per person per card
        builder.HasIndex(x => new { x.RoleCardId, x.PersonId, x.IsActive })
            .HasDatabaseName("IX_RoleCardPersonAssignment_RoleCard_Person_Active");

        builder.HasIndex(x => x.PersonId)
            .HasDatabaseName("IX_RoleCardPersonAssignment_PersonId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_RoleCardPersonAssignment_CreatedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_RoleCardPersonAssignment_EndedAtUtc_AfterTenureStart",
                "[EndedAtUtc] IS NULL OR [EndedAtUtc] >= [TenureStartUtc]");
        });
    }
}
