using System.Net;
using System.Text;
using System.Text.Json;
using HumanOS.Common;
using HumanOS.Contracts.ProcessDocuments;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services.ProcessDocuments;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// HTTP-triggered Azure Functions for Step 1 of the Work Step Learning Assignment feature:
/// Ingesting and extracting structured process documents (PDF) into Azure Data Lake Storage.
/// </summary>
public sealed class ProcessDocumentFunction
{
    private readonly ProcessDocumentPipelineService _pipeline;
    private readonly ProcessDocumentOrchestrator _orchestrator;
    private readonly IProcessDocumentStorageService _storageService;
    private readonly IWorkStepRequirementsAnalyzer _stepAnalyzer;
    private readonly IStepBusinessRequirementsAnalyzer _businessRequirementsAnalyzer;
    private readonly IProcessWideLearningRecommendationAnalyzer _processWideAnalyzer;
    private readonly HumanOS.Agents.Studio.WebGroundingService _webGrounding;
    private readonly HumanOS.Services.WebGroundingSearchService _perplexitySearch;
    private readonly HumanOS.Services.ProcessDocuments.CourseOutlineService _courseOutlineService;
    private readonly IEngramStudioClassCandidateFinder _candidateFinder;
    private readonly IEngramStudioEngramSelector _engramSelector;
    private readonly ILearningContentCoverageAnalyzer _coverageAnalyzer;
    private readonly ILearningContentGapDraftGenerator _draftGenerator;
    private readonly IStepLearningAssignmentGenerator _assignmentGenerator;
    private readonly IEmployeeStepLearningAssignmentService _employeeAssignmentService;
    private readonly IProcessVersionDiffService _versionDiffService;
    private readonly IProcessDocumentExtractionService _extractionService;
    private readonly HumanOS.Services.ProcessDocuments.ProcessEngramGenerationService _engramGenerationService;
    private readonly HumanOS.Services.ProcessDocuments.IProcessEngramUpdateArbiterService _updateArbiterService;
    private readonly IDbContextFactory<HumanOsDbContext>? _dbContextFactory;
    private readonly ILogger<ProcessDocumentFunction> _logger;

    public ProcessDocumentFunction(
        ProcessDocumentPipelineService pipeline,
        ProcessDocumentOrchestrator orchestrator,
        IProcessDocumentStorageService storageService,
        IWorkStepRequirementsAnalyzer stepAnalyzer,
        IStepBusinessRequirementsAnalyzer businessRequirementsAnalyzer,
        IProcessWideLearningRecommendationAnalyzer processWideAnalyzer,
        HumanOS.Agents.Studio.WebGroundingService webGrounding,
        HumanOS.Services.WebGroundingSearchService perplexitySearch,
        HumanOS.Services.ProcessDocuments.CourseOutlineService courseOutlineService,
        IEngramStudioClassCandidateFinder candidateFinder,
        IEngramStudioEngramSelector engramSelector,
        ILearningContentCoverageAnalyzer coverageAnalyzer,
        ILearningContentGapDraftGenerator draftGenerator,
        IStepLearningAssignmentGenerator assignmentGenerator,
        IEmployeeStepLearningAssignmentService employeeAssignmentService,
        IProcessVersionDiffService versionDiffService,
        IProcessDocumentExtractionService extractionService,
        HumanOS.Services.ProcessDocuments.ProcessEngramGenerationService engramGenerationService,
        HumanOS.Services.ProcessDocuments.IProcessEngramUpdateArbiterService updateArbiterService,
        IDbContextFactory<HumanOsDbContext>? dbContextFactory = null,
        ILogger<ProcessDocumentFunction>? logger = null)
    {
        _pipeline = pipeline;
        _orchestrator = orchestrator;
        _storageService = storageService;
        _stepAnalyzer = stepAnalyzer;
        _businessRequirementsAnalyzer = businessRequirementsAnalyzer;
        _processWideAnalyzer = processWideAnalyzer;
        _webGrounding = webGrounding;
        _perplexitySearch = perplexitySearch;
        _courseOutlineService = courseOutlineService;
        _candidateFinder = candidateFinder;
        _engramSelector = engramSelector;
        _coverageAnalyzer = coverageAnalyzer;
        _draftGenerator = draftGenerator;
        _assignmentGenerator = assignmentGenerator;
        _employeeAssignmentService = employeeAssignmentService;
        _versionDiffService = versionDiffService;
        _extractionService = extractionService;
        _engramGenerationService = engramGenerationService;
        _updateArbiterService = updateArbiterService;
        _dbContextFactory = dbContextFactory;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ProcessDocumentFunction>.Instance;
    }

    /// <summary>
    /// Resolves the organization/tenant id for a request. An explicit query-string value (the
    /// canonical internal tenant GUID the frontend bootstraps via auth, e.g. "organizationId" or
    /// "tenantId") ALWAYS takes priority over the raw X-Azure-TID header, because that header carries
    /// the Azure AD directory id, not our internal TenantId — the two are different GUID spaces and
    /// can legitimately differ. Resolving the header first previously caused write (upload) and read
    /// (structure fetch/list) calls to silently use different organization ids for the same request.
    /// </summary>
    private static string? ResolveOrganizationId(HttpRequestData request, System.Collections.Specialized.NameValueCollection query)
    {
        var orgId = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
        if (string.IsNullOrWhiteSpace(orgId) && request.Headers.TryGetValues("X-Azure-TID", out var tidVals))
        {
            orgId = tidVals.FirstOrDefault();
        }
        return orgId;
    }

    /// <summary>
    /// Resolves the authenticated user id for a request, preferring an explicit query-string value
    /// over the X-Azure-OID header for the same reason as <see cref="ResolveOrganizationId"/>.
    /// </summary>
    private static string? ResolveUserId(HttpRequestData request, System.Collections.Specialized.NameValueCollection query)
    {
        var userId = query["userId"] ?? query["user_id"];
        if (string.IsNullOrWhiteSpace(userId) && request.Headers.TryGetValues("X-Azure-OID", out var oidVals))
        {
            userId = oidVals.FirstOrDefault();
        }
        return userId;
    }

    [Function("UploadProcessDocument")]
    public async Task<HttpResponseData> RunUploadAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        // 1. Resolve authentication/identity: explicit query values take priority over headers.
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        // Determine request content type
        var contentTypeHeader = request.Headers.TryGetValues("Content-Type", out var ctVals)
            ? ctVals.FirstOrDefault() ?? string.Empty
            : string.Empty;

        byte[]? fileBytes = null;
        string? fileName = null;
        string? fileContentType = null;
        string? processName = query["processName"] ?? query["process_name"];
        string? processDescription = query["processDescription"] ?? query["process_description"];
        string documentType = query["documentType"] ?? query["document_type"] ?? "BusinessProcess";
        Guid? authorPersonId = null;
        Guid? departmentId = null;
        var isAsync = string.Equals(query["async"], "true", StringComparison.OrdinalIgnoreCase);

        // 2. Parse payload based on Content-Type
        if (contentTypeHeader.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            var multipart = await MultipartFormDataHelper.ParseAsync(request.Body, contentTypeHeader, cancellationToken);

            if (multipart.Fields.TryGetValue("user_id", out var formUserId) || multipart.Fields.TryGetValue("userId", out formUserId))
            {
                userId ??= formUserId;
            }
            if (multipart.Fields.TryGetValue("organization_id", out var formOrgId) || multipart.Fields.TryGetValue("organizationId", out formOrgId))
            {
                organizationId ??= formOrgId;
            }
            if (multipart.Fields.TryGetValue("process_name", out var formProcName) || multipart.Fields.TryGetValue("processName", out formProcName))
            {
                processName ??= formProcName;
            }
            if (multipart.Fields.TryGetValue("process_description", out var formProcDesc) || multipart.Fields.TryGetValue("processDescription", out formProcDesc))
            {
                processDescription ??= formProcDesc;
            }
            if (multipart.Fields.TryGetValue("document_type", out var formDocumentType) || multipart.Fields.TryGetValue("documentType", out formDocumentType))
            {
                documentType = formDocumentType;
            }
            if (multipart.Fields.TryGetValue("author_person_id", out var formAuthorId) || multipart.Fields.TryGetValue("authorPersonId", out formAuthorId))
            {
                if (!string.IsNullOrWhiteSpace(formAuthorId))
                {
                    if (!Guid.TryParse(formAuthorId, out var parsedAuthorId))
                    {
                        return await FunctionResponseFactory.ErrorResponseAsync(
                            request, HttpStatusCode.BadRequest, "InvalidAuthorId", "Invalid author_person_id format.", cancellationToken);
                    }

                    authorPersonId = parsedAuthorId;
                }
            }
            if (multipart.Fields.TryGetValue("department_id", out var formDeptId) || multipart.Fields.TryGetValue("departmentId", out formDeptId))
            {
                if (!string.IsNullOrWhiteSpace(formDeptId))
                {
                    if (!Guid.TryParse(formDeptId, out var parsedDeptId))
                    {
                        return await FunctionResponseFactory.ErrorResponseAsync(
                            request, HttpStatusCode.BadRequest, "InvalidDepartmentId", "Invalid department_id format.", cancellationToken);
                    }

                    departmentId = parsedDeptId;
                }
            }
            if (multipart.Fields.TryGetValue("is_async", out var formAsync) || multipart.Fields.TryGetValue("async", out formAsync))
            {
                isAsync = isAsync || string.Equals(formAsync, "true", StringComparison.OrdinalIgnoreCase);
            }

            var filePart = multipart.Files.FirstOrDefault();
            if (filePart != null)
            {
                fileBytes = filePart.Data;
                fileName = filePart.FileName;
                fileContentType = filePart.ContentType;
            }
        }
        else if (contentTypeHeader.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
        {
            ProcessDocumentUploadRequest? jsonRequest;
            try
            {
                jsonRequest = await JsonSerializer.DeserializeAsync<ProcessDocumentUploadRequest>(
                    request.Body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    cancellationToken);
            }
            catch (JsonException ex)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidJson", $"Request JSON is invalid: {ex.Message}", cancellationToken);
            }

            if (jsonRequest != null)
            {
                userId ??= jsonRequest.UserId;
                organizationId ??= jsonRequest.OrganizationId;
                processName ??= jsonRequest.ProcessName;
                processDescription ??= jsonRequest.ProcessDescription;
                documentType = jsonRequest.DocumentType ?? documentType;
                authorPersonId = jsonRequest.AuthorPersonId;
                departmentId = jsonRequest.DepartmentId;
                fileName = jsonRequest.FileName;
                fileContentType = jsonRequest.ContentType ?? "application/pdf";
                isAsync = isAsync || jsonRequest.IsAsync;

                if (!string.IsNullOrWhiteSpace(jsonRequest.ContentBase64))
                {
                    try
                    {
                        fileBytes = Convert.FromBase64String(jsonRequest.ContentBase64);
                    }
                    catch (FormatException)
                    {
                        return await FunctionResponseFactory.ErrorResponseAsync(
                            request, HttpStatusCode.BadRequest, "InvalidBase64", "The file content is not valid base64.", cancellationToken);
                    }
                }
            }
        }
        else if (contentTypeHeader.Contains("pdf", StringComparison.OrdinalIgnoreCase))
        {
            // Raw PDF stream in body
            using var ms = new MemoryStream();
            await request.Body.CopyToAsync(ms, cancellationToken);
            fileBytes = ms.ToArray();
            fileName = query["fileName"] ?? "document.pdf";
            fileContentType = "application/pdf";
        }

