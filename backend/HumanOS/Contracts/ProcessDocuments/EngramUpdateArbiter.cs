using System.Text.Json.Serialization;

namespace HumanOS.Contracts.ProcessDocuments;

/// <summary>One section/candidate pairing whose rule-layer (title match + vector similarity) result was
/// ambiguous, sent to the LLM arbiter for a final, meaning-based call — the last and most expensive of the
/// three layers (title filter -> vector filter -> LLM) used by the Engram update-impact wizard.</summary>
public sealed class EngramUpdateArbiterPair
{
    public required string SectionId { get; init; }
    public required string SectionTitle { get; init; }
    public required string SectionText { get; init; }
    public required string CandidateTitle { get; init; }
    public required string CandidateText { get; init; }
    public double VectorSimilarity { get; init; }
}

public sealed class EngramUpdateArbiterResult
{
    [JsonPropertyName("sectionId")]
    public string SectionId { get; set; } = string.Empty;

    [JsonPropertyName("classification")]
    public string Classification { get; set; } = "modified"; // unchanged | modified | removed

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

public sealed class EngramUpdateArbiterAgentResult
{
    [JsonPropertyName("decisions")]
    public List<EngramUpdateArbiterResult> Decisions { get; set; } = [];
}
