namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// The pedagogical step types generated per section (Step 3) — independent
/// of Graph's <see cref="HumanOS.Models.Capabilities.Graph.ExperienceStepType"/>
/// (this pipeline never touches that enum/table). Fixed order:
/// Hypothesis -&gt; Teaching -&gt; ApplyYourKnowledge (optional, replaces the now-hidden
/// DeepDive) -&gt; Recall (optional) -&gt; Production (optional) -&gt; Assessment.
/// </summary>
public enum StructuredLearningStepType
{
    Hypothesis = 0,
    Teaching = 1,
    DeepDive = 2,
    Recall = 3,
    Production = 4,
    Assessment = 5,

    /// <summary>Worked problem + solution cards, illustrated with a
    /// diagram/sketch-style image (2026-11-30) — generated in a SECOND pass,
    /// after Teaching's text and illustrations already exist, so the
    /// problem can ground itself in both. Replaces DeepDive (now hidden,
    /// see StructuredLearningPedagogyService) in the step sequence.</summary>
    ApplyYourKnowledge = 6
}
