using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.Data.Configurations;

/// <summary>"Start My Workplace Application" practice/attempt persistence (2026-11-23) — see
/// <see cref="StructuredLearningWorkplacePractice"/>. Deliberately independent of
/// Capability/Evidence/CapabilityEvidence (see that class's remarks).</summary>
public sealed class StructuredLearningWorkplacePracticeConfiguration
    : IEntityTypeConfiguration<StructuredLearningWorkplacePractice>
{
    public void Configure(EntityTypeBuilder<StructuredLearningWorkplacePractice> builder)
    {
        builder.ToTable("StructuredLearningWorkplacePractice", "dbo");

        builder.HasKey(x => x.StructuredLearningWorkplacePracticeId)
            .HasName("PK_StructuredLearningWorkplacePractice");

        builder.Property(x => x.StructuredLearningWorkplacePracticeId)
            .HasDefaultValueSql("NEWID()");

        builder.Property(x => x.PracticeTitle)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.Instructions)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.ExpectedArtifact)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.EvidenceModality)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.CriteriaJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.ConstraintsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.CompletionGuidance)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.CriteriaVersion)
            .IsRequired();

        builder.Property(x => x.CreatedDate)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(x => x.Section)
            .WithMany()
            .HasForeignKey(x => x.StructuredLearningDocumentSectionId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_StructuredLearningWorkplacePractice_Section");

        builder.HasIndex(x => new { x.StructuredLearningDocumentSectionId, x.PersonId })
            .HasDatabaseName("IX_StructuredLearningWorkplacePractice_Section_Person");
    }
}

public sealed class StructuredLearningWorkplacePracticeAttemptConfiguration
    : IEntityTypeConfiguration<StructuredLearningWorkplacePracticeAttempt>
{
    public void Configure(EntityTypeBuilder<StructuredLearningWorkplacePracticeAttempt> builder)
    {
        builder.ToTable("StructuredLearningWorkplacePracticeAttempt", "dbo");

        builder.HasKey(x => x.StructuredLearningWorkplacePracticeAttemptId)
            .HasName("PK_StructuredLearningWorkplacePracticeAttempt");

        builder.Property(x => x.StructuredLearningWorkplacePracticeAttemptId)
            .HasDefaultValueSql("NEWID()");

        builder.Property(x => x.AttemptNumber)
            .IsRequired();

        builder.Property(x => x.EvidenceModality)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.SubmittedEvidenceText)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.CriteriaResultsJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.OverallFeedback)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.StrengthsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ImprovementAreasJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.SuggestedNextAttempt)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.HumanReviewReason)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedDate)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.SubmittedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(x => x.Practice)
            .WithMany(p => p.Attempts)
            .HasForeignKey(x => x.StructuredLearningWorkplacePracticeId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_StructuredLearningWorkplacePracticeAttempt_Practice");

        builder.HasIndex(x => new { x.StructuredLearningWorkplacePracticeId, x.AttemptNumber })
            .IsUnique()
            .HasDatabaseName("IX_StructuredLearningWorkplacePracticeAttempt_Practice_AttemptNumber");
    }
}
