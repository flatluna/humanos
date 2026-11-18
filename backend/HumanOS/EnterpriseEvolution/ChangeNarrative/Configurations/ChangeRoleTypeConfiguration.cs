using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeRoleTypeConfiguration : IEntityTypeConfiguration<ChangeRoleType>
{
    public void Configure(EntityTypeBuilder<ChangeRoleType> builder)
    {
        builder.ToTable("ChangeRoleType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ChangeRoleType");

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
            .HasDatabaseName("UX_ChangeRoleType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeRoleType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeRoleType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ChangeRoleType { TypeId = 1, Code = ChangeRoleTypeCode.ExecutiveSponsor, Name = "Executive Sponsor", Description = "Owns the mandate and removes organizational barriers.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeRoleType { TypeId = 2, Code = ChangeRoleTypeCode.TransformationLead, Name = "Transformation Lead", Description = "Coordinates the change day to day.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeRoleType { TypeId = 3, Code = ChangeRoleTypeCode.ProcessOwnerSme, Name = "Process Owner / SME", Description = "Defines and validates the target process or behavior.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeRoleType { TypeId = 4, Code = ChangeRoleTypeCode.Manager, Name = "Manager", Description = "Owns adoption within a team; receives instructions, never raw metrics.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
