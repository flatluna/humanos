using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeNarrativeStatusTypeConfiguration : IEntityTypeConfiguration<ChangeNarrativeStatusType>
{
    public void Configure(EntityTypeBuilder<ChangeNarrativeStatusType> builder)
    {
        builder.ToTable("ChangeNarrativeStatusType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ChangeNarrativeStatusType");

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
            .HasDatabaseName("UX_ChangeNarrativeStatusType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeNarrativeStatusType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeNarrativeStatusType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ChangeNarrativeStatusType { TypeId = 1, Code = ChangeNarrativeStatusTypeCode.Draft, Name = "Draft", Description = "Narrative version being edited.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeNarrativeStatusType { TypeId = 2, Code = ChangeNarrativeStatusTypeCode.InReview, Name = "In Review", Description = "Submitted and awaiting sponsor/reviewer decision.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeNarrativeStatusType { TypeId = 3, Code = ChangeNarrativeStatusTypeCode.Approved, Name = "Approved", Description = "Approved and immutable.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeNarrativeStatusType { TypeId = 4, Code = ChangeNarrativeStatusTypeCode.Rejected, Name = "Rejected", Description = "Returned for rework after review.", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeNarrativeStatusType { TypeId = 5, Code = ChangeNarrativeStatusTypeCode.Superseded, Name = "Superseded", Description = "Replaced by a later approved version.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeNarrativeStatusType { TypeId = 6, Code = ChangeNarrativeStatusTypeCode.ConditionallyApproved, Name = "Conditionally Approved", Description = "Approved subject to listed conditions being met.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
