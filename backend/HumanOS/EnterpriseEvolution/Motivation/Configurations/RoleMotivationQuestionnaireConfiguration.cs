using HumanOS.EnterpriseEvolution.Motivation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Motivation.Configurations;

public sealed class RoleMotivationQuestionnaireConfiguration : IEntityTypeConfiguration<RoleMotivationQuestionnaire>
{
    public void Configure(EntityTypeBuilder<RoleMotivationQuestionnaire> builder)
    {
        builder.ToTable("RoleMotivationQuestionnaire", "cm");
        builder.HasKey(x => x.QuestionnaireId);
        builder.Property(x => x.QuestionnaireId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.Property(x => x.LanguageCode).HasMaxLength(10).IsRequired();
        builder.Property(x => x.ContextJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.QuestionnaireJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.GeneratedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.ApprovedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.ApprovalNotes).HasColumnType("nvarchar(max)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasOne(x => x.Initiative).WithMany().HasForeignKey(x => x.InitiativeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RoleCard).WithMany().HasForeignKey(x => x.RoleCardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.GeneratedByPerson).WithMany().HasForeignKey(x => x.GeneratedByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ApprovedByPerson).WithMany().HasForeignKey(x => x.ApprovedByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.RoleCardId, x.RoleCardVersion, x.TemplateVersion, x.LanguageCode })
            .IsUnique()
            .HasDatabaseName("UX_RoleMotivationQuestionnaire_Version");
        builder.HasIndex(x => new { x.InitiativeId, x.Status });
    }
}
