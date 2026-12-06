using HumanOS.EnterpriseEvolution.Organization.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Organization.Configurations;

public sealed class RoleCardOutcomeMetricConfiguration : IEntityTypeConfiguration<RoleCardOutcomeMetric>
{
    public void Configure(EntityTypeBuilder<RoleCardOutcomeMetric> builder)
    {
        builder.ToTable("RoleCardOutcomeMetric", "dbo");

        builder.HasKey(x => x.RoleCardOutcomeMetricId)
            .HasName("PK_RoleCardOutcomeMetric");

        builder.Property(x => x.RoleCardOutcomeMetricId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.RoleCardId)
            .IsRequired();

        builder.Property(x => x.OutcomeMetricId)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnType("datetime2(3)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.CreatedByPersonId);

        /*
         * Foreign keys
         */

        builder.HasOne(x => x.RoleCard)
            .WithMany(x => x.OutcomeMetrics)
            .HasForeignKey(x => x.RoleCardId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardOutcomeMetric_RoleCard");

        builder.HasOne(x => x.OutcomeMetric)
            .WithMany()
            .HasForeignKey(x => x.OutcomeMetricId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardOutcomeMetric_OutcomeMetric");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoleCardOutcomeMetric_CreatedByPerson");

        /*
         * Indexes
         */

        // One selection per metric per card
        builder.HasIndex(x => new { x.RoleCardId, x.OutcomeMetricId })
            .IsUnique()
            .HasDatabaseName("IX_RoleCardOutcomeMetric_RoleCard_OutcomeMetric");

        builder.HasIndex(x => x.OutcomeMetricId)
            .HasDatabaseName("IX_RoleCardOutcomeMetric_OutcomeMetricId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_RoleCardOutcomeMetric_CreatedByPersonId");
    }
}
