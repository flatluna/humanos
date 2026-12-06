using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.Data.Configurations;

public sealed class StructuredLearningEngramRuntimeUsageConfiguration : IEntityTypeConfiguration<StructuredLearningEngramRuntimeUsage>
{
    public void Configure(EntityTypeBuilder<StructuredLearningEngramRuntimeUsage> builder)
    {
        builder.HasKey(u => u.StructuredLearningEngramRuntimeUsageId);

        builder.Property(u => u.Channel).HasMaxLength(16).IsRequired();
        builder.Property(u => u.ModelName).HasMaxLength(100);
        builder.Property(u => u.StepType).HasMaxLength(32);
        builder.Property(u => u.QuestionText).HasColumnType("nvarchar(max)");
        builder.Property(u => u.ResponseText).HasColumnType("nvarchar(max)");
        builder.Property(u => u.QuestionTextTokens);
        builder.Property(u => u.ResponseTextTokens);
        builder.Property(u => u.ReasoningOutputTokens);
        builder.Property(u => u.CachedInputTokens).HasDefaultValue(0);
        builder.Property(u => u.VoiceCallId).HasMaxLength(200);
        builder.Property(u => u.TranscriptionModel).HasMaxLength(100);
        builder.Property(u => u.AudioInputTokens).HasDefaultValue(0);
        builder.Property(u => u.CachedAudioInputTokens).HasDefaultValue(0);
        builder.Property(u => u.AudioOutputTokens).HasDefaultValue(0);
        builder.Property(u => u.TextInputTokens).HasDefaultValue(0);
        builder.Property(u => u.CachedTextInputTokens).HasDefaultValue(0);
        builder.Property(u => u.TextOutputTokens).HasDefaultValue(0);

        builder.Property(u => u.CreatedDate)
            .HasDefaultValueSql("GETUTCDATE()")
            .IsRequired();

        builder.HasIndex(u => u.PersonId);
        builder.HasIndex(u => u.StructuredLearningDocumentId);
        builder.HasIndex(u => u.StructuredLearningDocumentSectionId);
        builder.HasIndex(u => u.StructuredLearningEngramSessionId);
        builder.HasIndex(u => u.VoiceCallId)
            .HasFilter("[VoiceCallId] IS NOT NULL")
            .HasDatabaseName("IX_StructuredLearningEngramRuntimeUsages_VoiceCallId");
    }
}
