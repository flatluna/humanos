namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// A reference/template entry in the global "known applications" catalog (e.g. SAP S/4HANA,
/// Workday, Salesforce). Tenant-agnostic — not scoped by TenantId — so it can be reused across
/// every company. Lets a user creating a <see cref="TechnologyApplication"/> pick a well-known
/// app instead of typing everything from scratch; selecting one copies its fields and suggested
/// modules into the tenant's own record (the copy is then fully editable/removable — this catalog
/// is only a starting point, never a hard dependency). Intentionally not exhaustive: any app not
/// in the catalog can still be added from a blank form. Maintained over time via
/// <c>HumanOS.Data.TechnologyCatalogSeeder</c> (idempotent, matched by Name) and expected to grow
/// as more tenants add applications that aren't yet represented here.
/// </summary>
public sealed class TechnologyCatalogTemplate
{
    public Guid TechnologyCatalogTemplateId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Suggested values in <see cref="TechnologyCategory"/>.</summary>
    public string Category { get; set; } = TechnologyCategory.Other;

    public string? Vendor { get; set; }

    /// <summary>Free-text industry tag (e.g. "General", "Retail", "Healthcare", "Financial
    /// Services", "Manufacturing") used only to help surface relevant templates first; it never
    /// filters out a result, since the same app is often used across industries.</summary>
    public string? Industry { get; set; }

    public string? Description { get; set; }

    /// <summary>True for curated/reviewed entries (e.g. the seeded set). False marks an entry
    /// that hasn't been reviewed yet (e.g. submitted by a tenant) so an admin can tell the two
    /// apart when maintaining the catalog; never blocks selection either way.</summary>
    public bool IsVerified { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<TechnologyCatalogTemplateModule> Modules { get; set; } = [];
}
