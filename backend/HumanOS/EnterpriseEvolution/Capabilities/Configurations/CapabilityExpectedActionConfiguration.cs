using HumanOS.EnterpriseEvolution.Capabilities.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Capabilities.Configurations;

public sealed class CapabilityExpectedActionConfiguration : IEntityTypeConfiguration<CapabilityExpectedAction>
{
    public void Configure(EntityTypeBuilder<CapabilityExpectedAction> builder)
    {
        builder.ToTable("CapabilityExpectedAction", "dbo");
        builder.HasKey(x => x.CapabilityExpectedActionId).HasName("PK_CapabilityExpectedAction");
        builder.Property(x => x.CapabilityExpectedActionId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Capability)
            .WithMany(x => x.ExpectedActions)
            .HasForeignKey(x => x.InitiativeCapabilityId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.ExpectedAction)
            .WithMany()
            .HasForeignKey(x => x.TargetBehaviorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InitiativeCapabilityId, x.TargetBehaviorId })
            .IsUnique()
            .HasDatabaseName("UX_CapabilityExpectedAction");
        builder.HasIndex(x => x.TargetBehaviorId).HasDatabaseName("IX_CapabilityExpectedAction_TargetBehaviorId");
    }
}
