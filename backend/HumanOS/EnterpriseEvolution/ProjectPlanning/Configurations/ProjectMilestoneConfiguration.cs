using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Configurations;

public sealed class ProjectMilestoneConfiguration : IEntityTypeConfiguration<ProjectMilestone>
{
    public void Configure(EntityTypeBuilder<ProjectMilestone> builder)
    {
        builder.ToTable("ProjectMilestone", "cm");

        builder.HasKey(x => x.ProjectMilestoneId)
            .HasName("PK_ProjectMilestone");

        builder.Property(x => x.ProjectMilestoneId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.InitiativeId)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.SequenceOrder)
            .IsRequired();

        builder.Property(x => x.TargetDate);

        builder.Property(x => x.OwnerPersonId);

        builder.Property(x => x.IsGoLive)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.WhatWillBeDelivered)
            .HasMaxLength(2000);

        builder.Property(x => x.WhoWillBeImpacted)
            .HasMaxLength(2000);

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
            .WithMany(x => x.ProjectMilestones)
            .HasForeignKey(x => x.InitiativeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestone_Initiative");

        builder.HasOne(x => x.OwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.OwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestone_OwnerPerson");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestone_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestone_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ProjectMilestone_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.InitiativeId, x.SequenceOrder })
            .HasDatabaseName("IX_ProjectMilestone_Initiative_SequenceOrder");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ProjectMilestone_TenantId");

        builder.HasIndex(x => x.OwnerPersonId)
            .HasDatabaseName("IX_ProjectMilestone_OwnerPersonId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ProjectMilestone_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ProjectMilestone_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ProjectMilestone_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ProjectMilestone_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
