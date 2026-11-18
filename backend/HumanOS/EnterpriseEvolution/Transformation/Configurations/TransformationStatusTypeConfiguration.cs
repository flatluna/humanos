using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Transformation.Configurations;

/// <summary>
/// Maps <see cref="TransformationStatusType"/> per the ref.TransformationStatusType
/// design doc (Nov 2026), section 8 "Proposed SQL for Execution".
/// </summary>
public sealed class TransformationStatusTypeConfiguration : IEntityTypeConfiguration<TransformationStatusType>
{
    public void Configure(EntityTypeBuilder<TransformationStatusType> builder)
    {
        builder.ToTable("TransformationStatusType", "ref");

        builder.HasKey(x => x.TransformationStatusTypeId)
            .HasName("PK_TransformationStatusType");

        builder.Property(x => x.TransformationStatusTypeId)
            .ValueGeneratedOnAdd();

        builder.Property(x => x.Code)
            .HasColumnType("varchar(50)")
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

        builder.Property(x => x.IsInitial)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.IsTerminal)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.RequiresReason)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasDatabaseName("UQ_TransformationStatusType_Code");

        builder.HasIndex(x => x.SortOrder)
            .IsUnique()
            .HasDatabaseName("UQ_TransformationStatusType_SortOrder");

        // Exactly one active initial status is allowed at any time.
        builder.HasIndex(x => x.IsInitial)
            .IsUnique()
            .HasDatabaseName("UX_TransformationStatusType_OneInitial")
            .HasFilter("[IsInitial] = 1 AND [IsActive] = 1");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_TST_Code",
                "[Code] = UPPER([Code]) AND [Code] NOT LIKE '% %' AND LEN(TRIM([Code])) > 0");

            table.HasCheckConstraint(
                "CK_TST_SortOrder",
                "[SortOrder] > 0");

            table.HasCheckConstraint(
                "CK_TST_InitialTerminal",
                "NOT ([IsInitial] = 1 AND [IsTerminal] = 1)");
        });

        builder.HasData(
            new TransformationStatusType { TransformationStatusTypeId = 1, Code = TransformationStatusTypeCode.Draft, Name = "Draft", Description = "Change in preparation.", SortOrder = 10, IsInitial = true, IsTerminal = false, RequiresReason = false, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 2, Code = TransformationStatusTypeCode.SponsorshipReview, Name = "Sponsorship Review", Description = "Waiting on the sponsor's decision.", SortOrder = 20, IsInitial = false, IsTerminal = false, RequiresReason = false, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 3, Code = TransformationStatusTypeCode.DiscoveryAuthorized, Name = "Discovery Authorized", Description = "Approved to start Discovery.", SortOrder = 30, IsInitial = false, IsTerminal = false, RequiresReason = false, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 4, Code = TransformationStatusTypeCode.Active, Name = "Active", Description = "Transformation actively underway.", SortOrder = 40, IsInitial = false, IsTerminal = false, RequiresReason = false, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 5, Code = TransformationStatusTypeCode.OnHold, Name = "On Hold", Description = "Temporarily paused.", SortOrder = 50, IsInitial = false, IsTerminal = false, RequiresReason = true, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 6, Code = TransformationStatusTypeCode.Closed, Name = "Closed", Description = "Finished and closed.", SortOrder = 60, IsInitial = false, IsTerminal = true, RequiresReason = false, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) },
            new TransformationStatusType { TransformationStatusTypeId = 7, Code = TransformationStatusTypeCode.Cancelled, Name = "Cancelled", Description = "Cancelled before completion.", SortOrder = 70, IsInitial = false, IsTerminal = true, RequiresReason = true, CreatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), UpdatedAtUtc = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) });
    }
}
