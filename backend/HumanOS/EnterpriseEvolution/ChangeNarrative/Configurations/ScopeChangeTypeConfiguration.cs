using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ScopeChangeTypeConfiguration : IEntityTypeConfiguration<ScopeChangeType>
{
    public void Configure(EntityTypeBuilder<ScopeChangeType> builder)
    {
        builder.ToTable("ScopeChangeType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ScopeChangeType");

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
            .HasDatabaseName("UX_ScopeChangeType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ScopeChangeType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ScopeChangeType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ScopeChangeType { TypeId = 1, Code = ScopeChangeTypeCode.Introduce, Name = "Introduce", Description = "A new element is being introduced.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeChangeType { TypeId = 2, Code = ScopeChangeTypeCode.Modify, Name = "Modify", Description = "An existing element is being modified.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeChangeType { TypeId = 3, Code = ScopeChangeTypeCode.Replace, Name = "Replace", Description = "An existing element is being replaced.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeChangeType { TypeId = 4, Code = ScopeChangeTypeCode.Integrate, Name = "Integrate", Description = "An element is being integrated with another.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeChangeType { TypeId = 5, Code = ScopeChangeTypeCode.Retire, Name = "Retire", Description = "An existing element is being retired.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeChangeType { TypeId = 6, Code = ScopeChangeTypeCode.NotDetermined, Name = "Not Determined", Description = "The type of change is not yet known.", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
