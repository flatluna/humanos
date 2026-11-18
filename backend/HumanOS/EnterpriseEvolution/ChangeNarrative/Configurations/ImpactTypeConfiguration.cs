using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ImpactTypeConfiguration : IEntityTypeConfiguration<ImpactType>
{
    public void Configure(EntityTypeBuilder<ImpactType> builder)
    {
        builder.ToTable("ImpactType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ImpactType");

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
            .HasDatabaseName("UX_ImpactType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ImpactType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ImpactType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ImpactType { TypeId = 1, Code = ImpactTypeCode.Process, Name = "Process", Description = "The scope element changes how a process is performed.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 2, Code = ImpactTypeCode.Role, Name = "Role", Description = "The scope element changes a role's responsibilities.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 3, Code = ImpactTypeCode.Capability, Name = "Capability", Description = "The scope element requires a new or different skill/capability.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 4, Code = ImpactTypeCode.Technology, Name = "Technology", Description = "The scope element changes a system or application.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 5, Code = ImpactTypeCode.Policy, Name = "Policy", Description = "The scope element changes a governing policy.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 6, Code = ImpactTypeCode.Department, Name = "Department", Description = "The scope element changes a department/unit.", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 7, Code = ImpactTypeCode.Metric, Name = "Metric", Description = "The scope element changes what is measured or how.", SortOrder = 7, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 8, Code = ImpactTypeCode.Communication, Name = "Communication", Description = "The scope element requires new/different communication.", SortOrder = 8, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) },
            new ImpactType { TypeId = 9, Code = ImpactTypeCode.Culture, Name = "Culture", Description = "The scope element affects norms, behaviors, or culture.", SortOrder = 9, CreatedAtUtc = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc) });
    }
}
