using HumanOS.EnterpriseEvolution.Capabilities.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Capabilities.Configurations;

public sealed class CapabilityEngramConfiguration : IEntityTypeConfiguration<CapabilityEngram>
{
    public void Configure(EntityTypeBuilder<CapabilityEngram> builder)
    {
        builder.ToTable("CapabilityEngram", "dbo");
        builder.HasKey(x => x.CapabilityEngramId).HasName("PK_CapabilityEngram");
        builder.Property(x => x.CapabilityEngramId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.RelationshipPurpose).HasMaxLength(80).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Capability)
            .WithMany(x => x.Engrams)
            .HasForeignKey(x => x.InitiativeCapabilityId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Engram)
            .WithMany()
            .HasForeignKey(x => x.StructuredLearningDocumentSectionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InitiativeCapabilityId, x.StructuredLearningDocumentSectionId })
            .IsUnique()
            .HasDatabaseName("UX_CapabilityEngram");
        builder.HasIndex(x => x.StructuredLearningDocumentSectionId)
            .HasDatabaseName("IX_CapabilityEngram_SectionId");
    }
}
