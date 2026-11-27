// Guards the grounding contract of the copilot tools themselves: a meta answer
// (navigation) must carry citable sources so the composition path is allowed,
// while capability listings are meta answers that must NOT require sources.
using DentalLab.Application.AI;
using DentalLab.Application.Identity;
using Xunit;

namespace DentalLab.UnitTests;

public sealed class CopilotToolGroundingTests
{
    private static MembershipContext Ctx()
    {
        var perms = new[]
        {
            "ai.read", "cases.read", "tasks.read", "quality.read", "assets.read",
            "inventory.read", "equipment.read", "knowledge.read", "notifications.read",
            "workflow.read", "shipping.read", "finance.read", "reports.view",
        };
        return new MembershipContext(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, true, perms, 0);
    }

    [Fact]
    public async Task Navigation_Answer_Carries_Safe_Sources()
    {
        var tool = new CopilotNavigationTool();
        var result = await tool.ExecuteAsync(Ctx(),
            new CopilotToolRequest("Where do I find material lots?", "en", null, null));
        Assert.Equal(CopilotIntent.Navigation, result.Intent);
        Assert.NotEmpty(result.Sources);
        Assert.All(result.Sources, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Route));
            Assert.StartsWith("/org/", s.Route);
        });
    }

    [Fact]
    public async Task Capabilities_Answer_Is_Meta_Without_Sources()
    {
        var tool = new CopilotUnknownTool();
        var result = await tool.ExecuteAsync(Ctx(),
            new CopilotToolRequest("What can you do?", "en", null, null));
        Assert.Equal(CopilotIntent.Unknown, result.Intent);
        Assert.Empty(result.Sources);
    }
}
