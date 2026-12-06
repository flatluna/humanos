using System.Text.Json;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HumanOS.Services;

/// <summary>
/// Generates a "content" PDF for a Structured Learning Document (Studio)
/// course that never had an original source PDF to retain (e.g. courses
/// created from "Texto/idea" instead of an uploaded file, or created before
/// PDF retention existed). Rather than the original file, this PDF is built
/// directly from what the course actually has today: title, audience,
/// executive summary, then one section per Engram with its token count,
/// generated step content (Hypothesis/Teaching/DeepDive/...), the images
/// used, and the original extracted source text the Engram was built from.
/// Lets a course that has no uploaded PDF still get a "Original PDF" card
/// (see StructuredLearningDocumentDetailPage.tsx) by attaching THIS
/// generated file as its SourceDocumentFileName/SourceDocumentStoragePath
/// (see GenerateStructuredLearningCoursePdfFunction).
///
/// Per 2026-11-18 feedback: the Teaching step is the only one that maps
/// 1:1 to a source-extracted Engram, so it gets BOTH halves shown clearly
/// (the "Original Text" box the AI read, then the "AI Generated Content"
/// box the AI produced from it), with the Engram's images placed in
/// between the two — exactly the order a reviewer would want to compare
/// source vs. output. Other steps (Hypothesis/DeepDive/Recall/...) only
/// ever existed as AI output, so they just get the AI-generated box.
/// </summary>
public static class StructuredLearningCoursePdfGenerator
{
    static StructuredLearningCoursePdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private static readonly string AccentColor = Colors.Blue.Darken2;
    private static readonly string OriginalTextBg = Colors.Amber.Lighten4;
    private static readonly string OriginalTextBorder = Colors.Amber.Medium;
    private static readonly string AiTextBg = Colors.Blue.Lighten5;
    private static readonly string AiTextBorder = Colors.Blue.Medium;

    public sealed class EngramImage
    {
        public string Purpose { get; set; } = string.Empty;

        public string? Caption { get; set; }

        /// <summary>Decoded image bytes, when embedded inline; null when this
        /// image is only listed by caption (e.g. to bound PDF size/generation time).</summary>
        public byte[]? Bytes { get; set; }
    }

    public sealed class EngramStep
    {
        public string StepType { get; set; } = string.Empty;

        /// <summary>The generated narration/voice text for this step.</summary>
        public string Content { get; set; } = string.Empty;
    }

    public sealed class Engram
    {
        public int SortOrder { get; set; }

        public string ChapterTitle { get; set; } = string.Empty;

        public string SubchapterTitle { get; set; } = string.Empty;

        public int TotalTokens { get; set; }

        /// <summary>The original extracted source text this Engram was generated from
        /// (shown, for comparison, right above the Teaching step's AI-generated text).</summary>
        public string SourceText { get; set; } = string.Empty;

        /// <summary>Raw <c>StructuredLearningDocumentSection.StaticRecallItemsJson</c>
        /// (2026-11-18) — populated ONLY when the course designer pre-generated a
        /// fixed Recall question bank shared by every student. Null/empty means
        /// Recall is fully dynamic (a different question per student/attempt),
        /// in which case there is nothing static to print in this PDF.</summary>
        public string? StaticRecallItemsJson { get; set; }

        /// <summary>Raw <c>StructuredLearningDocumentSection.StaticAssessmentQuestionsJson</c>
        /// (2026-11-18) — same idea as <see cref="StaticRecallItemsJson"/> but for
        /// the Assessment step.</summary>
        public string? StaticAssessmentQuestionsJson { get; set; }

        public List<EngramStep> Steps { get; set; } = [];

        public List<EngramImage> Images { get; set; } = [];
    }

