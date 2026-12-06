using FluentAssertions;
using HumanOS.Agents.Studio;
using Xunit;

namespace HumanOS.Tests.Agents.Studio;

public class TocExtractionAgentDidacticClassificationTests
{
    [Theory]
    [InlineData("From AI Awareness to Practical Executive Judgment")]
    [InlineData("Capability Statement")]
    [InlineData("Classification is not a Maturity Score")]
    [InlineData("Decision Sequence")]
    [InlineData("Escalation Principle")]
    [InlineData("Opportunity Map Fields")]
    [InlineData("Guiding Questions for an AI Decision")]
    [InlineData("Applied Evidence Status")]
    [InlineData("Credential Boundary")]
    [InlineData("AI Foundations is the Entry Point")]
    public void DidacticRubric_ExplicitlyProtectsKnownSupportingLearningContent(string example)
    {
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain(example);
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain("IsDidacticContent=true");
    }

    [Theory]
    [InlineData("Document Purpose")]
    [InlineData("Source Hierarchy")]
    [InlineData("Intended Use")]
    [InlineData("Course Generation Boundary")]
    [InlineData("Structural Rule")]
    [InlineData("Program Configuration")]
    [InlineData("Delivery Guidance")]
    [InlineData("AI Tutor Requirement")]
    [InlineData("Progress and Recovery")]
    [InlineData("Minimum Content Required")]
    [InlineData("Version Note")]
    public void DidacticRubric_RecognizesProductionMetadata(string example)
    {
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain(example);
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain("PRIMARY audience is a builder/tutor/platform");
    }

    [Fact]
    public void DidacticRubric_SeparatesAudienceLearningValueAndFormat()
    {
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain("PRIMARY AUDIENCE")
            .And.Contain("LEARNING VALUE")
            .And.Contain("FORMAT / LENGTH")
            .And.Contain("SUPPORTING DIDACTIC CONTENT")
            .And.Contain("DOUBLE-PURPOSE RULE");
    }

    [Fact]
    public void DirectExtractionPrompt_RequiresVerbatimContent()
    {
        TocExtractionAgent.DirectExtractionInstructions
            .Should().Contain("Content is always copied verbatim")
            .And.Contain("Never rewrite, paraphrase, translate, normalize")
            .And.Contain("Every character of the source's substantive content");
    }

    [Fact]
    public void DidacticRubric_HandlesTutorPassingAndScoringBoundaries()
    {
        TocExtractionAgent.DidacticClassificationRubric
            .Should().Contain("THREE HIGH-VALUED BOUNDARY CASES")
            .And.Contain("AI TUTOR REQUIREMENT / EXPLICIT TUTOR COMMANDS")
            .And.Contain("MIXED PASSING / SCORING RULE")
            .And.Contain("SCENARIO SCORING GUIDE / EVALUATOR RUBRIC");
        TocExtractionAgent.DirectExtractionInstructions
            .Should().Contain("split it at the natural source boundary")
            .And.Contain("different IsDidacticContent values");
    }

    [Fact]
    public void GapResolutionPrompt_UsesSameRubricAndKeepsSourceIntact()
    {
        var prompt = TocExtractionAgent.BuildGapResolutionPrompt(
            "Credential Boundary\nA credential validates knowledge, not implementation.",
            ["Decision principles"],
            ["Credential Boundary\nA credential validates knowledge, not implementation."]);

        prompt.Should().Contain("DIDACTIC CLASSIFICATION RUBRIC")
            .And.Contain("Credential Boundary")
            .And.Contain("Content is always copied verbatim")
            .And.Contain("DOUBLE-PURPOSE RULE");
    }

    [Fact]
    public void DirectExtractionPrompt_PrioritizesTraceableGranularity()
    {
        TocExtractionAgent.DirectExtractionInstructions
            .Should().Contain("GRANULARITY RULE (2026-11-27)")
            .And.Contain("preserve it as a separate engram")
            .And.Contain("Short content is valid")
            .And.Contain("Favor MORE engrams")
            .And.Contain("Never merge distinct outcomes");
    }

    [Fact]
    public void DirectExtractionPrompt_SeparatesMeaningfulTableAndQuestionUnits()
    {
        TocExtractionAgent.DirectExtractionInstructions
            .Should().Contain("TABLES, FORMS, AND QUESTION SETS")
            .And.Contain("split them at exact source boundaries")
            .And.Contain("A set of guiding questions should be split by distinct question");
    }

    [Fact]
    public void DirectExtractionPrompt_PreservesSubstantiveImageContent()
    {
        TocExtractionAgent.DirectExtractionInstructions
            .Should().Contain("IMAGE-DESCRIPTION CHAPTERS")
            .And.Contain("Each real section of the image's own")
            .And.Contain("This exception does NOT apply to a real authored closing note");
    }
}
