using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class BaselineStatusTypeConfiguration : IEntityTypeConfiguration<BaselineStatusType>
{
    public void Configure(EntityTypeBuilder<BaselineStatusType> builder)
    {
        builder.ToTable("BaselineStatusType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_BaselineStatusType");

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
            .HasDatabaseName("UX_BaselineStatusType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_BaselineStatusType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_BaselineStatusType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new BaselineStatusType { TypeId = 1, Code = BaselineStatusTypeCode.Available, Name = "Available", Description = "A reliable baseline value already exists.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new BaselineStatusType { TypeId = 2, Code = BaselineStatusTypeCode.NeedsValidation, Name = "Needs Validation", Description = "A baseline exists but has not been verified.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new BaselineStatusType { TypeId = 3, Code = BaselineStatusTypeCode.DoesNotExist, Name = "Does Not Exist", Description = "No baseline value exists today.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new BaselineStatusType { TypeId = 4, Code = BaselineStatusTypeCode.EstablishDuringDiscovery, Name = "Establish During Discovery", Description = "The baseline will be established later, during Discovery.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
