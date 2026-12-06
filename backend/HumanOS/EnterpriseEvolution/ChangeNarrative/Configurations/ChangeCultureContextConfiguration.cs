using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeCultureContextConfiguration : IEntityTypeConfiguration<ChangeCultureContext>
{
    public void Configure(EntityTypeBuilder<ChangeCultureContext> builder)
    {
        builder.ToTable("ChangeCultureContext", "cm");

        builder.HasKey(x => x.ChangeCultureContextId)
            .HasName("PK_ChangeCultureContext");

        builder.Property(x => x.ChangeCultureContextId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.NarrativeVersionId)
            .IsRequired();

        builder.Property(x => x.CulturePrincipleId)
            .IsRequired();

        builder.Property(x => x.Influence)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.ChangeImpactSummary)
            .HasMaxLength(2000)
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
            .WithMany(x => x.CultureContexts)
            .HasForeignKey(x => x.NarrativeVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeCultureContext_NarrativeVersion");

        // Do not cascade-delete contexts when the underlying Culture Library
        // principle is deleted/retired — the context row is its own record.
        builder.HasOne(x => x.CulturePrinciple)
            .WithMany(x => x.ChangeCultureContexts)
            .HasForeignKey(x => x.CulturePrincipleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeCultureContext_CulturePrinciple");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeCultureContext_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeCultureContext_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeCultureContext_DeletedByPerson");

        /*
         * Indexes
         */

        // A given principle may only be contextualized once per narrative version.
        builder.HasIndex(x => new { x.NarrativeVersionId, x.CulturePrincipleId })
            .IsUnique()
            .HasDatabaseName("UX_ChangeCultureContext_NarrativeVersion_CulturePrinciple");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeCultureContext_TenantId");

        builder.HasIndex(x => x.CulturePrincipleId)
            .HasDatabaseName("IX_ChangeCultureContext_CulturePrincipleId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeCultureContext_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeCultureContext_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeCultureContext_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeCultureContext_Influence",
                "[Influence] IN ('Enabler', 'Friction', 'Both')");

            table.HasCheckConstraint(
                "CK_ChangeCultureContext_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
