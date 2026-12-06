namespace HumanOS.Agents.Studio;

/// <summary>Validation result for a <see cref="CourseOptimizationProposal"/>
/// once resolved against the real source text — see
/// <see cref="StructuredLearningOptimizationResolver"/>'s own doc comment.
/// Mirrors the feature's own "Critical Validation Requirements" /
/// "Optimization Summary" output contract.</summary>
public sealed class OptimizationValidationResult
{
    public int OriginalEngramCount { get; set; }

    public int ResolvedEngramCount { get; set; }

    /// <summary>True only when EVERY original Engram was used exactly once
    /// (unchanged, merged, or split) somewhere in the resolved output.</summary>
    public bool CoveragePreserved { get; set; }

    public double CoveragePercent { get; set; }

    /// <summary>Always false by construction — the resolver only ever
    /// slices/concatenates original verbatim text, never rewrites it.</summary>
    public bool ContentModified { get; set; }

    /// <summary>True if one or more original Engrams could not be placed
    /// anywhere in the resolved output (e.g. the proposal referenced an
    /// unknown title, or a split StartMarker couldn't be located) — the
    /// caller must treat the whole proposal as REJECTED when this is true.</summary>
    public bool ContentRemoved { get; set; }

    /// <summary>Always false by construction.</summary>
    public bool ContentAdded { get; set; }

    public List<string> Errors { get; set; } = [];

    public bool IsValid => Errors.Count == 0 && CoveragePreserved;
}

/// <summary>
/// Deterministically (NO LLM call) turns a <see cref="CourseOptimizationProposal"/>
/// into real Chapters/Engrams by slicing/concatenating the ORIGINAL
/// verbatim text — this is the code that actually guarantees the feature's
/// "never rewrite, never lose content" contract; the agent only ever
/// supplies groupings and exact verbatim split markers, it never hands back
/// new prose for this resolver to trust blindly.
/// </summary>
public static class StructuredLearningOptimizationResolver
{
    /// <summary>Normalizes a title for matching purposes only (never used
    /// for the actual resolved Title/Content — those stay exactly as given)
    /// — collapses whitespace runs and trims, case-insensitive. The agent
    /// is instructed to echo titles back verbatim, but LLMs occasionally
    /// introduce a double space, trailing/leading whitespace, or a case
    /// change when copying long titles; matching should be forgiving of
    /// THAT without ever accepting a genuinely different title.</summary>
    private static string NormalizeTitle(string title) =>
        System.Text.RegularExpressions.Regex.Replace(title.Trim(), @"\s+", " ").ToLowerInvariant();

    /// <summary>Diagnostic helper only — when an Engram Id the agent
    /// referenced isn't in the current chapter's pool, checks whether it
    /// actually belongs to a DIFFERENT original chapter, which is the most
    /// common real-world cause (the agent tried to move content across
    /// chapters, which PreserveChapters=true forbids). Returns a short
    /// clarifying suffix, or empty string if the Id doesn't exist at all.</summary>
    private static string DescribeCrossChapterId(int id, List<OptimizerChapterInput> allOriginalChapters)
    {
        foreach (var chapter in allOriginalChapters)
        {
            if (chapter.Engrams.Any(e => e.Id == id))
            {
                return $" (it belongs to a different chapter: '{chapter.Title}' — moving content across chapters is not allowed here)";
            }
        }

        return string.Empty;
    }

