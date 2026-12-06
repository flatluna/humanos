using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

public sealed class BuddyVoiceSessionRequest
{
    public Guid? PersonId { get; set; }

    public string? PersonName { get; set; }

    /// <summary>"en" | "es" — defaults to Spanish.</summary>
    public string? LanguageCode { get; set; }
}

public sealed class BuddyVoiceSdpRequest
{
    public string ClientSecret { get; set; } = string.Empty;
    public string Sdp { get; set; } = string.Empty;
}

public sealed class BuddyVoiceSdpResponse
{
    public string Sdp { get; set; } = string.Empty;
}

/// <summary>
/// Buddy (2026-09-22) — mints a short-lived Azure OpenAI Realtime session
/// for the employee portal's main-page voice companion (replaces the
/// previous static "Mia" card). Grounded in the employee's own profile,
/// skills, CQI score, objectives, achievements/completed classes,
/// department and manager (see <see cref="BuddyContextBuilder"/>) — never
/// a course/lesson, and never a grading channel. Same WebRTC ephemeral-
/// token pattern as VoiceTutorSessionFunction: the real Azure OpenAI API
/// key never leaves this backend.
/// </summary>
public sealed class BuddyVoiceSessionFunction
{
    private readonly RealtimeVoiceSessionService _voiceSessionService;
    private readonly BuddyContextBuilder _buddyContextBuilder;
    private readonly PersonService _personService;
    private readonly WebGroundingSearchService _webGroundingService;
    private readonly TenantQuotaService _quotaService;

    public BuddyVoiceSessionFunction(
        RealtimeVoiceSessionService voiceSessionService,
        BuddyContextBuilder buddyContextBuilder,
        PersonService personService,
        WebGroundingSearchService webGroundingService,
        TenantQuotaService quotaService)
    {
        _voiceSessionService = voiceSessionService;
        _buddyContextBuilder = buddyContextBuilder;
        _personService = personService;
        _webGroundingService = webGroundingService;
        _quotaService = quotaService;
    }

    [Function("BuddyVoiceSession")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "humanos/buddy/voice-session")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        if (!_voiceSessionService.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "BuddyNotConfigured",
                "Buddy is not configured (missing AzureOpenAIRealtimeDeploymentName/AzureOpenAIApiKey settings).",
                cancellationToken);
        }

        BuddyVoiceSessionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<BuddyVoiceSessionRequest>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        body ??= new BuddyVoiceSessionRequest();

        var employeeId = body.PersonId ?? await ResolveAuthenticatedEmployeeIdAsync(request, cancellationToken);
        var isEnglish = string.Equals(body.LanguageCode, "en", StringComparison.OrdinalIgnoreCase);

        // Quota enforcement (2026-10-04) — Buddy voice minutes/month per
        // employee, configured per tenant via the admin "Quotas" page (see
        // QuotaCatalog/TenantQuotaService). Text chat (BuddyChatFunction,
        // same skills/tools) is never subject to this — only the more
        // expensive Realtime voice channel. Fails OPEN (lets the call
        // through) if the employee/tenant can't be resolved, same
        // best-effort posture as the rest of this function's identity
        // resolution.
        if (employeeId.HasValue)
        {
            var person = await _personService.GetByIdAsync(employeeId.Value, cancellationToken);
            if (person?.TenantId is Guid tenantId)
            {
                var (exceeded, usedSeconds, limitSeconds) = await _quotaService.HasExceededBuddyVoiceQuotaAsync(
                    tenantId, employeeId.Value, cancellationToken);
                if (exceeded)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request,
                        HttpStatusCode.TooManyRequests,
                        "VoiceQuotaExceeded",
                        isEnglish
                            ? $"You've used your Buddy voice time for this month ({usedSeconds / 60}/{limitSeconds / 60} min). Keep going with Buddy's text chat instead."
                            : $"Ya usaste tu tiempo de voz de Buddy este mes ({usedSeconds / 60}/{limitSeconds / 60} min). Continúa con el chat de texto de Buddy.",
                        cancellationToken);
                }
            }
        }

        var instructions = await _buddyContextBuilder.BuildInstructionsAsync(employeeId, body.PersonName, isEnglish, cancellationToken);
        var tools = _webGroundingService.IsConfigured ? BuildTools() : null;

        try
        {
            var session = await _voiceSessionService.CreateEphemeralSessionAsync(instructions, cancellationToken, tools);

            return await FunctionResponseFactory.SuccessResponseAsync(request, new VoiceTutorSessionResponseDto
            {
                ClientSecret = session.ClientSecret,
                RealtimeCallsUrl = session.RealtimeCallsUrl,
                Model = session.Model,
                Voice = session.Voice,
                ExpiresAtUnixSeconds = session.ExpiresAtUnixSeconds
            }, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadGateway, "VoiceSessionMintFailed", ex.Message, cancellationToken);
        }
    }

    [Function("BuddyVoiceSdp")]
    public async Task<HttpResponseData> RunSdpAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "humanos/buddy/voice-session/sdp")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        BuddyVoiceSdpRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<BuddyVoiceSdpRequest>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.ClientSecret) || string.IsNullOrWhiteSpace(body.Sdp))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "ClientSecret and Sdp are required.", cancellationToken);
        }

        try
        {
            var (answerSdp, _) = await _voiceSessionService.NegotiateSdpAsync(
                body.ClientSecret, body.Sdp, usesTools: true, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, new BuddyVoiceSdpResponse { Sdp = answerSdp }, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadGateway, "BuddyVoiceSdpNegotiationFailed", ex.Message, cancellationToken);
        }
    }

    private async Task<Guid?> ResolveAuthenticatedEmployeeIdAsync(HttpRequestData request, CancellationToken cancellationToken)
    {
        if (request.Headers.TryGetValues("X-Azure-OID", out var oidValues) && !string.IsNullOrWhiteSpace(oidValues.FirstOrDefault()) &&
            request.Headers.TryGetValues("X-Azure-TID", out var tidValues) && !string.IsNullOrWhiteSpace(tidValues.FirstOrDefault()))
        {
            var person = await _personService.GetByAzureIdentityAsync(oidValues.First(), tidValues.First(), cancellationToken);
            if (person is not null)
            {
                return person.PersonId;
            }
        }

        return null;
    }

    /// <summary>Buddy's only Realtime tool (2026-09-28): lets the model search the live
    /// web via Perplexity Sonar (see BuddyWebSearchFunction/WebGroundingSearchService) instead
    /// of ever inventing external facts. The browser executes the actual call (it can't reach
    /// the Perplexity API key directly) and answers back with a function_call_output
    /// over the Realtime data channel — same pattern as EngramReviewAgent's
    /// search_other_chapters tool.</summary>
    private static object[] BuildTools() =>
    [
        new
        {
            type = "function",
            name = "search_the_web",
            description = "Searches the live web for current, real information (industry facts, definitions, best practices, general knowledge) needed to answer the employee's question without inventing anything.",
            parameters = new
            {
                type = "object",
                properties = new
                {
                    query = new { type = "string", description = "The search query." }
                },
                required = new[] { "query" }
            }
        }
    ];
}