        // 3. Authenticate and Authorize validation
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or form parameters.",
                cancellationToken);
        }

        // 4. File existence validation
        if (fileBytes == null || fileBytes.Length == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.BadRequest,
                "MissingFile",
                "No PDF file was provided in the request.",
                cancellationToken);
        }

        // Validate mandatory process name
        if (string.IsNullOrWhiteSpace(processName))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.BadRequest,
                "ProcessNameRequired",
                "El nombre del proceso es obligatorio y debe ser único en la organización.",
                cancellationToken);
        }

        documentType = documentType.Trim();
        if (!string.Equals(documentType, "BusinessProcess", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(documentType, "Policy", StringComparison.OrdinalIgnoreCase))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentType",
                "document_type must be 'BusinessProcess' or 'Policy'.", cancellationToken);
        }

        documentType = string.Equals(documentType, "Policy", StringComparison.OrdinalIgnoreCase)
            ? "Policy"
            : "BusinessProcess";

        // Validate unique process name across the tenant
        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
                var tenantGuid = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    organizationId = tenantGuid.Value.ToString("D").ToLowerInvariant();
                    var trimmedName = processName.Trim();
                    var nameExists = await db.ProcessDocuments
                        .AnyAsync(p => p.TenantId == tenantGuid.Value && p.Title.ToLower() == trimmedName.ToLower(), cancellationToken);

                    if (nameExists)
                    {
                        return await FunctionResponseFactory.ErrorResponseAsync(
                            request,
                            HttpStatusCode.Conflict,
                            "DuplicateProcessName",
                            $"Ya existe un proceso registrado con el nombre '{trimmedName}'. El nombre del proceso debe ser único.",
                            cancellationToken);
                    }
                }
            }
            catch (Exception dbEx)
            {
                _logger.LogWarning(dbEx, "Failed to check process name uniqueness in RunUploadAsync");
            }
        }

        // 5. PDF validation & Size check
        try
        {
            ProcessDocumentPipelineService.ValidatePdf(fileBytes, fileName, fileContentType);
        }
        catch (ProcessDocumentValidationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, ex.ErrorCode, ex.Message, cancellationToken);
        }

        if (fileBytes.Length > _pipeline.MaxFileSizeBytes)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.BadRequest,
                "OversizedFile",
                $"File exceeds maximum permitted size of {_pipeline.MaxFileSizeBytes / (1024 * 1024)}MB.",
                cancellationToken);
        }

        // 6. Asynchronous execution mode if requested
        if (isAsync)
        {
            var asyncDocId = _orchestrator.StartAsync(
                fileBytes,
                fileName ?? "document.pdf",
                fileContentType,
                userId,
                organizationId,
                processName,
                processDescription,
                documentType,
                authorPersonId,
                departmentId);

            var asyncResponse = new ProcessDocumentUploadResponse
            {
                DocumentId = asyncDocId,
                FileName = fileName ?? "document.pdf",
                ProcessName = processName ?? string.Empty,
                Status = "accepted",
                StatusUrl = $"/api/process-documents/{asyncDocId}/status"
            };

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, asyncResponse, HttpStatusCode.Accepted, cancellationToken);
        }

        // 7. Synchronous execution
        try
        {
            var result = await _pipeline.ProcessAsync(
                fileBytes,
                fileName ?? "document.pdf",
                fileContentType,
                userId,
                organizationId,
                processName,
                processDescription,
                documentType,
                authorPersonId,
                departmentId,
                cancellationToken);

            _orchestrator.RegisterCompleted(result.DocumentId, result);

            return await FunctionResponseFactory.CreatedResponseAsync(
                request, result, cancellationToken);
        }
        catch (ProcessDocumentUnauthorizedException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", ex.Message, cancellationToken);
        }
        catch (ProcessDocumentValidationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, ex.ErrorCode, ex.Message, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            var code = ex.Message.StartsWith("Storage failure", StringComparison.OrdinalIgnoreCase)
                ? "StorageFailure"
                : "DocumentProcessingFailure";

            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, code, ex.Message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing process document");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "InternalError", ex.Message, cancellationToken);
        }
    }

    [Function("GetProcessDocumentStatus")]
    public async Task<HttpResponseData> RunStatusAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/status")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var status = _orchestrator.GetStatus(documentId);
        if (status == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No processing job found for document ID '{documentId}'.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, status, cancellationToken: cancellationToken);
    }

    [Function("GetProcessDocumentStructure")]
    public async Task<HttpResponseData> RunGetStructureAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        var orgId = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];

        if (string.IsNullOrWhiteSpace(orgId) && request.Headers.TryGetValues("X-Azure-TID", out var tidVals))
        {
            orgId = tidVals.FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(orgId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "OrganizationIdRequired", "organizationId is required.", cancellationToken);
        }

        var structured = await GetStructuredDocumentWithFallbackAsync(orgId, documentId, cancellationToken);
        if (structured == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"Structured extraction not found for document ID '{documentId}'.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, structured, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// "Mega reto" step 1: re-extract an updated source PDF for an ALREADY-approved process (edit mode)
    /// and AI-diff it against the current structure. Does NOT persist anything — the new structure and
    /// diff are returned directly to the caller so the user can review/toggle each change before calling
    /// <see cref="RunCompareNewVersionApplyAsync"/>. Never creates a new ProcessDocumentId.
    /// </summary>
    [Function("CompareProcessDocumentNewVersion")]
    public async Task<HttpResponseData> RunCompareNewVersionAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/new-version/compare")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        var contentTypeHeader = request.Headers.TryGetValues("Content-Type", out var ctVals)
            ? ctVals.FirstOrDefault() ?? string.Empty
            : string.Empty;

        byte[]? fileBytes = null;
        string? fileName = null;
        string? fileContentType = null;

        if (contentTypeHeader.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            var multipart = await MultipartFormDataHelper.ParseAsync(request.Body, contentTypeHeader, cancellationToken);
            if (multipart.Fields.TryGetValue("user_id", out var formUserId) || multipart.Fields.TryGetValue("userId", out formUserId))
            {
                userId ??= formUserId;
            }
            if (multipart.Fields.TryGetValue("organization_id", out var formOrgId) || multipart.Fields.TryGetValue("organizationId", out formOrgId))
            {
                organizationId ??= formOrgId;
            }

            var filePart = multipart.Files.FirstOrDefault();
            if (filePart != null)
            {
                fileBytes = filePart.Data;
                fileName = filePart.FileName;
                fileContentType = filePart.ContentType;
            }
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        if (fileBytes == null || fileBytes.Length == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFile", "No PDF file was provided in the request.", cancellationToken);
        }

        try
        {
            ProcessDocumentPipelineService.ValidatePdf(fileBytes, fileName, fileContentType);
        }
        catch (ProcessDocumentValidationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest, ex.ErrorCode, ex.Message, cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);

        var oldStructure = await GetStructuredDocumentWithFallbackAsync(canonicalOrgId, documentId, cancellationToken);
        if (oldStructure == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No existing process document found for ID '{documentId}'. A new version can only be compared against an already-saved process.", cancellationToken);
        }

        if (!_versionDiffService.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DiffServiceNotConfigured", "The process-version comparison AI service is not configured.", cancellationToken);
        }

        ProcessDocumentStructure newStructure;
        try
        {
            // Pure "preview" extraction: reuses the same two-phase extraction service used for brand-new
            // uploads, but keyed by the EXISTING documentId and never persisted to storage here — nothing
            // is saved/overwritten until the user reviews the diff and calls the Apply endpoint.
            var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "updated.pdf" : Path.GetFileName(fileName);
            var (_, structured) = await _extractionService.ExtractAndStructureAsync(
                fileBytes,
                safeFileName,
                documentId,
                oldStructure.ProcessName,
                oldStructure.ExecutiveSummary,
                sourceStoragePath: string.Empty,
                cancellationToken,
                canonicalOrgId);
            newStructure = structured;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to extract new-version structure for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ExtractionFailed", $"Failed to process the updated PDF: {ex.Message}", cancellationToken);
        }

        List<ProcessVersionStepChange> changes;
        try
        {
            changes = await _versionDiffService.CompareAsync(oldStructure, newStructure, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to compare process versions for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "CompareFailed", $"Failed to compare the updated PDF against the current process: {ex.Message}", cancellationToken);
        }

        var response = new ProcessVersionCompareResponse
        {
            DocumentId = documentId,
            NewStructure = newStructure,
            Changes = changes,
            AddedCount = changes.Count(c => c.Status == "added"),
            ModifiedCount = changes.Count(c => c.Status == "modified"),
            RemovedCount = changes.Count(c => c.Status == "removed"),
            UnchangedCount = changes.Count(c => c.Status == "unchanged"),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// "Mega reto" step 2: applies a reviewed new-version diff. The caller has already merged accepted
    /// changes into a final structure on the frontend (starting from NewStructure returned by Compare and
    /// re-applying OLD content for any rejected changes); this endpoint simply persists that merged
    /// structure over the current draft, bumps <see cref="HumanOS.Models.Processes.ProcessDocumentRecord.Version"/>,
    /// and flags the linked Capability (if any) as needing a course-content refresh. The user still has to
    /// proceed through the normal wizard steps and re-approve ("Approve & Save") for the change to reach SQL.
    /// </summary>
    [Function("ApplyProcessDocumentNewVersion")]
    public async Task<HttpResponseData> RunCompareNewVersionApplyAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/new-version/apply")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        ProcessVersionApplyRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ProcessVersionApplyRequest>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest, "InvalidJson", $"Request JSON is invalid: {ex.Message}", cancellationToken);
        }

        if (body == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest, "MissingBody", "Request body is required.", cancellationToken);
        }

        string? userId = ResolveUserId(request, query) ?? body.UserId;
        string? organizationId = ResolveOrganizationId(request, query) ?? body.OrganizationId;

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);

        var existing = await GetStructuredDocumentWithFallbackAsync(canonicalOrgId, documentId, cancellationToken);
        if (existing == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No existing process document found for ID '{documentId}'.", cancellationToken);
        }

        // Bump the version label (e.g. "1.0" -> "2.0"; non-numeric/unparsable values just get ".1" appended).
        string newVersionLabel = "2.0";
        string oldVersionLabel = "1.0";
        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                Guid? docGuid = Guid.TryParse(documentId, out var parsedDocId) ? parsedDocId : null;
                if (docGuid.HasValue)
                {
                    var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid.Value, cancellationToken);
                    if (record != null)
                    {
                        oldVersionLabel = record.Version ?? "1.0";
                        var parts = (record.Version ?? "1.0").Split('.');
                        if (parts.Length > 0 && double.TryParse(record.Version, out var currentVersionNumber))
                        {
                            newVersionLabel = (Math.Floor(currentVersionNumber) + 1).ToString("0.0");
                        }
                        else
                        {
                            newVersionLabel = $"{record.Version}.1";
                        }
                        record.Version = newVersionLabel;
                        record.UpdatedDate = DateTime.UtcNow;

                        if (record.CapabilitySkillId.HasValue)
                        {
                            var skill = await db.Skills.FirstOrDefaultAsync(s => s.SkillId == record.CapabilitySkillId.Value, cancellationToken);
                            if (skill != null)
                            {
                                skill.NeedsCourseRefresh = true;
                                skill.UpdatedDate = DateTime.UtcNow;
                            }
                        }

                        await db.SaveChangesAsync(cancellationToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to bump Version/flag NeedsCourseRefresh for document {DocumentId}", documentId);
            }
        }

        // The compare/preview step re-extracts the new PDF with its own fileName and an empty
        // sourceStoragePath (nothing is persisted at compare time), so the AI's "new structure" used as
        // the merge base carries that preview metadata in SourceFile. Unless the caller is actually
        // uploading new PDF bytes here, keep pointing at the real original PDF blob/fileName so the
        // "Archivo fuente original" reference and download link aren't silently corrupted by a no-op preview.
        if (string.IsNullOrWhiteSpace(body.SourceContentBase64) && existing.SourceFile != null)
        {
            body.MergedStructure.SourceFile = existing.SourceFile;
        }

        // The new version's Phase A re-extraction is a fresh, independent LLM call against the NEW PDF —
        // it does not know about the previous version's own header metadata, so if the LLM doesn't re-find
        // one of these fields this time (non-determinism, a slightly reformatted header, etc.) it comes
        // back empty and would otherwise silently blank out the Step 2 "Process Summary" view even though
        // nothing about this process-level info actually changed. Keep the OLD value for any field the
        // new extraction left empty; a real edit to the new PDF's header will still come through fine.
        var ms = body.MergedStructure;
        if (string.IsNullOrWhiteSpace(ms.Purpose)) ms.Purpose = existing.Purpose;
        if (string.IsNullOrWhiteSpace(ms.ProcessOwner)) ms.ProcessOwner = existing.ProcessOwner;
        if (string.IsNullOrWhiteSpace(ms.Trigger)) ms.Trigger = existing.Trigger;
        if (string.IsNullOrWhiteSpace(ms.Scope)) ms.Scope = existing.Scope;
        if (string.IsNullOrWhiteSpace(ms.FinalOutput)) ms.FinalOutput = existing.FinalOutput;
        if (ms.ParticipatingRoles.Count == 0) ms.ParticipatingRoles = existing.ParticipatingRoles;
        if (ms.SystemsUsed.Count == 0) ms.SystemsUsed = existing.SystemsUsed;
        if (ms.Inputs.Count == 0) ms.Inputs = existing.Inputs;
        if (ms.ApplicablePolicies.Count == 0) ms.ApplicablePolicies = existing.ApplicablePolicies;
        ms.DocumentType = existing.DocumentType;
        ms.AuthorPersonId = existing.AuthorPersonId;
        ms.DepartmentId = existing.DepartmentId;
        ms.CreatedAtUtc = existing.CreatedAtUtc;

        // Quantify this version's change log entry (for the Step 2 "diario de cambios") from the
        // accepted step-level changes the user reviewed in the compare modal.
        var acceptedChanges = (body.Changes ?? []).Where(c => c.Accepted).ToList();
        var (linesAdded, linesRemoved) = ComputeLineDiffCounts(acceptedChanges);
        body.MergedStructure.UploadedAtUtc = DateTime.UtcNow;
        body.MergedStructure.UploadedBy = userId;
        body.MergedStructure.LastVersionChangeSummary = new ProcessVersionChangeSummary
        {
            FromVersion = oldVersionLabel,
            ToVersion = newVersionLabel,
            AppliedAtUtc = DateTime.UtcNow,
            AddedCount = acceptedChanges.Count(c => c.Status == "added"),
            ModifiedCount = acceptedChanges.Count(c => c.Status == "modified"),
            RemovedCount = acceptedChanges.Count(c => c.Status == "removed"),
            UnchangedCount = acceptedChanges.Count(c => c.Status == "unchanged"),
            LinesAdded = linesAdded,
            LinesRemoved = linesRemoved,
        };

        // Persist the merged structure over the current draft (same deterministic path as the original
        // extraction) — this is what wizard steps 2-5 will read/display/re-approve from now on.
        // Never discard history: archive the CURRENT (pre-apply) structure first, under its own version
        // label, so every version ever applied stays retrievable via the version-history endpoints below.
        string? archivedBlobName = null;
        string? archivedDiffBlobName = null;
        try
        {
            archivedBlobName = await _storageService.ArchiveStructuredVersionAsync(canonicalOrgId, documentId, oldVersionLabel, existing, cancellationToken);
            archivedDiffBlobName = await _storageService.SaveVersionDiffAsync(canonicalOrgId, documentId, oldVersionLabel, newVersionLabel, body.Changes ?? [], cancellationToken);
            // Keep the pre-apply original PDF downloadable forever under its own version label, before it
            // gets overwritten below by any newly-uploaded PDF bytes.
            await _storageService.ArchiveSourcePdfAsync(canonicalOrgId, documentId, oldVersionLabel, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to archive previous structure/diff before applying new version for document {DocumentId}", documentId);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(body.SourceContentBase64))
            {
                // The compare/preview step never persisted anything, so body.MergedStructure.SourceFile is
                // still empty/bogus at this point. Upload the new bytes and point SourceFile at the real
                // blob path the upload actually wrote to — otherwise the live "PDF original" link 404s
                // (SourcePdfNotFound) even though the bytes were saved successfully. The old PDF was
                // already archived above (under oldVersionLabel) before this overwrites the live blob.
                var pdfBytes = Convert.FromBase64String(body.SourceContentBase64);
                using var pdfStream = new MemoryStream(pdfBytes);
                var safeFileName = string.IsNullOrWhiteSpace(body.SourceFileName) ? "updated.pdf" : Path.GetFileName(body.SourceFileName);
                var newStoragePath = await _storageService.UploadSourcePdfAsync(canonicalOrgId, documentId, safeFileName, pdfStream, cancellationToken);
                body.MergedStructure.SourceFile = new SourceFileInfo
                {
                    FileName = safeFileName,
                    ContentType = "application/pdf",
                    StoragePath = newStoragePath
                };
            }

            await _storageService.SaveStructuredResultAsync(canonicalOrgId, documentId, body.MergedStructure, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to persist merged new-version structure for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ApplyFailed", $"Failed to save the merged new version: {ex.Message}", cancellationToken);
        }

        // NOTE: the "enriched" PDF is no longer generated. Studio course generation is now a manual step
        // (the user uploads the original source PDF directly into Studio's own ingestion), so Enterprise
        // only needs to extract Skills/Capabilities from the original content — no second PDF is produced.

        // Flag the affected Studio engrams (sections) as stale so they can be reviewed/regenerated so they can be reviewed/regenerated
        // selectively, instead of silently going out of sync with the just-applied new version. Only
        // chapters touched by an accepted, non-"unchanged" step change are marked; chapter_id was
        // already stabilized by title on the frontend (buildMergedStructure), so this lookup survives
        // re-extraction. Any brand-new chapters are also added to the Studio course if one exists.
        int staleSectionsCount = 0;
        if (_dbContextFactory != null)
        {
            try
            {
                Guid? docGuid = Guid.TryParse(documentId, out var parsedDocId2) ? parsedDocId2 : null;
                if (docGuid.HasValue)
                {
                    await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                    var record = await db.ProcessDocuments.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid.Value, cancellationToken);
                    if (record?.StudioDocumentId != null)
                    {
                        var changedTitles = (body.Changes ?? [])
                            .Where(c => c.Accepted && c.Status != "unchanged")
                            .Select(c => c.ChapterTitle)
                            .Where(t => !string.IsNullOrWhiteSpace(t))
                            .ToHashSet();
                        var changedChapterIds = body.MergedStructure.Chapters
                            .Where(c => changedTitles.Contains(c.Title))
                            .Select(c => c.ChapterId)
                            .Where(id => !string.IsNullOrWhiteSpace(id))
                            .ToList();

                        staleSectionsCount = await _engramGenerationService.MarkStaleAsync(
                            record.StudioDocumentId.Value, changedChapterIds, cancellationToken);

                        await _engramGenerationService.AddMissingChaptersAsync(
                            docGuid.Value, record.StudioDocumentId.Value, record.TenantId,
                            body.MergedStructure, "es", cancellationToken, record.Version);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to mark stale Studio engrams after applying new version for document {DocumentId}", documentId);
            }
        }

        var response = new ProcessVersionApplyResponse
        {
            DocumentId = documentId,
            NewVersion = newVersionLabel,
            ArchivedPreviousVersionBlobName = archivedBlobName,
            ArchivedDiffBlobName = archivedDiffBlobName,
            StaleEngramSectionsCount = staleSectionsCount,
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }

    /// <summary>Explicit "Generar curso en Studio" button. First call creates a brand-new Studio
    /// course (one engram per process chapter) and persists its id onto ProcessDocument.StudioDocumentId;
    /// if a course already exists for this process, this instead just adds sections for any chapters
    /// not yet linked (no-op if there are none).</summary>
    [Function("GenerateProcessStudioCourse")]
    public async Task<HttpResponseData> RunGenerateProcessStudioCourseAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/generate")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "NoDbContext", "Database is not configured.", cancellationToken);
        }
        if (!Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var structure = await GetStructuredDocumentWithFallbackAsync(canonicalOrgId, documentId, cancellationToken);
        if (structure == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No structure found for document '{documentId}'.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No process document record found for '{documentId}'.", cancellationToken);
        }

        // "Regenerar curso completo desde PDF nuevo" (2026-12-03): the alternative to the Engram-by-
        // Engram gap-restructure/process-update review flows — instead of mapping existing Engrams to
        // what changed, this throws away the mapping entirely and builds a brand-new Studio course
        // from scratch out of the CURRENT process structure. Costlier (reprocesses everything, not just
        // what changed) but the only safe option when the process changed too deeply for an Engram-to-
        // Engram diff to make sense. The previous course is left untouched in storage (nothing is
        // deleted) — only ProcessDocument.StudioDocumentId is repointed to the new one.
        var forceFullRegen = string.Equals(query["forceFullRegen"], "true", StringComparison.OrdinalIgnoreCase);

        // Course text language (2026-12-04): previously hardcoded to "es" regardless of the source
        // process document's actual language, silently generating Spanish text even for an
        // English-authored process — the reviewer now picks the language explicitly in the UI
        // before generating.
        var requestedLanguageCode = query["languageCode"];
        var languageCode = string.IsNullOrWhiteSpace(requestedLanguageCode) ? "es" : requestedLanguageCode!;

        try
        {
            if (record.StudioDocumentId.HasValue && !forceFullRegen)
            {
                await _engramGenerationService.AddMissingChaptersAsync(
                    docGuid, record.StudioDocumentId.Value, record.TenantId, structure, languageCode, cancellationToken, record.Version);
                record.StudioCourseGeneratedFromVersion = record.Version;
                record.UpdatedDate = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                var studioDocumentId = await _engramGenerationService.GenerateAsync(
                    docGuid, record.TenantId, structure.DocumentTitle, structure, languageCode, cancellationToken, record.Version);
                record.StudioDocumentId = studioDocumentId;
                record.StudioCourseGeneratedFromVersion = record.Version;
                record.UpdatedDate = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to generate/update Studio course for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "GenerateFailed", $"Failed to generate the Studio course: {ex.Message}", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { studioDocumentId = record.StudioDocumentId }, cancellationToken: cancellationToken);
    }

    /// <summary>Returns the current Studio-linkage status for a process document: whether a course has
    /// been generated yet, how many of its engrams are flagged stale after an applied new version,
    /// how many are still pending pedagogy generation, and which process version the course was last
    /// generated from vs. the process's current version (2026-11-17: pendingCount/isComplete/version
    /// fields added so Enterprise can show "course finished" vs "still generating" vs "outdated").</summary>
    [Function("GetProcessStudioCourseStatus")]
    public async Task<HttpResponseData> RunGetProcessStudioCourseStatusAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/status")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new
                {
                    studioDocumentId = (Guid?)null,
                    staleCount = 0,
                    pendingCount = 0,
                    totalEngrams = 0,
                    isComplete = false,
                    currentVersion = (string?)null,
                    generatedFromVersion = (string?)null,
                    isOutdated = false,
                    lastVersionUpdatedAtUtc = (DateTime?)null,
                    lastVersionUpdatedBy = (string?)null,
                },
                cancellationToken: cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        ProcessDocumentStructure? storedStructure = null;
        string? lastVersionUpdatedBy = null;
        DateTime? lastVersionUpdatedAtUtc = record?.UpdatedDate;

        if (record != null)
        {
            try
            {
                storedStructure = await GetStructuredDocumentWithFallbackAsync(
                    record.TenantId.ToString("D"), documentId, cancellationToken);
                if (storedStructure?.UploadedAtUtc.HasValue == true)
                {
                    lastVersionUpdatedAtUtc = storedStructure.UploadedAtUtc;
                }

                lastVersionUpdatedBy = storedStructure?.UploadedBy;
                if (!string.IsNullOrWhiteSpace(lastVersionUpdatedBy))
                {
                    var updatedByPerson = await db.People.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.AzureOid == lastVersionUpdatedBy && p.TenantId == record.TenantId, cancellationToken);
                    if (updatedByPerson?.Email != null)
                    {
                        var profile = await db.PersonProfiles.AsNoTracking()
                            .FirstOrDefaultAsync(p => p.PersonId == updatedByPerson.PersonId, cancellationToken);
                        lastVersionUpdatedBy = !string.IsNullOrWhiteSpace(profile?.DisplayName)
                            ? profile.DisplayName
                            : updatedByPerson.Email;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to load latest-version author metadata for process document {DocumentId}", documentId);
            }
        }

        // Courses created through Studio's own "New Structured Learning" wizard (the older flow,
        // reached via the "Generar curso"/studio-launch link) never went through
        // RunGenerateProcessStudioCourseAsync, so ProcessDocumentRecord.StudioDocumentId was never
        // set even though a course clearly exists for this process. Backfill it once by matching
        // the linked capability Skill's name against StructuredLearningDocument.DocumentName/
        // TargetSkill — the same fuzzy match SkillService already uses to show "Español"/"Recreate
        // course" links (2026-11-17), so this status stops looking empty for every pre-existing course.
        if (record != null && record.StudioDocumentId == null)
        {
            var linkedSkill = await db.Skills.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SourceProcessDocumentId == docGuid, cancellationToken);
            if (linkedSkill != null)
            {
                static string Normalize(string? value) => string.IsNullOrWhiteSpace(value)
                    ? string.Empty
                    : System.Text.RegularExpressions.Regex.Replace(value.Trim(), @"\s+", " ");

                var skillNameNorm = Normalize(linkedSkill.Name);
                var matchedDoc = await db.StructuredLearningDocuments.AsNoTracking()
                    .Where(d => d.TenantId == record.TenantId)
                    .Select(d => new { d.StructuredLearningDocumentId, d.DocumentName, d.TargetSkill })
                    .ToListAsync(cancellationToken);
                var match = matchedDoc.FirstOrDefault(d =>
                    (d.TargetSkill != null && string.Equals(Normalize(d.TargetSkill), skillNameNorm, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(Normalize(d.DocumentName), skillNameNorm, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    record.StudioDocumentId = match.StructuredLearningDocumentId;
                    record.UpdatedDate = DateTime.UtcNow;
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
        }

        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new
                {
                    studioDocumentId = (Guid?)null,
                    staleCount = 0,
                    pendingCount = 0,
                    totalEngrams = 0,
                    isComplete = false,
                    currentVersion = record?.Version,
                    generatedFromVersion = (string?)null,
                    isOutdated = false,
                    lastVersionUpdatedAtUtc,
                    lastVersionUpdatedBy,
                },
                cancellationToken: cancellationToken);
        }

        var totalEngrams = await db.StructuredLearningDocumentSections.AsNoTracking()
            .CountAsync(s => s.StructuredLearningDocumentId == record.StudioDocumentId.Value, cancellationToken);
        // IsStaleAfterProcessUpdate alone isn't reliable here: the Fase 1 review flow
        // (RunMarkProcessEngramSectionsStaleAsync) re-flags a section as stale every time the
        // reviewer opens the "Actualizar curso" preview, even for a section whose content was
        // ALREADY regenerated for the current process version — the flag is really "needs another
        // look", not "content is behind". The one field that's only ever written together with
        // clearing the stale flag (RegenerateStaleSectionsAsync / ApplyFase1SectionUpdatesAsync) is
        // SourceProcessVersionApplied, so a section genuinely counts as stale only when its content
        // hasn't actually been regenerated for the process's current version yet.
        var staleCount = await db.StructuredLearningDocumentSections.AsNoTracking()
            .CountAsync(s => s.StructuredLearningDocumentId == record.StudioDocumentId.Value
                && s.IsStaleAfterProcessUpdate
                && s.SourceProcessVersionApplied != record.Version, cancellationToken);
        var pendingCount = await db.StructuredLearningDocumentSections.AsNoTracking()
            .CountAsync(s => s.StructuredLearningDocumentId == record.StudioDocumentId.Value
                && s.PedagogyStatus != StructuredLearningPedagogyStatus.Completed, cancellationToken);
        var isComplete = totalEngrams > 0 && pendingCount == 0 && staleCount == 0;
        var isOutdated = staleCount > 0
            || (record.StudioCourseGeneratedFromVersion != null && record.StudioCourseGeneratedFromVersion != record.Version);

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new
            {
                studioDocumentId = record.StudioDocumentId,
                staleCount,
                pendingCount,
                totalEngrams,
                isComplete,
                currentVersion = record.Version,
                generatedFromVersion = record.StudioCourseGeneratedFromVersion,
                isOutdated,
                lastVersionUpdatedAtUtc,
                lastVersionUpdatedBy,
            },
            cancellationToken: cancellationToken);
    }

    /// <summary>Shared timeline-inference logic used by both the version-timeline and
    /// update-impact endpoints: builds the chronological version list and figures out (a) which
    /// version was active when the course was created (inferred from CreatedDate vs archived
    /// ArchivedAtUtc timestamps when not explicitly known) and (b) which version the course content
    /// currently reflects (StudioCourseGeneratedFromVersion when known, else same as the creation
    /// version — never falls back to "current version", which would wrongly hide a real gap).</summary>
    private async Task<(List<(string VersionLabel, DateTimeOffset? ArchivedAtUtc)> Timeline, int CreationIndex, int BuiltIndex, DateTime? CourseCreatedAtUtc)>
        BuildCourseVersionTimelineAsync(
            HumanOS.Models.Processes.ProcessDocumentRecord record,
            string canonicalOrgId,
            string documentId,
            HumanOsDbContext db,
            CancellationToken cancellationToken)
    {
        DateTime? courseCreatedAtUtc = null;
        if (record.StudioDocumentId != null)
        {
            courseCreatedAtUtc = await db.StructuredLearningDocuments.AsNoTracking()
                .Where(d => d.StructuredLearningDocumentId == record.StudioDocumentId.Value)
                .Select(d => (DateTime?)d.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var archivedVersions = await _storageService.ListArchivedVersionsAsync(canonicalOrgId, documentId, cancellationToken);

        var timeline = archivedVersions
            .OrderBy(v => v.ArchivedAtUtc)
            .Select(v => (VersionLabel: v.VersionLabel, ArchivedAtUtc: (DateTimeOffset?)v.ArchivedAtUtc))
            .ToList();
        timeline.Add((VersionLabel: record.Version ?? "1.0", ArchivedAtUtc: (DateTimeOffset?)null));

        int creationIndex = 0;
        if (courseCreatedAtUtc.HasValue)
        {
            var createdAtOffset = new DateTimeOffset(DateTime.SpecifyKind(courseCreatedAtUtc.Value, DateTimeKind.Utc));
            for (var i = 0; i < timeline.Count; i++)
            {
                if (timeline[i].ArchivedAtUtc.HasValue && timeline[i].ArchivedAtUtc.Value <= createdAtOffset)
                {
                    creationIndex = i;
                }
            }
        }

        var builtFromLabel = record.StudioCourseGeneratedFromVersion;
        int builtIndex = creationIndex;
        if (!string.IsNullOrWhiteSpace(builtFromLabel))
        {
            var match = timeline.FindIndex(v => string.Equals(v.VersionLabel, builtFromLabel, StringComparison.OrdinalIgnoreCase));
            if (match >= 0)
            {
                builtIndex = match;
            }
        }

        return (timeline, creationIndex, builtIndex, courseCreatedAtUtc);
    }

    /// <summary>Normalizes a chapter/step title for fuzzy matching between
    /// <c>ProcessVersionStepChange</c>'s plain titles (e.g. "Begin Core Orientation") and
    /// <c>StructuredLearningDocumentSection</c>'s prefixed titles (e.g. "Step 4. Begin Core
    /// Orientation", "1. Commercial Employee Onboarding Process"). Strips an optional leading "Step"
    /// word plus "N. "/"N) " numbering prefix, trims, and lowercases.</summary>
    private static string NormalizeChapterTitle(string title)
    {
        var trimmed = title.Trim();
        var match = System.Text.RegularExpressions.Regex.Match(
            trimmed, @"^(?:step\s+)?\d+[\.\):]\s*(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return (match.Success ? match.Groups[1].Value : trimmed).Trim().ToLowerInvariant();
    }

    /// <summary>Builds the full "old vs new" version timeline for a process document's Studio course:
    /// one row per process version from the course's creation version through the current version,
    /// each flagged as the creation version, already-incorporated ("ya actualizado"), or a gap ("no
    /// actualizado"). The creation version is inferred by comparing the course's CreatedDate against
    /// the archived versions' ArchivedAtUtc timestamps (legacy courses have no stored
    /// StudioCourseGeneratedFromVersion), and the "built from" version is
    /// StudioCourseGeneratedFromVersion when known, else the same as the creation version (assumes the
    /// course was never regenerated). 2026-11-18: added to answer "qué versión usó el curso y qué
    /// cambió desde entonces".</summary>
    [Function("GetProcessStudioCourseVersionTimeline")]
    public async Task<HttpResponseData> RunGetProcessStudioCourseVersionTimelineAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/version-timeline")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", "Process document not found.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var (timeline, creationIndex, builtIndex, courseCreatedAtUtc) =
            await BuildCourseVersionTimelineAsync(record, canonicalOrgId, documentId, db, cancellationToken);

        var versionRows = timeline.Select((v, i) => new
        {
            versionLabel = v.VersionLabel,
            archivedAtUtc = v.ArchivedAtUtc,
            isCreationVersion = i == creationIndex,
            isIncorporated = i <= builtIndex,
            isGap = i > builtIndex,
            // The live/current version was never archived (only versions that got SUPERSEDED get an
            // archived-source-pdf blob), so it has no per-version source-pdf — use the "enriched-pdf"
            // endpoint instead, which always serves whatever is the current live PDF.
            sourcePdfUrl = v.ArchivedAtUtc.HasValue
                ? $"/api/process-documents/{documentId}/versions/{Uri.EscapeDataString(v.VersionLabel)}/source-pdf"
                : $"/api/process-documents/{documentId}/enriched-pdf",
        }).ToList();

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new
            {
                studioDocumentId = record.StudioDocumentId,
                courseCreatedAtUtc,
                creationVersion = timeline[creationIndex].VersionLabel,
                builtFromVersion = timeline[builtIndex].VersionLabel,
                currentVersion = record.Version,
                versions = versionRows,
            },
            cancellationToken: cancellationToken);
    }

    /// <summary>The "mega challenge" view: for a Studio course whose process has moved on since it was
    /// built (gap detected), this returns everything a reviewer needs on one screen — the old vs new
    /// process version, every step-level change between them (git-style added/removed/modified, reusing
    /// the same diff records already archived when each new version was applied), and exactly which
    /// Engrams (course sections) are affected and need regenerating. This is read-only; the actual
    /// update is still done via <see cref="RunRegenerateStaleProcessEngramsAsync"/> (2026-11-18).</summary>
    [Function("GetProcessEngramUpdateImpact")]
    public async Task<HttpResponseData> RunGetProcessEngramUpdateImpactAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/update-impact")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new
                {
                    oldVersion = (string?)null,
                    newVersion = record?.Version,
                    changes = Array.Empty<ProcessVersionStepChange>(),
                    affectedEngrams = Array.Empty<object>(),
                    staleCount = 0,
                    totalEngrams = 0,
                },
                cancellationToken: cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var (timeline, _, builtIndex, _) = await BuildCourseVersionTimelineAsync(record, canonicalOrgId, documentId, db, cancellationToken);
        var builtFromVersion = timeline[builtIndex].VersionLabel;
        var currentVersion = record.Version ?? "1.0";

        var allDiffs = await _storageService.ListVersionDiffsAsync(canonicalOrgId, documentId, cancellationToken);

        // Walk the from->to chain starting at builtFromVersion, collecting every step-level change
        // along the way, so a course that's several versions behind shows the FULL accumulated diff,
        // not just the single most recent apply.
        var relevantChanges = new List<ProcessVersionStepChange>();
        var cursor = builtFromVersion;
        var guard = 0;
        while (guard++ < 200)
        {
            var next = allDiffs.FirstOrDefault(d => string.Equals(d.FromVersion, cursor, StringComparison.OrdinalIgnoreCase));
            if (next == null) break;
            relevantChanges.AddRange(next.Changes.Where(c => c.Status != "unchanged"));
            cursor = next.ToVersion;
            if (string.Equals(cursor, currentVersion, StringComparison.OrdinalIgnoreCase)) break;
        }

        var sections = await db.StructuredLearningDocumentSections.AsNoTracking()
            .Where(s => s.StructuredLearningDocumentId == record.StudioDocumentId.Value)
            .OrderBy(s => s.SortOrder)
            .Select(s => new
            {
                s.StructuredLearningDocumentSectionId,
                s.ChapterTitle,
                s.SubchapterTitle,
                s.Capability,
                s.IsStaleAfterProcessUpdate,
                s.PedagogyStatus,
            })
            .ToListAsync(cancellationToken);

        // Besides whatever is already flagged IsStaleAfterProcessUpdate (the normal path, set when a
        // new version is applied WHILE the course is already linked), also catch sections affected by
        // the accumulated diff — this covers legacy courses whose StudioDocumentId link was only
        // backfilled AFTER the version changed, so the apply-time MarkStaleAsync never had a chance to
        // flag them even though the content is just as out of date.
        //
        // Match at STEP granularity first (OldStepName/NewStepName vs SubchapterTitle, e.g. "Step 4.
        // Begin Core Orientation") so only the Engram(s) for the step that actually changed get
        // flagged — not every Engram under the same chapter. Only fall back to chapter-wide matching
        // for a change that has no step name at all (a true chapter-level change).
        var changedStepNames = relevantChanges
            .SelectMany(c => new[] { c.OldStepName, c.NewStepName })
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => NormalizeChapterTitle(t!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var chapterWideChangeTitles = relevantChanges
            .Where(c => string.IsNullOrWhiteSpace(c.OldStepName) && string.IsNullOrWhiteSpace(c.NewStepName))
            .Select(c => c.ChapterTitle)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(NormalizeChapterTitle)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missedSectionIds = sections
            .Where(s => !s.IsStaleAfterProcessUpdate && (
                (s.SubchapterTitle != null && changedStepNames.Contains(NormalizeChapterTitle(s.SubchapterTitle)))
                || (s.ChapterTitle != null && chapterWideChangeTitles.Contains(NormalizeChapterTitle(s.ChapterTitle)))))
            .Select(s => s.StructuredLearningDocumentSectionId)
            .ToList();
        if (missedSectionIds.Count > 0)
        {
            // Self-heal: persist the flag now so RegenerateStaleProcessEngrams (which only looks at
            // IsStaleAfterProcessUpdate) actually picks these sections up when the reviewer clicks
            // "Actualizar estos engrams", instead of silently skipping them.
            var toFlag = await db.StructuredLearningDocumentSections
                .Where(s => missedSectionIds.Contains(s.StructuredLearningDocumentSectionId))
                .ToListAsync(cancellationToken);
            foreach (var s in toFlag)
            {
                s.IsStaleAfterProcessUpdate = true;
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        var affectedEngrams = sections
            .Where(s => s.IsStaleAfterProcessUpdate || missedSectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .Select(s => new
            {
                sectionId = s.StructuredLearningDocumentSectionId,
                chapterTitle = s.ChapterTitle,
                // Every Engram under a chapter shares the same ChapterTitle, so show the
                // subchapter/capability instead — otherwise the reviewer sees the same label
                // repeated for every single affected Engram and can't tell them apart.
                subchapterTitle = s.SubchapterTitle,
                capability = s.Capability,
                pedagogyStatus = s.PedagogyStatus.ToString(),
            })
            .ToList();

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new
            {
                oldVersion = builtFromVersion,
                newVersion = currentVersion,
                changes = relevantChanges,
                affectedEngrams,
                staleCount = affectedEngrams.Count,
                totalEngrams = sections.Count,
            },
            cancellationToken: cancellationToken);
    }

    // Heuristic similarity cutoffs for the vector-based update-impact comparison (Fase 1, 2026-11-18):
    // above UnchangedSimilarityThreshold the content is considered effectively the same Engram;
    // between the two thresholds it's the SAME unit of content but meaningfully reworded/changed
    // ("modified"); below ModifiedSimilarityThreshold there's no real match at all.
    private const double UnchangedSimilarityThreshold = 0.97;
    private const double ModifiedSimilarityThreshold = 0.80;

    private static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length == 0 || b.Length == 0 || a.Length != b.Length) return 0;
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        if (normA == 0 || normB == 0) return 0;
        return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    private static readonly System.Text.RegularExpressions.Regex StepNumberRegex =
        new(@"^\s*(?:step\s+)?(\d+)\s*[.:)]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Extracts the leading step number from a title like "Step 4. Begin Core Orientation" or
    /// "4. Begin Core Orientation" (candidate titles built by <see cref="ProcessEngramGenerationService.BuildCandidateExtractionAsync"/>
    /// don't always carry the "Step " word, so both forms are accepted). Returns null when the title
    /// doesn't start with a recognizable step number (e.g. chapter-level titles/candidates).</summary>
    private static int? ParseStepNumber(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        var match = StepNumberRegex.Match(title);
        return match.Success && int.TryParse(match.Groups[1].Value, out var n) ? n : null;
    }

    /// <summary>Projects <see cref="ProcessStepImage"/> (snake_case JSON properties, meant for the
    /// process-structure contract) into the plain camelCase shape the rest of this endpoint's response
    /// already uses, so the frontend's generic camelCase-&gt;PascalCase DTO conversion keeps working.</summary>
    private static List<object> ProjectStepImages(IReadOnlyList<ProcessStepImage> images) =>
        images.Select(img => (object)new { sourcePage = img.SourcePage, contentType = img.ContentType, dataUrl = img.DataUrl }).ToList();

    /// <summary>"Mega challenge" step 1 (2026-11-18): instead of diffing process-version TEXT against
    /// Engram titles (fragile — breaks the moment a step gets renamed), this re-runs the exact same
    /// text-building + embedding pipeline that originally created every process-sourced Engram (see
    /// <see cref="ProcessEngramGenerationService.BuildCandidateExtractionAsync"/>) against the CURRENT
    /// process structure, then vector-compares every resulting candidate against every existing
    /// course section's ALREADY-STORED embedding. This is read-only — a preview the reviewer confirms
    /// before anything is written (that "apply" step is a separate, later endpoint).</summary>
    [Function("GetProcessEngramUpdateImpactV2")]
    public async Task<HttpResponseData> RunGetProcessEngramUpdateImpactV2Async(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/update-impact-v2")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var (timeline, _, builtIndex, _) = await BuildCourseVersionTimelineAsync(record, canonicalOrgId, documentId, db, cancellationToken);
        var builtFromVersion = timeline[builtIndex].VersionLabel;
        var currentVersion = record.Version ?? "1.0";

        var structure = await GetStructuredDocumentWithFallbackAsync(canonicalOrgId, documentId, cancellationToken);
        if (structure == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "StructureNotFound", $"No structure found for document '{documentId}'.", cancellationToken);
        }

        var candidates = await _engramGenerationService.BuildCandidateExtractionAsync(structure, cancellationToken);

        var sections = await db.StructuredLearningDocumentSections.AsNoTracking()
            .Where(s => s.StructuredLearningDocumentId == record.StudioDocumentId.Value)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        // Sections the reviewer already flagged as wrong, forcing a fresh LLM recheck regardless of
        // what the rule/vector layers decide (the human-in-the-loop "worst case" escalation).
        var forceLlmSectionIds = (query["forceLlmSectionIds"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Layer 2 (vector): for every section, find its single best-matching candidate by cosine
        // similarity — the real like-for-like comparison, since both sides are embedded the exact
        // same way.
        var bestCandidateIndexPerSection = new int?[sections.Count];
        var bestScorePerSection = new double[sections.Count];
        for (var i = 0; i < sections.Count; i++)
        {
            var sectionEmbedding = sections[i].Embedding.Memory.IsEmpty ? null : sections[i].Embedding.Memory.ToArray();
            var bestScore = 0.0;
            int? bestIndex = null;
            if (sectionEmbedding != null)
            {
                for (var c = 0; c < candidates.Count; c++)
                {
                    var score = CosineSimilarity(sectionEmbedding, candidates[c].Embedding);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIndex = c;
                    }
                }
            }
            bestCandidateIndexPerSection[i] = bestIndex;
            bestScorePerSection[i] = bestScore;
        }

        // Layer 1 (title): a section is a confident title match with its best-vector candidate when
        // their normalized step/chapter titles agree — cheap, deterministic identity signal.
        bool TitleMatches(int sectionIndex, int candidateIndex)
        {
            var sectionTitle = sections[sectionIndex].SubchapterTitle ?? sections[sectionIndex].ChapterTitle;
            if (string.IsNullOrWhiteSpace(sectionTitle)) return false;
            return string.Equals(
                NormalizeChapterTitle(sectionTitle),
                NormalizeChapterTitle(candidates[candidateIndex].Title),
                StringComparison.OrdinalIgnoreCase);
        }

        // Layer 0 (step number — authoritative, 2026-11-18): the business rule the reviewer asked for
        // is that two steps occupying the SAME numbered slot (e.g. "Step 4." in both the old course and
        // the re-extracted current process) are always the SAME evolving unit of work, even when the
        // title and content changed completely — never "removed" + a separately-surfaced "new" step.
        // Pure vector similarity can't express that (it just finds whatever candidate happens to read
        // closest, which can be a different step entirely once a step's content is fully replaced), so
        // this is checked first and, when present, overrides the vector-driven pairing above.
        var candidateStepNumbers = candidates.Select(c => ParseStepNumber(c.Title)).ToArray();
        var stepNumberMatchIndexPerSection = new int?[sections.Count];
        for (var i = 0; i < sections.Count; i++)
        {
            var sectionStepNumber = ParseStepNumber(sections[i].SubchapterTitle ?? sections[i].ChapterTitle);
            if (sectionStepNumber == null) continue;

            var sectionEmbedding = sections[i].Embedding.Memory.IsEmpty ? null : sections[i].Embedding.Memory.ToArray();
            int? bestSameNumberIndex = null;
            var bestSameNumberScore = -1.0;
            for (var c = 0; c < candidates.Count; c++)
            {
                if (candidates[c].Kind != "step" || candidateStepNumbers[c] != sectionStepNumber) continue;

                var score = sectionEmbedding != null ? CosineSimilarity(sectionEmbedding, candidates[c].Embedding) : 0.0;
                if (score > bestSameNumberScore)
                {
                    bestSameNumberScore = score;
                    bestSameNumberIndex = c;
                }
            }
            stepNumberMatchIndexPerSection[i] = bestSameNumberIndex;
        }

        var sectionResults = new object?[sections.Count];
        var matchedCandidateIndexPerSection = new int?[sections.Count];
        var stepNumberAuthoritativePerSection = new bool[sections.Count];
        var arbiterPairs = new List<EngramUpdateArbiterPair>();
        var arbiterPairSectionIndex = new List<int>();

        for (var i = 0; i < sections.Count; i++)
        {
            var sectionIdStr = sections[i].StructuredLearningDocumentSectionId.ToString();
            var forced = forceLlmSectionIds.Contains(sectionIdStr);

            // Step-number pairing (layer 0) wins over the pure vector best-match whenever it exists:
            // the same numbered slot (e.g. "Step 4.") is always treated as the same evolving unit of
            // work, so it can never be classified "removed" even when its title/content changed 100%.
            var stepNumberIndex = stepNumberMatchIndexPerSection[i];
            var stepNumberAuthoritative = stepNumberIndex != null;
            var effectiveIndex = stepNumberIndex ?? bestCandidateIndexPerSection[i];
            var effectiveScore = stepNumberIndex != null
                ? (sections[i].Embedding.Memory.IsEmpty ? 0.0 : CosineSimilarity(sections[i].Embedding.Memory.ToArray(), candidates[stepNumberIndex.Value].Embedding))
                : bestScorePerSection[i];
            var titleMatches = effectiveIndex != null && TitleMatches(i, effectiveIndex.Value);

            matchedCandidateIndexPerSection[i] = effectiveIndex;
            stepNumberAuthoritativePerSection[i] = stepNumberAuthoritative;

            string? ruleClassification = null;
            if (!forced)
            {
                if (titleMatches && effectiveScore >= UnchangedSimilarityThreshold)
                {
                    ruleClassification = "unchanged"; // layer 1 + layer 2 agree with high confidence.
                }
                else if (!stepNumberAuthoritative && (effectiveIndex == null || effectiveScore < ModifiedSimilarityThreshold))
                {
                    ruleClassification = "removed"; // only reachable when no same-numbered-step pairing exists.
                }
                // Everything else (title doesn't match cleanly, or similarity sits in the gray zone
                // between the two thresholds) is genuinely ambiguous -> layer 3 (LLM) decides. A
                // step-number-authoritative pairing that isn't a confident "unchanged" always lands
                // here too, so the LLM can explain WHAT changed — but is forced below to never
                // resolve to "removed".
            }

            if (ruleClassification != null)
            {
                sectionResults[i] = new
                {
                    sectionId = sectionIdStr,
                    chapterTitle = sections[i].ChapterTitle,
                    subchapterTitle = sections[i].SubchapterTitle,
                    capability = sections[i].Capability,
                    pedagogyStatus = sections[i].PedagogyStatus.ToString(),
                    classification = ruleClassification,
                    classificationSource = stepNumberAuthoritative ? "rule-stepnumber" : "rule",
                    similarity = Math.Round(effectiveScore, 4),
                    bestMatchTitle = effectiveIndex != null ? candidates[effectiveIndex.Value].Title : null,
                    bestMatchKind = effectiveIndex != null ? candidates[effectiveIndex.Value].Kind : null,
                    reason = (string?)null,
                    // So the reviewer can see exactly what they're approving: the current Engram's
                    // stored text vs. the text the updated Engram would get (2026-11-18).
                    oldText = sections[i].Text,
                    newText = ruleClassification == "removed" ? null : effectiveIndex != null ? candidates[effectiveIndex.Value].Text : null,
                    newStepImages = effectiveIndex != null ? ProjectStepImages(candidates[effectiveIndex.Value].StepImages) : new List<object>(),
                };
            }
            else
            {
                arbiterPairSectionIndex.Add(i);
                arbiterPairs.Add(new EngramUpdateArbiterPair
                {
                    SectionId = sectionIdStr,
                    SectionTitle = sections[i].SubchapterTitle ?? sections[i].ChapterTitle ?? string.Empty,
                    SectionText = sections[i].Text ?? string.Empty,
                    CandidateTitle = effectiveIndex != null ? candidates[effectiveIndex.Value].Title : "(no close candidate found)",
                    CandidateText = effectiveIndex != null ? candidates[effectiveIndex.Value].Text : string.Empty,
                    VectorSimilarity = effectiveScore,
                });
            }
        }

        // Layer 3 (LLM): only the ambiguous pairs — never the whole course — are sent, one batched call.
        if (arbiterPairs.Count > 0 && _updateArbiterService.IsConfigured)
        {
            var decisions = await _updateArbiterService.ClassifyAsync(arbiterPairs, cancellationToken);
            var decisionsBySectionId = decisions.ToDictionary(d => d.SectionId, StringComparer.OrdinalIgnoreCase);

            for (var p = 0; p < arbiterPairs.Count; p++)
            {
                var sectionIndex = arbiterPairSectionIndex[p];
                var pair = arbiterPairs[p];
                var bestIndex = matchedCandidateIndexPerSection[sectionIndex];
                var stepNumberAuthoritative = stepNumberAuthoritativePerSection[sectionIndex];
                decisionsBySectionId.TryGetValue(pair.SectionId, out var decision);

                // The reviewer's business rule: a same-numbered-step pairing is always an evolving
                // unit of work, never "removed" — if the LLM still landed on "removed" (e.g. because
                // it only judged the text, not the slot), force it to "modified" instead.
                var classification = decision?.Classification ?? "modified";
                var reason = decision?.Reason;
                if (stepNumberAuthoritative && classification == "removed")
                {
                    classification = "modified";
                    reason = "Mismo número de paso que el contenido anterior; el contenido cambió por completo pero ocupa el mismo lugar del proceso, así que se trata como modificado." +
                        (string.IsNullOrWhiteSpace(reason) ? string.Empty : $" ({reason})");
                }

                sectionResults[sectionIndex] = new
                {
                    sectionId = pair.SectionId,
                    chapterTitle = sections[sectionIndex].ChapterTitle,
                    subchapterTitle = sections[sectionIndex].SubchapterTitle,
                    capability = sections[sectionIndex].Capability,
                    pedagogyStatus = sections[sectionIndex].PedagogyStatus.ToString(),
                    classification,
                    classificationSource = stepNumberAuthoritative ? "rule-stepnumber+llm" : "llm",
                    similarity = Math.Round(pair.VectorSimilarity, 4),
                    bestMatchTitle = bestIndex != null ? candidates[bestIndex.Value].Title : null,
                    bestMatchKind = bestIndex != null ? candidates[bestIndex.Value].Kind : null,
                    reason,
                    oldText = sections[sectionIndex].Text,
                    newText = classification == "removed" ? null : bestIndex != null ? candidates[bestIndex.Value].Text : null,
                    newStepImages = bestIndex != null ? ProjectStepImages(candidates[bestIndex.Value].StepImages) : new List<object>(),
                };
            }
        }
        else
        {
            // Arbiter not configured (no AzureOpenAI key set): fall back to the gray-zone default of
            // "modified" rather than silently dropping these sections from the preview.
            for (var p = 0; p < arbiterPairs.Count; p++)
            {
                var sectionIndex = arbiterPairSectionIndex[p];
                var pair = arbiterPairs[p];
                var bestIndex = matchedCandidateIndexPerSection[sectionIndex];
                sectionResults[sectionIndex] = new
                {
                    sectionId = pair.SectionId,
                    chapterTitle = sections[sectionIndex].ChapterTitle,
                    subchapterTitle = sections[sectionIndex].SubchapterTitle,
                    capability = sections[sectionIndex].Capability,
                    pedagogyStatus = sections[sectionIndex].PedagogyStatus.ToString(),
                    classification = "modified",
                    classificationSource = "rule-fallback",
                    similarity = Math.Round(pair.VectorSimilarity, 4),
                    bestMatchTitle = bestIndex != null ? candidates[bestIndex.Value].Title : null,
                    bestMatchKind = bestIndex != null ? candidates[bestIndex.Value].Kind : null,
                    reason = "LLM arbiter not configured; defaulted to 'modified' for manual review.",
                    oldText = sections[sectionIndex].Text,
                    newText = bestIndex != null ? candidates[bestIndex.Value].Text : null,
                    newStepImages = bestIndex != null ? ProjectStepImages(candidates[bestIndex.Value].StepImages) : new List<object>(),
                };
            }
        }

        string ClassificationOf(object? s) => (string)s!.GetType().GetProperty("classification")!.GetValue(s)!;

        // A candidate is "claimed" once some section's final classification pairs with it (including
        // step-number-authoritative pairings) — only candidates nobody claims are genuinely "new".
        var claimedCandidateIndexes = new HashSet<int>();
        for (var i = 0; i < sections.Count; i++)
        {
            var matchedIndex = matchedCandidateIndexPerSection[i];
            if (matchedIndex != null && ClassificationOf(sectionResults[i]) != "removed")
            {
                claimedCandidateIndexes.Add(matchedIndex.Value);
            }
        }

        // A candidate counts as genuinely "new" content only if no section claims it, no section is a
        // decent (>= ModifiedSimilarityThreshold) vector match for it, AND no section's title matches
        // it either — otherwise it's already accounted for as some section's match above.
        var candidateResults = new List<object>();
        for (var c = 0; c < candidates.Count; c++)
        {
            if (claimedCandidateIndexes.Contains(c)) continue;

            var bestSectionScore = 0.0;
            var anyTitleMatch = false;
            for (var i = 0; i < sections.Count; i++)
            {
                var sectionEmbedding = sections[i].Embedding.Memory.IsEmpty ? null : sections[i].Embedding.Memory.ToArray();
                if (sectionEmbedding != null)
                {
                    var score = CosineSimilarity(sectionEmbedding, candidates[c].Embedding);
                    if (score > bestSectionScore) bestSectionScore = score;
                }
                if (TitleMatches(i, c)) anyTitleMatch = true;
            }

            if (bestSectionScore < ModifiedSimilarityThreshold && !anyTitleMatch)
            {
                candidateResults.Add(new
                {
                    kind = candidates[c].Kind,
                    chapterId = candidates[c].ChapterId,
                    stepId = candidates[c].StepId,
                    title = candidates[c].Title,
                    classification = "new",
                    bestExistingSimilarity = Math.Round(bestSectionScore, 4),
                    newText = candidates[c].Text,
                    newStepImages = ProjectStepImages(candidates[c].StepImages),
                });
            }
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new
            {
                oldVersion = builtFromVersion,
                newVersion = currentVersion,
                sections = sectionResults,
                newCandidates = candidateResults,
                unchangedCount = sectionResults.Count(s => ClassificationOf(s) == "unchanged"),
                modifiedCount = sectionResults.Count(s => ClassificationOf(s) == "modified"),
                removedCount = sectionResults.Count(s => ClassificationOf(s) == "removed"),
                newCount = candidateResults.Count,
                llmReviewedCount = arbiterPairs.Count,
            },
            cancellationToken: cancellationToken);
    }

    /// <summary>Flags the given Engram sections as stale based on the Fase 1 (vector + LLM) preview's
    /// own "modified"/"removed" classification — the ONLY reliable signal when this process has no
    /// archived version-diff record to drive the legacy git-style detector. The reviewer calls this
    /// right before <see cref="RunRegenerateStaleProcessEngramsAsync"/> so "Actualizar curso" always
    /// regenerates exactly the Engrams Fase 1 flagged, regardless of whether a formal new PDF version
    /// was ever archived (2026-11-18).</summary>
    [Function("MarkProcessEngramSectionsStale")]
    public async Task<HttpResponseData> RunMarkProcessEngramSectionsStaleAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/mark-stale")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "NotConfigured", "Database is not configured.", cancellationToken);
        }

        MarkStaleRequestBody? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<MarkStaleRequestBody>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body must be valid JSON.", cancellationToken);
        }

        var sectionIds = (body?.SectionIds ?? [])
            .Select(id => Guid.TryParse(id, out var g) ? g : (Guid?)null)
            .Where(g => g.HasValue)
            .Select(g => g!.Value)
            .ToList();
        if (sectionIds.Count == 0)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(request, new { markedCount = 0 }, cancellationToken: cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var sections = await db.StructuredLearningDocumentSections
            .Where(s => sectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .ToListAsync(cancellationToken);
        foreach (var s in sections)
        {
            s.IsStaleAfterProcessUpdate = true;
        }
        await db.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { markedCount = sections.Count }, cancellationToken: cancellationToken);
    }

    private sealed class MarkStaleRequestBody
    {
        public List<string>? SectionIds { get; set; }
    }

    /// <summary>Applies the reviewer-approved Fase 1 updates for one, several, or every pending
    /// Engram — using the EXACT text/images already shown in the Antes/Después preview (the request
    /// body carries them back verbatim; nothing is re-extracted here), through the SAME generation
    /// pipeline (pedagogy orchestrator with the course's own language/config) used everywhere else
    /// in Studio. Returns 409 if a generation is already running for this course, so the UI can
    /// block the reviewer from launching a second one instead of silently doing nothing
    /// (2026-11-18).</summary>
    [Function("ApplyProcessEngramFase1Updates")]
    public async Task<HttpResponseData> RunApplyProcessEngramFase1UpdatesAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/apply-fase1-updates")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        ApplyFase1UpdatesRequestBody? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ApplyFase1UpdatesRequestBody>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body must be valid JSON.", cancellationToken);
        }

        var updates = (body?.Updates ?? [])
            .Where(u => Guid.TryParse(u.SectionId, out _) && !string.IsNullOrWhiteSpace(u.NewText))
            .Select(u => new ProcessEngramGenerationService.Fase1SectionUpdate
            {
                SectionId = Guid.Parse(u.SectionId),
                NewText = u.NewText!,
                NewStepImages = (u.NewStepImages ?? [])
                    .Select(img => new ProcessEngramGenerationService.Fase1ImageUpdate
                    {
                        SourcePage = img.SourcePage,
                        ContentType = img.ContentType ?? "image/png",
                        DataUrl = img.DataUrl ?? "",
                    })
                    .ToList(),
            })
            .ToList();
        if (updates.Count == 0)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(request, new { updatedCount = 0 }, cancellationToken: cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking().FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        ProcessEngramGenerationService.Fase1ApplyResult result;
        try
        {
            result = await _engramGenerationService.ApplyFase1SectionUpdatesAsync(record.StudioDocumentId.Value, updates, cancellationToken, record.Version);
        }
        catch (HumanOS.Services.StructuredLearningPedagogyOrchestrator.ActiveRunConflictException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "GenerationAlreadyRunning",
                "Ya hay una generación de contenido en curso para este curso. Espera a que termine antes de aplicar otra actualización.",
                cancellationToken);
        }
        catch (HumanOS.Services.StructuredLearningPedagogyOrchestrator.MissingKnowledgeFactsException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "MissingKnowledgeFacts", ex.Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to apply Fase 1 Engram updates for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ApplyFailed", $"Failed to apply the Engram updates: {ex.Message}", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new
        {
            updatedCount = result.UpdatedCount,
            pedagogyRunId = result.PedagogyRunId,
            includeKnowledgeGraphEntities = result.IncludeKnowledgeGraphEntities,
            includeKnowledgeGraphConnections = result.IncludeKnowledgeGraphConnections,
        }, cancellationToken: cancellationToken);
    }

    /// <summary>Preview-only (2026-12-03): given an already-generated Gap Analysis' detected
    /// changes (forwarded verbatim by the caller, which already has them from the Deploy step's
    /// read-only Gap Analysis panel), asks
    /// <see cref="HumanOS.Agents.Studio.StructuredLearningEngramGapRestructureAgent"/> to classify
    /// every current Engram of this process' Studio course (Unchanged/Modified/Removed) and
    /// propose brand-new Engrams for Added content with no existing match. Nothing is written to
    /// the database by this endpoint — it only returns a proposal for human review.</summary>
    [Function("GetProcessEngramGapRestructureProposal")]
    public async Task<HttpResponseData> RunGetProcessEngramGapRestructureProposalAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/gap-restructure-proposal")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        GapRestructureProposalRequestBody? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<GapRestructureProposalRequestBody>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body must be valid JSON.", cancellationToken);
        }

        var changes = (body?.Changes ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.Topic) && !string.IsNullOrWhiteSpace(c.ChangeSummary))
            .Select(c => new HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChange
            {
                StatusCode = HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChangeStatusCode.All.Contains(
                    c.StatusCode ?? "", StringComparer.OrdinalIgnoreCase)
                    ? c.StatusCode!
                    : HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChangeStatusCode.Modified,
                Topic = c.Topic!,
                ChangeSummary = c.ChangeSummary!,
            })
            .ToList();

        if (changes.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NoChanges", "At least one Gap Analysis change is required.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        var languageCode = string.IsNullOrWhiteSpace(body?.LanguageCode) ? "es" : body!.LanguageCode!;

        HumanOS.Agents.Studio.EngramGapRestructureResponse proposal;
        try
        {
            proposal = await _engramGenerationService.BuildGapRestructureProposalAsync(
                record.StudioDocumentId.Value, changes, languageCode, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured", ex.Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to build Gap restructure proposal for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ProposalFailed", $"Failed to build the restructure proposal: {ex.Message}", cancellationToken);
        }

        // Cache the result (2026-12-04) — this call reads every current Engram's full text through
        // an LLM call, so the review page loads this cache on subsequent visits instead of paying
        // for the agent again every time it's reopened/reloaded.
        record.GapRestructureProposalJson = JsonSerializer.Serialize(proposal);
        record.GapRestructureProposalGapAnalysisActionItemId = Guid.TryParse(body?.GapAnalysisActionItemId, out var gid) ? gid : null;
        record.GapRestructureProposalGeneratedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, proposal, cancellationToken: cancellationToken);
    }

    /// <summary>Returns the cached gap-restructure proposal for this process (see
    /// <see cref="RunGetProcessEngramGapRestructureProposalAsync"/>'s caching comment), if one was
    /// generated for the SAME Gap Analysis action item — avoids re-running the agent (and its LLM
    /// cost) every time the review page is opened or reloaded. Returns <c>cached: false</c> (no
    /// error) when there is no usable cache, so the frontend can fall back to showing the "run
    /// analysis" button (2026-12-04).</summary>
    [Function("GetCachedProcessEngramGapRestructureProposal")]
    public async Task<HttpResponseData> RunGetCachedProcessEngramGapRestructureProposalAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/gap-restructure-proposal")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        var gapAnalysisActionItemId = query["gapAnalysisActionItemId"];

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking().FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);

        var isUsable = record?.GapRestructureProposalJson != null
            && (!Guid.TryParse(gapAnalysisActionItemId, out var requestedGid)
                || record.GapRestructureProposalGapAnalysisActionItemId == requestedGid);

        if (!isUsable)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(request, new { cached = false }, cancellationToken: cancellationToken);
        }

        var cachedProposal = JsonSerializer.Deserialize<HumanOS.Agents.Studio.EngramGapRestructureResponse>(record!.GapRestructureProposalJson!);
        var alreadyApplied = Guid.TryParse(gapAnalysisActionItemId, out var gid)
            && record.GapRestructureAppliedGapAnalysisActionItemId == gid;
        return await FunctionResponseFactory.SuccessResponseAsync(request, new
        {
            cached = true,
            generatedAtUtc = record.GapRestructureProposalGeneratedAtUtc,
            proposal = cachedProposal,
            alreadyApplied,
            appliedAtUtc = alreadyApplied ? record.GapRestructureAppliedAtUtc : null,
        }, cancellationToken: cancellationToken);
    }
    /// logo, Knowledge Graph, Apply-Your-Knowledge) — shown to the reviewer right before applying a
    /// gap-restructure proposal so they re-confirm the config the regenerated Engrams will use, since
    /// Teaching/Recall/Assessment/KG are regenerated from scratch for every Modified + New Engram
    /// (2026-12-03). Deliberately omits the legacy DeepDive fields (MaxDeepDiveCardsPerNode,
    /// ShowDeepDiveAgentChat, EnableDeepDiveAgentVoice) — DeepDive was replaced by
    /// ApplyYourKnowledge and must never resurface in new UI.</summary>
    [Function("GetProcessStudioCourseConfigSummary")]
    public async Task<HttpResponseData> RunGetProcessStudioCourseConfigSummaryAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/studio-course/config-summary")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.AsNoTracking().FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        var doc = await db.StructuredLearningDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == record.StudioDocumentId.Value, cancellationToken);
        if (doc == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "StudioCourseNotFound", "The linked Studio course no longer exists.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new
        {
            courseTitle = doc.DocumentName,
            languageCode = doc.CourseLanguageCode,
            includeRecallStep = doc.IncludeRecallStep,
            recallItemsRequired = doc.RecallItemsRequired,
            recallGenerationMode = doc.RecallGenerationMode,
            includeAssessmentStep = doc.IncludeAssessmentStep,
            assessmentQuestionType = doc.AssessmentQuestionType,
            assessmentQuestionsPerRound = doc.AssessmentQuestionsPerRound,
            assessmentGenerationMode = doc.AssessmentGenerationMode,
            imageStyleDescription = doc.ImageStyleDescription,
            brandLogoStoragePath = doc.BrandLogoStoragePath,
            useScenedLecture = doc.UseScenedLecture,
            includeKnowledgeGraphEntities = doc.IncludeKnowledgeGraphEntities,
            includeKnowledgeGraphConnections = doc.IncludeKnowledgeGraphConnections,
            showKnowledgeGraphToLearners = doc.ShowKnowledgeGraphToLearners,
            maxApplyYourKnowledgeCardsPerNode = doc.MaxApplyYourKnowledgeCardsPerNode,
            includeWorkplaceApplicationStep = doc.IncludeWorkplaceApplicationStep,
            includeHypothesisStep = doc.IncludeHypothesisStep,
            showQaProfessorStep = doc.ShowQaProfessorStep,
            enableQaProfessorVoice = doc.EnableQaProfessorVoice,
        }, cancellationToken: cancellationToken);
    }

    /// <summary>Applies the reviewer-approved subset of a gap-restructure proposal (Modified text
    /// replaced in place, New Engrams created, Removed Engrams soft-flagged) and kicks off ONE
    /// pedagogy regeneration run covering every touched Engram — mirrors
    /// ApplyProcessEngramFase1Updates' request/response/error shape so the frontend can reuse the
    /// same apply + progress-polling pattern (2026-12-03).</summary>
    [Function("ApplyProcessEngramGapRestructure")]
    public async Task<HttpResponseData> RunApplyProcessEngramGapRestructureAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/apply-gap-restructure")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        ApplyGapRestructureRequestBody? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ApplyGapRestructureRequestBody>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body must be valid JSON.", cancellationToken);
        }

        var approvedItems = (body?.ApprovedItems ?? [])
            .Select(i => new HumanOS.Agents.Studio.EngramGapRestructureItemDto
            {
                Action = i.Action ?? "",
                SectionId = Guid.TryParse(i.SectionId, out var sid) ? sid : null,
                ChapterTitle = i.ChapterTitle ?? "",
                Title = i.Title ?? "",
                ProposedText = i.ProposedText,
            })
            .ToList();

        if (approvedItems.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NoApprovedItems", "At least one approved item is required.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        ProcessEngramGenerationService.GapRestructureApplyResult result;
        try
        {
            result = await _engramGenerationService.ApplyGapRestructureAsync(
                record.StudioDocumentId.Value, approvedItems, cancellationToken, record.Version);
        }
        catch (HumanOS.Services.StructuredLearningPedagogyOrchestrator.ActiveRunConflictException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "ActiveRunConflict", ex.Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to apply Gap restructure for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ApplyFailed", $"Failed to apply the restructure: {ex.Message}", cancellationToken);
        }

        // Record that this exact Gap Analysis action item's proposal was applied (2026-12-04) —
        // lets the review page detect "already applied" on a later load/reload and stop offering
        // the "Aplicar cambios aprobados" button again for the same action item, which would
        // otherwise re-run ApplyGapRestructureAsync and (despite its own idempotency guard for New
        // items) needlessly redo Modified-item text/embedding replacement and a full Pedagogy run.
        if (Guid.TryParse(body?.GapAnalysisActionItemId, out var appliedActionItemId))
        {
            record.GapRestructureAppliedGapAnalysisActionItemId = appliedActionItemId;
            record.GapRestructureAppliedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new
        {
            modifiedCount = result.ModifiedCount,
            newCount = result.NewCount,
            removedCount = result.RemovedCount,
            pedagogyRunId = result.PedagogyRunId,
            includeKnowledgeGraphEntities = result.IncludeKnowledgeGraphEntities,
            includeKnowledgeGraphConnections = result.IncludeKnowledgeGraphConnections,
        }, cancellationToken: cancellationToken);
    }

    private sealed class ApplyGapRestructureRequestBody
    {
        public List<ApplyGapRestructureItem>? ApprovedItems { get; set; }
        public string? GapAnalysisActionItemId { get; set; }
    }

    private sealed class ApplyGapRestructureItem
    {
        public string? Action { get; set; }
        public string? SectionId { get; set; }
        public string? ChapterTitle { get; set; }
        public string? Title { get; set; }
        public string? ProposedText { get; set; }
    }

    private sealed class GapRestructureProposalRequestBody
    {
        public List<GapRestructureChangeItem>? Changes { get; set; }
        public string? LanguageCode { get; set; }
        public string? GapAnalysisActionItemId { get; set; }
    }

    private sealed class GapRestructureChangeItem
    {
        public string? StatusCode { get; set; }
        public string? Topic { get; set; }
        public string? ChangeSummary { get; set; }
    }

    private sealed class ApplyFase1UpdatesRequestBody
    {
        public List<ApplyFase1UpdateItem>? Updates { get; set; }
    }

    private sealed class ApplyFase1UpdateItem
    {
        public string SectionId { get; set; } = "";
        public string? NewText { get; set; }
        public List<ApplyFase1ImageItem>? NewStepImages { get; set; }
    }

    private sealed class ApplyFase1ImageItem
    {
        public int SourcePage { get; set; }
        public string? ContentType { get; set; }
        public string? DataUrl { get; set; }
    }

    /// <summary>"Actualizar estos engrams": regenerates ONLY the stale sections' content from the
    /// current process structure and reruns the pedagogy pipeline for just those (every other,
    /// already-Completed section is left untouched).</summary>
    [Function("RegenerateStaleProcessEngrams")]
    public async Task<HttpResponseData> RunRegenerateStaleProcessEngramsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/studio-course/regenerate-stale")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null || !Guid.TryParse(documentId, out var docGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId", "documentId must be a GUID.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var structure = await GetStructuredDocumentWithFallbackAsync(canonicalOrgId, documentId, cancellationToken);
        if (structure == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No structure found for document '{documentId}'.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var record = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == docGuid, cancellationToken);
        if (record?.StudioDocumentId == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NoStudioCourse", "No Studio course has been generated for this process yet.", cancellationToken);
        }

        int regeneratedCount;
        try
        {
            regeneratedCount = await _engramGenerationService.RegenerateStaleSectionsAsync(
                record.StudioDocumentId.Value, structure, "es", cancellationToken, record.Version);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to regenerate stale Studio engrams for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "RegenerateFailed", $"Failed to regenerate stale engrams: {ex.Message}", cancellationToken);
        }

        // Every section that was stale is now refreshed from the current structure, so the course as
        // a whole now matches this version — record it so the "outdated" badge clears (2026-11-17).
        record.StudioCourseGeneratedFromVersion = record.Version;
        record.UpdatedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { regeneratedCount }, cancellationToken: cancellationToken);
    }
    /// the full change history before/after applying new PDF versions.</summary>
    [Function("ListProcessDocumentVersions")]
    public async Task<HttpResponseData> RunListProcessDocumentVersionsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/versions")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var versions = await _storageService.ListArchivedVersionsAsync(canonicalOrgId, documentId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, versions, cancellationToken: cancellationToken);
    }

    /// <summary>Fetches the full structure snapshot for one archived version (by blobName from the list
    /// endpoint), e.g. to let HR preview or restore an older version.</summary>
    [Function("GetProcessDocumentVersion")]
    public async Task<HttpResponseData> RunGetProcessDocumentVersionAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/versions/{blobName}")]
        HttpRequestData request,
        string documentId,
        string blobName,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var structure = await _storageService.GetArchivedVersionAsync(canonicalOrgId, documentId, blobName, cancellationToken);
        if (structure == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "VersionNotFound", $"Archived version '{blobName}' was not found for document '{documentId}'.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, structure, cancellationToken: cancellationToken);
    }

    /// <summary>Lists every applied version-to-version diff (v1→v2, v2→v3, ...) for a document, most
    /// recent first, so HR can see exactly what changed at each step without re-diffing full content.</summary>
    [Function("ListProcessDocumentVersionDiffs")]
    public async Task<HttpResponseData> RunListProcessDocumentVersionDiffsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/version-diffs")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);
        var diffs = await _storageService.ListVersionDiffsAsync(canonicalOrgId, documentId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, diffs, cancellationToken: cancellationToken);
    }

    [Function("GetProcessDocuments")]
    public async Task<HttpResponseData> RunGetProcessDocumentsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(request, Array.Empty<object>(), cancellationToken: cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.SuccessResponseAsync(request, Array.Empty<object>(), cancellationToken: cancellationToken);
            }

            var list = await db.ProcessDocuments
                .AsNoTracking()
                .Where(p => p.TenantId == tenantGuid.Value)
                .OrderByDescending(p => p.CreatedDate)
                .Select(p => new
                {
                    ProcessDocumentId = p.ProcessDocumentId,
                    Title = p.Title,
                    Code = p.Code,
                    Version = p.Version,
                    Status = p.Status,
                    Description = p.Description,
                    DocumentType = p.DocumentType,
                    AuthorPersonId = p.AuthorPersonId,
                    CreatedByPersonId = p.CreatedByPersonId,
                    OwnerPersonId = p.OwnerPersonId,
                    DepartmentId = p.DepartmentId,
                    TotalStepsCount = p.TotalStepsCount,
                    UniqueSkillsCount = p.UniqueSkillsCount,
                    CreatedDate = p.CreatedDate,
                    UpdatedDate = p.UpdatedDate
                })
                .ToListAsync(cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(request, list, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve process documents");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "QueryFailure", ex.Message, cancellationToken);
        }
    }

    [Function("GetProcessDocumentDetail")]
    public async Task<HttpResponseData> RunGetProcessDocumentDetailAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/detail")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .AsNoTracking()
                .Include(p => p.Chapters)
                .Include(p => p.Steps.OrderBy(s => s.OrderIndex))
                    .ThenInclude(s => s.Skills)
                // Without these Includes, ScopedDepartments/ScopedJobRoles below always resolve to empty
                // collections (EF Core does not lazy-load), so "Who must follow this process?" silently
                // reverted to unselected on every refresh even though SetProcessDocumentScope saved correctly.
                .Include(p => p.ScopedDepartments)
                .Include(p => p.ScopedJobRoles)
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "NotFound", $"Process document with ID '{documentId}' was not found in database.", cancellationToken);
            }

            // Also attempt to get the source file metadata or structured result from storage if available
            var storageDoc = await GetStructuredDocumentWithFallbackAsync(tenantGuid.Value.ToString("D"), documentId, cancellationToken);

            // dbo.ProcessStep has no SourceContent/StepImages columns (that real PDF text excerpt +
            // real extracted images only ever lived in blob storage) — so look them up by step number
            // from the same storage fallback used for SourceFile/Tables/Appendices above, otherwise the
            // "Review Process Steps" screen goes blank for every step once the process is saved to SQL.
            var storageStepsByNumber = (storageDoc?.Chapters ?? [])
                .SelectMany(c => c.Steps)
                .Where(s => !string.IsNullOrWhiteSpace(s.StepNumber))
                .GroupBy(s => s.StepNumber)
                .ToDictionary(g => g.Key, g => g.First());

            // Fallback: the blob-stored structure only has LastVersionChangeSummary for versions applied
            // AFTER that field was introduced — older documents (or versions applied before this fix)
            // have an already-archived diff record with the same counts, so recompute it from there
            // instead of silently hiding the "% changed" card forever for those documents.
            var lastVersionChangeSummary = storageDoc?.LastVersionChangeSummary;
            if (lastVersionChangeSummary == null)
            {
                try
                {
                    var archivedDiffs = await _storageService.ListVersionDiffsAsync(tenantGuid.Value.ToString("D"), documentId, cancellationToken);
                    var latestDiff = archivedDiffs.OrderByDescending(d => d.ArchivedAtUtc).FirstOrDefault();
                    if (latestDiff != null)
                    {
                        var acceptedChanges = latestDiff.Changes.Where(c => c.Accepted).ToList();
                        var (linesAdded, linesRemoved) = ComputeLineDiffCounts(acceptedChanges);
                        lastVersionChangeSummary = new ProcessVersionChangeSummary
                        {
                            FromVersion = latestDiff.FromVersion,
                            ToVersion = latestDiff.ToVersion,
                            AppliedAtUtc = latestDiff.ArchivedAtUtc.UtcDateTime,
                            AddedCount = acceptedChanges.Count(c => c.Status == "added"),
                            ModifiedCount = acceptedChanges.Count(c => c.Status == "modified"),
                            RemovedCount = acceptedChanges.Count(c => c.Status == "removed"),
                            UnchangedCount = acceptedChanges.Count(c => c.Status == "unchanged"),
                            LinesAdded = linesAdded,
                            LinesRemoved = linesRemoved,
                        };
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to backfill LastVersionChangeSummary from archived diffs for document {DocumentId}", documentId);
                }
            }

            // Reconstruct ProcessDocumentStructureDto
            var chaptersDto = record.Chapters
                .OrderBy(c => c.ChapterNumber)
                .Select(c =>
                {
                    var chSteps = record.Steps
                        .Where(s => s.ProcessChapterId == c.ProcessChapterId)
                        .OrderBy(s => s.OrderIndex)
                        .Select(s =>
                        {
                            var activities = !string.IsNullOrWhiteSpace(s.ActivitiesJson)
                                ? JsonSerializer.Deserialize<List<string>>(s.ActivitiesJson) ?? []
                                : new List<string>();

                            var deliverables = !string.IsNullOrWhiteSpace(s.DeliverablesJson)
                                ? JsonSerializer.Deserialize<List<string>>(s.DeliverablesJson) ?? []
                                : new List<string>();

                            var sourcePages = !string.IsNullOrWhiteSpace(s.SourcePagesJson)
                                ? JsonSerializer.Deserialize<List<int>>(s.SourcePagesJson) ?? []
                                : new List<int>();

                            storageStepsByNumber.TryGetValue(s.StepNumber ?? string.Empty, out var storageStep);

                            return new ProcessStep
                            {
                                StepId = !string.IsNullOrWhiteSpace(s.StepNumber) ? $"step-{s.StepNumber}" : $"step-{s.OrderIndex}",
                                StepNumber = s.StepNumber,
                                StepName = s.Name,
                                Objective = s.Objective ?? string.Empty,
                                RequiredActivities = activities,
                                RequiredSkills = s.Skills.Select(sk => sk.SkillName).ToList(),
                                Deliverables = deliverables,
                                CompletionCondition = s.CompletionCondition ?? string.Empty,
                                SourcePages = sourcePages,
                                SourceContent = !string.IsNullOrWhiteSpace(s.SourceContent) ? s.SourceContent : (storageStep?.SourceContent ?? string.Empty),
                                StepImages = !string.IsNullOrWhiteSpace(s.StepImagesJson)
                                    ? JsonSerializer.Deserialize<List<ProcessStepImage>>(s.StepImagesJson) ?? []
                                    : (storageStep?.StepImages ?? []),
                                Substeps = [],
                                Checklists = []
                            };
                        })
                        .ToList();

                    return new ProcessChapter
                    {
                        ChapterId = $"ch-{c.ChapterNumber}",
                        ChapterNumber = c.ChapterNumber.ToString(),
                        Title = c.Title,
                        Description = c.Description ?? string.Empty,
                        Modules = [],
                        Steps = chSteps
                    };
                })
                .ToList();

            var structure = new ProcessDocumentStructure
            {
                DocumentId = record.ProcessDocumentId.ToString("D"),
                ProcessName = record.Title,
                ProcessCode = record.Code ?? string.Empty,
                DocumentTitle = record.Title,
                SourceFile = storageDoc?.SourceFile ?? new SourceFileInfo
                {
                    FileName = $"{record.Title}.pdf",
                    ContentType = "application/pdf",
                    StoragePath = record.StorageBlobPath
                },
                Chapters = chaptersDto,
                Tables = storageDoc?.Tables ?? [],
                Appendices = storageDoc?.Appendices ?? [],
                Warnings = storageDoc?.Warnings ?? [],
                ProcessingStatus = "completed",
                // Process-level metadata (executive summary, Purpose/Owner/Trigger/Scope/FinalOutput,
                // roles/systems/policies/metrics) only ever lives in the blob-stored structured result
                // (Phase A extraction) — the SQL ProcessDocumentRecord/ProcessChapterRecord/ProcessStepRecord
                // tables never persisted these fields, so this reconstruction silently dropped them,
                // showing "Not specified in the document" on Step 2 even when the blob had real data.
                ExecutiveSummary = storageDoc?.ExecutiveSummary ?? string.Empty,
                Purpose = storageDoc?.Purpose ?? string.Empty,
                DocumentType = record.DocumentType,
                AuthorPersonId = record.AuthorPersonId,
                DepartmentId = record.DepartmentId,
                CreatedAtUtc = record.CreatedDate,
                ProcessOwner = storageDoc?.ProcessOwner ?? string.Empty,
                Trigger = storageDoc?.Trigger ?? string.Empty,
                Scope = storageDoc?.Scope ?? string.Empty,
                Inputs = storageDoc?.Inputs ?? [],
                FinalOutput = storageDoc?.FinalOutput ?? string.Empty,
                ParticipatingRoles = storageDoc?.ParticipatingRoles ?? [],
                SystemsUsed = storageDoc?.SystemsUsed ?? [],
                ApplicablePolicies = storageDoc?.ApplicablePolicies ?? [],
                Metrics = storageDoc?.Metrics ?? [],
                Version = record.Version,
                Status = record.Status,
                PageCount = storageDoc?.PageCount ?? 0,
                EstimatedTokenCount = storageDoc?.EstimatedTokenCount ?? 0,
                UploadedAtUtc = storageDoc?.UploadedAtUtc,
                UploadedBy = storageDoc?.UploadedBy,
                AppliesToAllDepartments = record.AppliesToAllDepartments,
                DepartmentIds = record.ScopedDepartments.Select(d => d.DepartmentId).ToList(),
                JobRoleIds = record.ScopedJobRoles.Select(r => r.JobRoleId).ToList(),
                ProcessWideLearningRecommendation = storageDoc?.ProcessWideLearningRecommendation,
                LastVersionChangeSummary = lastVersionChangeSummary
            };

            // Reconstruct StepRequirements and StepCoverages
            var stepRequirements = new Dictionary<string, WorkStepRequirementsAnalysisResult>();
            var stepCoverages = new Dictionary<string, LearningContentCoverageResponse>();

            foreach (var st in record.Steps)
            {
                var stepKey = !string.IsNullOrWhiteSpace(st.StepNumber) ? $"step-{st.StepNumber}" : $"step-{st.OrderIndex}";

                var obsAbilities = !string.IsNullOrWhiteSpace(st.ObservableAbilitiesJson)
                    ? JsonSerializer.Deserialize<List<string>>(st.ObservableAbilitiesJson) ?? []
                    : new List<string>();

                var reqToolNames = !string.IsNullOrWhiteSpace(st.RequiredToolsJson)
                    ? JsonSerializer.Deserialize<List<string>>(st.RequiredToolsJson) ?? []
                    : new List<string>();

                var tools = reqToolNames.Select(tn => new RequiredToolItem { Name = tn, UseInStep = "Herramienta requerida para el paso" }).ToList();

                var sourcePages = !string.IsNullOrWhiteSpace(st.SourcePagesJson)
                    ? JsonSerializer.Deserialize<List<int>>(st.SourcePagesJson) ?? []
                    : new List<int>();

                // Build categorized skill lists
                var softSkills = new List<SkillItem>();
                var technicalSkills = new List<SkillItem>();
                var businessSkills = new List<SkillItem>();
                var deptProcSkills = new List<SkillItem>();
                var hrProcSkills = new List<SkillItem>();
                var aiSkills = new List<SkillItem>();

                var coveredList = new List<CoveredRequirementItem>();
                var gapList = new List<ContentGapItem>();

                foreach (var sk in st.Skills)
                {
                    var item = new SkillItem
                    {
                        SkillId = sk.SkillId?.ToString("D") ?? $"skill-{sk.Category}-{sk.SkillName.ToLower().Replace(" ", "-")}",
                        Name = sk.SkillName,
                        Reason = sk.Reason ?? "Requerimiento identificado para el paso",
                        Category = sk.Category,
                        IsAiSkill = sk.IsAiSkill
                    };

                    if (sk.IsAiSkill)
                    {
                        aiSkills.Add(item);
                    }
                    else if (sk.Category == "soft-skills")
                    {
                        softSkills.Add(item);
                    }
                    else if (sk.Category == "department-processes")
                    {
                        deptProcSkills.Add(item);
                    }
                    else if (sk.Category == "hr-processes")
                    {
                        hrProcSkills.Add(item);
                    }
                    else
                    {
                        technicalSkills.Add(item);
                    }

                    if (string.Equals(sk.CoverageStatus, "covered", StringComparison.OrdinalIgnoreCase))
                    {
                        coveredList.Add(new CoveredRequirementItem
                        {
                            Requirement = sk.SkillName,
                            Criticality = sk.Criticality,
                            Category = sk.Category,
                            IsAiSkill = sk.IsAiSkill,
                            MatchedCapabilityName = sk.MatchedCourseName
                        });
                    }
                    else
                    {
                        gapList.Add(new ContentGapItem
                        {
                            Requirement = sk.SkillName,
                            Criticality = sk.Criticality,
                            Category = sk.Category,
                            IsAiSkill = sk.IsAiSkill,
                            IsInCatalog = string.Equals(sk.CoverageStatus, "in_catalog_pending_course", StringComparison.OrdinalIgnoreCase),
                            TargetClassName = sk.MatchedCourseName,
                            GapReason = sk.Reason ?? "Requiere asignación o creación de curso formativo"
                        });
                    }
                }

                stepRequirements[stepKey] = new WorkStepRequirementsAnalysisResult
                {
                    DocumentId = record.ProcessDocumentId.ToString("D"),
                    StepId = stepKey,
                    StepNumber = st.StepNumber,
                    WorkStep = st.Name,
                    EmployeeMustBeAbleTo = obsAbilities,
                    RequiredSkillAreas = new RequiredSkillAreas
                    {
                        SoftSkills = softSkills,
                        TechnicalSkills = technicalSkills,
                        BusinessSkills = businessSkills,
                        DepartmentProcesses = deptProcSkills,
                        HrProcesses = hrProcSkills,
                        AiSkills = aiSkills
                    },
                    RequiredTools = tools,
                    CompletionEvidence = !string.IsNullOrWhiteSpace(st.CompletionCondition) ? [st.CompletionCondition] : [],
                    Assumptions = [],
                    Warnings = [],
                    SourcePages = sourcePages
                };

                stepCoverages[stepKey] = new LearningContentCoverageResponse
                {
                    DocumentId = record.ProcessDocumentId.ToString("D"),
                    StepId = stepKey,
                    StepNumber = st.StepNumber,
                    WorkStep = st.Name,
                    OverallCoverageStatus = gapList.Count == 0 ? "fully_covered" : (coveredList.Count > 0 ? "partially_covered" : "uncovered"),
                    CoverageSummary = $"{coveredList.Count} cubiertas, {gapList.Count} con brecha.",
                    CoveredRequirements = coveredList,
                    ContentGaps = gapList,
                    Assumptions = [],
                    Warnings = [],
                    SourcePages = sourcePages
                };
            }

            var responseObj = new
            {
                processDocumentId = record.ProcessDocumentId,
                title = record.Title,
                code = record.Code,
                version = record.Version,
                description = record.Description,
                departmentId = record.DepartmentId,
                jobRoleId = record.JobRoleId,
                ownerPersonId = record.OwnerPersonId,
                documentType = record.DocumentType,
                authorPersonId = record.AuthorPersonId,
                createdByPersonId = record.CreatedByPersonId,
                status = record.Status,
                totalStepsCount = record.TotalStepsCount,
                uniqueSkillsCount = record.UniqueSkillsCount,
                createdDate = record.CreatedDate,
                updatedDate = record.UpdatedDate,
                structure = structure,
                stepRequirements = stepRequirements,
                stepCoverages = stepCoverages,
                processWideLearningRecommendation = storageDoc?.ProcessWideLearningRecommendation
            };

            return await FunctionResponseFactory.SuccessResponseAsync(request, responseObj, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve process document detail for {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "QueryFailure", ex.Message, cancellationToken);
        }
    }

    /// <summary>Streams back the "enriched" PDF (index + extracted content + matched images) for HR
    /// to preview — this is the exact document that gets handed to Studio for course generation once
    /// the process is saved as a Capability, so HR can see/authorize the final result before approving.</summary>
    [Function("GetProcessDocumentEnrichedPdf")]
    public async Task<HttpResponseData> RunGetProcessDocumentEnrichedPdfAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/enriched-pdf")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "DocumentNotFound", "Process document not found.", cancellationToken);
            }

            // The "enriched" PDF is no longer generated (Studio course generation is now a manual step
            // where the user uploads the original source PDF directly into Studio). Kept for backward
            // compatibility: old processes that already have one still get it; everything else now falls
            // back to serving the original source PDF, since there is no second/enriched document anymore.
            if (!string.IsNullOrWhiteSpace(record.EnrichedPdfStoragePath))
            {
                var enrichedStream = await _storageService.DownloadEnrichedPdfAsync(
                    record.StorageContainer, record.EnrichedPdfStoragePath, cancellationToken);

                var enrichedResponse = request.CreateResponse(HttpStatusCode.OK);
                enrichedResponse.Headers.Add("Content-Type", "application/pdf");
                var enrichedDispositionName = string.IsNullOrWhiteSpace(record.EnrichedPdfFileName) ? "enriched.pdf" : record.EnrichedPdfFileName;
                enrichedResponse.Headers.Add("Content-Disposition", $"inline; filename=\"{enrichedDispositionName}\"");
                enrichedResponse.Headers.Add("Access-Control-Expose-Headers", "Content-Disposition");
                await enrichedStream.CopyToAsync(enrichedResponse.Body, cancellationToken);
                return enrichedResponse;
            }

            var structuredResult = await _storageService.GetStructuredResultAsync(record.StorageContainer, documentId, cancellationToken);
            if (structuredResult == null || string.IsNullOrWhiteSpace(structuredResult.SourceFile?.StoragePath))
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "SourcePdfNotFound",
                    "The original PDF for this process could not be found in storage.", cancellationToken);
            }

            var stream = await _storageService.DownloadSourcePdfAsync(
                record.StorageContainer, structuredResult.SourceFile.StoragePath, cancellationToken);

            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/pdf");
            var dispositionName = string.IsNullOrWhiteSpace(structuredResult.SourceFile.FileName) ? "original.pdf" : structuredResult.SourceFile.FileName;
            response.Headers.Add("Content-Disposition", $"inline; filename=\"{dispositionName}\"");
            response.Headers.Add("Access-Control-Expose-Headers", "Content-Disposition");
            await stream.CopyToAsync(response.Body, cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to stream enriched PDF for {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DownloadError", ex.Message, cancellationToken);
        }
    }

    /// <summary>Streams back the ORIGINAL PDF exactly as HR uploaded it (before extraction/enrichment),
    /// so HR can always compare "lo que subí" vs. the enriched version Studio consumes.</summary>
    [Function("GetProcessDocumentSourcePdf")]
    public async Task<HttpResponseData> RunGetProcessDocumentSourcePdfAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/source-pdf")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "DocumentNotFound", "Process document not found.", cancellationToken);
            }

            var structuredResult = await _storageService.GetStructuredResultAsync(record.StorageContainer, documentId, cancellationToken);
            if (structuredResult == null || string.IsNullOrWhiteSpace(structuredResult.SourceFile?.StoragePath))
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "SourcePdfNotFound",
                    "The original PDF for this process could not be found in storage.", cancellationToken);
            }

            var stream = await _storageService.DownloadSourcePdfAsync(
                record.StorageContainer, structuredResult.SourceFile.StoragePath, cancellationToken);

            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/pdf");
            var dispositionName = string.IsNullOrWhiteSpace(structuredResult.SourceFile.FileName) ? "original.pdf" : structuredResult.SourceFile.FileName;
            response.Headers.Add("Content-Disposition", $"inline; filename=\"{dispositionName}\"");
            await stream.CopyToAsync(response.Body, cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to stream source PDF for {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DownloadError", ex.Message, cancellationToken);
        }
    }

    /// <summary>Streams back the ORIGINAL PDF exactly as it was when a specific past version was
    /// archived (saved by ApplyProcessDocumentNewVersion via ArchiveSourcePdfAsync), so each row in the
    /// version-history panel can show its own PDF, not only the currently-loaded one.</summary>
    [Function("GetProcessDocumentVersionSourcePdf")]
    public async Task<HttpResponseData> RunGetProcessDocumentVersionSourcePdfAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/versions/{versionLabel}/source-pdf")]
        HttpRequestData request,
        string documentId,
        string versionLabel,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "DocumentNotFound", "Process document not found.", cancellationToken);
            }

            // Must use the same canonical org id (resolved tenant GUID) that ArchiveSourcePdfAsync used
            // to WRITE the blob (see RunCompareNewVersionApplyAsync/RunRepairProcessDocumentSourcePdfAsync),
            // not record.StorageContainer (an unrelated blob container name) — otherwise this always 404s
            // even for versions that really were archived.
            var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId ?? string.Empty, userId, cancellationToken);
            var stream = await _storageService.DownloadArchivedSourcePdfAsync(canonicalOrgId, documentId, versionLabel, cancellationToken);
            if (stream == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "VersionSourcePdfNotFound",
                    $"No archived PDF was found for version '{versionLabel}'.", cancellationToken);
            }

            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/pdf");
            response.Headers.Add("Content-Disposition", $"inline; filename=\"original-v{versionLabel}.pdf\"");
            await stream.CopyToAsync(response.Body, cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to stream archived source PDF for {DocumentId} version {VersionLabel}", documentId, versionLabel);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DownloadError", ex.Message, cancellationToken);
        }
    }

    /// <summary>
    /// One-time data-repair endpoint for documents whose version history was created BEFORE per-version
    /// PDF archiving existed (so some archived rows have no PDF of their own, and/or the "current" live
    /// PDF actually still holds an older version's bytes because no new bytes were ever resent at apply
    /// time). Two independent actions, either or both may be requested in a single call:
    ///   1. If <c>archiveCurrentAsVersion</c> is provided, the CURRENT live PDF (whatever it is right
    ///      now) is copied into the per-version archive under that label — use this to recreate a
    ///      missing historical archive from the live blob when that live blob still genuinely holds the
    ///      old version's bytes (nothing has overwritten it yet).
    ///   2. If a PDF file is uploaded in the multipart body, it REPLACES the live/current PDF — use this
    ///      to correct the current version's PDF when its content actually belongs to an older version.
    /// Run step 1 before step 2 so the old bytes aren't lost before being archived.
    /// </summary>
    [Function("RepairProcessDocumentSourcePdf")]
    public async Task<HttpResponseData> RunRepairProcessDocumentSourcePdfAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/source-pdf/repair")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);
        string? archiveCurrentAsVersion = query["archiveCurrentAsVersion"];

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        byte[]? fileBytes = null;
        string? fileName = null;

        var contentTypeHeader = request.Headers.TryGetValues("Content-Type", out var ctVals)
            ? ctVals.FirstOrDefault() ?? string.Empty
            : string.Empty;
        if (contentTypeHeader.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            var multipart = await MultipartFormDataHelper.ParseAsync(request.Body, contentTypeHeader, cancellationToken);
            var filePart = multipart.Files.FirstOrDefault();
            if (filePart != null)
            {
                fileBytes = filePart.Data;
                fileName = filePart.FileName;
            }
        }

        if (string.IsNullOrWhiteSpace(archiveCurrentAsVersion) && (fileBytes == null || fileBytes.Length == 0))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NothingToDo",
                "Provide 'archiveCurrentAsVersion' and/or an uploaded PDF file.", cancellationToken);
        }

        var canonicalOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId, userId, cancellationToken);

        try
        {
            string? archivedBlobName = null;
            if (!string.IsNullOrWhiteSpace(archiveCurrentAsVersion))
            {
                var archived = await _storageService.ArchiveSourcePdfAsync(canonicalOrgId, documentId, archiveCurrentAsVersion, cancellationToken);
                archivedBlobName = archived ? archiveCurrentAsVersion : null;
            }

            string? newStoragePath = null;
            if (fileBytes != null && fileBytes.Length > 0)
            {
                ProcessDocumentPipelineService.ValidatePdf(fileBytes, fileName, "application/pdf");
                var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "original.pdf" : Path.GetFileName(fileName);
                using var pdfStream = new MemoryStream(fileBytes);
                newStoragePath = await _storageService.UploadSourcePdfAsync(canonicalOrgId, documentId, safeFileName, pdfStream, cancellationToken);

                // Keep the persisted structure's SourceFile pointer in sync so GetProcessDocumentSourcePdf
                // (the "current version" download link) serves these freshly-uploaded bytes.
                var structuredResult = await _storageService.GetStructuredResultAsync(canonicalOrgId, documentId, cancellationToken);
                if (structuredResult != null)
                {
                    structuredResult.SourceFile = new SourceFileInfo
                    {
                        FileName = safeFileName,
                        ContentType = "application/pdf",
                        StoragePath = newStoragePath,
                    };
                    await _storageService.SaveStructuredResultAsync(canonicalOrgId, documentId, structuredResult, cancellationToken);
                }
            }

            return await FunctionResponseFactory.SuccessResponseAsync(request, new
            {
                archivedAsVersion = archivedBlobName,
                newSourceStoragePath = newStoragePath,
            }, cancellationToken: cancellationToken);
        }
        catch (ProcessDocumentValidationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest, ex.ErrorCode, ex.Message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to repair source PDF for {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "RepairFailed", ex.Message, cancellationToken);
        }
    }

    /// <summary>
    /// "Undo" the most-recently-applied version: reverts the live/current structure and source PDF back
    /// to the version immediately before it, then permanently deletes that archived snapshot, its
    /// archived PDF, and its diff record. Only the CURRENT version can ever be deleted (enforced by
    /// comparing <paramref name="versionLabel"/> against the DB's live Version), and only when there is
    /// an older version to revert to — the very first/original version can never be deleted. Because
    /// each delete can only ever target the single latest version, repeated calls necessarily undo
    /// versions strictly in reverse creation order; a version "in the middle" can never be deleted.
    /// </summary>
    [Function("DeleteProcessDocumentVersion")]
    public async Task<HttpResponseData> RunDeleteProcessDocumentVersionAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "process-documents/{documentId}/versions/{versionLabel}")]
        HttpRequestData request,
        string documentId,
        string versionLabel,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized", "Authentication required.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);
            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "DocumentNotFound", "Process document not found.", cancellationToken);
            }

            var currentVersion = record.Version ?? "1.0";
            if (!string.Equals(currentVersion, versionLabel, StringComparison.OrdinalIgnoreCase))
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Conflict, "CanOnlyDeleteLatestVersion",
                    $"Only the current latest version (V{currentVersion}) can be deleted; versions must be undone one at a time, in reverse order.", cancellationToken);
            }

            var canonicalOrgId = record.StorageContainer;

            // Find the transition that produced the current version, so we know what to revert to.
            var diffs = await _storageService.ListVersionDiffsAsync(canonicalOrgId, documentId, cancellationToken);
            var incomingDiff = diffs
                .Where(d => string.Equals(d.ToVersion, versionLabel, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(d => d.ArchivedAtUtc)
                .FirstOrDefault();
            if (incomingDiff == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Conflict, "CannotDeleteOriginalVersion",
                    "This is the original version of the process and cannot be deleted.", cancellationToken);
            }

            var previousVersionLabel = incomingDiff.FromVersion;

            var archivedVersions = await _storageService.ListArchivedVersionsAsync(canonicalOrgId, documentId, cancellationToken);
            var previousArchive = archivedVersions
                .Where(v => string.Equals(v.VersionLabel, previousVersionLabel, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(v => v.ArchivedAtUtc)
                .FirstOrDefault();
            if (previousArchive == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "PreviousVersionNotFound",
                    $"No archived snapshot was found for the previous version (V{previousVersionLabel}); cannot safely undo.", cancellationToken);
            }

            var restoredStructure = await _storageService.GetArchivedVersionAsync(canonicalOrgId, documentId, previousArchive.BlobName, cancellationToken);
            if (restoredStructure == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "PreviousVersionNotFound",
                    $"The archived snapshot for V{previousVersionLabel} could not be read; cannot safely undo.", cancellationToken);
            }

            // Restore the previous version's PDF as the live PDF, if it was archived; otherwise the
            // restored structure's own SourceFile pointer is left as-is (best effort for old data).
            var archivedPdfStream = await _storageService.DownloadArchivedSourcePdfAsync(canonicalOrgId, documentId, previousVersionLabel, cancellationToken);
            if (archivedPdfStream != null)
            {
                await using (archivedPdfStream)
                {
                    var restoredFileName = string.IsNullOrWhiteSpace(restoredStructure.SourceFile?.FileName) ? "original.pdf" : restoredStructure.SourceFile!.FileName;
                    var newStoragePath = await _storageService.UploadSourcePdfAsync(canonicalOrgId, documentId, restoredFileName, archivedPdfStream, cancellationToken);
                    restoredStructure.SourceFile = new SourceFileInfo
                    {
                        FileName = restoredFileName,
                        ContentType = "application/pdf",
                        StoragePath = newStoragePath,
                    };
                }
            }

            await _storageService.SaveStructuredResultAsync(canonicalOrgId, documentId, restoredStructure, cancellationToken);

            record.Version = previousVersionLabel;
            record.UpdatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);

            // The archived snapshot/PDF/diff for this transition are no longer needed now that they've
            // been restored back to "live" — delete them so the history stays clean and consistent.
            await _storageService.DeleteArchivedVersionAsync(canonicalOrgId, documentId, previousArchive.BlobName, cancellationToken);
            await _storageService.DeleteArchivedSourcePdfAsync(canonicalOrgId, documentId, previousVersionLabel, cancellationToken);
            await _storageService.DeleteVersionDiffsByToVersionAsync(canonicalOrgId, documentId, versionLabel, cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(request, new
            {
                revertedToVersion = previousVersionLabel,
            }, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete/undo version {VersionLabel} for document {DocumentId}", versionLabel, documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DeleteVersionFailed", ex.Message, cancellationToken);
        }
    }

    [Function("SetProcessDocumentOwner")]
    public async Task<HttpResponseData> RunSetProcessDocumentOwnerAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "process-documents/{documentId}/owner")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        SetProcessDocumentOwnerRequest? ownerReq = null;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                ownerReq = JsonSerializer.Deserialize<SetProcessDocumentOwnerRequest>(bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SetProcessDocumentOwnerRequest body");
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "NotFound", $"Process document with ID '{documentId}' was not found.", cancellationToken);
            }

            Guid? ownerPersonId = null;
            if (!string.IsNullOrWhiteSpace(ownerReq?.OwnerPersonId))
            {
                if (!Guid.TryParse(ownerReq.OwnerPersonId, out var parsedOwnerId))
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidOwnerId", "Invalid ownerPersonId format.", cancellationToken);
                }
                ownerPersonId = parsedOwnerId;
            }

            record.OwnerPersonId = ownerPersonId;
            record.UpdatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, new { processDocumentId = record.ProcessDocumentId, ownerPersonId = record.OwnerPersonId }, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set owner for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "UpdateFailure", ex.Message, cancellationToken);
        }
    }

    /// <summary>Corrects a process document's Document Type / Author / Department after upload —
    /// e.g. legacy records saved before these fields existed, or a value picked wrong on upload.
    /// Same lightweight inline-edit pattern as <see cref="RunSetProcessDocumentOwnerAsync"/>.</summary>
    [Function("SetProcessDocumentMetadata")]
    public async Task<HttpResponseData> RunSetProcessDocumentMetadataAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "process-documents/{documentId}/metadata")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        SetProcessDocumentMetadataRequest? metadataReq = null;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                metadataReq = JsonSerializer.Deserialize<SetProcessDocumentMetadataRequest>(bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SetProcessDocumentMetadataRequest body");
        }

        if (metadataReq == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body is required.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "NotFound", $"Process document with ID '{documentId}' was not found.", cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadataReq.DocumentType))
            {
                if (metadataReq.DocumentType != "BusinessProcess" && metadataReq.DocumentType != "Policy")
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidDocumentType", "documentType must be 'BusinessProcess' or 'Policy'.", cancellationToken);
                }
                record.DocumentType = metadataReq.DocumentType;
            }

            if (metadataReq.ClearAuthor)
            {
                record.AuthorPersonId = null;
            }
            else if (!string.IsNullOrWhiteSpace(metadataReq.AuthorPersonId))
            {
                if (!Guid.TryParse(metadataReq.AuthorPersonId, out var parsedAuthorId))
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidAuthorId", "Invalid authorPersonId format.", cancellationToken);
                }
                record.AuthorPersonId = parsedAuthorId;
            }

            if (metadataReq.ClearDepartment)
            {
                record.DepartmentId = null;
            }
            else if (!string.IsNullOrWhiteSpace(metadataReq.DepartmentId))
            {
                if (!Guid.TryParse(metadataReq.DepartmentId, out var parsedDepartmentId))
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidDepartmentId", "Invalid departmentId format.", cancellationToken);
                }
                var departmentExists = await db.Departments
                    .AnyAsync(d => d.DepartmentId == parsedDepartmentId && d.TenantId == tenantGuid.Value, cancellationToken);
                if (!departmentExists)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidDepartmentId", "Department does not belong to this tenant.", cancellationToken);
                }
                record.DepartmentId = parsedDepartmentId;
            }

            record.UpdatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new
                {
                    processDocumentId = record.ProcessDocumentId,
                    documentType = record.DocumentType,
                    authorPersonId = record.AuthorPersonId,
                    departmentId = record.DepartmentId,
                },
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set metadata for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "UpdateFailure", ex.Message, cancellationToken);
        }
    }

    /// <summary>Persists "Who must follow this process?" (AppliesToAllDepartments/DepartmentIds/JobRoleIds)
    /// immediately on toggle from Step 2, instead of requiring the full save-analysis flow (which also
    /// deletes/rebuilds all chapters/steps/skills) to be reached. Same delete-then-insert scope pattern
    /// as RunSaveProcessAnalysisAsync.</summary>
    [Function("SetProcessDocumentScope")]
    public async Task<HttpResponseData> RunSetProcessDocumentScopeAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "process-documents/{documentId}/scope")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        SetProcessDocumentScopeRequest? scopeReq;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            scopeReq = JsonSerializer.Deserialize<SetProcessDocumentScopeRequest>(bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SetProcessDocumentScopeRequest body");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body could not be parsed.", cancellationToken);
        }

        if (scopeReq == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body is required.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (record == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "NotFound", $"Process document with ID '{documentId}' was not found.", cancellationToken);
            }

            record.AppliesToAllDepartments = scopeReq.AppliesToAllDepartments;
            record.UpdatedDate = DateTime.UtcNow;

            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessDocumentDepartment WHERE ProcessDocumentId = {0}", procGuid);
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessDocumentJobRole WHERE ProcessDocumentId = {0}", procGuid);

            if (!scopeReq.AppliesToAllDepartments)
            {
                foreach (var deptId in scopeReq.DepartmentIds.Distinct())
                {
                    db.ProcessDocumentDepartments.Add(new Models.Processes.ProcessDocumentDepartment
                    {
                        ProcessDocumentId = procGuid,
                        DepartmentId = deptId,
                    });
                }

                foreach (var roleId in scopeReq.JobRoleIds.Distinct())
                {
                    db.ProcessDocumentJobRoles.Add(new Models.Processes.ProcessDocumentJobRole
                    {
                        ProcessDocumentId = procGuid,
                        JobRoleId = roleId,
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new
                {
                    processDocumentId = record.ProcessDocumentId,
                    appliesToAllDepartments = record.AppliesToAllDepartments,
                    departmentIds = scopeReq.AppliesToAllDepartments ? new List<Guid>() : scopeReq.DepartmentIds,
                    jobRoleIds = scopeReq.AppliesToAllDepartments ? new List<Guid>() : scopeReq.JobRoleIds,
                },
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set scope for process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "UpdateFailure", ex.Message, cancellationToken);
        }
    }

    [Function("DeleteProcessDocument")]
    public async Task<HttpResponseData> RunDeleteProcessDocumentAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "process-documents/{documentId}")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable", "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document ID format.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantNotFound", "Could not resolve tenant.", cancellationToken);
            }

            var recordExists = await db.ProcessDocuments
                .AnyAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            if (!recordExists)
            {
                // Never "Approved & Saved" — no SQL row exists, so it's invisible in the processes list,
                // but its blob-only draft (structure JSON, source PDF, etc.) still lingers in storage and
                // can be reopened by direct URL. Clean that up too instead of just returning 404. Resolve
                // the CANONICAL storage org key the same way every read/write of the blob document does,
                // since the raw query-string organizationId may not match the container the draft was
                // actually saved under.
                var canonicalOrgIdForDelete = await ResolveCanonicalStorageOrgIdAsync(organizationId ?? string.Empty, userId, cancellationToken);
                var deletedBlobCount = await _storageService.DeleteDocumentBlobsAsync(canonicalOrgIdForDelete, documentId, cancellationToken);
                if (deletedBlobCount > 0)
                {
                    return await FunctionResponseFactory.SuccessResponseAsync(
                        request,
                        new { success = true, message = $"Removed {deletedBlobCount} orphaned blob(s) for a process that was never approved/saved." },
                        cancellationToken: cancellationToken);
                }

                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "NotFound", $"Process document with ID '{documentId}' was not found.", cancellationToken);
            }

            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessStepSkill WHERE ProcessStepId IN (SELECT ProcessStepId FROM dbo.ProcessStep WHERE ProcessDocumentId = {0})", procGuid);
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessStep WHERE ProcessDocumentId = {0}", procGuid);
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessChapter WHERE ProcessDocumentId = {0}", procGuid);
            // Also remove the Capability/Skill that was created from this process (via "Save as Capability"),
            // so deleting a process doesn't leave an orphaned skill behind in the catalog.
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.Skill WHERE SourceProcessDocumentId = {0}", procGuid);
            await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.ProcessDocument WHERE ProcessDocumentId = {0}", procGuid);

            return await FunctionResponseFactory.SuccessResponseAsync(request, new { success = true, message = "Process document deleted successfully." }, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete process document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DeleteFailure", ex.Message, cancellationToken);
        }
    }

    [Function("AnalyzeWorkStepRequirements")]
    public async Task<HttpResponseData> RunAnalyzeStepAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/analyze-requirements")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage (with bidirectional fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Find relevant tables (e.g. matching step source pages)
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        // 5. Check analyzer configuration
        if (!_stepAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        // Optional: Parse existing identified skills from body to prevent duplicate skill synonyms across steps
        var cumulativeSkills = new List<SkillItem>();
        try
        {
            if (request.Body != null && request.Body.CanRead && request.Body.Length > 0)
            {
                using var reader = new StreamReader(request.Body);
                var rawBody = await reader.ReadToEndAsync(cancellationToken);
                if (!string.IsNullOrWhiteSpace(rawBody) && rawBody.TrimStart().StartsWith('['))
                {
                    var parsed = JsonSerializer.Deserialize<List<SkillItem>>(rawBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (parsed != null) cumulativeSkills.AddRange(parsed);
                }
            }
        }
        catch
        {
            // Optional body parameter; continue gracefully if absent
        }

        // Also query the organization's real Skill Catalog (dbo.Skill) from Database
        var catalogSkills = new List<SkillItem>();
        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
                var tenantGuid = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    var dbSkills = await db.Skills
                        .AsNoTracking()
                        .Where(s => s.TenantId == tenantGuid.Value && s.IsActive)
                        .Select(s => new SkillItem
                        {
                            SkillId = $"skill-{s.Category}-{s.Name.ToLower().Replace(" ", "-")}",
                            Name = s.Name,
                            Category = s.Category,
                            Reason = s.Description ?? "Existing organization catalog skill"
                        })
                        .ToListAsync(cancellationToken);

                    catalogSkills.AddRange(dbSkills);
                }
            }
            catch (Exception dbEx)
            {
                _logger.LogWarning(dbEx, "Failed to load tenant skills from DB in RunAnalyzeStepAsync; proceeding with request context.");
            }
        }

        // 6. Perform requirements analysis
        try
        {
            var analysisResult = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                relevantTables,
                cumulativeSkills,
                catalogSkills,
                cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, analysisResult, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing requirements for step {StepId} of document {DocumentId}", stepId, documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step requirements: {ex.Message}",
                cancellationToken);
        }
    }

    /// <summary>
    /// PHASE B — deep business-requirements analysis for ONE step at a time (role, systems, trigger, business
    /// rules, exceptions), using only that step's own verbatim SourceContent captured during the fast Phase A
    /// index extraction (UploadProcessDocument). Updates and persists the step in place so the wizard can show
    /// the analyzed fields immediately. Intended to be called once per step, as the user reviews each step,
    /// never for the whole document at once.
    /// </summary>
    [Function("AnalyzeStepBusinessRequirements")]
    public async Task<HttpResponseData> RunAnalyzeStepBusinessRequirementsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/analyze-business-requirements")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;
        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        if (!_businessRequirementsAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "StepBusinessRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        // 4. Perform the deep per-step analysis and apply the results onto the step
        try
        {
            var analysis = await _businessRequirementsAnalyzer.AnalyzeStepAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                cancellationToken);

            targetStep.PrimaryResponsibleRole = analysis.PrimaryResponsibleRole;
            targetStep.SupportingRoles = analysis.SupportingRoles;
            targetStep.SystemsAndTools = analysis.SystemsAndTools;
            targetStep.Trigger = analysis.Trigger;
            targetStep.RequiredInputs = analysis.RequiredInputs;
            targetStep.DecisionsAndHumanJudgment = analysis.DecisionsAndHumanJudgment;
            targetStep.BusinessRulesAndControls = analysis.BusinessRulesAndControls;
            targetStep.ExceptionsAndEscalations = analysis.ExceptionsAndEscalations;
            targetStep.EvidenceProducedOrRequired = analysis.EvidenceProducedOrRequired;
            targetStep.CompletionCondition = analysis.CompletionCondition;
            targetStep.MissingInformation = analysis.MissingInformation;
            targetStep.BusinessRequirementsAnalyzed = true;

            // Classify (Wizard Step 3): owner status + categorized lists with stable per-category IDs.
            targetStep.OwnerRole = analysis.OwnerRole;
            targetStep.OwnerStatus = analysis.OwnerIdentified ? "Identified" : "ToBeConfirmed";
            targetStep.ClassifiedInputs = BuildCodedList(analysis.Inputs, document.ProcessCode, targetStep.StepCode, "IN");
            targetStep.ClassifiedSystems = BuildCodedList(analysis.Systems, document.ProcessCode, targetStep.StepCode, "SYS");
            targetStep.ClassifiedDependencies = BuildCodedList(analysis.Dependencies, document.ProcessCode, targetStep.StepCode, "DEP");
            targetStep.ClassifiedBusinessRules = BuildCodedList(analysis.BusinessRules, document.ProcessCode, targetStep.StepCode, "BR");
            targetStep.ClassifiedExceptions = BuildCodedList(analysis.Exceptions, document.ProcessCode, targetStep.StepCode, "EX");
            targetStep.ClassifiedOutputs = BuildCodedList(analysis.Outputs, document.ProcessCode, targetStep.StepCode, "OUT");
            targetStep.ProcessClassified = true;

            // Map Activities, assigning stable ActivityIds [ProcessCode]-[StepCode]-A[NN] here (not by the AI).
            targetStep.Activities = analysis.Activities
                .OrderBy(a => a.ActivitySequence)
                .Select((a, idx) =>
                {
                    var sequence = a.ActivitySequence > 0 ? a.ActivitySequence : idx + 1;
                    return new ProcessActivity
                    {
                        ActivityId = $"{document.ProcessCode}-{targetStep.StepCode}-A{sequence:D2}",
                        ActivitySequence = sequence,
                        ActivityName = a.ActivityName,
                        ActivityDescription = a.ActivityDescription,
                        ActivityType = a.ActivityType,
                        PrimaryResponsibleRole = a.PrimaryResponsibleRole,
                        SystemsAndTools = a.SystemsAndTools,
                        HumanJudgmentRequired = a.HumanJudgmentRequired,
                        AiContribution = a.AiContribution,
                        HumanVerificationRequired = a.HumanVerificationRequired,
                        RequiredCapabilities = a.RequiredCapabilities,
                        SuggestedLearningMethod = a.SuggestedLearningMethod,
                        SourcePage = a.SourcePage,
                        RequiredInputs = a.RequiredInputs,
                        Outputs = a.Outputs,
                        BusinessRules = a.BusinessRules,
                        ReadinessCriteria = a.ReadinessCriteria,
                        SourceText = a.SourceText,
                        MissingInformation = a.MissingInformation
                    };
                })
                .ToList();

            // 5. Persist the updated document so the analyzed step is available on subsequent reads
            await _storageService.SaveStructuredResultAsync(normalizedOrgId, documentId, document, cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, targetStep, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing business requirements for step {StepId} of document {DocumentId}", stepId, documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step business requirements: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("AnalyzeProcessLearningNeeds")]
    public async Task<HttpResponseData> RunAnalyzeProcessLearningNeedsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/analyze-all-requirements")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Resolve the CANONICAL storage org key the same way GetProcessDocumentDetail does (via the
        // DB Tenant/Person tables), instead of guessing from whichever org id header happened to arrive.
        // This guarantees analysis results are read from / written to the exact same location the
        // detail endpoint reads from on page load.
        var resolvedOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId.Trim(), userId, cancellationToken);

        // 3. Retrieve structured process JSON from Azure Data Lake Storage (with bidirectional fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(resolvedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        if (document.Chapters.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.UnprocessableEntity,
                "NoStepsFound",
                $"Process document '{documentId}' has no chapters/steps to analyze.",
                cancellationToken);
        }

        // 3. Check analyzer configuration
        if (!_processWideAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "ProcessWideLearningRecommendationAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        // 3b. Pull the COMPLETE verbatim text of the original source PDF (every page, no chapter/step
        // interpretation) so the skill-gap analysis isn't limited to whatever the chapter/step extraction
        // pass captured — this closes the gap where trailing narrative (examples, completion criteria,
        // operating rules not shaped as "Step N.") would otherwise be invisible to this analysis too.
        string? fullDocumentText = null;
        if (!string.IsNullOrWhiteSpace(document.SourceFile?.StoragePath))
        {
            try
            {
                using var sourceStream = await _storageService.DownloadSourcePdfAsync(
                    resolvedOrgId, document.SourceFile.StoragePath, cancellationToken);
                using var sourceMemory = new MemoryStream();
                await sourceStream.CopyToAsync(sourceMemory, cancellationToken);
                fullDocumentText = _extractionService.ExtractFullDocumentText(sourceMemory.ToArray(), documentId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "AnalyzeProcessLearningNeeds: could not load full source PDF text for document {DocumentId}; continuing with chapters/steps only.", documentId);
            }
        }

        // 4. PHASE 1 — identify the skill gaps for the whole process WITHOUT any internet findings yet,
        // so each gap's exact name/category is fixed before we search (avoids generic, unfocused queries).
        var context = string.Join(" — ", document.Chapters.Select(c => c.Title));
        ProcessWideLearningRecommendationResult result;
        try
        {
            result = await _processWideAnalyzer.AnalyzeProcessAsync(
                documentId,
                document.ProcessName,
                document.Chapters,
                webFindings: null,
                fullDocumentText,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error identifying whole-process skill gaps for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                "Failed to analyze the process document. See logs for details.",
                cancellationToken);
        }

        // 5. PHASE 0 — match each gap against the tenant's EXISTING dbo.Skill catalog first; gaps that are
        // already covered skip internet search entirely (per user's "catalog before internet" design).
        if (result.SkillGaps.Count > 0 && _dbContextFactory != null && _processWideAnalyzer.IsConfigured)
        {
            try
            {
                await using var catalogDb = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                var tenantGuid = await ResolveTenantGuidAsync(normalizedOrgId, userId, catalogDb, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    var catalogSkills = await catalogDb.Skills
                        .AsNoTracking()
                        .Where(s => s.TenantId == tenantGuid.Value && s.IsActive)
                        .Select(s => new CatalogSkillEntry
                        {
                            SkillId = s.SkillId.ToString(),
                            Name = s.Name,
                            Description = s.Description,
                            Category = s.Category,
                        })
                        .ToListAsync(cancellationToken);

                    if (catalogSkills.Count > 0)
                    {
                        result.SkillGaps = await _processWideAnalyzer.MatchGapsToCatalogAsync(
                            result.SkillGaps, catalogSkills, cancellationToken);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "AnalyzeProcessLearningNeeds: catalog-matching pass failed for document {DocumentId}, continuing without it.", documentId);
            }
        }

        // 6. PHASE 2 — real internet search, ONE targeted query PER skill gap NOT already covered by the
        // catalog (technology-skills first, since the user wants the exact tool/module named in the process
        // searched specifically, e.g. the precise Salesforce module mentioned — not a generic process-wide
        // query). Each skill's findings are kept in their own "### Skill: <name>" labeled section so course
        // assignment can't cross-contaminate skills.
        var gapsNeedingSearch = result.SkillGaps.Where(g => !g.IsFromCatalog).ToList();
        if (gapsNeedingSearch.Count > 0)
        {
            var orderedGaps = gapsNeedingSearch
                .OrderBy(g => g.Category == "technology-skills" ? 0 : 1)
                .ToList();

            var labeledFindings = new StringBuilder();
            foreach (var gap in orderedGaps)
            {
                var skillFindings = await SearchCoursesForSkillAsync(gap.Name, document.ProcessName, context, cancellationToken);
                if (!string.IsNullOrWhiteSpace(skillFindings))
                {
                    labeledFindings.AppendLine($"### Skill: {gap.Name}");
                    labeledFindings.AppendLine(skillFindings);
                    labeledFindings.AppendLine();
                }
            }

            // 6. PHASE 3 — assign only the courses found in each skill's own labeled section back to that gap.
            if (labeledFindings.Length > 0)
            {
                try
                {
                    gapsNeedingSearch = await _processWideAnalyzer.AssignCoursesToGapsAsync(
                        document.ProcessName,
                        gapsNeedingSearch,
                        labeledFindings.ToString(),
                        cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "AnalyzeProcessLearningNeeds: course assignment pass failed for document {DocumentId}, skill gaps will have no courses.", documentId);
                    result.Warnings.Add("Course search completed but course assignment failed; no courses were attached.");
                }
            }
            else
            {
                result.Warnings.Add("No verified internet courses were found for any skill gap.");
            }
        }

        // 7. Preserve any previously manually-assigned skills (added by the user via the catalog picker)
        // that the fresh LLM pass didn't re-identify, so re-running the analysis for "new ideas" never
        // silently discards the user's manual choices.
        var previousManualGaps = document.ProcessWideLearningRecommendation?.SkillGaps
            .Where(g => g.IsManual)
            .ToList() ?? [];
        if (previousManualGaps.Count > 0)
        {
            var existingNames = new HashSet<string>(result.SkillGaps.Select(g => g.Name.Trim().ToLowerInvariant()));
            foreach (var manualGap in previousManualGaps)
            {
                if (existingNames.Add(manualGap.Name.Trim().ToLowerInvariant()))
                {
                    result.SkillGaps.Add(manualGap);
                }
            }
        }

        // 8. Persist the recommendation (with a fresh "analyzed at" timestamp + the version it was run
        // against) so it survives navigation and future sessions without requiring the user to re-run the
        // analysis, and so the UI can warn when a newer version has since been applied.
        result.AnalyzedAt = DateTime.UtcNow;
        if (_dbContextFactory != null && Guid.TryParse(documentId, out var analyzedDocGuid))
        {
            try
            {
                await using var versionDb = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                var versionRecord = await versionDb.ProcessDocuments.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.ProcessDocumentId == analyzedDocGuid, cancellationToken);
                result.AnalyzedAtVersion = versionRecord?.Version ?? "1.0";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "AnalyzeProcessLearningNeeds: failed to resolve current version for document {DocumentId} while stamping recommendation.", documentId);
            }
        }
        document.ProcessWideLearningRecommendation = result;
        try
        {
            await _storageService.SaveStructuredResultAsync(resolvedOrgId, documentId, document, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "AnalyzeProcessLearningNeeds: failed to persist process-wide learning recommendation for document {DocumentId}.", documentId);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request, result, cancellationToken: cancellationToken);
    }

    [Function("SaveProcessWideLearningRecommendation")]
    public async Task<HttpResponseData> RunSaveProcessWideLearningRecommendationAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "process-documents/{documentId}/process-wide-recommendation")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Unauthorized, "Unauthorized",
                "Organization ID must be provided via header (X-Azure-TID) or query parameter.", cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // Resolve the CANONICAL storage org key (same DB-backed resolution GetProcessDocumentDetail uses)
        // instead of guessing from whichever org id header happened to arrive on this request.
        var resolvedOrgId = await ResolveCanonicalStorageOrgIdAsync(organizationId.Trim(), userId, cancellationToken);

        ProcessWideLearningRecommendationResult? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ProcessWideLearningRecommendationResult>(
                request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", $"Invalid request body: {ex.Message}", cancellationToken);
        }

        if (body == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body is required.", cancellationToken);
        }

        var document = await GetStructuredDocumentWithFallbackAsync(resolvedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.", cancellationToken);
        }

        // Manual-only saves (e.g. adding/removing a manually-assigned skill) never represent a new LLM
        // run, so the original "analyzed at" timestamp is preserved unless none exists yet.
        body.AnalyzedAt ??= document.ProcessWideLearningRecommendation?.AnalyzedAt;
        document.ProcessWideLearningRecommendation = body;

        try
        {
            await _storageService.SaveStructuredResultAsync(resolvedOrgId, documentId, document, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to persist process-wide learning recommendation for document {DocumentId}.", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "SaveFailure", "Failed to save the skill recommendation.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request, new { success = true, analyzedAt = body.AnalyzedAt }, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Runs ONE real internet search targeted at a single skill gap (e.g. the exact Salesforce module named
    /// in the process), preferring WebGroundingSearchService and falling back to WebGroundingService.
    /// Returns the raw findings text (answer + citations), or null if no results/search unavailable.
    /// </summary>
    private async Task<string?> SearchCoursesForSkillAsync(
        string skillName,
        string processName,
        string chapterContext,
        CancellationToken cancellationToken)
    {
        if (_perplexitySearch.IsConfigured)
        {
            try
            {
                var searchQuery = $"Contexto del proceso \"{processName}\" ({chapterContext}).\n\n" +
                    $"Busca cursos reales y verificables (con título exacto, proveedor/plataforma y URL) disponibles " +
                    $"actualmente en internet específicamente para aprender: {skillName}.";
                var perplexityResult = await _perplexitySearch.SearchAsync(searchQuery, cancellationToken);
                var findings = perplexityResult.Answer;
                if (perplexityResult.Citations.Count > 0)
                {
                    findings += "\n\nCitations:\n" + string.Join("\n", perplexityResult.Citations);
                }
                return findings;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "SearchCoursesForSkillAsync: Perplexity search failed for skill '{SkillName}', trying web grounding fallback.", skillName);
            }
        }

        if (_webGrounding.IsConfigured)
        {
            try
            {
                var groundingResult = await _webGrounding.SearchAsync(
                    $"Best real training courses for: {skillName}", chapterContext, cancellationToken);
                return groundingResult.Text;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "SearchCoursesForSkillAsync: web grounding search failed for skill '{SkillName}'.", skillName);
            }
        }

        return null;
    }

    /// <summary>
    /// Given a recommended course (title/provider/URL) for a specific skill gap, extracts its real module
    /// index by scraping the course page; if that fails, the LLM drafts a plausible outline instead
    /// (clearly labeled "ai-suggested"). EngramsIQ Studio can use either as a starting draft to auto-generate
    /// the course content.
    /// </summary>
    [Function("GetCourseOutline")]
    public async Task<HttpResponseData> RunGetCourseOutlineAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "courses/outline")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        CourseOutlineRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<CourseOutlineRequest>(
                request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", $"Invalid request body: {ex.Message}", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.CourseTitle))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingCourseTitle", "'courseTitle' is required.", cancellationToken);
        }

        try
        {
            var result = await _courseOutlineService.GetOrGenerateOutlineAsync(body, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error getting/generating course outline for '{CourseTitle}'", body.CourseTitle);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "CourseOutlineFailure",
                "Failed to extract or generate a course outline. See logs for details.", cancellationToken);
        }
    }

    [Function("SearchCandidateClasses")]
    public async Task<HttpResponseData> RunSearchCandidateClassesAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/candidate-classes")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage (with fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Retrieve or generate Step 2 requirements analysis
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        // Try reading requirements from request body first
        WorkStepRequirementsAnalysisResult? requirementsAnalysis = null;
        try
        {
            if (request.Body != null && request.Body.CanRead && request.Body.Length > 0)
            {
                using var reader = new StreamReader(request.Body);
                var rawBody = await reader.ReadToEndAsync(cancellationToken);
                if (!string.IsNullOrWhiteSpace(rawBody) && rawBody.TrimStart().StartsWith('{'))
                {
                    requirementsAnalysis = JsonSerializer.Deserialize<WorkStepRequirementsAnalysisResult>(rawBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
            }
        }
        catch { }

        // Resolve real tenant GUID
        var resolvedOrg = normalizedOrgId;
        var catalogSkills = new List<SkillItem>();
        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
                var tenantGuid = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    resolvedOrg = tenantGuid.Value.ToString();
                    var dbSkills = await db.Skills
                        .AsNoTracking()
                        .Where(s => s.TenantId == tenantGuid.Value && s.IsActive)
                        .Select(s => new SkillItem
                        {
                            SkillId = $"skill-{s.Category}-{s.Name.ToLower().Replace(" ", "-")}",
                            Name = s.Name,
                            Category = s.Category,
                            Reason = s.Description ?? "Existing organization catalog skill"
                        })
                        .ToListAsync(cancellationToken);

                    catalogSkills.AddRange(dbSkills);
                }
            }
            catch (Exception dbEx)
            {
                _logger.LogWarning(dbEx, "Failed to resolve tenant or load skills in RunSearchCandidateClassesAsync");
            }
        }

        if (requirementsAnalysis == null)
        {
            if (!_stepAnalyzer.IsConfigured)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request,
                    HttpStatusCode.ServiceUnavailable,
                    "AnalyzerNotConfigured",
                    "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                    cancellationToken);
            }

            try
            {
                requirementsAnalysis = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                    documentId,
                    document.ProcessName,
                    chapterOrPhase,
                    targetStep,
                    relevantTables,
                    previouslyIdentifiedSkills: null,
                    catalogSkills: catalogSkills,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to analyze requirements for step {StepId}", stepId);
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request,
                    HttpStatusCode.InternalServerError,
                    "AnalysisFailure",
                    $"Failed to analyze step requirements prior to catalog search: {ex.Message}",
                    cancellationToken);
            }
        }

        // 5. Search Engram Studio for candidate Classes
        try
        {
            var candidateClasses = await _candidateFinder.FindCandidateClassesAsync(
                requirementsAnalysis,
                resolvedOrg,
                language: query["language"],
                maxResults: 5,
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, candidateClasses, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Engram Studio catalog is unavailable", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(ex, "Engram Studio catalog was unavailable during search");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "CatalogUnavailable",
                "Engram Studio catalog is currently unavailable. Please try again later.",
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to find candidate classes for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SearchFailure",
                $"Failed to search candidate classes: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("SelectRelevantEngrams")]
    public async Task<HttpResponseData> RunSelectRelevantEngramsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/relevant-engrams")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage (with fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Retrieve or generate Step 2 requirements analysis
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        // Resolve real tenant GUID and load catalog skills
        var resolvedOrg = normalizedOrgId;
        var catalogSkills = new List<SkillItem>();
        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
                var tenantGuid = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    resolvedOrg = tenantGuid.Value.ToString();
                    var dbSkills = await db.Skills
                        .AsNoTracking()
                        .Where(s => s.TenantId == tenantGuid.Value && s.IsActive)
                        .Select(s => new SkillItem
                        {
                            SkillId = $"skill-{s.Category}-{s.Name.ToLower().Replace(" ", "-")}",
                            Name = s.Name,
                            Category = s.Category,
                            Reason = s.Description ?? "Existing organization catalog skill"
                        })
                        .ToListAsync(cancellationToken);

                    catalogSkills.AddRange(dbSkills);
                }
            }
            catch (Exception dbEx)
            {
                _logger.LogWarning(dbEx, "Failed to resolve tenant or load skills in RunSelectRelevantEngramsAsync");
            }
        }

        if (!_stepAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        WorkStepRequirementsAnalysisResult requirementsAnalysis;
        try
        {
            requirementsAnalysis = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                relevantTables,
                previouslyIdentifiedSkills: null,
                catalogSkills: catalogSkills,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze requirements for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step requirements: {ex.Message}",
                cancellationToken);
        }

        // 5. Retrieve or generate Step 3 candidate Classes
        CandidateClassSearchResponse candidateSearch;
        try
        {
            candidateSearch = await _candidateFinder.FindCandidateClassesAsync(
                requirementsAnalysis,
                resolvedOrg,
                language: query["language"],
                maxResults: 5,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to search candidate classes for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CandidateSearchFailure",
                $"Failed to search candidate classes: {ex.Message}",
                cancellationToken);
        }

        // 6. Verify that all candidate Class IDs came from Step 3 (do not trust arbitrary Class IDs sent by UX)
        var candidateClassesToUse = candidateSearch.CandidateClasses;

        if (request.Body != null && request.Body.CanRead && request.Body.Length > 0)
        {
            try
            {
                var bodyOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var selectRequest = await JsonSerializer.DeserializeAsync<SelectRelevantEngramsRequest>(request.Body, bodyOptions, cancellationToken);
                if (selectRequest?.CandidateClassIds != null && selectRequest.CandidateClassIds.Count > 0)
                {
                    var validStep3ClassIds = candidateSearch.CandidateClasses
                        .Select(c => c.ClassId)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                    var unverifiedIds = selectRequest.CandidateClassIds
                        .Where(id => !validStep3ClassIds.Contains(id))
                        .ToList();

                    if (unverifiedIds.Count > 0)
                    {
                        return await FunctionResponseFactory.ErrorResponseAsync(
                            request,
                            HttpStatusCode.BadRequest,
                            "UnverifiedCandidateClassId",
                            $"Candidate class IDs must come from the Step 3 candidate search result. Unverified IDs: {string.Join(", ", unverifiedIds)}",
                            cancellationToken);
                    }

                    candidateClassesToUse = candidateSearch.CandidateClasses
                        .Where(c => selectRequest.CandidateClassIds.Contains(c.ClassId, StringComparer.OrdinalIgnoreCase))
                        .ToList();
                }
            }
            catch (JsonException)
            {
                // If body isn't a custom filter payload, proceed with candidateSearch.CandidateClasses as default
            }
        }

        // 7. Select relevant Engrams via EngramStudioEngramSelector
        try
        {
            var engramSelection = await _engramSelector.SelectRelevantEngramsAsync(
                requirementsAnalysis,
                candidateClassesToUse,
                resolvedOrg,
                language: query["language"],
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, engramSelection, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Engram Studio catalog is unavailable", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(ex, "Engram Studio catalog was unavailable during Engram selection");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "CatalogUnavailable",
                "Engram Studio catalog is currently unavailable. Please try again later.",
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to select relevant Engrams for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SelectionFailure",
                $"Failed to select relevant Engrams: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("AnalyzeLearningContentCoverage")]
    public async Task<HttpResponseData> RunAnalyzeContentCoverageAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/content-coverage")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage (with fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Retrieve or generate Step 2 requirements analysis
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        if (!_stepAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        WorkStepRequirementsAnalysisResult requirementsAnalysis;
        try
        {
            requirementsAnalysis = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                relevantTables,
                previouslyIdentifiedSkills: null,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze requirements for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step requirements: {ex.Message}",
                cancellationToken);
        }

        // 5. Retrieve or generate Step 3 candidate Classes
        CandidateClassSearchResponse candidateSearch;
        try
        {
            candidateSearch = await _candidateFinder.FindCandidateClassesAsync(
                requirementsAnalysis,
                normalizedOrgId,
                language: query["language"],
                maxResults: 5,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to search candidate classes for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CandidateSearchFailure",
                $"Failed to search candidate classes: {ex.Message}",
                cancellationToken);
        }

        // 6. Select relevant Engrams via EngramStudioEngramSelector (Step 4)
        RelevantEngramsResponse step4Result;
        try
        {
            step4Result = await _engramSelector.SelectRelevantEngramsAsync(
                requirementsAnalysis,
                candidateSearch.CandidateClasses,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to select relevant Engrams for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SelectionFailure",
                $"Failed to select relevant Engrams: {ex.Message}",
                cancellationToken);
        }

        // 7. Perform Step 5 Content Coverage and Gap Analysis
        if (!_coverageAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "LearningContentCoverageAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        try
        {
            var coverageOrgId = normalizedOrgId;
            if (_dbContextFactory != null)
            {
                try
                {
                    using var db = _dbContextFactory.CreateDbContext();
                    var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
                    var resolvedTenant = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
                    if (resolvedTenant.HasValue)
                    {
                        coverageOrgId = resolvedTenant.Value.ToString();
                    }
                }
                catch { }
            }

            var coverageResult = await _coverageAnalyzer.AnalyzeCoverageAndGapsAsync(
                step4Result,
                requirementsAnalysis,
                coverageOrgId,
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, coverageResult, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze content coverage for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CoverageAnalysisFailure",
                $"Failed to analyze learning content coverage: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("GenerateContentGapDraft")]
    public async Task<HttpResponseData> RunGenerateContentGapDraftAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/content-gap-draft")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage (with fallback)
        var document = await GetStructuredDocumentWithFallbackAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Retrieve or generate Step 2 requirements analysis
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        if (!_stepAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        WorkStepRequirementsAnalysisResult requirementsAnalysis;
        try
        {
            requirementsAnalysis = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                relevantTables,
                previouslyIdentifiedSkills: null,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze requirements for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step requirements: {ex.Message}",
                cancellationToken);
        }

        // 5. Retrieve or generate Step 3 candidate Classes
        CandidateClassSearchResponse candidateSearch;
        try
        {
            candidateSearch = await _candidateFinder.FindCandidateClassesAsync(
                requirementsAnalysis,
                normalizedOrgId,
                language: query["language"],
                maxResults: 5,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to search candidate classes for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CandidateSearchFailure",
                $"Failed to search candidate classes: {ex.Message}",
                cancellationToken);
        }

        // 6. Select relevant Engrams via EngramStudioEngramSelector (Step 4)
        RelevantEngramsResponse step4Result;
        try
        {
            step4Result = await _engramSelector.SelectRelevantEngramsAsync(
                requirementsAnalysis,
                candidateSearch.CandidateClasses,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to select relevant Engrams for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SelectionFailure",
                $"Failed to select relevant Engrams: {ex.Message}",
                cancellationToken);
        }

        // 7. Perform Step 5 Content Coverage Analysis
        if (!_coverageAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "LearningContentCoverageAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        LearningContentCoverageResponse step5Result;
        try
        {
            step5Result = await _coverageAnalyzer.AnalyzeCoverageAndGapsAsync(
                step4Result,
                requirementsAnalysis,
                normalizedOrgId,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze content coverage for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CoverageAnalysisFailure",
                $"Failed to analyze learning content coverage: {ex.Message}",
                cancellationToken);
        }

        // 8. Perform Step 6 Content Gap Draft Generation
        if (!_draftGenerator.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "GeneratorNotConfigured",
                "LearningContentGapDraftGenerator is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        try
        {
            var draftResult = await _draftGenerator.GenerateContentGapDraftAsync(
                step5Result,
                requirementsAnalysis,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, draftResult, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate content gap drafts for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "DraftGenerationFailure",
                $"Failed to generate content gap drafts: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("GenerateStepLearningAssignment")]
    public async Task<HttpResponseData> RunGenerateStepLearningAssignmentAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/learning-assignment")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Retrieve structured process JSON from Azure Data Lake Storage
        var document = await _storageService.GetStructuredResultAsync(normalizedOrgId, documentId, cancellationToken);
        if (document == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "DocumentNotFound",
                $"Process document with ID '{documentId}' was not found in organization '{normalizedOrgId}'.",
                cancellationToken);
        }

        // 3. Locate requested step
        ProcessStep? targetStep = null;
        string chapterOrPhase = string.Empty;

        foreach (var chapter in document.Chapters)
        {
            var match = chapter.Steps.FirstOrDefault(s =>
                string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.StepNumber, stepId, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                targetStep = match;
                chapterOrPhase = chapter.Title;
                break;
            }
        }

        if (targetStep == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "StepNotFound",
                $"Work step with ID '{stepId}' was not found in document '{documentId}'.",
                cancellationToken);
        }

        // 4. Retrieve or generate Step 2 requirements analysis for GenerateStepLearningAssignment
        List<ProcessTable> relevantTables = [];
        if (targetStep.SourcePages.Count > 0 && document.Tables.Count > 0)
        {
            relevantTables = document.Tables
                .Where(t => targetStep.SourcePages.Contains(t.SourcePage))
                .ToList();
        }

        if (!_stepAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "WorkStepRequirementsAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        WorkStepRequirementsAnalysisResult requirementsAnalysis;
        try
        {
            requirementsAnalysis = await _stepAnalyzer.AnalyzeStepRequirementsAsync(
                documentId,
                document.ProcessName,
                chapterOrPhase,
                targetStep,
                relevantTables,
                previouslyIdentifiedSkills: null,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze requirements for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AnalysisFailure",
                $"Failed to analyze step requirements: {ex.Message}",
                cancellationToken);
        }

        // 5. Retrieve or generate Step 3 candidate Classes
        CandidateClassSearchResponse candidateSearch;
        try
        {
            candidateSearch = await _candidateFinder.FindCandidateClassesAsync(
                requirementsAnalysis,
                normalizedOrgId,
                language: query["language"],
                maxResults: 5,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to search candidate classes for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CandidateSearchFailure",
                $"Failed to search candidate classes: {ex.Message}",
                cancellationToken);
        }

        // 6. Select relevant Engrams via EngramStudioEngramSelector (Step 4)
        RelevantEngramsResponse step4Result;
        try
        {
            step4Result = await _engramSelector.SelectRelevantEngramsAsync(
                requirementsAnalysis,
                candidateSearch.CandidateClasses,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to select relevant Engrams for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SelectionFailure",
                $"Failed to select relevant Engrams: {ex.Message}",
                cancellationToken);
        }

        // 7. Perform Step 5 Content Coverage Analysis
        if (!_coverageAnalyzer.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "AnalyzerNotConfigured",
                "LearningContentCoverageAnalyzer is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        LearningContentCoverageResponse step5Result;
        try
        {
            step5Result = await _coverageAnalyzer.AnalyzeCoverageAndGapsAsync(
                step4Result,
                requirementsAnalysis,
                normalizedOrgId,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze content coverage for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "CoverageAnalysisFailure",
                $"Failed to analyze learning content coverage: {ex.Message}",
                cancellationToken);
        }

        // 8. Perform Step 6 Content Gap Draft Generation
        if (!_draftGenerator.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "GeneratorNotConfigured",
                "LearningContentGapDraftGenerator is not configured (missing Azure OpenAI credentials).",
                cancellationToken);
        }

        LearningContentGapDraftResponse step6Result;
        try
        {
            step6Result = await _draftGenerator.GenerateContentGapDraftAsync(
                step5Result,
                requirementsAnalysis,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate content gap drafts for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "DraftGenerationFailure",
                $"Failed to generate content gap drafts: {ex.Message}",
                cancellationToken);
        }

        // 9. Generate Standard Step Learning Assignment (Step 7)
        try
        {
            var assignmentResult = await _assignmentGenerator.GenerateAssignmentAsync(
                requirementsAnalysis,
                step4Result,
                step5Result,
                step6Result,
                normalizedOrgId,
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(
                request, assignmentResult, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate Step Learning Assignment for step {StepId}", stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AssignmentGenerationFailure",
                $"Failed to generate Step Learning Assignment: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("CreateEmployeeStepLearningAssignment")]
    public async Task<HttpResponseData> RunCreateEmployeeAssignmentAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/steps/{stepId}/employee-assignments")]
        HttpRequestData request,
        string documentId,
        string stepId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and authorize user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(organizationId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. User ID and Organization ID must be provided via headers (X-Azure-OID, X-Azure-TID) or query parameters.",
                cancellationToken);
        }

        var normalizedOrgId = organizationId.Trim().ToLowerInvariant();

        // 2. Parse request body for employeeId
        string? employeeIdStr = query["employeeId"] ?? query["employee_id"];

        if (request.Body != null && request.Body.CanRead && request.Body.Length > 0)
        {
            try
            {
                var bodyOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var body = await JsonSerializer.DeserializeAsync<CreateEmployeeAssignmentRequest>(request.Body, bodyOptions, cancellationToken);
                if (!string.IsNullOrWhiteSpace(body?.EmployeeId))
                {
                    employeeIdStr = body.EmployeeId;
                }
            }
            catch (JsonException)
            {
                // Fall back to query param
            }
        }

        if (string.IsNullOrWhiteSpace(employeeIdStr) || !Guid.TryParse(employeeIdStr, out var employeeGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.BadRequest,
                "InvalidEmployeeId",
                "A valid employeeId GUID is required in the request body or query.",
                cancellationToken);
        }

        // 3. Create employee assignment via EmployeeStepLearningAssignmentService
        try
        {
            var assignment = await _employeeAssignmentService.CreateEmployeeAssignmentAsync(
                employeeGuid,
                documentId,
                stepId,
                normalizedOrgId,
                language: query["language"],
                cancellationToken: cancellationToken);

            return await FunctionResponseFactory.CreatedResponseAsync(
                request, assignment, cancellationToken: cancellationToken);
        }
        catch (KeyNotFoundException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "NotFound",
                ex.Message,
                cancellationToken);
        }
        catch (UnauthorizedAccessException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Forbidden,
                "Forbidden",
                ex.Message,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create employee learning assignment for employee {EmployeeId} on step {StepId}", employeeGuid, stepId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "AssignmentError",
                $"Failed to personalize and assign learning: {ex.Message}",
                cancellationToken);
        }
    }

    [Function("GetEmployeeStepLearningAssignment")]
    public async Task<HttpResponseData> RunGetEmployeeAssignmentAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "employee-step-learning-assignments/{assignmentId}")]
        HttpRequestData request,
        string assignmentId,
        CancellationToken cancellationToken)
    {
        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        var orgId = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];

        if (string.IsNullOrWhiteSpace(orgId) && request.Headers.TryGetValues("X-Azure-TID", out var tidVals))
        {
            orgId = tidVals.FirstOrDefault();
        }

        var assignment = await _employeeAssignmentService.GetAssignmentByIdAsync(
            assignmentId, orgId, cancellationToken);

        if (assignment is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "AssignmentNotFound",
                $"Employee step learning assignment '{assignmentId}' was not found.",
                cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request, assignment, cancellationToken: cancellationToken);
    }

    [Function("SaveProcessAnalysis")]
    public async Task<HttpResponseData> RunSaveProcessAnalysisAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/save-analysis")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate user/organization
                var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        if (string.IsNullOrWhiteSpace(organizationId) && string.IsNullOrWhiteSpace(userId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.Unauthorized,
                "Unauthorized",
                "Authentication required. Either organizationId or userId must be provided.",
                cancellationToken);
        }

        var normalizedOrgId = (organizationId ?? string.Empty).Trim().ToLowerInvariant();

        // 2. Read request body
        SaveProcessAnalysisRequest? saveReq = null;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                saveReq = JsonSerializer.Deserialize<SaveProcessAnalysisRequest>(bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SaveProcessAnalysisRequest body");
        }

        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "DbUnavailable",
                "Database context factory is not configured.",
                cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

            var explicitOrg = query["organizationId"] ?? query["organization_id"] ?? query["tenantId"] ?? query["tenant_id"];
            var tenantGuid = await ResolveTenantGuidAsync(explicitOrg ?? organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request,
                    HttpStatusCode.BadRequest,
                    "TenantNotFound",
                    $"No active tenant found for organization identifier '{organizationId}'.",
                    cancellationToken);
            }

            var tenantId = tenantGuid.Value;
            var procGuid = Guid.TryParse(documentId, out var parsedDocId) ? parsedDocId : Guid.NewGuid();

            // 3. Resolve structured document from request or storage
            ProcessDocumentStructure? document = saveReq?.Structure;
            if (document == null && !string.IsNullOrWhiteSpace(normalizedOrgId))
            {
                document = await _storageService.GetStructuredResultAsync(normalizedOrgId, documentId, cancellationToken);
            }
            if (document == null)
            {
                document = await _storageService.GetStructuredResultAsync(tenantId.ToString("D").ToLowerInvariant(), documentId, cancellationToken);
            }

            if (document == null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request,
                    HttpStatusCode.NotFound,
                    "DocumentNotFound",
                    $"Process document with ID '{documentId}' was not found in storage.",
                    cancellationToken);
            }

            Guid.TryParse(userId, out var requestedPersonId);
            var actingPersonId = await db.People
                .AsNoTracking()
                .Where(p => p.TenantId == tenantId
                    && (p.AzureOid == userId || (requestedPersonId != Guid.Empty && p.PersonId == requestedPersonId)))
                .Select(p => (Guid?)p.PersonId)
                .FirstOrDefaultAsync(cancellationToken);

            var authorPersonId = document.AuthorPersonId;
            if (authorPersonId.HasValue)
            {
                var authorExists = await db.People.AnyAsync(
                    p => p.PersonId == authorPersonId.Value && p.TenantId == tenantId && p.IsActive,
                    cancellationToken);
                if (!authorExists)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidAuthor",
                        "The selected author does not belong to this organization or is inactive.",
                        cancellationToken);
                }
            }

            var normalizedDocumentType = string.Equals(document.DocumentType, "Policy", StringComparison.OrdinalIgnoreCase)
                ? "Policy"
                : "BusinessProcess";
            document.DocumentType = normalizedDocumentType;
            document.AuthorPersonId = authorPersonId;
            document.CreatedAtUtc ??= DateTime.UtcNow;

            var departmentId = document.DepartmentId ?? saveReq?.DepartmentId;
            if (departmentId.HasValue)
            {
                var departmentExists = await db.Departments.AnyAsync(
                    d => d.DepartmentId == departmentId.Value && d.TenantId == tenantId,
                    cancellationToken);
                if (!departmentExists)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidDepartmentId",
                        "The selected department does not belong to this organization.",
                        cancellationToken);
                }
            }
            document.DepartmentId = departmentId;

            // Execute all mutations inside execution strategy to support SqlServerRetryingExecutionStrategy
            var strategy = db.Database.CreateExecutionStrategy();
            SaveProcessAnalysisResponse? resp = null;

            await strategy.ExecuteAsync(async () =>
            {
                // Delete existing child records directly with SQL commands to avoid EF Core cascade-delete concurrency conflicts
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM dbo.ProcessStepSkill WHERE ProcessStepId IN (SELECT ProcessStepId FROM dbo.ProcessStep WHERE ProcessDocumentId = {0})", procGuid);
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM dbo.ProcessStep WHERE ProcessDocumentId = {0}", procGuid);
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM dbo.ProcessChapter WHERE ProcessDocumentId = {0}", procGuid);

                // Find or create ProcessDocumentRecord (no child includes needed since they were cleared above)
                var record = await db.ProcessDocuments
                    .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid, cancellationToken);

                if (record == null)
                {
                    record = new Models.Processes.ProcessDocumentRecord
                    {
                        ProcessDocumentId = procGuid,
                        TenantId = tenantId,
                        CreatedDate = document.CreatedAtUtc.Value.ToUniversalTime(),
                        CreatedByPersonId = actingPersonId,
                    };
                    db.ProcessDocuments.Add(record);
                }

                var resolvedTitle = (!string.IsNullOrWhiteSpace(saveReq?.Title) ? saveReq.Title : (!string.IsNullOrWhiteSpace(document.ProcessName) ? document.ProcessName : "Process Document")).Trim();

                // Check title uniqueness across other process documents in the organization
                var titleExists = await db.ProcessDocuments
                    .AnyAsync(p => p.TenantId == tenantId && p.ProcessDocumentId != procGuid && p.Title.ToLower() == resolvedTitle.ToLower(), cancellationToken);
                if (titleExists)
                {
                    throw new InvalidOperationException($"Ya existe un proceso registrado con el nombre '{resolvedTitle}'. El nombre del proceso debe ser único.");
                }

                record.Title = resolvedTitle;
                record.DocumentType = normalizedDocumentType;
                record.AuthorPersonId = authorPersonId;
                record.CreatedByPersonId ??= actingPersonId;
                record.Code = saveReq?.Code ?? record.Code;
                record.Description = saveReq?.Description ?? record.Description;
                record.DepartmentId = departmentId ?? record.DepartmentId;
                record.JobRoleId = saveReq?.JobRoleId ?? record.JobRoleId;
                record.AppliesToAllDepartments = saveReq?.AppliesToAllDepartments ?? document.AppliesToAllDepartments;
                record.StorageContainer = tenantId.ToString("D").ToLowerInvariant();
                record.StorageBlobPath = $"process-documents/{documentId}/structured/process-structure.json";
                record.Status = "Analyzed";
                record.UpdatedDate = DateTime.UtcNow;

                // Replace Department/JobRole scope links (delete-then-insert, same pattern as steps/skills above)
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM dbo.ProcessDocumentDepartment WHERE ProcessDocumentId = {0}", procGuid);
                await db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM dbo.ProcessDocumentJobRole WHERE ProcessDocumentId = {0}", procGuid);

                var scopedDepartmentIds = (saveReq?.DepartmentIds ?? document.DepartmentIds ?? []).Distinct().ToList();
                var scopedJobRoleIds = (saveReq?.JobRoleIds ?? document.JobRoleIds ?? []).Distinct().ToList();

                foreach (var deptId in scopedDepartmentIds)
                {
                    db.ProcessDocumentDepartments.Add(new Models.Processes.ProcessDocumentDepartment
                    {
                        ProcessDocumentId = procGuid,
                        DepartmentId = deptId,
                    });
                }

                foreach (var roleId in scopedJobRoleIds)
                {
                    db.ProcessDocumentJobRoles.Add(new Models.Processes.ProcessDocumentJobRole
                    {
                        ProcessDocumentId = procGuid,
                        JobRoleId = roleId,
                    });
                }

                // Load existing tenant skills to resolve foreign keys and coverage status
                var tenantSkills = await db.Skills
                    .AsNoTracking()
                    .Where(s => s.TenantId == tenantId && s.IsActive)
                    .ToListAsync(cancellationToken);
                var tenantSkillMap = new Dictionary<string, Models.OrgStructure.Skill>(StringComparer.OrdinalIgnoreCase);
                foreach (var sk in tenantSkills)
                {
                    if (!string.IsNullOrWhiteSpace(sk.Name))
                    {
                        tenantSkillMap[sk.Name.Trim()] = sk;
                    }
                }

                // Build consolidated full text from all chapters and steps
                var fullTextBuilder = new System.Text.StringBuilder();
                fullTextBuilder.AppendLine($"PROCESS: {record.Title}");
                if (!string.IsNullOrWhiteSpace(record.Description)) fullTextBuilder.AppendLine(record.Description);

                var newChapters = new List<Models.Processes.ProcessChapterRecord>();
                var newSteps = new List<Models.Processes.ProcessStepRecord>();
                int order = 1;
                var uniqueSkillNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int chIdx = 0; chIdx < document.Chapters.Count; chIdx++)
                {
                    var ch = document.Chapters[chIdx];
                    var chRecord = new Models.Processes.ProcessChapterRecord
                    {
                        ProcessChapterId = Guid.NewGuid(),
                        ProcessDocumentId = procGuid,
                        ChapterNumber = chIdx + 1,
                        Title = !string.IsNullOrWhiteSpace(ch.Title) ? ch.Title : $"Phase {chIdx + 1}",
                        Description = ch.Description
                    };
                    newChapters.Add(chRecord);

                    fullTextBuilder.AppendLine($"\nCHAPTER {chRecord.ChapterNumber}: {chRecord.Title}");

                    foreach (var st in ch.Steps)
                    {
                        List<string>? obsAbilities = null;
                        List<string>? reqTools = null;
                        WorkStepRequirementsAnalysisResult? reqAnalysis = null;
                        if (saveReq?.StepRequirements != null && saveReq.StepRequirements.TryGetValue(st.StepId, out reqAnalysis))
                        {
                            obsAbilities = reqAnalysis.EmployeeMustBeAbleTo;
                            reqTools = reqAnalysis.RequiredTools?.Select(t => t.Name).ToList();
                        }

                        var stRecord = new Models.Processes.ProcessStepRecord
                        {
                            ProcessStepId = Guid.NewGuid(),
                            ProcessDocumentId = procGuid,
                            ProcessChapterId = chRecord.ProcessChapterId,
                            StepNumber = !string.IsNullOrWhiteSpace(st.StepNumber) ? st.StepNumber : order.ToString(),
                            OrderIndex = order++,
                            Name = st.StepName,
                            Objective = st.Objective,
                            ActivitiesJson = st.RequiredActivities.Count > 0 ? JsonSerializer.Serialize(st.RequiredActivities) : null,
                            ObservableAbilitiesJson = obsAbilities != null && obsAbilities.Count > 0 ? JsonSerializer.Serialize(obsAbilities) : null,
                            RequiredToolsJson = reqTools != null && reqTools.Count > 0 ? JsonSerializer.Serialize(reqTools) : null,
                            DeliverablesJson = st.Deliverables.Count > 0 ? JsonSerializer.Serialize(st.Deliverables) : null,
                            CompletionCondition = st.CompletionCondition,
                            SourcePagesJson = st.SourcePages.Count > 0 ? JsonSerializer.Serialize(st.SourcePages) : null,
                            SourceContent = !string.IsNullOrWhiteSpace(st.SourceContent) ? st.SourceContent : null,
                            StepImagesJson = st.StepImages.Count > 0 ? JsonSerializer.Serialize(st.StepImages) : null,
                            IsExcluded = false
                        };

                        fullTextBuilder.AppendLine($"  STEP {stRecord.StepNumber}: {stRecord.Name}");
                        if (!string.IsNullOrWhiteSpace(stRecord.Objective)) fullTextBuilder.AppendLine($"    Objective: {stRecord.Objective}");

                        // Attach Step Skills from coverage analysis if provided, or directly from StepRequirements
                        if (saveReq?.StepCoverages != null && saveReq.StepCoverages.TryGetValue(st.StepId, out var coverage) && coverage != null)
                        {
                            foreach (var cov in coverage.CoveredRequirements)
                            {
                                uniqueSkillNames.Add(cov.Requirement);
                                tenantSkillMap.TryGetValue(cov.Requirement.Trim(), out var matchedSkill);
                                stRecord.Skills.Add(new Models.Processes.ProcessStepSkillRecord
                                {
                                    ProcessStepSkillId = Guid.NewGuid(),
                                    ProcessStepId = stRecord.ProcessStepId,
                                    SkillId = matchedSkill?.SkillId,
                                    SkillName = cov.Requirement,
                                    Category = cov.Category ?? "job-skills",
                                    IsAiSkill = cov.IsAiSkill,
                                    Criticality = cov.Criticality ?? "critical",
                                    CoverageStatus = "covered",
                                    MatchedCourseName = cov.MatchedCapabilityName
                                });
                            }

                            foreach (var gap in coverage.ContentGaps)
                            {
                                uniqueSkillNames.Add(gap.Requirement);
                                tenantSkillMap.TryGetValue(gap.Requirement.Trim(), out var matchedSkill);
                                stRecord.Skills.Add(new Models.Processes.ProcessStepSkillRecord
                                {
                                    ProcessStepSkillId = Guid.NewGuid(),
                                    ProcessStepId = stRecord.ProcessStepId,
                                    SkillId = matchedSkill?.SkillId,
                                    SkillName = gap.Requirement,
                                    Category = gap.Category ?? "job-skills",
                                    IsAiSkill = gap.IsAiSkill,
                                    Criticality = gap.Criticality ?? "critical",
                                    Reason = gap.GapReason,
                                    CoverageStatus = gap.IsInCatalog ? "in_catalog_pending_course" : "new_skill_required",
                                    MatchedCourseName = gap.TargetClassName
                                });
                            }
                        }
                        else if (reqAnalysis?.RequiredSkillAreas != null)
                        {
                            void AddSkills(IEnumerable<SkillItem>? list, string category, bool isAi)
                            {
                                if (list == null) return;
                                foreach (var sk in list)
                                {
                                    if (string.IsNullOrWhiteSpace(sk.Name)) continue;
                                    uniqueSkillNames.Add(sk.Name);
                                    var trimmed = sk.Name.Trim();
                                    var inCatalog = tenantSkillMap.TryGetValue(trimmed, out var matchedSkill);

                                    stRecord.Skills.Add(new Models.Processes.ProcessStepSkillRecord
                                    {
                                        ProcessStepSkillId = Guid.NewGuid(),
                                        ProcessStepId = stRecord.ProcessStepId,
                                        SkillId = matchedSkill?.SkillId,
                                        SkillName = trimmed,
                                        Category = category,
                                        IsAiSkill = isAi,
                                        Criticality = "critical",
                                        Reason = sk.Reason,
                                        CoverageStatus = inCatalog ? "in_catalog_pending_course" : "new_skill_required"
                                    });
                                }
                            }

                            AddSkills(reqAnalysis.RequiredSkillAreas.SoftSkills, "soft-skills", false);
                            AddSkills(reqAnalysis.RequiredSkillAreas.TechnicalSkills, "job-skills", false);
                            AddSkills(reqAnalysis.RequiredSkillAreas.BusinessSkills, "job-skills", false);
                            AddSkills(reqAnalysis.RequiredSkillAreas.DepartmentProcesses, "department-processes", false);
                            AddSkills(reqAnalysis.RequiredSkillAreas.HrProcesses, "hr-processes", false);
                            AddSkills(reqAnalysis.RequiredSkillAreas.AiSkills, "job-skills", true);
                        }

                        newSteps.Add(stRecord);
                    }
                }

                record.FullText = fullTextBuilder.ToString();
                record.TotalStepsCount = newSteps.Count;

                await db.ProcessChapters.AddRangeAsync(newChapters, cancellationToken);
                await db.ProcessSteps.AddRangeAsync(newSteps, cancellationToken);

                await db.SaveChangesAsync(cancellationToken);

                // UniqueSkillsCount must reflect whichever is larger: the skills identified via this per-step
                // save (uniqueSkillNames, from StepCoverages/RequiredSkillAreas) or the skills already
                // accepted/linked via "Vincular al Proceso" (dbo.ProcessSkillRequirement) — never silently
                // regress the count saved by the other analysis path.
                var linkedSkillsCount = await db.ProcessSkillRequirements
                    .Where(r => r.ProcessDocumentId == record.ProcessDocumentId)
                    .Select(r => r.SkillName)
                    .Distinct()
                    .CountAsync(cancellationToken);
                record.UniqueSkillsCount = Math.Max(uniqueSkillNames.Count, linkedSkillsCount);
                await db.SaveChangesAsync(cancellationToken);

                // NOTE: the "enriched" PDF is no longer generated here. Studio course generation is now a
                // manual step (the user uploads the original source PDF directly into Studio's own
                // ingestion); Enterprise only needs to extract Skills/Capabilities from the original PDF.

                resp = new SaveProcessAnalysisResponse
                {
                    Success = true,
                    ProcessDocumentId = procGuid,
                    Title = record.Title,
                    TotalSteps = record.TotalStepsCount,
                    TotalSkills = record.UniqueSkillsCount,
                    StorageContainer = record.StorageContainer,
                    StorageBlobPath = record.StorageBlobPath,
                    Message = "Process document and Skills Training Matrix successfully saved to database."
                };
            });

            return await FunctionResponseFactory.SuccessResponseAsync(request, resp, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save process analysis for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.InternalServerError,
                "SaveProcessAnalysisFailure",
                $"Error saving process analysis to database: {ex.Message}",
                cancellationToken);
        }
    }

    /// <summary>Saves (or updates, if <c>processSkillRequirementId</c> is supplied via query string) a Step 4
    /// skill gap as a formal, scoped training requirement for this process: which Job Role(s)/Department(s)/the
    /// whole company must have it, and whether it is required or just recommended.</summary>
    [Function("SaveProcessSkillRequirement")]
    public async Task<HttpResponseData> RunSaveProcessSkillRequirementAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/skill-requirements")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable",
                "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId",
                $"'{documentId}' is not a valid process document ID.", cancellationToken);
        }

        SaveProcessSkillRequirementRequest? reqBody;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            reqBody = JsonSerializer.Deserialize<SaveProcessSkillRequirementRequest>(
                bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SaveProcessSkillRequirementRequest body");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body could not be parsed.", cancellationToken);
        }

        if (reqBody == null || string.IsNullOrWhiteSpace(reqBody.SkillName))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "SkillNameRequired", "skillName is required.", cancellationToken);
        }

        if (reqBody.IsNewFromInternet && !string.IsNullOrWhiteSpace(reqBody.MatchedSkillId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidSkillSource",
                "A skill requirement cannot be both 'isNewFromInternet' and reference an existing 'matchedSkillId'.", cancellationToken);
        }

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

            var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
            var existingId = Guid.TryParse(query["processSkillRequirementId"], out var parsedReqId) ? parsedReqId : (Guid?)null;

            // Resolve the matched dbo.Skill: case (a) reuse the catalog skill as-is (nothing created);
            // case (b) create a brand-new Skill row from the real internet course, source + outline preserved.
            Guid? matchedSkillId = Guid.TryParse(reqBody.MatchedSkillId, out var parsedSkillId) ? parsedSkillId : null;

            if (reqBody.IsNewFromInternet)
            {
                string? newSkillUserId = ResolveUserId(request, query);
                string? newSkillOrgId = ResolveOrganizationId(request, query);

                var tenantGuid = await ResolveTenantGuidAsync(newSkillOrgId, newSkillUserId, db, cancellationToken);
                if (!tenantGuid.HasValue)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.Unauthorized, "TenantRequired",
                        "Could not resolve the tenant for this new internet-sourced skill. Provide X-Azure-OID/X-Azure-TID headers or organizationId.", cancellationToken);
                }

                var newSkill = new Models.OrgStructure.Skill
                {
                    SkillId = Guid.NewGuid(),
                    TenantId = tenantGuid.Value,
                    Category = reqBody.Category,
                    Name = reqBody.SkillName.Trim(),
                    Description = reqBody.Reason,
                    IsActive = true,
                    SourceCourseTitle = reqBody.SourceCourseTitle,
                    SourceCourseProvider = reqBody.SourceCourseProvider,
                    SourceCourseUrl = reqBody.SourceCourseUrl,
                    SourceOutlineJson = reqBody.SourceOutlineModules is { Count: > 0 }
                        ? JsonSerializer.Serialize(reqBody.SourceOutlineModules)
                        : null,
                    SourceOutlineSource = reqBody.SourceOutlineSource,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow,
                };

                db.Skills.Add(newSkill);
                await db.SaveChangesAsync(cancellationToken);
                matchedSkillId = newSkill.SkillId;
            }
            else if (matchedSkillId.HasValue)
            {
                var catalogSkillExists = await db.Skills.AnyAsync(s => s.SkillId == matchedSkillId.Value, cancellationToken);
                if (!catalogSkillExists)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidMatchedSkillId",
                        $"matchedSkillId '{matchedSkillId}' does not reference an existing Skill.", cancellationToken);
                }
            }

            if (!await db.ProcessDocuments.AnyAsync(p => p.ProcessDocumentId == procGuid, cancellationToken))
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "DocumentNotFound",
                    $"Process document '{documentId}' was not found.", cancellationToken);
            }

            var departmentIds = reqBody.DepartmentIds
                .Select(id => Guid.TryParse(id, out var g) ? g : (Guid?)null)
                .Where(g => g.HasValue).Select(g => g!.Value).Distinct().ToList();
            var jobRoleIds = reqBody.JobRoleIds
                .Select(id => Guid.TryParse(id, out var g) ? g : (Guid?)null)
                .Where(g => g.HasValue).Select(g => g!.Value).Distinct().ToList();

            Models.Processes.ProcessSkillRequirement? record = existingId.HasValue
                ? await db.ProcessSkillRequirements
                    .Include(r => r.ScopedDepartments)
                    .Include(r => r.ScopedJobRoles)
                    .FirstOrDefaultAsync(r => r.ProcessSkillRequirementId == existingId.Value && r.ProcessDocumentId == procGuid, cancellationToken)
                : null;

            var isNew = record == null;
            record ??= new Models.Processes.ProcessSkillRequirement
            {
                ProcessSkillRequirementId = Guid.NewGuid(),
                ProcessDocumentId = procGuid,
                CreatedDate = DateTime.UtcNow,
            };

            record.SkillName = reqBody.SkillName.Trim();
            record.Category = reqBody.Category;
            record.IsAiSkill = reqBody.IsAiSkill;
            record.Reason = reqBody.Reason;
            record.AppliesToAllDepartments = reqBody.AppliesToAllDepartments;
            record.IsRequired = reqBody.IsRequired;
            record.MatchedSkillId = matchedSkillId;
            record.UpdatedDate = DateTime.UtcNow;

            if (isNew)
            {
                db.ProcessSkillRequirements.Add(record);
            }
            else
            {
                record.ScopedDepartments.Clear();
                record.ScopedJobRoles.Clear();
            }

            if (!reqBody.AppliesToAllDepartments)
            {
                foreach (var deptId in departmentIds)
                {
                    record.ScopedDepartments.Add(new Models.Processes.ProcessSkillRequirementDepartment
                    {
                        ProcessSkillRequirementId = record.ProcessSkillRequirementId,
                        DepartmentId = deptId,
                    });
                }

                foreach (var roleId in jobRoleIds)
                {
                    record.ScopedJobRoles.Add(new Models.Processes.ProcessSkillRequirementJobRole
                    {
                        ProcessSkillRequirementId = record.ProcessSkillRequirementId,
                        JobRoleId = roleId,
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            await RefreshProcessUniqueSkillsCountAsync(db, procGuid, cancellationToken);

            var response = new ProcessSkillRequirementResponse
            {
                ProcessSkillRequirementId = record.ProcessSkillRequirementId,
                ProcessDocumentId = record.ProcessDocumentId,
                SkillName = record.SkillName,
                Category = record.Category,
                IsAiSkill = record.IsAiSkill,
                Reason = record.Reason,
                AppliesToAllDepartments = record.AppliesToAllDepartments,
                IsRequired = record.IsRequired,
                DepartmentIds = record.ScopedDepartments.Select(d => d.DepartmentId.ToString()).ToList(),
                JobRoleIds = record.ScopedJobRoles.Select(r => r.JobRoleId.ToString()).ToList(),
                MatchedSkillId = record.MatchedSkillId?.ToString(),
            };

            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save process skill requirement for document {DocumentId}", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "SaveProcessSkillRequirementFailure",
                $"Error saving skill requirement: {ex.Message}", cancellationToken);
        }
    }

    /// <summary>Saves the WHOLE process (not an individual skill gap) as a "department-processes"
    /// Capability Catalog Skill — so HR can later open it in Studio and generate its course, exactly
    /// like any other capability. Reuses the process's already-uploaded original PDF and its
    /// chapter/step outline as the Skill's source document + course outline. Re-calling this for the
    /// same process updates the existing catalog entry instead of creating a duplicate.</summary>
    [Function("SaveProcessAsCapability")]
    public async Task<HttpResponseData> RunSaveProcessAsCapabilityAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "process-documents/{documentId}/save-as-capability")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable",
                "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId",
                $"'{documentId}' is not a valid process document ID.", cancellationToken);
        }

        SaveProcessAsCapabilityRequest? reqBody;
        try
        {
            using var reader = new StreamReader(request.Body);
            var bodyText = await reader.ReadToEndAsync(cancellationToken);
            reqBody = JsonSerializer.Deserialize<SaveProcessAsCapabilityRequest>(
                bodyText, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse SaveProcessAsCapabilityRequest body");
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Request body could not be parsed.", cancellationToken);
        }

        if (reqBody == null || !Guid.TryParse(reqBody.DepartmentId, out var departmentGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "DepartmentRequired",
                "departmentId is required and must be a valid GUID — it identifies who authored this process (e.g. HR, Finance).", cancellationToken);
        }

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        string? userId = ResolveUserId(request, query);
        string? organizationId = ResolveOrganizationId(request, query);

        try
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

            var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
            if (!tenantGuid.HasValue)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.Unauthorized, "TenantRequired", "Could not resolve the tenant.", cancellationToken);
            }

            var record = await db.ProcessDocuments
                .Include(p => p.Chapters)
                .Include(p => p.Steps.OrderBy(s => s.OrderIndex))
                .FirstOrDefaultAsync(p => p.ProcessDocumentId == procGuid && p.TenantId == tenantGuid.Value, cancellationToken);

            // The wizard lets the user "Save as Capability" BEFORE the final "Approve & Save Process
            // to Database" step persists the ProcessDocuments SQL row (that only happens via
            // SaveProcessAnalysis, called right after this succeeds). At that point the structured
            // index/PDF already exist in blob storage even though no SQL row exists yet — so create a
            // minimal row here instead of 404ing; SaveProcessAnalysis will fill in chapters/steps
            // normally afterwards, exactly as if the row had existed all along.
            ProcessDocumentStructure? storageDocForNewRecord = null;
            if (record == null)
            {
                storageDocForNewRecord = await GetStructuredDocumentWithFallbackAsync(tenantGuid.Value.ToString("D"), documentId, cancellationToken);
                if (storageDocForNewRecord == null)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.NotFound, "DocumentNotFound",
                        $"Process document '{documentId}' was not found.", cancellationToken);
                }

                record = new Models.Processes.ProcessDocumentRecord
                {
                    ProcessDocumentId = procGuid,
                    TenantId = tenantGuid.Value,
                    Title = (!string.IsNullOrWhiteSpace(storageDocForNewRecord.ProcessName) ? storageDocForNewRecord.ProcessName : "Process Document").Trim(),
                    Status = "Structured",
                    CreatedDate = DateTime.UtcNow,
                };
                db.ProcessDocuments.Add(record);

                // Persist the new ProcessDocumentRecord by itself first. Otherwise EF Core detects a
                // circular FK dependency once the new Skill (added further below) references this
                // record via SourceProcessDocumentId while this record references the Skill back via
                // CapabilitySkillId — both rows being newly-added makes the insert order ambiguous.
                await db.SaveChangesAsync(cancellationToken);
            }

            var departmentExists = await db.Departments.AnyAsync(
                d => d.DepartmentId == departmentGuid && d.TenantId == tenantGuid.Value, cancellationToken);
            if (!departmentExists)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidDepartmentId",
                    $"departmentId '{departmentGuid}' does not reference an existing Department for this tenant.", cancellationToken);
            }

            // Persists who authored this process — distinct from ScopedDepartments/
            // AppliesToAllDepartments, which track who must FOLLOW it, not who wrote it.
            record.DepartmentId = departmentGuid;

            // Reuse the real, already-extracted source PDF + chapter/step outline instead of
            // re-scraping or re-uploading anything.
            var storageDoc = storageDocForNewRecord ?? await GetStructuredDocumentWithFallbackAsync(tenantGuid.Value.ToString("D"), documentId, cancellationToken);
            var outlineModules = record.Chapters
                .OrderBy(c => c.ChapterNumber)
                .Select(c => new CourseOutlineModule
                {
                    Title = $"{c.ChapterNumber}. {c.Title}",
                    Lessons = record.Steps
                        .Where(s => s.ProcessChapterId == c.ProcessChapterId)
                        .OrderBy(s => s.OrderIndex)
                        .Select(s => s.Name)
                        .ToList(),
                })
                .ToList();

            var skill = record.CapabilitySkillId.HasValue
                ? await db.Skills.FirstOrDefaultAsync(s => s.SkillId == record.CapabilitySkillId.Value, cancellationToken)
                : null;
            var alreadyExisted = skill != null;

            skill ??= new Models.OrgStructure.Skill
            {
                SkillId = Guid.NewGuid(),
                TenantId = tenantGuid.Value,
                CreatedDate = DateTime.UtcNow,
            };

            // A Policy document goes into its own "policies" catalog tab instead of
            // "department-processes", so HR doesn't have to sift through operational
            // workflows to find company policies (2026-11-18).
            skill.Category = string.Equals(record.DocumentType, "Policy", StringComparison.OrdinalIgnoreCase)
                ? "policies"
                : "department-processes";
            skill.Name = record.Title;
            skill.Description = record.Description;
            skill.AssignmentScope = "DEPARTMENT_ESSENTIAL";
            skill.IsActive = true;
            // SourceFile.StoragePath comes back as "{containerName}/{blobPath}" (see
            // ProcessDocumentStorageService.UploadSourcePdfAsync), but SkillDocumentStorageService
            // (used by GetSkillDocumentFunction) resolves the container from TenantId itself and
            // expects a container-relative path — strip the leading "{containerName}/" so the
            // existing "Generar curso"/document download flow can find the blob.
            // Prefer the "enriched" PDF (index + extracted content + matched images, generated at
            // save-analysis time) over the original source PDF, so Studio's course-generation
            // pipeline gets pre-structured, correctly-illustrated content for every Engram.
            var rawStoragePath = record.EnrichedPdfStoragePath ?? storageDoc?.SourceFile?.StoragePath ?? record.StorageBlobPath;
            var containerPrefix = tenantGuid.Value.ToString("D").ToLowerInvariant() + "/";
            skill.DocumentStoragePath = rawStoragePath != null && rawStoragePath.ToLowerInvariant().StartsWith(containerPrefix)
                ? rawStoragePath[containerPrefix.Length..]
                : rawStoragePath;
            skill.DocumentFileName = record.EnrichedPdfFileName ?? storageDoc?.SourceFile?.FileName ?? $"{record.Title}.pdf";
            skill.SourceOutlineJson = outlineModules.Count > 0 ? JsonSerializer.Serialize(outlineModules) : null;
            skill.SourceOutlineSource = "scraped";
            skill.SourceProcessDocumentId = procGuid;
            skill.UpdatedDate = DateTime.UtcNow;

            if (!alreadyExisted)
            {
                db.Skills.Add(skill);
            }

            record.CapabilitySkillId = skill.SkillId;

            await db.SaveChangesAsync(cancellationToken);

            var response = new SaveProcessAsCapabilityResponse { SkillId = skill.SkillId, AlreadyExisted = alreadyExisted };
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save process {DocumentId} as a capability", documentId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "SaveProcessAsCapabilityFailure",
                $"Error saving process as capability: {ex.Message}", cancellationToken);
        }
    }

    /// <summary>Lists the saved, scoped skill training requirements for a process (Step 4 "Save" results).</summary>
    [Function("GetProcessSkillRequirements")]
    public async Task<HttpResponseData> RunGetProcessSkillRequirementsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "process-documents/{documentId}/skill-requirements")]
        HttpRequestData request,
        string documentId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable",
                "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidDocumentId",
                $"'{documentId}' is not a valid process document ID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var records = await db.ProcessSkillRequirements
            .AsNoTracking()
            .Include(r => r.ScopedDepartments)
            .Include(r => r.ScopedJobRoles)
            .Where(r => r.ProcessDocumentId == procGuid)
            .OrderBy(r => r.SkillName)
            .Select(r => new ProcessSkillRequirementResponse
            {
                ProcessSkillRequirementId = r.ProcessSkillRequirementId,
                ProcessDocumentId = r.ProcessDocumentId,
                SkillName = r.SkillName,
                Category = r.Category,
                IsAiSkill = r.IsAiSkill,
                Reason = r.Reason,
                AppliesToAllDepartments = r.AppliesToAllDepartments,
                IsRequired = r.IsRequired,
                DepartmentIds = r.ScopedDepartments.Select(d => d.DepartmentId.ToString()).ToList(),
                JobRoleIds = r.ScopedJobRoles.Select(jr => jr.JobRoleId.ToString()).ToList(),
                MatchedSkillId = r.MatchedSkillId != null ? r.MatchedSkillId.ToString() : null,
            })
            .ToListAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, records, cancellationToken: cancellationToken);
    }

    /// <summary>Removes a previously saved scoped skill training requirement.</summary>
    [Function("DeleteProcessSkillRequirement")]
    public async Task<HttpResponseData> RunDeleteProcessSkillRequirementAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "process-documents/{documentId}/skill-requirements/{requirementId}")]
        HttpRequestData request,
        string documentId,
        string requirementId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "DbUnavailable",
                "Database context factory is not configured.", cancellationToken);
        }

        if (!Guid.TryParse(documentId, out var procGuid) || !Guid.TryParse(requirementId, out var reqGuid))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidId", "Invalid document or requirement ID.", cancellationToken);
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var record = await db.ProcessSkillRequirements
            .FirstOrDefaultAsync(r => r.ProcessSkillRequirementId == reqGuid && r.ProcessDocumentId == procGuid, cancellationToken);

        if (record == null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "RequirementNotFound", "Skill requirement not found.", cancellationToken);
        }

        db.ProcessSkillRequirements.Remove(record);
        await db.SaveChangesAsync(cancellationToken);

        await RefreshProcessUniqueSkillsCountAsync(db, procGuid, cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { success = true }, cancellationToken: cancellationToken);
    }

    /// <summary>Recomputes and persists dbo.ProcessDocument.UniqueSkillsCount from the actual accepted/linked
    /// dbo.ProcessSkillRequirement rows for this document, so the process list's "Skills Matrix" count always
    /// reflects what was really linked (via "Vincular al Proceso"), regardless of which analysis path
    /// (per-step vs. process-wide) produced the recommendations.</summary>
    private static async Task RefreshProcessUniqueSkillsCountAsync(HumanOsDbContext db, Guid processDocumentId, CancellationToken cancellationToken)
    {
        var uniqueCount = await db.ProcessSkillRequirements
            .Where(r => r.ProcessDocumentId == processDocumentId)
            .Select(r => r.SkillName)
            .Distinct()
            .CountAsync(cancellationToken);

        var proc = await db.ProcessDocuments.FirstOrDefaultAsync(p => p.ProcessDocumentId == processDocumentId, cancellationToken);
        if (proc != null && proc.UniqueSkillsCount != uniqueCount)
        {
            proc.UniqueSkillsCount = uniqueCount;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Converts the AI's raw labeled items for one classification category into CodedListItem entries
    /// with stable IDs in the form [ProcessCode]-[StepCode]-[CategoryPrefix][NN], assigned here (never by the
    /// AI) so IDs never change across re-analysis.</summary>
    private static List<CodedListItem> BuildCodedList(
        List<ClassifiedItemDto> items,
        string processCode,
        string stepCode,
        string categoryPrefix)
    {
        var source = items is { Count: > 0 } ? items : [new ClassifiedItemDto { Label = "None identified in the source" }];
        return source
            .Select((item, idx) => new CodedListItem
            {
                Id = $"{processCode}-{stepCode}-{categoryPrefix}{idx + 1:D2}",
                Label = item.Label
            })
            .ToList();
    }

    private static async Task<Guid?> ResolveTenantGuidAsync(
        string? organizationId,
        string? userId,
        HumanOsDbContext db,
        CancellationToken cancellationToken)
    {
        // Prefer resolving via the authenticated person's own Person.TenantId FIRST: this is the only
        // unambiguous signal, since the Azure AD "tid" (directory id) is shared across every tenant
        // hosted under that same Azure AD directory and can coincidentally collide with a totally
        // different tenant's internal TenantId PK. A real production bug happened from exactly this:
        // one tenant's Azure AD tid equaled ANOTHER tenant's internal TenantId, so checking TenantId
        // directly resolved uploads to the wrong tenant's storage key while reads (using the correct
        // internal TenantId from the authenticated app context) looked under the right one, causing a
        // permanent 404 on the structured-document fetch right after upload.
        // Only match the Person by their own AzureOid. Matching on AzureTid (the Azure AD directory id)
        // is unsafe: that id is shared by every tenant hosted under the same Azure AD directory, so it
        // can return an arbitrary, unrelated person's record and silently resolve to the wrong tenant.
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var person = await db.People
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.AzureOid == userId && p.TenantId != null, cancellationToken);
            if (person?.TenantId != null) return person.TenantId.Value;
        }

        if (!string.IsNullOrWhiteSpace(organizationId))
        {
            var tenant = await db.Tenants
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.AzureTenantId == organizationId, cancellationToken);
            if (tenant != null) return tenant.TenantId;
        }

        if (Guid.TryParse(organizationId, out var parsedGuid))
        {
            var exists = await db.Tenants.AnyAsync(t => t.TenantId == parsedGuid, cancellationToken);
            if (exists)
            {
                return parsedGuid;
            }
        }

        return null;
    }

    /// <summary>Computes git-diff-style aggregate line counts (added/removed) across a set of accepted
    /// step changes, by LCS-diffing each changed step's Old/NewSourceContent line-by-line. Used instead of
    /// a raw step-count percentage (e.g. "18% of steps changed"), which overstates the real size of small
    /// wording edits — a one-line tweak to a 40-line step would count as "100% of that step changed."</summary>
    private static (int LinesAdded, int LinesRemoved) ComputeLineDiffCounts(IEnumerable<ProcessVersionStepChange> changes)
    {
        var totalAdded = 0;
        var totalRemoved = 0;

        foreach (var change in changes)
        {
            switch (change.Status)
            {
                case "added":
                    totalAdded += SplitLines(change.NewSourceContent).Length;
                    break;
                case "removed":
                    totalRemoved += SplitLines(change.OldSourceContent).Length;
                    break;
                case "modified":
                    var (added, removed) = DiffLineCounts(change.OldSourceContent, change.NewSourceContent);
                    totalAdded += added;
                    totalRemoved += removed;
                    break;
                // "unchanged" contributes nothing.
            }
        }

        return (totalAdded, totalRemoved);
    }

    private static string[] SplitLines(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Classic LCS-based line diff (same approach as `diff`/git's default algorithm) — counts
    /// how many lines of <paramref name="oldText"/> were removed and how many lines of
    /// <paramref name="newText"/> were added to turn one into the other.</summary>
    private static (int Added, int Removed) DiffLineCounts(string? oldText, string? newText)
    {
        var oldLines = SplitLines(oldText);
        var newLines = SplitLines(newText);
        var n = oldLines.Length;
        var m = newLines.Length;

        // Standard O(n*m) LCS length table — step source texts are a few dozen lines at most, so this
        // stays cheap even aggregated across every changed step in a version apply.
        var lcs = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
        {
            for (var j = m - 1; j >= 0; j--)
            {
                lcs[i, j] = oldLines[i] == newLines[j]
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var commonLines = lcs[0, 0];
        return (Added: m - commonLines, Removed: n - commonLines);
    }

    /// <summary>
    /// Resolves the CANONICAL storage org key for a request's organization id, using the exact same
    /// DB-backed resolution (<see cref="ResolveTenantGuidAsync"/>) that <c>GetProcessDocumentDetail</c>
    /// uses to read a document. Callers that both READ and WRITE the structured document (e.g. to
    /// persist the process-wide learning recommendation) must resolve this key FIRST and use it for
    /// both operations — attempting a direct storage lookup by the raw org id header first (as a
    /// previous implementation did) can find a stale/orphaned copy saved under the wrong key and keep
    /// perpetuating the mismatch, since detail reads always resolve via the DB Tenant/Person tables.
    /// </summary>
    private async Task<string> ResolveCanonicalStorageOrgIdAsync(
        string organizationId,
        string? userId,
        CancellationToken cancellationToken)
    {
        if (_dbContextFactory != null)
        {
            try
            {
                await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                var tenantGuid = await ResolveTenantGuidAsync(organizationId, userId, db, cancellationToken);
                if (tenantGuid.HasValue)
                {
                    return tenantGuid.Value.ToString("D").ToLowerInvariant();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ResolveCanonicalStorageOrgIdAsync: failed to resolve canonical tenant for orgId {OrgId}", organizationId);
            }
        }

        return organizationId.ToLowerInvariant();
    }

    private async Task<ProcessDocumentStructure?> GetStructuredDocumentWithFallbackAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken)
    {
        var normalized = organizationId.ToLowerInvariant();
        var structured = await _storageService.GetStructuredResultAsync(normalized, documentId, cancellationToken);
        if (structured != null) return structured;

        if (_dbContextFactory != null)
        {
            try
            {
                using var db = _dbContextFactory.CreateDbContext();
                Guid? parsedOrgGuid = Guid.TryParse(organizationId, out var parsedG) ? parsedG : null;
                var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t =>
                    (parsedOrgGuid.HasValue && t.TenantId == parsedOrgGuid.Value) || t.AzureTenantId == organizationId, cancellationToken);

                if (tenant != null)
                {
                    if (parsedOrgGuid.HasValue && parsedOrgGuid.Value == tenant.TenantId && !string.IsNullOrWhiteSpace(tenant.AzureTenantId))
                    {
                        var altKey = tenant.AzureTenantId.ToLowerInvariant();
                        structured = await _storageService.GetStructuredResultAsync(altKey, documentId, cancellationToken);
                        if (structured != null) return structured;
                    }
                    else if (!string.IsNullOrWhiteSpace(tenant.AzureTenantId) && string.Equals(tenant.AzureTenantId, organizationId, StringComparison.OrdinalIgnoreCase))
                    {
                        var altKey = tenant.TenantId.ToString("D").ToLowerInvariant();
                        structured = await _storageService.GetStructuredResultAsync(altKey, documentId, cancellationToken);
                        if (structured != null) return structured;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed fallback lookup in GetStructuredDocumentWithFallbackAsync for orgId {OrgId}", organizationId);
            }
        }

        return structured;
    }
}
