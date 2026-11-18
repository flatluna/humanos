using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class PriorityTypeConfiguration : IEntityTypeConfiguration<PriorityType>
{
    public void Configure(EntityTypeBuilder<PriorityType> builder)
    {
        builder.ToTable("PriorityType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_PriorityType");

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
            .HasDatabaseName("UX_PriorityType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_PriorityType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_PriorityType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new PriorityType { TypeId = 1, Code = PriorityTypeCode.Low, Name = "Low", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new PriorityType { TypeId = 2, Code = PriorityTypeCode.Medium, Name = "Medium", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new PriorityType { TypeId = 3, Code = PriorityTypeCode.High, Name = "High", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new PriorityType { TypeId = 4, Code = PriorityTypeCode.Critical, Name = "Critical", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
