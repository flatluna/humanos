using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeNarrativeVersionConfiguration : IEntityTypeConfiguration<ChangeNarrativeVersion>
{
    public void Configure(EntityTypeBuilder<ChangeNarrativeVersion> builder)
    {
        builder.ToTable("ChangeNarrativeVersion", "cm");

        builder.HasKey(x => x.ChangeNarrativeVersionId)
            .HasName("PK_ChangeNarrativeVersion");

        builder.Property(x => x.ChangeNarrativeVersionId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.InitiativeId)
            .IsRequired();

        builder.Property(x => x.VersionNumber)
            .IsRequired();

        builder.Property(x => x.StatusTypeId)
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(x => x.ChangeStatement)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.NotChangingStatement)
            .HasMaxLength(2000);

        builder.Property(x => x.WhyNow)
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.ProblemOpportunity)
            .HasMaxLength(3000)
            .IsRequired();

        builder.Property(x => x.AudienceMessage)
            .HasMaxLength(3000);

        builder.Property(x => x.AssumptionsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ConstraintsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.OpenQuestionsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.InformationConfidenceTypeId)
            .HasDefaultValue((short)1)
            .IsRequired();

        builder.Property(x => x.SubmittedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.SubmittedByPersonId);

        builder.Property(x => x.ApprovedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.ApprovedByPersonId);

        builder.Property(x => x.SupersedesVersionId);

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
            .WithMany(x => x.NarrativeVersions)
            .HasForeignKey(x => x.InitiativeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_Initiative");

        builder.HasOne(x => x.StatusType)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.StatusTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_StatusType");

        builder.HasOne(x => x.InformationConfidenceType)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.InformationConfidenceTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_InformationConfidenceType");

        builder.HasOne(x => x.SubmittedByPerson)
            .WithMany()
            .HasForeignKey(x => x.SubmittedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_SubmittedByPerson");

        builder.HasOne(x => x.ApprovedByPerson)
            .WithMany()
            .HasForeignKey(x => x.ApprovedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_ApprovedByPerson");

        // Self-referencing: the prior version of the same narrative.
        builder.HasOne(x => x.SupersedesVersion)
            .WithMany()
            .HasForeignKey(x => x.SupersedesVersionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_SupersedesVersion");

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_CreatedByPerson");

        builder.HasOne(x => x.UpdatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.UpdatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_UpdatedByPerson");

        builder.HasOne(x => x.DeletedByPerson)
            .WithMany()
            .HasForeignKey(x => x.DeletedByPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ChangeNarrativeVersion_DeletedByPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => new { x.InitiativeId, x.VersionNumber })
            .IsUnique()
            .HasDatabaseName("UX_ChangeNarrativeVersion_Initiative_VersionNumber");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_TenantId");

        builder.HasIndex(x => x.StatusTypeId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_StatusTypeId");

        builder.HasIndex(x => x.InformationConfidenceTypeId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_InformationConfidenceTypeId");

        builder.HasIndex(x => x.SubmittedByPersonId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_SubmittedByPersonId");

        builder.HasIndex(x => x.ApprovedByPersonId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_ApprovedByPersonId");

        builder.HasIndex(x => x.SupersedesVersionId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_SupersedesVersionId");

        builder.HasIndex(x => x.CreatedByPersonId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_CreatedByPersonId");

        builder.HasIndex(x => x.UpdatedByPersonId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_UpdatedByPersonId");

        builder.HasIndex(x => x.DeletedByPersonId)
            .HasDatabaseName("IX_ChangeNarrativeVersion_DeletedByPersonId");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_VersionNumber_Positive",
                "[VersionNumber] > 0");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_ChangeStatement_Length",
                "LEN(TRIM([ChangeStatement])) >= 20");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_WhyNow_Length",
                "LEN(TRIM([WhyNow])) >= 20");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_ProblemOpportunity_NotEmpty",
                "LEN(TRIM([ProblemOpportunity])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_AssumptionsJson_Json",
                "[AssumptionsJson] IS NULL OR ISJSON([AssumptionsJson]) = 1");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_ConstraintsJson_Json",
                "[ConstraintsJson] IS NULL OR ISJSON([ConstraintsJson]) = 1");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_OpenQuestionsJson_Json",
                "[OpenQuestionsJson] IS NULL OR ISJSON([OpenQuestionsJson]) = 1");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeVersion_DeletedState",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) " +
                "OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
        });
    }
}
