using HumanOS.EnterpriseEvolution.Technology.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Data;

/// <summary>
/// One-off idempotent seeder for the global Technology &amp; Applications reference catalog (see
/// <see cref="TechnologyCatalogTemplate"/>). Invoked via `dotnet run -- --seed-technology-catalog`
/// (see Program.cs), same convention as <see cref="CatalogSeeder"/>. Safe to run multiple times —
/// existing templates (matched by Name) are left untouched, so re-running after adding new entries
/// below only inserts the new ones. This is intentionally a small, curated starting set covering
/// common enterprise systems across industries — not exhaustive. Extend the <see cref="Templates"/>
/// list over time as new common apps come up; anything not listed here can still be added to a
/// tenant's inventory from a blank form.
/// </summary>
public static class TechnologyCatalogSeeder
{
    private sealed record ModuleSeed(string Name, string? Description = null);

    private sealed record TemplateSeed(
        string Name,
        string Category,
        string? Vendor,
        string Industry,
        string Description,
        ModuleSeed[] Modules);

    private static readonly TemplateSeed[] Templates =
    [
        new("SAP S/4HANA", TechnologyCategory.Erp, "SAP", "General",
            "Core enterprise resource planning suite covering finance, supply chain, and operations.",
            [
                new("Finance (FI/CO)", "General ledger, accounts payable/receivable, controlling."),
                new("Supply Chain / Materials Management", "Procurement, inventory, logistics."),
                new("Human Capital Management", "Core HR, payroll, time management."),
                new("Production Planning", "Manufacturing and production scheduling."),
                new("Sales & Distribution", "Order-to-cash process."),
            ]),
        new("Oracle E-Business Suite / Fusion Cloud", TechnologyCategory.Erp, "Oracle", "General",
            "Enterprise resource planning covering finance, procurement, and HR.",
            [
                new("Financials"),
                new("Procurement"),
                new("Human Capital Management"),
                new("Supply Chain Management"),
            ]),
        new("Microsoft Dynamics 365", TechnologyCategory.Erp, "Microsoft", "General",
            "Cloud ERP/CRM suite for finance, operations, sales, and customer service.",
            [
                new("Finance"),
                new("Supply Chain Management"),
                new("Sales"),
                new("Customer Service"),
            ]),
        new("NetSuite", TechnologyCategory.Erp, "Oracle NetSuite", "General",
            "Cloud ERP popular with mid-market companies for finance, inventory, and order management.",
            [
                new("Financial Management"),
                new("Order Management"),
                new("Inventory Management"),
            ]),
        new("Workday", TechnologyCategory.Hris, "Workday", "General",
            "Cloud HR and finance system of record for workforce data, payroll, and talent management.",
            [
                new("Human Capital Management", "Core HR records, org structure, workforce data."),
                new("Payroll"),
                new("Talent Management", "Performance, goals, succession planning."),
                new("Recruiting"),
                new("Financial Management"),
            ]),
        new("ADP Workforce Now", TechnologyCategory.Hris, "ADP", "General",
            "Payroll and HR platform widely used by small and mid-size businesses.",
            [
                new("Payroll"),
                new("HR Management"),
                new("Time & Attendance"),
                new("Benefits Administration"),
            ]),
        new("UKG Pro (Ultimate Kronos Group)", TechnologyCategory.Hris, "UKG", "General",
            "HR, payroll, and workforce management suite.",
            [
                new("HR"),
                new("Payroll"),
                new("Workforce Management / Time & Attendance"),
            ]),
        new("BambooHR", TechnologyCategory.Hris, "BambooHR", "General",
            "HR information system popular with small and mid-size companies.",
            [
                new("Core HR"),
                new("Hiring / ATS"),
                new("Time Off Tracking"),
            ]),
        new("Salesforce Sales Cloud", TechnologyCategory.Crm, "Salesforce", "General",
            "Customer relationship management platform for sales pipeline and account management.",
            [
                new("Sales Cloud", "Leads, opportunities, pipeline management."),
                new("Service Cloud", "Customer support case management."),
                new("Marketing Cloud", "Campaign management and marketing automation."),
            ]),
        new("Microsoft Dynamics 365 Customer Engagement", TechnologyCategory.Crm, "Microsoft", "General",
            "CRM for sales, customer service, and marketing.",
            [
                new("Sales"),
                new("Customer Service"),
                new("Marketing"),
            ]),
        new("HubSpot", TechnologyCategory.Crm, "HubSpot", "General",
            "CRM and marketing/sales automation platform popular with small and mid-size companies.",
            [
                new("Marketing Hub"),
                new("Sales Hub"),
                new("Service Hub"),
            ]),
        new("ServiceNow", TechnologyCategory.Infrastructure, "ServiceNow", "General",
            "IT service management and workflow automation platform.",
            [
                new("IT Service Management", "Incident, problem, and change management."),
                new("IT Asset Management"),
                new("HR Service Delivery"),
            ]),
        new("Microsoft 365", TechnologyCategory.Productivity, "Microsoft", "General",
            "Productivity and collaboration suite (email, documents, meetings, chat).",
            [
                new("Exchange / Outlook", "Email and calendaring."),
                new("Teams", "Chat, meetings, and collaboration."),
                new("SharePoint / OneDrive", "Document management and file storage."),
                new("Word / Excel / PowerPoint", "Office productivity apps."),
            ]),
        new("Google Workspace", TechnologyCategory.Productivity, "Google", "General",
            "Productivity and collaboration suite (email, documents, meetings, chat).",
            [
                new("Gmail"),
                new("Google Drive & Docs"),
                new("Google Meet"),
                new("Google Calendar"),
            ]),
        new("Slack", TechnologyCategory.Communication, "Salesforce", "General",
            "Team messaging and collaboration platform.",
            [
                new("Messaging / Channels"),
                new("Workflow Automation"),
            ]),
        new("Zoom", TechnologyCategory.Communication, "Zoom", "General",
            "Video conferencing and webinar platform.",
            [
                new("Meetings"),
                new("Webinars"),
                new("Phone"),
            ]),
        new("Okta", TechnologyCategory.Infrastructure, "Okta", "General",
            "Identity and access management (single sign-on, MFA, user lifecycle).",
            [
                new("Single Sign-On"),
                new("Multi-Factor Authentication"),
                new("Lifecycle Management / Provisioning"),
            ]),
        new("Microsoft Entra ID (Azure AD)", TechnologyCategory.Infrastructure, "Microsoft", "General",
            "Identity and access management for Microsoft and third-party applications.",
            [
                new("Single Sign-On"),
                new("Conditional Access"),
                new("Identity Governance"),
            ]),
        new("NetSuite / QuickBooks", TechnologyCategory.Finance, "Intuit", "General",
            "Accounting and finance management for small and mid-size businesses.",
            [
                new("General Ledger"),
                new("Accounts Payable / Receivable"),
                new("Payroll"),
            ]),
        new("SAP Ariba", TechnologyCategory.Finance, "SAP", "General",
            "Procurement and supplier management platform.",
            [
                new("Sourcing"),
                new("Procurement"),
                new("Supplier Management"),
            ]),
        new("Coupa", TechnologyCategory.Finance, "Coupa", "General",
            "Business spend management platform (procurement, invoicing, expenses).",
            [
                new("Procurement"),
                new("Invoicing"),
                new("Expense Management"),
            ]),
        new("Oracle Retail / Retail Pro", TechnologyCategory.Other, "Oracle", "Retail",
            "Point-of-sale and retail merchandising platform.",
            [
                new("Point of Sale"),
                new("Merchandising"),
                new("Inventory Management"),
            ]),
        new("Epic Systems", TechnologyCategory.Other, "Epic", "Healthcare",
            "Electronic health records and clinical/administrative platform.",
            [
                new("Electronic Health Records"),
                new("Billing"),
                new("Scheduling"),
            ]),
        new("Manhattan Associates WMS", TechnologyCategory.Other, "Manhattan Associates", "Retail",
            "Warehouse and supply chain management for retail and distribution.",
            [
                new("Warehouse Management"),
                new("Transportation Management"),
            ]),
        new("Jira / Atlassian Suite", TechnologyCategory.Productivity, "Atlassian", "General",
            "Project tracking and software development collaboration tools.",
            [
                new("Jira", "Issue and project tracking."),
                new("Confluence", "Documentation and knowledge base."),
            ]),
    ];