    public static (List<OptimizerChapterInput> Chapters, OptimizationValidationResult Validation) Resolve(
        List<OptimizerChapterInput> originalChapters, CourseOptimizationProposal proposal)
    {
        var originalEngramCount = originalChapters.Sum(c => c.Engrams.Count);
        var validation = new OptimizationValidationResult
        {
            OriginalEngramCount = originalEngramCount,
        };

        if (string.Equals(proposal.Decision, "Rejected", StringComparison.OrdinalIgnoreCase) || proposal.Chapters.Count == 0)
        {
            validation.Errors.Add("Proposal was rejected (or returned no chapters) — nothing to apply.");
            return (originalChapters, validation);
        }

        var consumed = new HashSet<OptimizerEngramInput>();
        var resolvedChapters = new List<OptimizerChapterInput>();

        foreach (var chapterPlan in proposal.Chapters)
        {
            var sourceChapters = ResolveChapters(originalChapters, chapterPlan);
            if (sourceChapters.Count == 0)
            {
                var refs = chapterPlan.SourceChapterIds.Count > 0
                    ? string.Join(", ", chapterPlan.SourceChapterIds)
                    : string.Join(", ", chapterPlan.SourceChapterTitles);
                validation.Errors.Add($"Chapter plan '{chapterPlan.Title}' references unknown source chapter(s): {refs}.");
                continue;
            }

            var pool = sourceChapters.SelectMany(c => c.Engrams).ToList();
            var resolvedEngrams = ResolveEngrams(pool, chapterPlan.Engrams, consumed, validation, originalChapters);

            resolvedChapters.Add(new OptimizerChapterInput
            {
                Title = chapterPlan.Title,
                Engrams = resolvedEngrams,
            });
        }

        var allOriginalEngrams = originalChapters.SelectMany(c => c.Engrams).ToList();
        var missing = allOriginalEngrams.Where(e => !consumed.Contains(e)).ToList();
        if (missing.Count > 0)
        {
            validation.ContentRemoved = true;
            foreach (var m in missing)
            {
                validation.Errors.Add($"Engram '{m.Title}' was never referenced by the proposal — would be LOST.");
            }
        }

        validation.ResolvedEngramCount = resolvedChapters.Sum(c => c.Engrams.Count);
        validation.CoveragePercent = originalEngramCount == 0
            ? 100.0
            : Math.Round(100.0 * (originalEngramCount - missing.Count) / originalEngramCount, 1);
        validation.CoveragePreserved = missing.Count == 0 && validation.Errors.Count == 0;

        return (validation.IsValid ? resolvedChapters : originalChapters, validation);
    }

    private static List<OptimizerChapterInput> ResolveChapters(
        List<OptimizerChapterInput> originalChapters, ProposedChapterPlan chapterPlan)
    {
        if (chapterPlan.SourceChapterIds.Count > 0)
        {
            var idSet = chapterPlan.SourceChapterIds.ToHashSet();
            var byId = originalChapters.Where(c => idSet.Contains(c.Id)).ToList();
            if (byId.Count > 0)
            {
                return byId;
            }
        }

        // Fallback for proposals that didn't (or couldn't) use Ids —
        // normalized title matching, forgiving of whitespace/case only.
        var normalizedSourceTitles = chapterPlan.SourceChapterTitles.Select(NormalizeTitle).ToHashSet();
        return originalChapters.Where(c => normalizedSourceTitles.Contains(NormalizeTitle(c.Title))).ToList();
    }

