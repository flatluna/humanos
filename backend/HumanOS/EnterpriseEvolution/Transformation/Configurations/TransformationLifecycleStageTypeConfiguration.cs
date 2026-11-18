using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

public sealed class TransformationLifecycleStageTypeConfiguration : IEntityTypeConfiguration<TransformationLifecycleStageType>
{
    public void Configure(EntityTypeBuilder<TransformationLifecycleStageType> builder)
    {
        builder.ToTable("TransformationLifecycleStageType", "ref");

        builder.HasKey(x => x.TypeId)
            .HasName("PK_TransformationLifecycleStageType");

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
            .HasDatabaseName("UX_TransformationLifecycleStageType_Code");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_TransformationLifecycleStageType_Code_NotEmpty",
                "LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_TransformationLifecycleStageType_SortOrder_Positive",
                "[SortOrder] > 0");
        });

        builder.HasData(
            new TransformationLifecycleStageType { TypeId = 1, Code = TransformationLifecycleStageTypeCode.Initiate, Name = "Initiate", SortOrder = 1, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 2, Code = TransformationLifecycleStageTypeCode.Design, Name = "Design", SortOrder = 2, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 3, Code = TransformationLifecycleStageTypeCode.Develop, Name = "Develop", SortOrder = 3, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 4, Code = TransformationLifecycleStageTypeCode.Deploy, Name = "Deploy", SortOrder = 4, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 5, Code = TransformationLifecycleStageTypeCode.GoLive, Name = "Go-Live", SortOrder = 5, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 6, Code = TransformationLifecycleStageTypeCode.Stabilize, Name = "Stabilize", SortOrder = 6, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationLifecycleStageType { TypeId = 7, Code = TransformationLifecycleStageTypeCode.BenefitRealized, Name = "Benefit Realized", SortOrder = 7, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
