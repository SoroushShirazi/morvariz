// Phase 28: deterministic graph validation and execution helpers. The graph is
// a typed acyclic DAG; conditions are a fixed operator set. No user string is
// evaluated as code or SQL.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace DentalLab.Application.Automation;

public static partial class AutomationGraphEngine
{
    public const int MaxNodes = 30;
    public const int MaxEdges = 60;

    public static readonly string[] Conditions =
        ["equals", "notEquals", "contains", "isEmpty", "isNotEmpty"];

    public static readonly string[] Variables =
        ["event.action", "event.resourceId", "event.detail", "execution.id", "actor.membershipId"];

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_.]+)\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Serialize(AutomationGraph graph) =>
        JsonSerializer.Serialize(graph, Json);

    public static AutomationGraph? Deserialize(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null
                : JsonSerializer.Deserialize<AutomationGraph>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static AutomationValidationResult Validate(
        string triggerKey, AutomationGraph graph)
    {
        var issues = new List<AutomationValidationIssue>();
        var trigger = AutomationCatalogRegistry.Trigger(triggerKey);
        if (trigger is null)
            issues.Add(new("trigger.unknown", "error", "The trigger is not registered.", null));

        if (graph.Nodes.Count == 0)
            issues.Add(new("graph.empty", "error", "Add a trigger and at least one action.", null));
        if (graph.Nodes.Count > MaxNodes)
            issues.Add(new("graph.nodes", "error", $"At most {MaxNodes} nodes are allowed.", null));
        if (graph.Edges.Count > MaxEdges)
            issues.Add(new("graph.edges", "error", $"At most {MaxEdges} connections are allowed.", null));

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id) || !ids.Add(node.Id))
                issues.Add(new("node.id", "error", "Every node needs a unique id.", node.Id));
            if (node.Type is not ("trigger" or "condition" or "action" or "end"))
                issues.Add(new("node.type", "error", $"Unsupported node type '{node.Type}'.", node.Id));
            if (node.Type == "action")
            {
                var actionKey = Field(node, "actionKey");
                var action = AutomationCatalogRegistry.Action(actionKey);
                if (action is null)
                    issues.Add(new("action.unknown", "error", "The action is not registered.", node.Id));
                else
                {
                    foreach (var field in action.Fields.Where(f => f != "notes" && f != "assigneeMembershipId"))
                        if (string.IsNullOrWhiteSpace(Field(node, field)))
                            issues.Add(new("action.input", "error",
                                $"Action '{action.Name}' requires '{field}'.", node.Id));
                    if (actionKey == "notification.send")
                    {
                        if (!Notifications.NotificationEvents.All.Contains(Field(node, "eventType") ?? string.Empty))
                            issues.Add(new("notification.event", "error",
                                "Choose a supported notification event type.", node.Id));
                        if (!Notifications.NotificationEvents.Categories.Contains(Field(node, "category") ?? string.Empty))
                            issues.Add(new("notification.category", "error",
                                "Choose a supported notification category.", node.Id));
                    }
                }
            }
            if (node.Type == "condition")
            {
                var field = Field(node, "field");
                if (!Variables.Contains(field, StringComparer.Ordinal))
                    issues.Add(new("condition.field", "error", "Choose a supported data field.", node.Id));
                if (!Conditions.Contains(Field(node, "operator"), StringComparer.Ordinal))
                    issues.Add(new("condition.operator", "error", "Choose a supported operator.", node.Id));
            }
            if (node.Type == "trigger" && Field(node, "triggerKey") is { Length: > 0 } rk
                && !string.Equals(rk, triggerKey, StringComparison.Ordinal))
                issues.Add(new("trigger.mismatch", "error", "The trigger node must match the version trigger.", node.Id));
        }

        var triggerNodes = graph.Nodes.Where(n => n.Type == "trigger").ToList();
        if (triggerNodes.Count != 1)
            issues.Add(new("trigger.count", "error", "Exactly one trigger node is required.", null));
        if (!graph.Nodes.Any(n => n.Type == "action"))
            issues.Add(new("action.missing", "error", "At least one action is required.", null));
        if (!graph.Nodes.Any(n => n.Type == "end"))
            issues.Add(new("end.missing", "error", "Add an end node.", null));

        var byId = graph.Nodes.Where(n => ids.Contains(n.Id)).ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var edge in graph.Edges)
        {
            if (!byId.ContainsKey(edge.From) || !byId.ContainsKey(edge.To))
                issues.Add(new("edge.missing", "error", "A connection references a missing node.", null));
            if (edge.From == edge.To)
                issues.Add(new("edge.self", "error", "A node cannot connect to itself.", edge.From));
        }

        var outgoing = graph.Edges.GroupBy(e => e.From, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        foreach (var node in graph.Nodes.Where(n => n.Type is "condition").Where(n => byId.ContainsKey(n.Id)))
        {
            var labels = outgoing.GetValueOrDefault(node.Id, [])
                .Select(e => e.Label ?? string.Empty).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!labels.Contains("true") || !labels.Contains("false"))
                issues.Add(new("condition.branches", "error",
                    "A condition needs one true and one false connection.", node.Id));
        }
        foreach (var node in graph.Nodes.Where(n => n.Type is "trigger" or "condition" or "action")
                     .Where(n => byId.ContainsKey(n.Id)))
            if (!outgoing.ContainsKey(node.Id))
                issues.Add(new("node.deadend", "error", "This node has no outgoing connection.", node.Id));

        if (triggerNodes.Count == 1 && byId.ContainsKey(triggerNodes[0].Id))
        {
            var reached = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>();
            queue.Enqueue(triggerNodes[0].Id);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!reached.Add(current)) continue;
                foreach (var edge in outgoing.GetValueOrDefault(current, []))
                    if (byId.ContainsKey(edge.To)) queue.Enqueue(edge.To);
            }
            foreach (var node in graph.Nodes.Where(n => !reached.Contains(n.Id)))
                issues.Add(new("node.unreachable", "error", "This node is unreachable from the trigger.", node.Id));

            if (HasCycle(graph, byId)) issues.Add(new("graph.cycle", "error",
                "Automation graphs cannot contain cycles.", null));
        }

        if (trigger?.Kind == "schedule")
        {
            var triggerNode = triggerNodes.FirstOrDefault();
            if (triggerNode is null || string.IsNullOrWhiteSpace(Field(triggerNode, "time")))
                issues.Add(new("schedule.time", "error", "Schedule time is required (HH:mm).", triggerNode?.Id));
            if (triggerNode is not null && string.IsNullOrWhiteSpace(Field(triggerNode, "timezone")))
                issues.Add(new("schedule.timezone", "error", "Schedule timezone is required.", triggerNode.Id));
        }

        var actionKeys = graph.Nodes.Where(n => n.Type == "action")
            .Select(n => AutomationCatalogRegistry.Action(Field(n, "actionKey")))
            .Where(a => a is not null).Select(a => a!).ToList();
        if (AutomationCatalogRegistry.WouldSelfTrigger(trigger,
                graph.Nodes.Where(n => n.Type == "action").Select(n => Field(n, "actionKey"))))
            issues.Add(new("graph.self-trigger", "error",
                "An action in this automation writes the event that starts it; this would loop.", null));
        var risk = actionKeys.Count == 0 ? 0 : actionKeys.Max(a => a.RiskLevel);
        var approval = actionKeys.Any(a => a.RequiresApproval) || risk >= 2;
        var permissions = actionKeys.Select(a => a.RequiredPermission)
            .Concat(trigger is null ? [] : [trigger.RequiredPermission])
            .Distinct(StringComparer.Ordinal).OrderBy(p => p).ToList();

        return new AutomationValidationResult(
            issues.All(i => i.Severity != "error"), issues, risk, approval, permissions);
    }

    private static bool HasCycle(AutomationGraph graph, IReadOnlyDictionary<string, AutomationGraphNode> byId)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        bool Visit(string id)
        {
            if (state.GetValueOrDefault(id) == 1) return true;
            if (state.GetValueOrDefault(id) == 2) return false;
            state[id] = 1;
            foreach (var edge in graph.Edges.Where(e => e.From == id))
                if (byId.ContainsKey(edge.To) && Visit(edge.To)) return true;
            state[id] = 2;
            return false;
        }
        return graph.Nodes.Any(n => byId.ContainsKey(n.Id) && Visit(n.Id));
    }

    public static string? Field(AutomationGraphNode node, string name) =>
        node.Config.TryGetValue(name, out var value) ? value : null;

    public static string ResolveTemplate(string? value, IReadOnlyDictionary<string, string> vars)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return Placeholder().Replace(value, match =>
            vars.TryGetValue(match.Groups[1].Value, out var found) ? found : string.Empty);
    }

    public static bool Evaluate(string? field, string? op, string? expected, IReadOnlyDictionary<string, string> vars)
    {
        var actual = field is not null && vars.TryGetValue(field, out var value) ? value : null;
        return op switch
        {
            "equals" => string.Equals(actual ?? string.Empty, expected ?? string.Empty, StringComparison.OrdinalIgnoreCase),
            "notEquals" => !string.Equals(actual ?? string.Empty, expected ?? string.Empty, StringComparison.OrdinalIgnoreCase),
            "contains" => actual?.Contains(expected ?? string.Empty, StringComparison.OrdinalIgnoreCase) == true,
            "isEmpty" => string.IsNullOrEmpty(actual),
            "isNotEmpty" => !string.IsNullOrEmpty(actual),
            _ => false
        };
    }
}