    public static byte[] Generate(
        string courseName,
        string? audience,
        string? summary,
        List<Engram> engrams)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(11).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Text(courseName).FontSize(20).Bold().FontColor(AccentColor);
                    if (!string.IsNullOrWhiteSpace(audience))
                    {
                        col.Item().Text($"Audience: {audience}").FontSize(10).Italic().FontColor(Colors.Grey.Darken1);
                    }
                    col.Item().PaddingTop(8).PaddingBottom(10).LineHorizontal(1.5f).LineColor(AccentColor);
                });

                page.Content().Column(column =>
                {
                    column.Spacing(4);

                    if (!string.IsNullOrWhiteSpace(summary))
                    {
                        column.Item().PaddingBottom(6).Text("Summary").FontSize(16).Bold().FontColor(AccentColor);
                        column.Item().PaddingBottom(15).Text(FormatForReadability(summary));
                    }

                    // Index / table of contents
                    column.Item().PaddingBottom(10).Text("Index").FontSize(16).Bold().FontColor(AccentColor);
                    foreach (var engram in engrams)
                    {
                        column.Item().Text($"{engram.SortOrder}. {engram.ChapterTitle} — {engram.SubchapterTitle}");
                    }

                    column.Item().PaddingVertical(15).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);

                    // One section per Engram
                    foreach (var engram in engrams)
                    {
                        column.Item().PaddingTop(10).Background(Colors.Grey.Lighten4).Padding(8)
                            .Text($"Engram {engram.SortOrder}: {engram.ChapterTitle} — {engram.SubchapterTitle}")
                            .FontSize(15).Bold().FontColor(AccentColor);
                        column.Item().PaddingTop(2).PaddingBottom(4)
                            .Text($"Tokens: {engram.TotalTokens}").FontSize(9).Italic().FontColor(Colors.Grey.Darken1);

                        foreach (var step in engram.Steps)
                        {
                            column.Item().PaddingTop(10).Text(GetStepDisplayName(step.StepType)).FontSize(13).Bold().FontColor(Colors.Grey.Darken3);

                            var isTeaching = string.Equals(step.StepType, "Teaching", StringComparison.OrdinalIgnoreCase);
                            var isDeepDive = string.Equals(step.StepType, "DeepDive", StringComparison.OrdinalIgnoreCase);

                            // Image/original-text rules per step type (2026-11-18):
                            // - Hypothesis: AI content only, no images, no original text.
                            // - Teaching (Learn): image(s) first, then the original source
                            //   text (what the AI read), then the AI-generated content.
                            // - DeepDive: image(s) first, then the AI-generated content
                            //   (DeepDive never had an "original text" of its own).
                            // - Recall/Production/Assessment: AI content only.
                            var stepImages = isTeaching
                                ? engram.Images.Where(i => string.Equals(i.Purpose, "Teaching", StringComparison.OrdinalIgnoreCase)).ToList()
                                : isDeepDive
                                    ? engram.Images.Where(i => string.Equals(i.Purpose, "DeepDiveCard", StringComparison.OrdinalIgnoreCase)).ToList()
                                    : [];

                            if (stepImages.Count > 0)
                            {
                                RenderImages(column, stepImages);
                            }

                            if (isTeaching && !string.IsNullOrWhiteSpace(engram.SourceText))
                            {
                                column.Item().PaddingTop(6).Text("Original Text (source)").FontSize(10).SemiBold().FontColor(Colors.Amber.Darken3);
                                column.Item().PaddingTop(2).Background(OriginalTextBg).BorderLeft(3).BorderColor(OriginalTextBorder).Padding(8)
                                    .Text(FormatForReadability(engram.SourceText)).FontSize(10);
                            }

                            var isProduction = string.Equals(step.StepType, "Production", StringComparison.OrdinalIgnoreCase);
                            var isRecall = string.Equals(step.StepType, "Recall", StringComparison.OrdinalIgnoreCase);
                            var isAssessment = string.Equals(step.StepType, "Assessment", StringComparison.OrdinalIgnoreCase);

                            // "In your role" (Production) is 100% generated per student
                            // (2026-11-18 finding: WorkplaceApplicationStep fetches/caches
                            // its own result per sectionId+studentId; it never reads
                            // step.Content, and the runtime UI explicitly never renders
                            // step.Content for Production). There is no course-level
                            // template to show, so step.Content — whatever legacy text
                            // it may hold — is intentionally never printed here.
                            if (isProduction)
                            {
                                column.Item().PaddingTop(6).Text("Este paso es 100% dinámico y personalizado por estudiante — cada alumno recibe su propio reto generado según su rol/experiencia. No existe contenido de plantilla fijo para mostrar aquí.")
                                    .FontSize(10).Italic().FontColor(Colors.Grey.Darken2);
                                continue;
                            }

                            if (isRecall)
                            {
                                var staticRecallItems = ParseStaticRecallItems(engram.StaticRecallItemsJson);
                                if (staticRecallItems.Count > 0)
                                {
                                    column.Item().PaddingTop(6).Text("Banco estático — mismas preguntas para todos los estudiantes").FontSize(10).SemiBold().FontColor(Colors.Blue.Darken3);
                                    foreach (var (item, index) in staticRecallItems.Select((it, i) => (it, i)))
                                    {
                                        column.Item().PaddingTop(4).Background(AiTextBg).BorderLeft(3).BorderColor(AiTextBorder).Padding(8).Column(c =>
                                        {
                                            c.Item().Text($"{index + 1}. {item.Question}");
                                            if (!string.IsNullOrWhiteSpace(item.CorrectAnswer))
                                            {
                                                c.Item().PaddingTop(2).Text($"Respuesta correcta: {item.CorrectAnswer}").FontSize(9).Italic().FontColor(Colors.Grey.Darken2);
                                            }
                                        });
                                    }
                                }
                                else
                                {
                                    column.Item().PaddingTop(6).Text("Generado automáticamente — las preguntas de recall se crean dinámicamente en cada intento del estudiante, no son contenido fijo.")
                                        .FontSize(10).Italic().FontColor(Colors.Grey.Darken2);
                                }
                                continue;
                            }

                            if (isAssessment)
                            {
                                var staticAssessmentItems = ParseStaticAssessmentItems(engram.StaticAssessmentQuestionsJson);
                                if (staticAssessmentItems.Count > 0)
                                {
                                    column.Item().PaddingTop(6).Text("Banco estático — mismas preguntas para todos los estudiantes").FontSize(10).SemiBold().FontColor(Colors.Blue.Darken3);
                                    foreach (var item in staticAssessmentItems)
                                    {
                                        column.Item().PaddingTop(4).Background(AiTextBg).BorderLeft(3).BorderColor(AiTextBorder).Padding(8).Column(c =>
                                        {
                                            c.Item().Text($"{item.Slot}. {item.Text}");
                                            if (item.Options is { Count: > 0 })
                                            {
                                                foreach (var (option, optIndex) in item.Options.Select((o, i) => (o, i)))
                                                {
                                                    var marker = item.CorrectOptionIndex == optIndex ? "✓" : "–";
                                                    c.Item().PaddingTop(1).Text($"   {marker} {option}").FontSize(9.5f);
                                                }
                                            }
                                        });
                                    }
                                }
                                else
                                {
                                    // Assessment questions are usually generated dynamically
                                    // at runtime per attempt (see
                                    // startStructuredLearningAssessmentRound) rather than
                                    // stored as a static bank — only show this note when
                                    // there is genuinely no static bank to print.
                                    column.Item().PaddingTop(6).Text("Generado automáticamente — las preguntas de evaluación se crean dinámicamente en cada intento del estudiante, no son contenido fijo.")
                                        .FontSize(10).Italic().FontColor(Colors.Grey.Darken2);
                                }
                                continue;
                            }

                            if (!string.IsNullOrWhiteSpace(step.Content))
                            {
                                column.Item().PaddingTop(6).Text("AI Generated Content").FontSize(10).SemiBold().FontColor(Colors.Blue.Darken3);
                                column.Item().PaddingTop(2).Background(AiTextBg).BorderLeft(3).BorderColor(AiTextBorder).Padding(8)
                                    .Text(FormatForReadability(step.Content));
                            }
                        }

                        column.Item().PaddingVertical(12).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        });

        return doc.GeneratePdf();
    }

    /// <summary>Maps the raw StepType enum name to the exact Studio runtime
    /// label (StructuredLearningSectionPage.tsx / en.ts) so the PDF matches
    /// what students actually see — e.g. "Production" is shown as
    /// "In your role" (2026-11-18 fix: PDF was printing the raw enum name).</summary>
    private static string GetStepDisplayName(string stepType) => stepType switch
    {
        "Hypothesis" => "Before you start",
        "Teaching" => "Learn",
        "DeepDive" => "Deep dive",
        "Recall" => "Recall",
        "Production" => "In your role",
        "Assessment" => "Assessment",
        _ => stepType,
    };

    private static void RenderImages(QuestPDF.Fluent.ColumnDescriptor column, List<EngramImage> images)
    {
        column.Item().PaddingTop(8).Text("Images used").FontSize(11).SemiBold().FontColor(Colors.Grey.Darken3);
        foreach (var img in images)
        {
            var label = string.IsNullOrWhiteSpace(img.Caption) ? img.Purpose : $"{img.Purpose}: {img.Caption}";
            column.Item().PaddingTop(2).Text(label).FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
            if (img.Bytes is { Length: > 0 })
            {
                column.Item().PaddingTop(4).MaxHeight(220).Image(img.Bytes).FitArea();
            }
        }
    }

    /// <summary>Adds a blank line between sentences so dense generated/extracted
    /// paragraphs are easier to scan in the PDF (2026-11-18 request: "agrega
    /// espacios entre oraciones"). Deliberately simple (split on ". ") rather than
    /// full sentence-boundary detection — good enough for readability, and safe for
    /// both English and Spanish text.</summary>
    private static string FormatForReadability(string text)
    {
        var normalized = text.Replace("\r\n", "\n").Trim();
        var sentences = normalized.Split(". ", StringSplitOptions.RemoveEmptyEntries);
        var joined = string.Join(".\n\n", sentences.Select(s => s.TrimEnd('.', ' ').Trim()));
        if (joined.Length == 0)
        {
            return normalized;
        }

        return normalized.EndsWith('.') || normalized.EndsWith('?') || normalized.EndsWith('!')
            ? joined + "."
            : joined;
    }

    private sealed class StaticRecallItemDto
    {
        public string Question { get; set; } = string.Empty;
        public string? CorrectAnswer { get; set; }
    }

    private sealed class StaticAssessmentItemDto
    {
        public int Slot { get; set; }
        public string Text { get; set; } = string.Empty;
        public List<string>? Options { get; set; }
        public int? CorrectOptionIndex { get; set; }
    }

    /// <summary>Mirrors the private shape <c>StructuredLearningRecallEngine.StaticRecallItemJson</c>
    /// persists into <c>StructuredLearningDocumentSection.StaticRecallItemsJson</c>.</summary>
    private static List<StaticRecallItemDto> ParseStaticRecallItems(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<StaticRecallItemDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Mirrors the private shape <c>StructuredLearningAssessmentEngine.StaticAssessmentQuestionCacheItem</c>
    /// persists into <c>StructuredLearningDocumentSection.StaticAssessmentQuestionsJson</c>.</summary>
    private static List<StaticAssessmentItemDto> ParseStaticAssessmentItems(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<StaticAssessmentItemDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