    private static List<OptimizerEngramInput> ResolveEngrams(
        List<OptimizerEngramInput> pool,
        List<ProposedEngramPlan> plans,
        HashSet<OptimizerEngramInput> consumed,
        OptimizationValidationResult validation,
        List<OptimizerChapterInput> allOriginalChapters)
    {
        var result = new List<OptimizerEngramInput>();

        // Split pieces must be grouped by their shared source Engram so all
        // of that Engram's pieces can be ordered and sliced together.
        // Group by Id when provided (authoritative); otherwise by
        // normalized title (fallback for proposals without Ids).
        var splitPlans = plans.Where(p => p.SplitFromEngramId.HasValue || !string.IsNullOrWhiteSpace(p.SplitFromEngramTitle)).ToList();
        var splitGroups = splitPlans.GroupBy(p => p.SplitFromEngramId.HasValue
            ? "id:" + p.SplitFromEngramId.Value
            : "title:" + NormalizeTitle(p.SplitFromEngramTitle!));

        foreach (var group in splitGroups)
        {
            var first = group.First();
            var source = first.SplitFromEngramId.HasValue
                ? pool.FirstOrDefault(e => e.Id == first.SplitFromEngramId.Value)
                : pool.FirstOrDefault(e => NormalizeTitle(e.Title) == NormalizeTitle(first.SplitFromEngramTitle!));
            if (source is null)
            {
                var reference = first.SplitFromEngramId?.ToString() ?? first.SplitFromEngramTitle ?? "(unknown)";
                var crossChapterNote = first.SplitFromEngramId.HasValue
                    ? DescribeCrossChapterId(first.SplitFromEngramId.Value, allOriginalChapters)
                    : string.Empty;
                validation.Errors.Add($"Split source Engram '{reference}' was not found in its chapter's source pool{crossChapterNote}.");
                continue;
            }

            var positioned = new List<(ProposedEngramPlan Plan, int Position)>();
            var ok = true;
            foreach (var piece in group)
            {
                if (string.IsNullOrWhiteSpace(piece.StartMarker))
                {
                    positioned.Add((piece, 0));
                    continue;
                }

                var index = source.Content.IndexOf(piece.StartMarker, StringComparison.Ordinal);
                if (index < 0)
                {
                    validation.Errors.Add(
                        $"Split piece '{piece.Title}' StartMarker was not found verbatim in Engram '{source.Title}' — cannot locate the cut point.");
                    ok = false;
                    continue;
                }

                positioned.Add((piece, index));
            }

            if (!ok)
            {
                continue;
            }

            var ordered = positioned.OrderBy(p => p.Position).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                // The FIRST piece always absorbs everything from the very
                // start of the content (even before its own marker) so no
                // leading text is ever silently dropped, regardless of
                // exactly where the model placed the first marker.
                var start = i == 0 ? 0 : ordered[i].Position;
                var end = i < ordered.Count - 1 ? ordered[i + 1].Position : source.Content.Length;
                if (end <= start)
                {
                    validation.Errors.Add($"Split piece '{ordered[i].Plan.Title}' resolved to an empty/invalid slice of '{source.Title}'.");
                    continue;
                }

                result.Add(new OptimizerEngramInput
                {
                    Title = ordered[i].Plan.Title,
                    Content = source.Content[start..end],
                    IsDidacticContent = source.IsDidacticContent,
                });
            }

            consumed.Add(source);
        }

        foreach (var plan in plans.Where(p => !p.SplitFromEngramId.HasValue && string.IsNullOrWhiteSpace(p.SplitFromEngramTitle)))
        {
            var sources = new List<OptimizerEngramInput>();
            var missingSource = false;

            if (plan.SourceEngramIds.Count > 0)
            {
                foreach (var id in plan.SourceEngramIds)
                {
                    var match = pool.FirstOrDefault(e => e.Id == id);
                    if (match is null)
                    {
                        validation.Errors.Add($"Engram plan '{plan.Title}' references source Engram id '{id}'{DescribeCrossChapterId(id, allOriginalChapters)}.");
                        missingSource = true;
                        continue;
                    }

                    sources.Add(match);
                }
            }
            else
            {
                // Fallback for proposals that didn't (or couldn't) use
                // Ids — normalized title matching only.
                foreach (var title in plan.SourceEngramTitles)
                {
                    var normalizedTitle = NormalizeTitle(title);
                    var match = pool.FirstOrDefault(e => NormalizeTitle(e.Title) == normalizedTitle);
                    if (match is null)
                    {
                        validation.Errors.Add($"Engram plan '{plan.Title}' references unknown source Engram '{title}'.");
                        missingSource = true;
                        continue;
                    }

                    sources.Add(match);
                }
            }

            if (missingSource || sources.Count == 0)
            {
                continue;
            }

            foreach (var s in sources)
            {
                consumed.Add(s);
            }

            result.Add(new OptimizerEngramInput
            {
                Title = plan.Title,
                Content = string.Join("\n\n", sources.Select(s => s.Content)),
                IsDidacticContent = sources.All(s => s.IsDidacticContent),
            });
        }

        return result;
    }
}
