using HumanOS.AzureFunctions.Api;
using HumanOS.Data;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.EnterpriseEvolution.Technology.Functions;

/// <summary>
/// Read-only search endpoint for the global Technology Catalog (see
/// <see cref="HumanOS.EnterpriseEvolution.Technology.Models.TechnologyCatalogTemplate"/>), used by
/// the "New Application" flow to let a user start from a known app/template instead of a blank
/// form. Tenant-agnostic — not scoped by TenantId. Seeded/maintained via
/// <see cref="HumanOS.Data.TechnologyCatalogSeeder"/>; this endpoint never writes, only searches.
/// </summary>
public sealed class TechnologyCatalogFunctions
{
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public TechnologyCatalogFunctions(IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    [Function("GetTechnologyCatalogTemplates")]
    public async Task<HttpResponseData> GetTechnologyCatalogTemplatesAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/technology/catalog")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        var search = query["search"];

        var templatesQuery = dbContext.TechnologyCatalogTemplates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            templatesQuery = templatesQuery.Where(t =>
                EF.Functions.Like(t.Name, $"%{term}%") ||
                (t.Vendor != null && EF.Functions.Like(t.Vendor, $"%{term}%")) ||
                EF.Functions.Like(t.Category, $"%{term}%"));
        }

        var templates = await templatesQuery
            .Include(t => t.Modules)
            .OrderBy(t => t.Name)
            .Select(t => new
            {
                technologyCatalogTemplateId = t.TechnologyCatalogTemplateId,
                name = t.Name,
                category = t.Category,
                vendor = t.Vendor,
                industry = t.Industry,
                description = t.Description,
                isVerified = t.IsVerified,
                modules = t.Modules
                    .OrderBy(m => m.Name)
                    .Select(m => new
                    {
                        technologyCatalogTemplateModuleId = m.TechnologyCatalogTemplateModuleId,
                        name = m.Name,
                        description = m.Description,
                    }),
            })
            .ToListAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { templates }, cancellationToken: cancellationToken);
    }
}
