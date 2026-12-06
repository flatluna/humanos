using HumanOS.EnterpriseEvolution.Organization.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Organization.Configurations;

public sealed class RoleCardPersonProgressConfiguration : IEntityTypeConfiguration<RoleCardPersonProgress>
{
    public void Configure(EntityTypeBuilder<RoleCardPersonProgress> builder)
    {
        builder.ToTable("RoleCardPersonProgress", "dbo");

        builder.HasKey(x => x.RoleCardPersonProgressId)
            .HasName("PK_RoleCardPersonProgress");

        builder.Property(x => x.RoleCardPersonProgressId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.RoleCardPersonAssignmentId)
            .IsRequired();

        builder.Property(x => x.TargetBehaviorId)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .HasDefaultValue(RoleCardPersonProgressStatus.NotStarted)
            .IsRequired();

        builder.Property(x => x.CompletedAtUtc)
            .HasColumnType("datetime2(3)");

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2(3)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnType("datetime2(3)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.RoleCardPersonAssignment)
            .WithMany()
            .HasForeignKey(x => x.RoleCardPersonAssignmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardPersonProgress_RoleCardPersonAssignment");

        builder.HasOne(x => x.TargetBehavior)
            .WithMany()
            .HasForeignKey(x => x.TargetBehaviorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardPersonProgress_TargetBehavior");

        /*
         * Indexes
         */

        // One progress row per assigned person per behavior
        builder.HasIndex(x => new { x.RoleCardPersonAssignmentId, x.TargetBehaviorId })
            .IsUnique()
            .HasDatabaseName("UX_RoleCardPersonProgress_Assignment_Behavior");

        builder.HasIndex(x => x.TargetBehaviorId)
            .HasDatabaseName("IX_RoleCardPersonProgress_TargetBehaviorId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_RoleCardPersonProgress_Status",
                "[Status] IN ('NotStarted', 'InProgress', 'Completed')");

            table.HasCheckConstraint(
                "CK_RoleCardPersonProgress_CompletedAtUtc_Status",
                "([Status] = 'Completed' AND [CompletedAtUtc] IS NOT NULL) OR ([Status] <> 'Completed' AND [CompletedAtUtc] IS NULL)");
        });
    }
}
