using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HumanOS.Services;

/// <summary>
/// (2026-11-26) Builds a reviewable PDF of the OUTLINE PREVIEW step — the
/// chapters/engrams <see cref="CapabilityOutlinePreviewService"/> just
/// extracted from the source document, BEFORE the designer approves it and
/// the course is actually generated. Lets a reviewer read 100% of the
/// extracted content end-to-end in one PDF (instead of scrolling through
/// the web UI's collapsed per-node cards) to confirm nothing important was
/// dropped or misclassified before moving on to the next step. Every
/// engram's verbatim <see cref="CapabilityOutlineNodeDto.Content"/> is
/// printed in full, together with its <see cref="CapabilityOutlineNodeDto.IsDidacticContent"/>
/// flag and <see cref="CapabilityOutlineNodeDto.NonDidacticReason"/> so the
/// reviewer can quickly spot anything flagged as non-lesson filler.
/// </summary>
public static class CapabilityOutlinePreviewPdfGenerator
{
    static CapabilityOutlinePreviewPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private static readonly string AccentColor = Colors.Blue.Darken2;
    private static readonly string NonDidacticBg = Colors.Amber.Lighten4;
    private static readonly string NonDidacticBorder = Colors.Amber.Medium;

    public static byte[] Generate(
        string courseName, List<CapabilityOutlineChapterDto> chapters, string languageCode = "es")
    {
        var english = languageCode.Trim().ToLowerInvariant() == "en";
        var totalEngrams = chapters.Sum(c => c.Nodes.Count);
        var nonDidacticCount = chapters.Sum(c => c.Nodes.Count(n => !n.IsDidacticContent));

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text(courseName).FontSize(18).Bold().FontColor(AccentColor);
                    col.Item().PaddingTop(2).Text(english
                        ? $"Outline review — {chapters.Count} chapters, {totalEngrams} engrams" +
                          (nonDidacticCount > 0 ? $", {nonDidacticCount} marked as possibly non-didactic" : string.Empty)
                        : $"Revisión de índice — {chapters.Count} capítulos, {totalEngrams} engrams" +
                          (nonDidacticCount > 0 ? $", {nonDidacticCount} marcados como posiblemente no didácticos" : string.Empty))
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Spacing(14);

                    for (var chapterIndex = 0; chapterIndex < chapters.Count; chapterIndex++)
                    {
                        var chapter = chapters[chapterIndex];

                        col.Item().Column(chapterCol =>
                        {
                            chapterCol.Item().Text($"{(english ? "Chapter" : "Capítulo")} {chapterIndex + 1}. {chapter.Title}")
                                .FontSize(14).Bold().FontColor(AccentColor);

                            if (!string.IsNullOrWhiteSpace(chapter.Description))
                            {
                                chapterCol.Item().PaddingTop(2).Text(chapter.Description)
                                    .FontSize(9.5f).Italic().FontColor(Colors.Grey.Darken2);
                            }

                            for (var nodeIndex = 0; nodeIndex < chapter.Nodes.Count; nodeIndex++)
                            {
                                var node = chapter.Nodes[nodeIndex];
                                chapterCol.Item().PaddingTop(8).Column(nodeCol =>
                                {
                                    nodeCol.Item().Text($"Engram {chapterIndex + 1}.{nodeIndex + 1} — {node.Title}")
                                        .FontSize(11.5f).Bold();

                                    if (!string.IsNullOrWhiteSpace(node.Capability))
                                    {
                                        nodeCol.Item().PaddingTop(1).Text($"{(english ? "Capability" : "Capacidad")}: {node.Capability}")
                                            .FontSize(9).Italic().FontColor(Colors.Grey.Darken2);
                                    }

                                    if (!node.IsDidacticContent)
                                    {
                                        nodeCol.Item().PaddingTop(3).Background(NonDidacticBg)
                                            .BorderLeft(3).BorderColor(NonDidacticBorder)
                                            .Padding(5)
                                            .Text(english
                                                ? $"⚠️ Marked as possibly non-didactic: {node.NonDidacticReason ?? "no reason specified"}"
                                                : $"⚠️ Marcado como posiblemente no didáctico: {node.NonDidacticReason ?? "sin razón especificada"}")
                                            .FontSize(9).FontColor(Colors.Orange.Darken3);
                                    }

                                    var content = string.IsNullOrWhiteSpace(node.Content) ? node.StartMarker : node.Content;
                                    nodeCol.Item().PaddingTop(4).Text(content ?? string.Empty)
                                        .FontSize(9.5f).LineHeight(1.3f);
                                });
                            }
                        });

                        if (chapterIndex < chapters.Count - 1)
                        {
                            col.Item().PaddingTop(4).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten3);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span(english ? "Page " : "Página ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    x.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                    x.Span(english ? " of " : " de ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    x.TotalPages().FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        });

        return doc.GeneratePdf();
    }
}
