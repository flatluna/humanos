namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// Suggested values for <see cref="TechnologyApplication.Category"/>. Stored as a free-text
/// string (not an enum) so tenants can add their own categories without a migration.
/// </summary>
public static class TechnologyCategory
{
    public const string Erp = "ERP";
    public const string Crm = "CRM";
    public const string Hris = "HRIS";
    public const string Communication = "Communication";
    public const string Finance = "Finance";
    public const string Productivity = "Productivity";
    public const string CustomInHouse = "CustomInHouse";
    public const string Infrastructure = "Infrastructure";
    public const string Other = "Other";
}
