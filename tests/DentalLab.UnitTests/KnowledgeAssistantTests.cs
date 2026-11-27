// MP27: unit tests for deterministic query tokenization and stable citation
// identifiers. No model, database or network is involved.

using DentalLab.Application.KnowledgeAssistant;
using DentalLab.Domain.Knowledge;

namespace DentalLab.UnitTests;

public sealed class KnowledgeAssistantTests
{
    [Fact]
    public void Terms_Remove_Command_Words_And_Preserve_Identifiers()
    {
        var terms = KnowledgeAssistantService.ExtractTerms(
            "What does the ZR-100 manual say about sintering temperature?");

        Assert.Contains("zr-100", terms);
        Assert.Contains("sintering", terms);
        Assert.Contains("temperature", terms);
        Assert.DoesNotContain("what", terms);
        Assert.DoesNotContain("manual", terms);
        Assert.DoesNotContain("the", terms);
    }

    [Fact]
    public void Terms_Are_Deduplicated_And_Bounded()
    {
        var terms = KnowledgeAssistantService.ExtractTerms(
            "alpha alpha beta gamma delta epsilon zeta eta theta iota kappa lambda");
        Assert.Equal(8, terms.Count);
        Assert.Single(terms.Where(t => t == "alpha"));
    }

    [Fact]
    public void Terms_Keep_Persian_Technical_Terms()
    {
        var terms = KnowledgeAssistantService.ExtractTerms("دمای سینتر زیرکونیا چیست؟");
        Assert.Contains("دمای", terms);
        Assert.Contains("سینتر", terms);
        Assert.Contains("زیرکونیا", terms);
    }

    [Fact]
    public void Citation_Ids_Are_Stable_And_Typed()
    {
        var docId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var blockId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var revisionId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var stepId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        Assert.Equal($"doc:{docId:N}:{blockId:N}",
            KnowledgeAssistantService.CitationForDocument(docId, blockId));
        Assert.Equal($"tdoc:{docId:N}:{revisionId:N}:{stepId:N}",
            KnowledgeAssistantService.CitationForTechDoc(docId, revisionId, stepId));
        Assert.StartsWith("doc:", KnowledgeAssistantService.CitationForDocument(docId));
    }

    [Fact]
    public void Feedback_Categories_Are_Unique_And_Stable()
    {
        Assert.Equal(KnowledgeFeedbackCategory.All.Length,
            KnowledgeFeedbackCategory.All.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(KnowledgeFeedbackCategory.IncorrectCitation,
            KnowledgeFeedbackCategory.All);
    }
}
