using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class SourceSystemTypeConfiguration : IEntityTypeConfiguration<SourceSystemType>
{
    public void Configure(EntityTypeBuilder<SourceSystemType> builder)
    {
        builder.ToTable("SourceSystemType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_SourceSystemType");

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

        builder.Property(x => x.IsExternal)
            .IsRequired();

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
            .HasDatabaseName("UX_SourceSystemType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SourceSystemType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_SourceSystemType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new SourceSystemType { TypeId = 1, Code = SourceSystemTypeCode.EngramsIq, Name = "EngramsIQ", IsExternal = false, SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SourceSystemType { TypeId = 2, Code = SourceSystemTypeCode.AzureDevOps, Name = "Azure DevOps", IsExternal = true, SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SourceSystemType { TypeId = 3, Code = SourceSystemTypeCode.Jira, Name = "Jira", IsExternal = true, SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SourceSystemType { TypeId = 4, Code = SourceSystemTypeCode.ServiceNow, Name = "ServiceNow", IsExternal = true, SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SourceSystemType { TypeId = 5, Code = SourceSystemTypeCode.Imported, Name = "Imported File", IsExternal = true, SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SourceSystemType { TypeId = 6, Code = SourceSystemTypeCode.Other, Name = "Other", IsExternal = true, SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
