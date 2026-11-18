using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class SponsorshipRoleTypeConfiguration : IEntityTypeConfiguration<SponsorshipRoleType>
{
    public void Configure(EntityTypeBuilder<SponsorshipRoleType> builder)
    {
        builder.ToTable("SponsorshipRoleType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_SponsorshipRoleType");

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
            .HasDatabaseName("UX_SponsorshipRoleType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SponsorshipRoleType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_SponsorshipRoleType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new SponsorshipRoleType { TypeId = 1, Code = SponsorshipRoleTypeCode.PrimarySponsor, Name = "Primary Sponsor", Description = "The single accountable executive sponsor.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SponsorshipRoleType { TypeId = 2, Code = SponsorshipRoleTypeCode.CoalitionMember, Name = "Coalition Member", Description = "A supporting member of the guiding coalition.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SponsorshipRoleType { TypeId = 3, Code = SponsorshipRoleTypeCode.Influencer, Name = "Influencer", Description = "An informal leader whose visible support helps adoption.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
