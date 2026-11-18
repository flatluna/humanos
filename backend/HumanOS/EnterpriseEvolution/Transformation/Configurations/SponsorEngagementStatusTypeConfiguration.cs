using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class SponsorEngagementStatusTypeConfiguration : IEntityTypeConfiguration<SponsorEngagementStatusType>
{
    public void Configure(EntityTypeBuilder<SponsorEngagementStatusType> builder)
    {
        builder.ToTable("SponsorEngagementStatusType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_SponsorEngagementStatusType");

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
            .HasDatabaseName("UX_SponsorEngagementStatusType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SponsorEngagementStatusType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_SponsorEngagementStatusType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new SponsorEngagementStatusType { TypeId = 1, Code = SponsorEngagementStatusTypeCode.Active, Name = "Active", Description = "Visibly and consistently supporting the change.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SponsorEngagementStatusType { TypeId = 2, Code = SponsorEngagementStatusTypeCode.Passive, Name = "Passive", Description = "Nominally supportive but not visibly engaged.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SponsorEngagementStatusType { TypeId = 3, Code = SponsorEngagementStatusTypeCode.NotEngaged, Name = "Not Engaged", Description = "Has not yet taken part in sponsorship activities.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new SponsorEngagementStatusType { TypeId = 4, Code = SponsorEngagementStatusTypeCode.Resistant, Name = "Resistant", Description = "Actively or passively working against the change.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
