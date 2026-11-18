using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class InclusionTypeConfiguration : IEntityTypeConfiguration<InclusionType>
{
    public void Configure(EntityTypeBuilder<InclusionType> builder)
    {
        builder.ToTable("InclusionType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_InclusionType");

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
            .HasDatabaseName("UX_InclusionType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_InclusionType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_InclusionType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new InclusionType { TypeId = 1, Code = InclusionTypeCode.InScope, Name = "In Scope", Description = "Explicitly included.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new InclusionType { TypeId = 2, Code = InclusionTypeCode.OutOfScope, Name = "Out of Scope", Description = "Explicitly excluded.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new InclusionType { TypeId = 3, Code = InclusionTypeCode.ToBeConfirmed, Name = "To Be Confirmed", Description = "Not yet resolved.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
