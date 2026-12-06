namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// A suggested module/component for a <see cref="TechnologyCatalogTemplate"/> (e.g. SAP's "FI" or
/// "HCM" module). Copied into a tenant's own <see cref="TechnologyApplicationModule"/> records
/// when the template is applied — purely a suggestion, fully editable/removable afterwards.
/// </summary>
public sealed class TechnologyCatalogTemplateModule
{
    public Guid TechnologyCatalogTemplateModuleId { get; set; }

    public Guid TechnologyCatalogTemplateId { get; set; }

    public TechnologyCatalogTemplate TechnologyCatalogTemplate { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }
}
