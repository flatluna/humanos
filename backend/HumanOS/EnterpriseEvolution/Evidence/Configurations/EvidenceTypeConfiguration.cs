using HumanOS.EnterpriseEvolution.Evidence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Evidence.Configurations;

public sealed class EvidenceTypeConfiguration : IEntityTypeConfiguration<EvidenceType>
{
    public void Configure(EntityTypeBuilder<EvidenceType> builder)
    {
        builder.ToTable("EvidenceType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_EvidenceType");

        builder.Property(x => x.TypeId)
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Code)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(500);

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.IsSystem)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasDatabaseName("UX_EvidenceType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_EvidenceType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_EvidenceType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new EvidenceType { TypeId = 1, Code = EvidenceTypeCode.Document, Name = "Document", Description = "A document artifact (policy, procedure, memo, etc.).", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 2, Code = EvidenceTypeCode.Metric, Name = "Metric", Description = "A quantitative data point or dataset extract.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 3, Code = EvidenceTypeCode.Report, Name = "Report", Description = "A formal analysis or summary report.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 4, Code = EvidenceTypeCode.Interview, Name = "Interview", Description = "Notes or transcript from a stakeholder interview.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 5, Code = EvidenceTypeCode.Observation, Name = "Observation", Description = "Direct observation of current-state behavior or process.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 6, Code = EvidenceTypeCode.Assessment, Name = "Assessment", Description = "A structured assessment or scored evaluation.", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 7, Code = EvidenceTypeCode.SystemRecord, Name = "System Record", Description = "An authoritative record pulled directly from a source system.", SortOrder = 7, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new EvidenceType { TypeId = 8, Code = EvidenceTypeCode.Other, Name = "Other", Description = "An evidence artifact not covered by the other categories.", SortOrder = 8, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
