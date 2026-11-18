using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ScopeTypeConfiguration : IEntityTypeConfiguration<ScopeType>
{
    public void Configure(EntityTypeBuilder<ScopeType> builder)
    {
        builder.ToTable("ScopeType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ScopeType");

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
            .HasDatabaseName("UX_ScopeType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ScopeType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ScopeType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ScopeType { TypeId = 1, Code = ScopeTypeCode.Process, Name = "Process", Description = "A business process affected by the change.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 2, Code = ScopeTypeCode.Policy, Name = "Policy", Description = "A governing policy affected by the change.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 3, Code = ScopeTypeCode.Technology, Name = "Technology", Description = "An application or system affected by the change.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 4, Code = ScopeTypeCode.Organization, Name = "Organization", Description = "A whole organization affected by the change.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 5, Code = ScopeTypeCode.Department, Name = "Department", Description = "A department/unit affected by the change.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 6, Code = ScopeTypeCode.Role, Name = "Role", Description = "A job role affected by the change.", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 7, Code = ScopeTypeCode.Location, Name = "Location", Description = "A physical or virtual location affected by the change.", SortOrder = 7, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 8, Code = ScopeTypeCode.Population, Name = "Population", Description = "A population/group of people affected by the change.", SortOrder = 8, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ScopeType { TypeId = 9, Code = ScopeTypeCode.Other, Name = "Other", Description = "A scope element not covered by the other categories.", SortOrder = 9, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
