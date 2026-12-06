using System.Text.Json;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Motivation.Models;
using HumanOS.EnterpriseEvolution.Communication.Models;
using HumanOS.EnterpriseEvolution.Organization.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

public sealed class RoleMotivationService
{
    private readonly HumanOsDbContext _db;
    private readonly RoleCardService _roleCards;
    private readonly RoleMotivationContextAgent _agent;

    public RoleMotivationService(HumanOsDbContext db, RoleCardService roleCards, RoleMotivationContextAgent agent)
    {
        _db = db;
        _roleCards = roleCards;
        _agent = agent;
    }

    public async Task<List<RoleMotivationQuestionnaireResponse>> ListAsync(
        Guid initiativeId, CancellationToken cancellationToken = default)
    {
        var rows = await _db.Set<RoleMotivationQuestionnaire>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && x.Status != RoleMotivationQuestionnaireStatus.Retired)
            .OrderByDescending(x => x.GeneratedAtUtc)
            .ToListAsync(cancellationToken);
        var responses = new List<RoleMotivationQuestionnaireResponse>();
        foreach (var row in rows) responses.Add(await MapAsync(row, cancellationToken));
        return responses;
    }

    public async Task<RoleMotivationQuestionnaireResponse> GenerateAsync(
        Guid roleCardId, string language, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var card = await _roleCards.GetByIdAsync(roleCardId, cancellationToken)
            ?? throw new InvalidOperationException("Role Card was not found.");
        if (card.Status != RoleCardStatus.Published)
            throw new InvalidOperationException("Publish the Role Card before designing Motivation.");
        var initiativeId = await _db.ChangeNarrativeVersions.AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == card.NarrativeVersionId)
            .Select(x => x.InitiativeId).SingleAsync(cancellationToken);
        var unchanged = await _db.ChangeNarrativeVersions.AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == card.NarrativeVersionId)
            .Select(x => x.NotChangingStatement ?? string.Empty)
            .SingleAsync(cancellationToken);
        var context = await _agent.ExtractAsync(card, unchanged, language, cancellationToken);
        var questions = BuildTemplates(context, language);
        var now = DateTime.UtcNow;

        var previous = await _db.Set<RoleMotivationQuestionnaire>()
            .Where(x => x.RoleCardId == roleCardId && x.RoleCardVersion == card.Version
                && x.TemplateVersion == 1)
            .ToListAsync(cancellationToken);
        if (previous.Any(x => x.Status == RoleMotivationQuestionnaireStatus.Approved))
            throw new InvalidOperationException("This Role Card already has an approved Motivation questionnaire. Publish a new Role Card version to regenerate it.");
        _db.RemoveRange(previous);

        var questionnaire = new RoleMotivationQuestionnaire
        {
            QuestionnaireId = Guid.NewGuid(),
            TenantId = card.TenantId,
            InitiativeId = initiativeId,
            RoleCardId = roleCardId,
            RoleCardVersion = card.Version,
            LanguageCode = language,
            ContextJson = JsonSerializer.Serialize(context),
            QuestionnaireJson = JsonSerializer.Serialize(questions),
            Status = RoleMotivationQuestionnaireStatus.Draft,
            GeneratedAtUtc = now,
            GeneratedByPersonId = actingPersonId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        _db.Add(questionnaire);
        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(questionnaire, cancellationToken);
    }

    public async Task<RoleMotivationQuestionnaireResponse> ApproveAsync(
        Guid questionnaireId, ApproveRoleMotivationRequest request, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _db.Set<RoleMotivationQuestionnaire>()
            .SingleAsync(x => x.QuestionnaireId == questionnaireId, cancellationToken);
        if (row.Status != RoleMotivationQuestionnaireStatus.Draft)
            throw new InvalidOperationException("Only Draft Motivation questionnaires can be approved.");
        row.Status = RoleMotivationQuestionnaireStatus.Approved;
        row.ApprovedAtUtc = DateTime.UtcNow;
        row.ApprovedByPersonId = actingPersonId;
        row.ApprovalNotes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        row.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<RoleMotivationQuestionnaireResponse> UpdateDraftAsync(
        Guid questionnaireId, UpdateRoleMotivationQuestionnaireRequest request,
        Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _db.Set<RoleMotivationQuestionnaire>()
            .SingleAsync(x => x.QuestionnaireId == questionnaireId, cancellationToken);
        if (row.Status != RoleMotivationQuestionnaireStatus.Draft)
        {
            var delivered = await _db.Set<RoleCommunicationAssignment>()
                .AnyAsync(x => x.RoleCardId == row.RoleCardId
                    && x.RoleCardVersion == row.RoleCardVersion
                    && x.Status != RoleCommunicationStatus.ReadyToSend
                    && x.Status != RoleCommunicationStatus.Cancelled
                    && x.Status != RoleCommunicationStatus.Superseded, cancellationToken);
            if (delivered)
                throw new InvalidOperationException("This questionnaire is approved and already linked to delivered communication. Publish a new Role Card version to revise it.");
            row.Status = RoleMotivationQuestionnaireStatus.Draft;
            row.ApprovedAtUtc = null;
            row.ApprovedByPersonId = null;
            row.ApprovalNotes = null;
        }

        var baselineFactors = new[] { "E1", "I1", "I2", "I3", "I4", "E2", "E3", "E4" };
        var questions = request.Questions.Select(x => new RoleMotivationQuestion
        {
            FactorCode = x.FactorCode.Trim().ToUpperInvariant(),
            Prompt = x.Prompt.Trim(),
            Options = x.Options.Select(o => o.Trim()).Where(o => o.Length > 0).ToList(),
            ClarityGate = x.ClarityGate,
            LowScoreCommentPrompt = string.IsNullOrWhiteSpace(x.LowScoreCommentPrompt) ? "What would have to change?" : x.LowScoreCommentPrompt.Trim(),
            HighScoreCommentPrompt = string.IsNullOrWhiteSpace(x.HighScoreCommentPrompt) ? "Anything you would like to add?" : x.HighScoreCommentPrompt.Trim(),
            ActionOwner = x.ActionOwner.Trim(),
        }).ToList();
        if (questions.Count != baselineFactors.Length
            || questions.Any(x => string.IsNullOrWhiteSpace(x.Prompt))
            || questions.Select(x => x.FactorCode).Distinct().Count() != baselineFactors.Length
            || baselineFactors.Any(code => !questions.Any(x => x.FactorCode == code))
            || questions.Any(x => x.Options.Count != 5)
            || questions.Count(x => x.ClarityGate) != 1
            || questions.Single(x => x.ClarityGate).FactorCode != "E1")
            throw new InvalidOperationException("All eight baseline factors are mandatory: keep every factor exactly once, five anchors per question, and E1 as the single clarity gate.");
        if (questions.Any(x => string.IsNullOrWhiteSpace(x.ActionOwner)))
            throw new InvalidOperationException("Every factor needs an action owner.");

        row.QuestionnaireJson = JsonSerializer.Serialize(questions);
        row.UpdatedAtUtc = DateTime.UtcNow;
        row.GeneratedByPersonId = actingPersonId;
        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(row, cancellationToken);
    }

    public async Task<RoleMotivationParticipationResponse> StartParticipationAsync(
        Guid questionnaireId, StartRoleMotivationRequest request, Guid personId, CancellationToken cancellationToken = default)
    {
        if (!request.OptedIn)
            throw new InvalidOperationException("Participation requires explicit opt-in.");
        var questionnaire = await _db.Set<RoleMotivationQuestionnaire>()
            .SingleAsync(x => x.QuestionnaireId == questionnaireId
                && x.Status == RoleMotivationQuestionnaireStatus.Approved, cancellationToken);
        var assignment = await _db.Set<RoleCommunicationAssignment>()
            .SingleAsync(x => x.CommunicationAssignmentId == request.CommunicationAssignmentId
                && x.PersonId == personId, cancellationToken);
        if (assignment.Status != RoleCommunicationStatus.Acknowledged
            || assignment.RoleCardId != questionnaire.RoleCardId
            || assignment.RoleCardVersion != questionnaire.RoleCardVersion
            || assignment.AcknowledgedRoleCardVersion != questionnaire.RoleCardVersion)
            throw new InvalidOperationException("Acknowledge the matching communication before starting Motivation.");

        var response = await _db.Set<RoleMotivationResponse>()
            .SingleOrDefaultAsync(x => x.QuestionnaireId == questionnaireId
                && x.CommunicationAssignmentId == assignment.CommunicationAssignmentId
                && x.PersonId == personId, cancellationToken);
        if (response is null)
        {
            var now = DateTime.UtcNow;
            response = new RoleMotivationResponse
            {
                ResponseId = Guid.NewGuid(),
                TenantId = questionnaire.TenantId,
                QuestionnaireId = questionnaireId,
                CommunicationAssignmentId = assignment.CommunicationAssignmentId,
                PersonId = personId,
                OptedIn = true,
                StartedAtUtc = now,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            _db.Add(response);
            await _db.SaveChangesAsync(cancellationToken);
        }
        return await MapParticipationAsync(response, cancellationToken);
    }

    public async Task<List<RoleMotivationResponseSummary>> ListResultsAsync(
        Guid initiativeId, CancellationToken cancellationToken = default)
    {
        var rows = await _db.Set<RoleMotivationResponse>()
            .AsNoTracking()
            .Where(x => x.QuestionnaireId != Guid.Empty
                && _db.Set<RoleMotivationQuestionnaire>().Any(q =>
                    q.QuestionnaireId == x.QuestionnaireId && q.InitiativeId == initiativeId))
            .OrderByDescending(x => x.UpdatedAtUtc)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0) return [];
        var questionnaireIds = rows.Select(x => x.QuestionnaireId).ToList();
        var questionnaireRoles = await _db.Set<RoleMotivationQuestionnaire>().AsNoTracking()
            .Where(x => questionnaireIds.Contains(x.QuestionnaireId))
            .Select(x => new { x.QuestionnaireId, RoleName = x.RoleCard.JobRole.Title })
            .ToDictionaryAsync(x => x.QuestionnaireId, x => x.RoleName, cancellationToken);
        var assignmentIds = rows.Select(x => x.CommunicationAssignmentId).ToList();
        var assignments = await _db.Set<RoleCommunicationAssignment>().AsNoTracking()
            .Where(x => assignmentIds.Contains(x.CommunicationAssignmentId))
            .Select(x => new { x.CommunicationAssignmentId, x.PersonId, x.ManagerId })
            .ToDictionaryAsync(x => x.CommunicationAssignmentId, cancellationToken);
        var personIds = assignments.Values.Select(x => x.PersonId)
            .Concat(assignments.Values.Select(x => x.ManagerId).Where(x => x.HasValue).Select(x => x!.Value))
            .Distinct().ToList();
        var profiles = await _db.PersonProfiles.AsNoTracking()
            .Where(x => personIds.Contains(x.PersonId))
            .ToDictionaryAsync(x => x.PersonId, x => x.DisplayName, cancellationToken);
        var emails = await _db.People.AsNoTracking()
            .Where(x => personIds.Contains(x.PersonId))
            .ToDictionaryAsync(x => x.PersonId, x => x.Email, cancellationToken);
        return rows.Select(response =>
        {
            var assignment = assignments.GetValueOrDefault(response.CommunicationAssignmentId);
            return new RoleMotivationResponseSummary
            {
                ResponseId = response.ResponseId,
                QuestionnaireId = response.QuestionnaireId,
                PersonId = response.PersonId,
                PersonName = profiles.GetValueOrDefault(response.PersonId)
                    ?? emails.GetValueOrDefault(response.PersonId)
                    ?? response.PersonId.ToString(),
                RoleName = questionnaireRoles.GetValueOrDefault(response.QuestionnaireId) ?? "Role",
                ManagerId = assignment?.ManagerId,
                ManagerName = assignment?.ManagerId is Guid managerId
                    ? profiles.GetValueOrDefault(managerId) ?? emails.GetValueOrDefault(managerId)
                    : null,
                Status = response.Status,
                Result = string.IsNullOrWhiteSpace(response.ResultJson)
                    ? null
                    : JsonSerializer.Deserialize<RoleMotivationResult>(response.ResultJson),
                StartedAtUtc = response.StartedAtUtc,
                CompletedAtUtc = response.CompletedAtUtc,
            };
        }).ToList();
    }

    public async Task<RoleMotivationParticipationResponse> GetParticipationAsync(
        Guid questionnaireId, Guid communicationAssignmentId, Guid personId, CancellationToken cancellationToken = default)
    {
        var response = await _db.Set<RoleMotivationResponse>()
            .SingleOrDefaultAsync(x => x.QuestionnaireId == questionnaireId
                && x.CommunicationAssignmentId == communicationAssignmentId
                && x.PersonId == personId, cancellationToken)
            ?? throw new InvalidOperationException("Motivation participation has not started.");
        return await MapParticipationAsync(response, cancellationToken);
    }

    public async Task<RoleMotivationParticipationResponse> SubmitAnswersAsync(
        Guid responseId, SubmitRoleMotivationRequest request, Guid personId, CancellationToken cancellationToken = default)
    {
        var response = await _db.Set<RoleMotivationResponse>()
            .SingleAsync(x => x.ResponseId == responseId && x.PersonId == personId, cancellationToken);
        if (response.Status != RoleMotivationResponseStatus.InProgress)
            return await MapParticipationAsync(response, cancellationToken);

        var questionnaire = await _db.Set<RoleMotivationQuestionnaire>()
            .SingleAsync(x => x.QuestionnaireId == response.QuestionnaireId, cancellationToken);
        var questions = JsonSerializer.Deserialize<List<RoleMotivationQuestion>>(questionnaire.QuestionnaireJson) ?? [];
        var byCode = questions.ToDictionary(x => x.FactorCode);
        var existing = JsonSerializer.Deserialize<List<RoleMotivationAnswer>>(response.AnswersJson) ?? [];
        var incoming = request.Answers
            .Select(x => new RoleMotivationAnswer
            {
                FactorCode = x.FactorCode.Trim().ToUpperInvariant(),
                Score = x.Score,
                Comment = string.IsNullOrWhiteSpace(x.Comment) ? null : x.Comment.Trim(),
            })
            .ToList();
        foreach (var answer in incoming)
        {
            if (!byCode.ContainsKey(answer.FactorCode) || answer.Score is < 1 or > 5)
                throw new InvalidOperationException("Each answer must reference a valid factor and choose one of its five anchors.");
            existing.RemoveAll(x => x.FactorCode == answer.FactorCode);
            existing.Add(answer);
        }

        var e1 = existing.SingleOrDefault(x => x.FactorCode == "E1");
        if (e1 is not null && !existing.Any(x => x.FactorCode != "E1"))
        {
            if (e1.Score <= 3)
            {
                response.Status = RoleMotivationResponseStatus.ClarityRequired;
                response.CompletedAtUtc = DateTime.UtcNow;
                var spanish = questionnaire.LanguageCode.StartsWith("es", StringComparison.OrdinalIgnoreCase);
                response.ResultJson = JsonSerializer.Serialize(new RoleMotivationResult
                {
                    ClarityScore = e1.Score,
                    FactorScores = new() { ["E1"] = e1.Score },
                    Actions =
                    [
                        new RoleMotivationAction
                        {
                            FactorCode = "E1",
                            OwnerType = "Manager",
                            Summary = spanish
                                ? "Aclarar qué cambia, qué se espera y cómo se verá un resultado aceptable antes de continuar."
                                : "Clarify what changes, what is expected, and what an acceptable result looks like before continuing.",
                        },
                    ],
                });
            }
            response.AnswersJson = JsonSerializer.Serialize(existing);
            response.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return await MapParticipationAsync(response, cancellationToken);
        }

        var required = byCode.Keys.Where(x => x != "E1").ToList();
        if (required.Any(x => !existing.Any(a => a.FactorCode == x)))
            throw new InvalidOperationException("Answer every remaining factor after the E1 clarity gate.");
        var scores = existing.ToDictionary(x => x.FactorCode, x => x.Score);
        var actions = BuildActions(scores, questionnaire.LanguageCode);
        var result = new RoleMotivationResult
        {
            ClarityScore = scores["E1"],
            MeaningfulnessScore = scores["I1"],
            WillingnessScore = scores["I2"],
            MotivationScore = Math.Min(scores["I1"], scores["I2"]),
            FactorScores = scores,
            Actions = actions,
        };
        response.Status = RoleMotivationResponseStatus.Completed;
        response.AnswersJson = JsonSerializer.Serialize(existing);
        response.ResultJson = JsonSerializer.Serialize(result);
        response.CompletedAtUtc = DateTime.UtcNow;
        response.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return await MapParticipationAsync(response, cancellationToken);
    }

    private static List<RoleMotivationQuestion> BuildTemplates(RoleMotivationContext c, string language)
    {
        var en = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        List<string> options(string factor) => en ? factor switch
        {
            "E1" => ["I still cannot explain what the change means for my work.", "I understand the change in general, but I am unclear about what I will personally need to do differently.", "I understand the main changes, but I am not yet clear about what good performance will look like.", "I can explain what I need to do differently in my role.", "I can explain the difference and distinguish an acceptable result from a good one."],
            "I1" => ["I cannot connect the change to anything that matters to me.", "I understand the business reason, but it does not connect with what I want from my work.", "Parts of the change appeal to me, while other parts feel like a loss.", "I can explain, in my own words, what the change gives me.", "The change fits where I want my work and development to go."],
            "I2" => ["I am not willing to follow the new approach.", "I will do it because it is required.", "I am willing to do some parts, but I have reservations about others.", "I am willing to follow the new approach.", "I want to do it and I am ready to begin."],
            "I3" => ["I do not think I can do this.", "Maybe with significant help, but not independently.", "I feel capable of some parts, but doubtful about others.", "I expect to succeed with normal learning and support.", "I am confident, based on previous experience, that I can do this."],
            "I4" => ["I do not think the change will succeed.", "I doubt it will succeed, although I am willing to be proved wrong.", "Some parts will work, but others depend on conditions that may not hold.", "I expect the change to succeed.", "I am confident it will succeed and can explain why."],
            "E2" => ["I am expected to do this on top of everything else without support.", "Some resources are available, but clearly not enough.", "I have what I need in some areas, but not consistently.", "I mainly have the time, tools, and support required.", "The resources are deliberate, including protected time and access to support."],
            "E3" => ["The environment works against the change.", "Nobody obstructs it, but nobody actively supports it.", "Support depends on the manager, team, or situation.", "The new expectations are clearly supported around me.", "Managers and colleagues actively reinforce the change."],
            _ => ["Mistakes would carry consequences, so I would avoid visible attempts.", "People say mistakes are acceptable, but I have not seen evidence I can rely on.", "It depends on the mistake or who becomes aware of it.", "I have seen mistakes during learning treated as opportunities to improve.", "Trying, reviewing, and learning from mistakes is expected."]
        } : factor switch
        {
            "E1" => ["Todavía no puedo explicar qué significa el cambio para mi trabajo.", "Entiendo el cambio en general, pero no qué debo hacer diferente.", "Entiendo los cambios principales, pero no cómo se verá un buen desempeño.", "Puedo explicar qué debo hacer diferente en mi rol.", "Puedo explicar la diferencia y distinguir un resultado aceptable de uno bueno."],
            "I1" => ["No veo relación entre este cambio y lo que me importa.", "Entiendo la razón del negocio, pero no conecta con lo que quiero de mi trabajo.", "Algunas partes me interesan y otras se sienten como una pérdida.", "Puedo explicar, con mis palabras, lo que me aporta este cambio.", "El cambio encaja con hacia dónde quiero llevar mi trabajo."],
            "I2" => ["No estoy dispuesto a seguir el nuevo enfoque.", "Lo haré porque es requerido.", "Estoy dispuesto en algunas partes, pero tengo reservas en otras.", "Estoy dispuesto a seguir el nuevo enfoque.", "Quiero hacerlo y estoy listo para comenzar."],
            "I3" => ["No creo que pueda hacerlo.", "Quizá con mucha ayuda, pero no de forma independiente.", "Me siento capaz en algunas partes, pero dudoso en otras.", "Espero lograrlo con aprendizaje y apoyo normales.", "Tengo confianza y experiencia previa que me dice que puedo hacerlo."],
            "I4" => ["No creo que el cambio funcionará.", "Dudo que funcione, aunque estoy dispuesto a comprobarlo.", "Algunas partes funcionarán, pero otras dependen de condiciones inciertas.", "Espero que el cambio tenga éxito.", "Confío en que tendrá éxito y puedo explicar por qué."],
            "E2" => ["Se espera que lo haga además de todo lo demás, sin apoyo.", "Hay algunos recursos, pero claramente no bastan.", "Tengo lo necesario en algunas áreas, no de forma consistente.", "En general tengo tiempo, herramientas y apoyo.", "Los recursos son deliberados, con tiempo protegido y acceso a apoyo."],
            "E3" => ["El entorno trabaja contra el cambio.", "Nadie lo bloquea, pero nadie lo apoya activamente.", "El apoyo depende del manager, equipo o situación.", "A mi alrededor se apoyan claramente las nuevas expectativas.", "Managers y colegas refuerzan activamente el cambio."],
            _ => ["Los errores tendrían consecuencias, por lo que evitaría intentos visibles.", "Dicen que se aceptan errores, pero no hay evidencia confiable.", "Depende del error o de quién se entere.", "He visto errores durante el aprendizaje tratados como oportunidades.", "Probar, revisar y aprender de errores es una parte esperada."]
        };

        return new[]
        {
            ("E1", en ? $"Thinking about {c.InitiativeName} and your {c.RoleName} role, which statement is closest to where you are?" : $"Pensando en {c.InitiativeName} y tu rol {c.RoleName}, ¿qué afirmación se acerca más a tu situación?", true),
            ("I1", en ? "What do these new work requirements mean for you personally?" : "¿Qué significan para ti personalmente estos nuevos requisitos de trabajo?", false),
            ("I2", en ? $"How willing are you to follow the new approach in {c.RoleName}?" : $"¿Qué tan dispuesto estás a seguir el nuevo enfoque en {c.RoleName}?", false),
            ("I3", en ? "How capable do you believe you are of successfully performing the new work requirements?" : "¿Qué tan capaz te consideras para cumplir exitosamente los nuevos requisitos de trabajo?", false),
            ("I4", en ? "Do you believe the redesigned approach will prepare you for the expected result?" : "¿Crees que el nuevo enfoque te preparará para lograr el resultado esperado?", false),
            ("E2", en ? "Do you have the time, tools, manager support, and access to support needed?" : "¿Tienes el tiempo, herramientas, apoyo del manager y acceso al soporte necesario?", false),
            ("E3", en ? "How is the environment around you responding to the new approach?" : "¿Cómo está respondiendo tu entorno al nuevo enfoque?", false),
            ("E4", en ? "What would happen if you made a mistake while practicing the new work?" : "¿Qué pasaría si cometieras un error mientras practicas el nuevo trabajo?", false),
        }.Select(x => new RoleMotivationQuestion
        {
            FactorCode = x.Item1,
            Prompt = x.Item2,
            Options = options(x.Item1),
            ClarityGate = x.Item3,
            LowScoreCommentPrompt = en ? "What would have to change?" : "¿Qué tendría que cambiar?",
            HighScoreCommentPrompt = en ? "Anything you would like to add?" : "¿Hay algo que quieras agregar?",
            ActionOwner = x.Item1 is "E1" or "I1" or "I2" or "I3" ? "Manager"
                : x.Item1 is "E2" or "E3" or "E4" ? "Organization" : "ChangeLead",
        }).ToList();
    }

    private static List<RoleMotivationAction> BuildActions(Dictionary<string, int> scores, string language)
    {
        var spanish = language.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        var managerFactors = new[] { "I1", "I2", "I3" };
        var organizationFactors = new[] { "E2", "E3", "E4" };
        var actions = managerFactors.Where(x => scores[x] <= 3)
            .Select(x => new RoleMotivationAction
            {
                FactorCode = x,
                OwnerType = "Manager",
                Summary = spanish
                    ? x switch
                    {
                        "I1" => "Conectar el cambio con el valor personal y profesional del colaborador.",
                        "I2" => "Conversar sobre reservas, expectativas y disposición para comenzar.",
                        _ => "Definir práctica, apoyo y evidencia que fortalezca la capacidad percibida.",
                    }
                    : x switch
                    {
                        "I1" => "Connect the change to the employee's personal and professional value.",
                        "I2" => "Discuss reservations, expectations, and willingness to begin.",
                        _ => "Define practice, support, and evidence that strengthen felt capability.",
                    },
            }).ToList();
        actions.AddRange(organizationFactors.Where(x => scores[x] <= 3).Select(x => new RoleMotivationAction
        {
            FactorCode = x,
            OwnerType = "Organization",
            Summary = spanish
                ? x switch
                {
                    "E2" => "Asegurar recursos, tiempo, herramientas y acceso al soporte requerido.",
                    "E3" => "Corregir señales, roles o incentivos que no refuercen el nuevo enfoque.",
                    _ => "Aclarar y demostrar un entorno seguro para practicar y aprender de errores.",
                }
                : x switch
                {
                    "E2" => "Secure the resources, time, tools, and access to required support.",
                    "E3" => "Correct signals, roles, or incentives that do not reinforce the new approach.",
                    _ => "Clarify and demonstrate a safe environment for practice and learning from mistakes.",
                },
        }));
        return actions;
    }

    private async Task<RoleMotivationParticipationResponse> MapParticipationAsync(
        RoleMotivationResponse response, CancellationToken cancellationToken)
    {
        var questionnaire = await _db.Set<RoleMotivationQuestionnaire>().AsNoTracking()
            .SingleAsync(x => x.QuestionnaireId == response.QuestionnaireId, cancellationToken);
        var roleName = await _db.RoleCards.AsNoTracking()
            .Where(x => x.RoleCardId == questionnaire.RoleCardId)
            .Select(x => x.JobRole.Title)
            .SingleAsync(cancellationToken);
        var questions = JsonSerializer.Deserialize<List<RoleMotivationQuestion>>(questionnaire.QuestionnaireJson) ?? [];
        var answers = JsonSerializer.Deserialize<List<RoleMotivationAnswer>>(response.AnswersJson) ?? [];
        var e1Passed = answers.SingleOrDefault(x => x.FactorCode == "E1")?.Score >= 4;
        return new RoleMotivationParticipationResponse
        {
            ResponseId = response.ResponseId,
            QuestionnaireId = questionnaire.QuestionnaireId,
            CommunicationAssignmentId = response.CommunicationAssignmentId,
            Status = response.Status,
            RoleName = roleName,
            Context = JsonSerializer.Deserialize<RoleMotivationContext>(questionnaire.ContextJson) ?? new(),
            VisibleQuestions = response.Status != RoleMotivationResponseStatus.InProgress
                ? []
                : e1Passed ? questions.Where(x => x.FactorCode != "E1").ToList() : questions.Where(x => x.FactorCode == "E1").ToList(),
            Answers = answers,
            Result = string.IsNullOrWhiteSpace(response.ResultJson)
                ? null
                : JsonSerializer.Deserialize<RoleMotivationResult>(response.ResultJson),
            StartedAtUtc = response.StartedAtUtc,
            CompletedAtUtc = response.CompletedAtUtc,
        };
    }

    private async Task<RoleMotivationQuestionnaireResponse> MapAsync(
        RoleMotivationQuestionnaire row, CancellationToken cancellationToken)
    {
        var roleName = await _db.RoleCards.AsNoTracking()
            .Where(x => x.RoleCardId == row.RoleCardId)
            .Select(x => x.JobRole.Title).SingleAsync(cancellationToken);
        var approvedByName = row.ApprovedByPersonId is Guid id
            ? await _db.People.Where(x => x.PersonId == id).Select(x => x.Email).FirstOrDefaultAsync(cancellationToken)
            : null;
        return new RoleMotivationQuestionnaireResponse
        {
            QuestionnaireId = row.QuestionnaireId,
            InitiativeId = row.InitiativeId,
            RoleCardId = row.RoleCardId,
            RoleName = roleName,
            RoleCardVersion = row.RoleCardVersion,
            TemplateVersion = row.TemplateVersion,
            Status = row.Status,
            LanguageCode = row.LanguageCode,
            Context = JsonSerializer.Deserialize<RoleMotivationContext>(row.ContextJson) ?? new(),
            Questions = JsonSerializer.Deserialize<List<RoleMotivationQuestion>>(row.QuestionnaireJson) ?? [],
            GeneratedAtUtc = row.GeneratedAtUtc,
            ApprovedAtUtc = row.ApprovedAtUtc,
            ApprovedByName = approvedByName,
            ApprovalNotes = row.ApprovalNotes,
        };
    }
}
