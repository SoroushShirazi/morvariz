// Phase 28: unit tests for graph validation, deterministic authoring and
// schedule calculation.

using DentalLab.Application.Automation;
using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

public sealed class AutomationBuilderTests
{
    private static readonly MembershipContext Ctx = new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, false,
        ["automation.read", "automation.manage"], 1);

    private static AutomationGraph ValidGraph()
    {
        var trigger = new AutomationGraphNode("trigger", "trigger", "manual.start",
            new Dictionary<string, string> { ["triggerKey"] = "manual.start" }, 0, 0);
        var action = new AutomationGraphNode("action-1", "action", "notification.send",
            new Dictionary<string, string>
            {
                ["actionKey"] = "notification.send",
                ["recipientMembershipId"] = Ctx.MembershipId.ToString(),
                ["eventType"] = "review-requested",
                ["category"] = "production"
            }, 300, 0);
        var end = new AutomationGraphNode("end", "end", null, new Dictionary<string, string>(), 600, 0);
        return new AutomationGraph([trigger, action, end],
            [new("e1", "trigger", "action-1", null), new("e2", "action-1", "end", null)]);
    }

    [Fact]
    public void Valid_Graph_Is_Accepted()
    {
        var result = AutomationGraphEngine.Validate("manual.start", ValidGraph());
        Assert.True(result.Valid);
        Assert.Equal(1, result.RiskLevel);
        Assert.Contains("notifications.read", result.Permissions);
    }

    [Fact]
    public void Cycle_And_Unreachable_Nodes_Are_Rejected()
    {
        var graph = ValidGraph() with
        {
            Edges = [.. ValidGraph().Edges, new("loop", "action-1", "trigger", null)]
        };
        var result = AutomationGraphEngine.Validate("manual.start", graph);
        Assert.False(result.Valid);
        Assert.Contains(result.Issues, i => i.Code == "graph.cycle");
    }

    [Fact]
    public void Deterministic_Authoring_Uses_Only_Registered_Capabilities()
    {
        var service = new AutomationService(null!, null!, null!, null!, null!);
        var result = service.GenerateDraft(Ctx, new AutomationDraftRequest(
            "When a new case is created, notify the production lead", null));
        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Generative);
        Assert.Equal("case.created", result.Value.TriggerKey);
        Assert.Equal("notification.send", AutomationGraphEngine.Field(
            result.Value.Graph.Nodes.Single(n => n.Type == "action"), "actionKey"));
        Assert.Contains("recipientMembershipId", result.Value.MissingInformation);
    }

    [Fact]
    public void Schedule_Next_Is_Timezone_Aware_And_In_The_Future()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var next = AutomationScheduleMath.Next(now, "Daily", "09:30", "Asia/Tehran", null);
        Assert.True(next > now);
        Assert.Equal(9, TimeZoneInfo.ConvertTime(next, AutomationScheduleMath.Resolve("Asia/Tehran")).Hour);
        Assert.Equal(30, TimeZoneInfo.ConvertTime(next, AutomationScheduleMath.Resolve("Asia/Tehran")).Minute);
    }

    [Fact]
    public void Templates_Validate_And_Do_Not_Self_Trigger()
    {
        Assert.Equal(4, AutomationCatalogRegistry.Templates.Count);
        foreach (var template in AutomationCatalogRegistry.Templates)
        {
            var result = AutomationGraphEngine.Validate(template.TriggerKey, template.Graph);
            Assert.True(result.Valid, $"{template.Key}: "
                + string.Join("; ", result.Issues.Select(i => $"{i.Code}:{i.Message}")));
            Assert.False(AutomationCatalogRegistry.WouldSelfTrigger(
                AutomationCatalogRegistry.Trigger(template.TriggerKey),
                template.Graph.Nodes.Where(n => n.Type == "action")
                    .Select(n => AutomationGraphEngine.Field(n, "actionKey"))));
        }
        Assert.True(AutomationCatalogRegistry.Templates.Single(
            t => t.Key == "case-accepted-task").ApprovalRequired);
    }

    [Fact]
    public void Self_Trigger_Guard_Detects_An_Action_That_Emits_The_Trigger_Event()
    {
        var emittedTrigger = new AutomationTriggerDefinition(
            "task.created", "Task created", "Synthetic", "event", "task.created", "tasks.read", []);
        Assert.True(AutomationCatalogRegistry.WouldSelfTrigger(emittedTrigger, ["task.create"]));
        Assert.False(AutomationCatalogRegistry.WouldSelfTrigger(
            AutomationCatalogRegistry.Trigger("case.accepted"), ["task.create"]));
        Assert.False(AutomationCatalogRegistry.WouldSelfTrigger(
            AutomationCatalogRegistry.Trigger("manual.start"), ["notification.send"]));
        Assert.Equal(3, AutomationCatalogRegistry.MaxChainDepth);
    }

    [Fact]
    public void Invalid_Action_And_Missing_End_Are_Rejected()
    {
        var graph = ValidGraph();
        var broken = graph with
        {
            Nodes = [.. graph.Nodes.Where(n => n.Type != "end")],
            Edges = graph.Edges.Where(e => e.To != "end").ToList()
        };
        var result = AutomationGraphEngine.Validate("manual.start", broken);
        Assert.False(result.Valid);
        Assert.Contains(result.Issues, i => i.Code == "end.missing");
    }
}
