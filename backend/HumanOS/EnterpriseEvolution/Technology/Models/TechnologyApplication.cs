using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Models.Tenancy;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// An application/system used by the company (ERP, CRM, internal tool, etc.), captured as part
/// of the Foundations "Technologies &amp; Applications" catalog so that a change/transformation
/// initiative can quickly answer "what systems, processes, and people are affected if this
/// changes?". Modules are tracked separately via <see cref="Modules"/> because the real impact of
/// a change is usually scoped to one module (e.g. SAP's "Payroll" module), not the whole app.
/// </summary>
public sealed class TechnologyApplication
{
    public Guid TechnologyApplicationId { get; set; }

    public Guid TenantId { get; set; }

    public Tenant? Tenant { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Suggested values in <see cref="TechnologyCategory"/>; free text so tenants can add their own.</summary>
    public string Category { get; set; } = TechnologyCategory.Other;

    /// <summary>Vendor/provider name, or null when <see cref="IsInternal"/> is true.</summary>
    public string? Vendor { get; set; }

    /// <summary>True for systems built in-house rather than purchased from a vendor.</summary>
    public bool IsInternal { get; set; }

    public string? Description { get; set; }

    /// <summary>Person accountable for this application overall. Individual modules may
    /// override this with their own <see cref="TechnologyApplicationModule.OwnerPersonId"/>.</summary>
    public Guid? OwnerPersonId { get; set; }

    public Person? OwnerPerson { get; set; }

    /// <summary>Suggested values in <see cref="TechnologyCriticality"/>.</summary>
    public string Criticality { get; set; } = TechnologyCriticality.Medium;

    /// <summary>True when this application is the authoritative system of record for its data
    /// (as opposed to a downstream/reporting consumer of another system's data).</summary>
    public bool IsSystemOfRecord { get; set; }

    /// <summary>Suggested values in <see cref="TechnologyStatus"/>.</summary>
    public string Status { get; set; } = TechnologyStatus.Active;

    /// <summary>Free-text notes on what this app integrates with, so cascading impact can be
    /// read even without a fully modeled integration graph.</summary>
    public string? IntegrationNotes { get; set; }

    /// <summary>Notes on a planned replacement/modernization, when <see cref="Status"/> is
    /// <see cref="TechnologyStatus.PlannedReplacement"/> or <see cref="TechnologyStatus.UnderEvaluation"/>.</summary>
    public string? ReplacementPlanNotes { get; set; }

    public DateOnly? LastReviewedDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Guid? CreatedByPersonId { get; set; }

    public Person? CreatedByPerson { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public List<TechnologyApplicationModule> Modules { get; set; } = [];

    /// <summary>Departments that use this application (app-level; a module can further narrow this).</summary>
    public List<TechnologyApplicationDepartment> ScopedDepartments { get; set; } = [];

    /// <summary>Job Roles that operate this application directly.</summary>
    public List<TechnologyApplicationJobRole> ScopedJobRoles { get; set; } = [];

    /// <summary>Business processes/policies that depend on this application.</summary>
    public List<TechnologyApplicationProcess> ScopedProcesses { get; set; } = [];

    /// <summary>Capability/skills required to operate this application.</summary>
    public List<TechnologyApplicationSkill> RequiredSkills { get; set; } = [];
}
