using HumanOS.EnterpriseEvolution.Technology.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumanOS.EnterpriseEvolution.Technology.Configurations;

public sealed class TechnologyApplicationConfiguration : IEntityTypeConfiguration<TechnologyApplication>
{
    public void Configure(EntityTypeBuilder<TechnologyApplication> builder)
    {
        builder.ToTable("TechnologyApplication", "dbo");
        builder.HasKey(x => x.TechnologyApplicationId);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(50).HasDefaultValue(TechnologyCategory.Other).IsRequired();
        builder.Property(x => x.Vendor).HasMaxLength(200);
        builder.Property(x => x.Criticality).HasMaxLength(20).HasDefaultValue(TechnologyCriticality.Medium).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(30).HasDefaultValue(TechnologyStatus.Active).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.Tenant)
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.OwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.OwnerPersonId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasMany(x => x.Modules)
            .WithOne(m => m.TechnologyApplication)
            .HasForeignKey(m => m.TechnologyApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.ScopedDepartments)
            .WithOne(d => d.TechnologyApplication)
            .HasForeignKey(d => d.TechnologyApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.ScopedJobRoles)
            .WithOne(r => r.TechnologyApplication)
            .HasForeignKey(r => r.TechnologyApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.ScopedProcesses)
            .WithOne(p => p.TechnologyApplication)
            .HasForeignKey(p => p.TechnologyApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.RequiredSkills)
            .WithOne(s => s.TechnologyApplication)
            .HasForeignKey(s => s.TechnologyApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TechnologyApplicationModuleConfiguration : IEntityTypeConfiguration<TechnologyApplicationModule>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationModule> builder)
    {
        builder.ToTable("TechnologyApplicationModule", "dbo");
        builder.HasKey(x => x.TechnologyApplicationModuleId);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Criticality).HasMaxLength(20).HasDefaultValue(TechnologyCriticality.Medium).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(30).HasDefaultValue(TechnologyStatus.Active).IsRequired();
        builder.Property(x => x.AdoptionStatus).HasMaxLength(30).HasDefaultValue(TechnologyModuleAdoptionStatus.InUse).IsRequired();

        builder.HasOne(x => x.OwnerPerson)
            .WithMany()
            .HasForeignKey(x => x.OwnerPersonId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.CreatedByPerson)
            .WithMany()
            .HasForeignKey(x => x.CreatedByPersonId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasMany(x => x.ScopedDepartments)
            .WithOne(d => d.TechnologyApplicationModule)
            .HasForeignKey(d => d.TechnologyApplicationModuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.ScopedJobRoles)
            .WithOne(r => r.TechnologyApplicationModule)
            .HasForeignKey(r => r.TechnologyApplicationModuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.ScopedProcesses)
            .WithOne(p => p.TechnologyApplicationModule)
            .HasForeignKey(p => p.TechnologyApplicationModuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.RequiredSkills)
            .WithOne(s => s.TechnologyApplicationModule)
            .HasForeignKey(s => s.TechnologyApplicationModuleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TechnologyApplicationDepartmentConfiguration : IEntityTypeConfiguration<TechnologyApplicationDepartment>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationDepartment> builder)
    {
        builder.ToTable("TechnologyApplicationDepartment", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationId, x.DepartmentId });

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationJobRoleConfiguration : IEntityTypeConfiguration<TechnologyApplicationJobRole>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationJobRole> builder)
    {
        builder.ToTable("TechnologyApplicationJobRole", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationId, x.JobRoleId });

        builder.HasOne(x => x.JobRole)
            .WithMany()
            .HasForeignKey(x => x.JobRoleId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationProcessConfiguration : IEntityTypeConfiguration<TechnologyApplicationProcess>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationProcess> builder)
    {
        builder.ToTable("TechnologyApplicationProcess", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationId, x.ProcessDocumentId });

        builder.HasOne(x => x.ProcessDocument)
            .WithMany()
            .HasForeignKey(x => x.ProcessDocumentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationSkillConfiguration : IEntityTypeConfiguration<TechnologyApplicationSkill>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationSkill> builder)
    {
        builder.ToTable("TechnologyApplicationSkill", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationId, x.SkillId });

        builder.HasOne(x => x.Skill)
            .WithMany()
            .HasForeignKey(x => x.SkillId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationModuleDepartmentConfiguration : IEntityTypeConfiguration<TechnologyApplicationModuleDepartment>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationModuleDepartment> builder)
    {
        builder.ToTable("TechnologyApplicationModuleDepartment", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationModuleId, x.DepartmentId });

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationModuleJobRoleConfiguration : IEntityTypeConfiguration<TechnologyApplicationModuleJobRole>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationModuleJobRole> builder)
    {
        builder.ToTable("TechnologyApplicationModuleJobRole", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationModuleId, x.JobRoleId });

        builder.HasOne(x => x.JobRole)
            .WithMany()
            .HasForeignKey(x => x.JobRoleId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationModuleProcessConfiguration : IEntityTypeConfiguration<TechnologyApplicationModuleProcess>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationModuleProcess> builder)
    {
        builder.ToTable("TechnologyApplicationModuleProcess", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationModuleId, x.ProcessDocumentId });

        builder.HasOne(x => x.ProcessDocument)
            .WithMany()
            .HasForeignKey(x => x.ProcessDocumentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyApplicationModuleSkillConfiguration : IEntityTypeConfiguration<TechnologyApplicationModuleSkill>
{
    public void Configure(EntityTypeBuilder<TechnologyApplicationModuleSkill> builder)
    {
        builder.ToTable("TechnologyApplicationModuleSkill", "dbo");
        builder.HasKey(x => new { x.TechnologyApplicationModuleId, x.SkillId });

        builder.HasOne(x => x.Skill)
            .WithMany()
            .HasForeignKey(x => x.SkillId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TechnologyCatalogTemplateConfiguration : IEntityTypeConfiguration<TechnologyCatalogTemplate>
{
    public void Configure(EntityTypeBuilder<TechnologyCatalogTemplate> builder)
    {
        builder.ToTable("TechnologyCatalogTemplate", "dbo");
        builder.HasKey(x => x.TechnologyCatalogTemplateId);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(50).HasDefaultValue(TechnologyCategory.Other).IsRequired();
        builder.Property(x => x.Vendor).HasMaxLength(200);
        builder.Property(x => x.Industry).HasMaxLength(100);
        builder.Property(x => x.IsVerified).HasDefaultValue(true).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();

        builder.HasMany(x => x.Modules)
            .WithOne(m => m.TechnologyCatalogTemplate)
            .HasForeignKey(m => m.TechnologyCatalogTemplateId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TechnologyCatalogTemplateModuleConfiguration : IEntityTypeConfiguration<TechnologyCatalogTemplateModule>
{
    public void Configure(EntityTypeBuilder<TechnologyCatalogTemplateModule> builder)
    {
        builder.ToTable("TechnologyCatalogTemplateModule", "dbo");
        builder.HasKey(x => x.TechnologyCatalogTemplateModuleId);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
    }
}
