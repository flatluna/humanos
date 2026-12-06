using HumanOS.EnterpriseEvolution.Communication.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Communication.Configurations;

public sealed class RoleCommunicationAssignmentConfiguration : IEntityTypeConfiguration<RoleCommunicationAssignment>
{
    public void Configure(EntityTypeBuilder<RoleCommunicationAssignment> builder)
    {
        builder.ToTable("RoleCommunicationAssignment", "cm");
        builder.HasKey(x => x.CommunicationAssignmentId).HasName("PK_RoleCommunicationAssignment");
        builder.Property(x => x.CommunicationAssignmentId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Status).HasMaxLength(40).IsRequired();
        builder.Property(x => x.DeliveryChannel).HasMaxLength(40).IsRequired();
        builder.Property(x => x.SnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.ManagerMessage).HasColumnType("nvarchar(max)");
        builder.Property(x => x.RoleCardVersion).IsRequired();
        builder.Property(x => x.CommunicationVersion).HasDefaultValue(1).IsRequired();
        builder.Property(x => x.CancellationReason).HasColumnType("nvarchar(max)");
        builder.Property(x => x.PreparedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.SentAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.OpenedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.AcknowledgedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.SupersededAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Initiative).WithMany().HasForeignKey(x => x.InitiativeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RoleCard).WithMany().HasForeignKey(x => x.RoleCardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PreparedByPerson).WithMany().HasForeignKey(x => x.PreparedByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SentByPerson).WithMany().HasForeignKey(x => x.SentByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CancelledByPerson).WithMany().HasForeignKey(x => x.CancelledByPersonId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InitiativeId, x.PersonId, x.RoleId, x.RoleCardId, x.RoleCardVersion })
            .HasFilter("[Status] <> 'Superseded' AND [Status] <> 'Cancelled'")
            .IsUnique()
            .HasDatabaseName("UX_RoleCommunicationAssignment_ActiveVersion");
        builder.HasIndex(x => new { x.InitiativeId, x.Status }).HasDatabaseName("IX_RoleCommunicationAssignment_Initiative_Status");
        builder.HasIndex(x => new { x.PersonId, x.Status }).HasDatabaseName("IX_RoleCommunicationAssignment_Person_Status");
        builder.HasIndex(x => x.ManagerId).HasDatabaseName("IX_RoleCommunicationAssignment_Manager");
    }
}

public sealed class RoleCommunicationEventConfiguration : IEntityTypeConfiguration<RoleCommunicationEvent>
{
    public void Configure(EntityTypeBuilder<RoleCommunicationEvent> builder)
    {
        builder.ToTable("RoleCommunicationEvent", "cm");
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.EventType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.EventAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.Metadata).HasColumnType("nvarchar(max)");
        builder.HasOne(x => x.Assignment).WithMany(x => x.Events).HasForeignKey(x => x.CommunicationAssignmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CommunicationAssignmentId, x.EventAtUtc });
    }
}

public sealed class CommunicationClarificationRequestConfiguration : IEntityTypeConfiguration<CommunicationClarificationRequest>
{
    public void Configure(EntityTypeBuilder<CommunicationClarificationRequest> builder)
    {
        builder.ToTable("CommunicationClarificationRequest", "cm");
        builder.HasKey(x => x.RequestId);
        builder.Property(x => x.RequestId).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.OptionalQuestion).HasColumnType("nvarchar(max)");
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(7)");
        builder.HasOne(x => x.Assignment).WithMany(x => x.ClarificationRequests).HasForeignKey(x => x.CommunicationAssignmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CompletedByPerson).WithMany().HasForeignKey(x => x.CompletedByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ManagerId, x.Status });
    }
}