    /// <summary>Idempotent by <see cref="TechnologyCatalogTemplate.Name"/> — running this again
    /// after adding new entries to <see cref="Templates"/> only inserts the new ones.</summary>
    public static async Task SeedAsync(HumanOsDbContext dbContext)
    {
        var now = DateTime.UtcNow;

        var existingNames = await dbContext.TechnologyCatalogTemplates
            .Select(t => t.Name)
            .ToListAsync();

        foreach (var seed in Templates)
        {
            if (existingNames.Contains(seed.Name))
            {
                Console.WriteLine($"Skip Technology Catalog Template '{seed.Name}' — already exists.");
                continue;
            }

            var template = new TechnologyCatalogTemplate
            {
                TechnologyCatalogTemplateId = Guid.NewGuid(),
                Name = seed.Name,
                Category = seed.Category,
                Vendor = seed.Vendor,
                Industry = seed.Industry,
                Description = seed.Description,
                IsVerified = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            foreach (var moduleSeed in seed.Modules)
            {
                template.Modules.Add(new TechnologyCatalogTemplateModule
                {
                    TechnologyCatalogTemplateModuleId = Guid.NewGuid(),
                    TechnologyCatalogTemplateId = template.TechnologyCatalogTemplateId,
                    Name = moduleSeed.Name,
                    Description = moduleSeed.Description,
                });
            }

            dbContext.TechnologyCatalogTemplates.Add(template);
            Console.WriteLine($"Seeded Technology Catalog Template '{seed.Name}' with {seed.Modules.Length} module(s).");
        }

        await dbContext.SaveChangesAsync();
    }
}
