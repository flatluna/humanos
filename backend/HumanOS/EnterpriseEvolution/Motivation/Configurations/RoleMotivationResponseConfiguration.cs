using HumanOS.EnterpriseEvolution.Motivation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Motivation.Configurations;

public sealed class RoleMotivationResponseConfiguration : IEntityTypeConfiguration<RoleMotivationResponse>
{
    public void Configure(EntityTypeBuilder<RoleMotivationResponse> builder)
    {
        builder.ToTable("RoleMotivationResponse", "cm");
        builder.HasKey(x => x.ResponseId);
        builder.Property(x => x.ResponseId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.Property(x => x.AnswersJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.ResultJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.StartedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => new { x.QuestionnaireId, x.CommunicationAssignmentId, x.PersonId })
            .IsUnique()
            .HasDatabaseName("UX_RoleMotivationResponse_Person");
        builder.HasIndex(x => new { x.PersonId, x.Status });
    }
}
