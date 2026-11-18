using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Configurations;

public sealed class ChangeDecisionTypeConfiguration : IEntityTypeConfiguration<ChangeDecisionType>
{
    public void Configure(EntityTypeBuilder<ChangeDecisionType> builder)
    {
        builder.ToTable("ChangeDecisionType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_ChangeDecisionType");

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
            .HasDatabaseName("UX_ChangeDecisionType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_ChangeDecisionType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_ChangeDecisionType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new ChangeDecisionType { TypeId = 1, Code = ChangeDecisionTypeCode.Approve, Name = "Approve", Description = "The narrative version is approved as reviewed.", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeDecisionType { TypeId = 2, Code = ChangeDecisionTypeCode.ConditionallyApprove, Name = "Conditionally Approve", Description = "Approved pending specific conditions being met.", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeDecisionType { TypeId = 3, Code = ChangeDecisionTypeCode.ReturnForChanges, Name = "Return For Changes", Description = "Returned to the owner for rework before re-review.", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeDecisionType { TypeId = 4, Code = ChangeDecisionTypeCode.Reject, Name = "Reject", Description = "The narrative version is rejected.", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new ChangeDecisionType { TypeId = 5, Code = ChangeDecisionTypeCode.PlaceOnHold, Name = "Place On Hold", Description = "Review is paused pending external factors.", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
