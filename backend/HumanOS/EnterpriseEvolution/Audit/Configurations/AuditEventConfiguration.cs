using HumanOS.EnterpriseEvolution.Audit.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Audit.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvent", "audit");

        builder.HasKey(x => x.AuditEventId)
            .HasName("PK_AuditEvent");

        builder.Property(x => x.AuditEventId)
            .HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.CorrelationId)
            .IsRequired();

        builder.Property(x => x.ActorType)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.ActorTenantUserPersonId);

        builder.Property(x => x.ActorOID);

        builder.Property(x => x.EntityType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.EntityId)
            .IsRequired();

        builder.Property(x => x.OperationCode)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.BeforeValuesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AfterValuesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ChangeReason)
            .HasMaxLength(1000);

        builder.Property(x => x.OccurredAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.PayloadHash)
            .HasMaxLength(128);

        /*
         * Foreign keys
         */

        // Append-only log: Restrict, never Cascade — a Person must never be
        // hard-deleted out from under historical audit rows.
        builder.HasOne(x => x.ActorTenantUserPerson)
            .WithMany()
            .HasForeignKey(x => x.ActorTenantUserPersonId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AuditEvent_ActorTenantUserPerson");

        /*
         * Indexes
         */

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_AuditEvent_TenantId");

        builder.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("IX_AuditEvent_CorrelationId");

        // Lets the platform query "full history for this entity" directly,
        // which is the table's core purpose per the doc.
        builder.HasIndex(x => new { x.EntityType, x.EntityId })
            .HasDatabaseName("IX_AuditEvent_EntityType_EntityId");

        builder.HasIndex(x => x.ActorTenantUserPersonId)
            .HasDatabaseName("IX_AuditEvent_ActorTenantUserPersonId");

        builder.HasIndex(x => x.OccurredAtUtc)
            .HasDatabaseName("IX_AuditEvent_OccurredAtUtc");

        /*
         * Check constraints
         */

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_AuditEvent_ActorType_Allowed",
                "[ActorType] IN ('USER', 'SYSTEM', 'AGENT', 'INTEGRATION')");

            table.HasCheckConstraint(
                "CK_AuditEvent_OperationCode_Allowed",
                "[OperationCode] IN ('CREATE', 'UPDATE', 'SUBMIT', 'APPROVE', 'REJECT', 'SUPERSEDE', 'DELETE')");

            table.HasCheckConstraint(
                "CK_AuditEvent_EntityType_NotEmpty",
                "LEN(TRIM([EntityType])) > 0");

            table.HasCheckConstraint(
                "CK_AuditEvent_BeforeValuesJson_Valid",
                "[BeforeValuesJson] IS NULL OR ISJSON([BeforeValuesJson]) = 1");

            table.HasCheckConstraint(
                "CK_AuditEvent_AfterValuesJson_Valid",
                "[AfterValuesJson] IS NULL OR ISJSON([AfterValuesJson]) = 1");
        });
    }
}
