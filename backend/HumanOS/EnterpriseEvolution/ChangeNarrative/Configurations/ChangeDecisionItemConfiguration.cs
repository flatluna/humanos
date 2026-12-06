using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeDecisionItemConfiguration : IEntityTypeConfiguration<ChangeDecisionItem>
{
    public void Configure(EntityTypeBuilder<ChangeDecisionItem> builder)
    {
        builder.ToTable("ChangeDecisionItem", "cm");
        builder.HasKey(x => x.ChangeDecisionItemId).HasName("PK_ChangeDecisionItem");

        builder.Property(x => x.ChangeDecisionItemId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.ChangeDecisionId).IsRequired();
        builder.Property(x => x.ItemTypeCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SourceStepCode).HasMaxLength(50);
        builder.Property(x => x.DueAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ResolutionRequirementCode).HasMaxLength(40);
        builder.Property(x => x.StatusCode).HasMaxLength(20).HasDefaultValue(ChangeDecisionItemStatusCode.Open).IsRequired();
        builder.Property(x => x.ResolvedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ResolutionNotes).HasMaxLength(2000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.ChangeDecision)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.ChangeDecisionId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ChangeDecisionItem_ChangeDecision");

        builder.HasOne(x => x.AssignedOwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.AssignedOwnerPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeDecisionItem_AssignedOwnerPerson");

        builder.HasIndex(x => x.ChangeDecisionId).HasDatabaseName("IX_ChangeDecisionItem_ChangeDecisionId");
        builder.HasIndex(x => x.AssignedOwnerPersonId).HasDatabaseName("IX_ChangeDecisionItem_AssignedOwnerPersonId");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeDecisionItem_Type",
                "[ItemTypeCode] IN ('CONDITION', 'REQUESTED_CHANGE')");
            table.HasCheckConstraint(
                "CK_ChangeDecisionItem_Status",
                "[StatusCode] IN ('OPEN', 'RESOLVED', 'WAIVED', 'CANCELED')");
            table.HasCheckConstraint(
                "CK_ChangeDecisionItem_ResolutionRequirement",
                "[ResolutionRequirementCode] IS NULL OR [ResolutionRequirementCode] IN " +
                "('BEFORE_ACTIVATION', 'BEFORE_MEASUREMENT', 'BY_DATE', 'BEFORE_NEXT_REVIEW')");
        });
    }
}
