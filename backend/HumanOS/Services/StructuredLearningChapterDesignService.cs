using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Storage;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>
/// Resolves/stores per-chapter ("module") logo + illustration-style
/// overrides (2026-11-12) — see <see cref="StructuredLearningChapterDesign"/>'s
/// own doc comment. Effective-value resolution is ALWAYS "the chapter's own
/// value if one was set, else the document's course-level value" — every
/// illustration-generation call site just swaps its existing document-level
/// lookup for the matching "effective" method here and gets chapter-aware
/// behavior for free, with no extra branching.
/// </summary>
public sealed class StructuredLearningChapterDesignService
{
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;

    public StructuredLearningChapterDesignService(
        IDbContextFactory<HumanOsDbContext> dbContextFactory,
        CapabilityGraphIllustrationStorageService illustrationStorage)
    {
        _dbContextFactory = dbContextFactory;
        _illustrationStorage = illustrationStorage;
    }

    /// <summary>Resolves the logo bytes to use for illustrations generated
    /// inside <paramref name="chapterTitle"/>: that chapter's own logo if one
    /// was attached, otherwise falls back to the document's course-level logo.
    /// Best-effort — returns null on any failure, same contract as the
    /// document-level lookup it wraps.</summary>
    public async Task<byte[]?> TryGetEffectiveLogoBytesAsync(
        HumanOsDbContext dbContext, Guid documentId, string? chapterTitle, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(chapterTitle))
        {
            try
            {
                var chapterLogoPath = await dbContext.StructuredLearningChapterDesigns
                    .AsNoTracking()
                    .Where(c => c.StructuredLearningDocumentId == documentId && c.ChapterTitle == chapterTitle)
                    .Select(c => c.BrandLogoStoragePath)
                    .FirstOrDefaultAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(chapterLogoPath))
                {
                    await using var stream = await _illustrationStorage.DownloadBrandLogoAsync(chapterLogoPath, cancellationToken);
                    using var memoryStream = new MemoryStream();
                    await stream.CopyToAsync(memoryStream, cancellationToken);
                    return memoryStream.ToArray();
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Fall through to the document-level logo below.
            }
        }

        return await _illustrationStorage.TryGetStructuredLearningDocumentLogoBytesAsync(dbContext, documentId, cancellationToken);
    }

    /// <summary>Resolves the image-style guidance text to use for
    /// <paramref name="chapterTitle"/>: that chapter's own description if
    /// set, else <paramref name="documentLevelDescription"/> (the course's
    /// own ImageStyleDescription, already loaded by the caller — avoids an
    /// extra document round-trip here).</summary>
    public async Task<string?> GetEffectiveImageStyleDescriptionAsync(
        HumanOsDbContext dbContext, Guid documentId, string? chapterTitle, string? documentLevelDescription, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(chapterTitle))
        {
            return documentLevelDescription;
        }

        var chapterStyle = await dbContext.StructuredLearningChapterDesigns
            .AsNoTracking()
            .Where(c => c.StructuredLearningDocumentId == documentId && c.ChapterTitle == chapterTitle)
            .Select(c => c.ImageStyleDescription)
            .FirstOrDefaultAsync(cancellationToken);

        return !string.IsNullOrWhiteSpace(chapterStyle) ? chapterStyle : documentLevelDescription;
    }

    public async Task<StructuredLearningChapterDesign?> FindAsync(
        Guid documentId, string chapterTitle, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.StructuredLearningChapterDesigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.StructuredLearningDocumentId == documentId && c.ChapterTitle == chapterTitle, cancellationToken);
    }

    public async Task<List<StructuredLearningChapterDesign>> ListAsync(
        Guid documentId, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.StructuredLearningChapterDesigns
            .AsNoTracking()
            .Where(c => c.StructuredLearningDocumentId == documentId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Creates or updates a chapter's ImageStyleDescription ONLY —
    /// leaves any existing logo on that chapter's row untouched. Null/empty
    /// clears the override (falls back to the course-level description
    /// again).</summary>
    public async Task SetImageStyleDescriptionAsync(
        Guid documentId, string chapterTitle, string? imageStyleDescription, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var design = await GetOrCreateTrackedAsync(dbContext, documentId, chapterTitle, cancellationToken);
        design.ImageStyleDescription = string.IsNullOrWhiteSpace(imageStyleDescription) ? null : imageStyleDescription.Trim();
        design.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Creates or updates a chapter's logo ONLY — leaves any existing
    /// ImageStyleDescription on that chapter's row untouched. Returns the
    /// uploaded blob storage path.</summary>
    public async Task<string> SetLogoAsync(
        Guid documentId, string chapterTitle, byte[] logoBytes, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var design = await GetOrCreateTrackedAsync(dbContext, documentId, chapterTitle, cancellationToken);

        using var stream = new MemoryStream(logoBytes);
        var storagePath = await _illustrationStorage.UploadStructuredLearningChapterLogoAsync(
            tenantId, documentId, SlugifyChapterTitle(chapterTitle), stream, cancellationToken);

        design.BrandLogoStoragePath = storagePath;
        design.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return storagePath;
    }

    private static async Task<StructuredLearningChapterDesign> GetOrCreateTrackedAsync(
        HumanOsDbContext dbContext, Guid documentId, string chapterTitle, CancellationToken cancellationToken)
    {
        var design = await dbContext.StructuredLearningChapterDesigns
            .FirstOrDefaultAsync(c => c.StructuredLearningDocumentId == documentId && c.ChapterTitle == chapterTitle, cancellationToken);

        if (design is null)
        {
            design = new StructuredLearningChapterDesign
            {
                StructuredLearningChapterDesignId = Guid.NewGuid(),
                StructuredLearningDocumentId = documentId,
                ChapterTitle = chapterTitle,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow,
            };
            dbContext.StructuredLearningChapterDesigns.Add(design);
        }

        return design;
    }

    private static string SlugifyChapterTitle(string chapterTitle)
    {
        var chars = chapterTitle.Trim().ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
            .ToArray();
        var slug = new string(chars);
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }
        return slug.Trim('-');
    }
}
