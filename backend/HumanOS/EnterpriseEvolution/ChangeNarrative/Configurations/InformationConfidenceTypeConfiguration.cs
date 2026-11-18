using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class InformationConfidenceTypeConfiguration : IEntityTypeConfiguration<InformationConfidenceType>
{
    public void Configure(EntityTypeBuilder<InformationConfidenceType> builder)
    {
        builder.ToTable("InformationConfidenceType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_InformationConfidenceType");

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
            .HasDatabaseName("UX_InformationConfidenceType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_InformationConfidenceType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_InformationConfidenceType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new InformationConfidenceType { TypeId = 1, Code = InformationConfidenceTypeCode.Preliminary, Name = "Preliminary", Description = "Early, unverified information.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new InformationConfidenceType { TypeId = 4, Code = InformationConfidenceTypeCode.Verified, Name = "Verified", Description = "Confirmed against at least one evidence source.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new InformationConfidenceType { TypeId = 5, Code = InformationConfidenceTypeCode.Hypothesis, Name = "Hypothesis", Description = "An educated guess, not yet checked against evidence.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new InformationConfidenceType { TypeId = 6, Code = InformationConfidenceTypeCode.ToBeDiscovered, Name = "To Be Discovered", Description = "Not yet known; tracked as an open question.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
