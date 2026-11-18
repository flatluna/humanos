namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// Per-chapter/module override (2026-11-12) of a course's own
/// <see cref="StructuredLearningDocument.BrandLogoStoragePath"/>/
/// <see cref="StructuredLearningDocument.ImageStyleDescription"/> — lets a
/// designer give an individual module/chapter its own logo and Learn-step
/// illustration style instead of inheriting the whole course's. One row per
/// (StructuredLearningDocumentId, ChapterTitle) pair; a chapter with no row
/// here simply falls back to the document-level fields — see
/// StructuredLearningChapterDesignService's own doc comment for the exact
/// effective-value resolution order.
/// </summary>
public sealed class StructuredLearningChapterDesign
{
    public Guid StructuredLearningChapterDesignId { get; set; }

    public Guid StructuredLearningDocumentId { get; set; }

    /// <summary>Matches <see cref="StructuredLearningDocumentSection.ChapterTitle"/>
    /// exactly (plain string match, not a foreign key — chapters aren't a
    /// separate entity in this pipeline).</summary>
    public string ChapterTitle { get; set; } = string.Empty;

    public string? BrandLogoStoragePath { get; set; }

    public string? ImageStyleDescription { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
