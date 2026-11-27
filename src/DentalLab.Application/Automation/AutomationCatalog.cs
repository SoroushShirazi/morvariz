// Phase 28: allowlisted trigger/action catalog. Only real Morvariz
// capabilities are exposed. This is the single source used by the API, the
// designer, simulation and runtime.

namespace DentalLab.Application.Automation;

public static class AutomationCatalogRegistry
{
    public const string Engine = "deterministic-automation-v1";
    public const string AiProvider = "none";
    public const bool GenerativeAi = false;
    public const int MaxChainDepth = 3;

    public static readonly IReadOnlyList<AutomationTriggerDefinition> Triggers =
    [
        new("manual.start", "Manual start", "An authorized user starts the automation explicitly.",
            "manual", null, "automation.manage", []),
        new("case.created", "Case created", "A case creation is recorded in the audit stream.",
            "event", "case.created", "cases.read", []),
        new("case.accepted", "Case accepted", "A case acceptance is recorded in the audit stream.",
            "event", "case.accepted", "cases.read", []),
        new("quality.ncr.created", "Nonconformance created", "A nonconformance record is created.",
            "event", "quality.ncr.created", "quality.read", []),
        new("document.uploaded", "Document uploaded", "A document upload is recorded.",
            "event", "document.uploaded", "assets.read", []),
        new("schedule.daily", "Daily schedule", "Runs once per day at a configured local time.",
            "schedule", null, "automation.manage", ["time", "timezone", "recurrence"]),
        new("schedule.weekly", "Weekly schedule", "Runs once per week at a configured local weekday and time.",
            "schedule", null, "automation.manage", ["time", "timezone", "weekday", "recurrence"]),
    ];

    public static readonly IReadOnlyList<AutomationActionDefinition> Actions =
    [
        new("notification.send", "Send in-app notification",
            "Creates one in-app notification for an active organization member.",
            1, "notifications.read", true, true, false,
            ["recipientMembershipId", "eventType", "category"], []),
        new("task.create", "Create production task",
            "Creates a production task on an accepted case through the existing production service.",
            2, "tasks.create", false, false, true,
            ["caseId", "title", "notes", "priority", "assigneeMembershipId"],
            ["task.created"]),
    ];

    public static readonly IReadOnlyList<AutomationTemplateDefinition> Templates =
    [
        Blueprint("case-created-notify", "Notify on new case",
            "When a case is created, notify the person who registered it so follow-up starts immediately.",
            "Case administration", "case.created", false,
            ["notification recipient (defaults to the automation owner)"],
            "Notification only. It does not accept, schedule or modify the case.",
            Build("case.created", Notification("review-requested", "case"))),
        Blueprint("case-accepted-task", "Follow up an accepted case",
            "When a case is accepted, create a production follow-up task for the case.",
            "Production", "case.accepted", true,
            ["task title (editable)", "assignee"],
            "Creates a task only. It never changes production status or approves work.",
            Build("case.accepted", Task("Follow up accepted case", "Normal"))),
        Blueprint("ncr-review-notify", "Quality review reminder",
            "When a nonconformance is created, notify the quality owner to review it.",
            "Quality support", "quality.ncr.created", false,
            ["notification recipient (defaults to the automation owner)"],
            "Notification only. It never closes an NCR or releases a hold.",
            Build("quality.ncr.created", Notification("review-requested", "quality"))),
        Blueprint("daily-reminder", "Daily review reminder",
            "Every day at 09:00 UTC, notify the automation owner to review open work.",
            "Notifications", "schedule.daily", false,
            ["local time", "timezone"],
            "Reminder only. Change the schedule only after confirming the organization timezone.",
            Build("schedule.daily", Notification("review-requested", "production"), time: "09:00", zone: "UTC")),
    ];

    public static AutomationTriggerDefinition? Trigger(string? key) =>
        Triggers.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.Ordinal));

    public static AutomationActionDefinition? Action(string? key) =>
        Actions.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.Ordinal));

    public static AutomationTemplateDefinition? Template(string? key) =>
        Templates.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.Ordinal));

    public static AutomationCatalog Snapshot() => new(
        Triggers, Actions, Templates, Engine, GenerativeAi, AiProvider);

    /// <summary>True when any action in the graph publishes the audit action that
    /// starts the same automation — the structural precondition for a
    /// self-trigger loop.</summary>
    public static bool WouldSelfTrigger(AutomationTriggerDefinition? trigger, IEnumerable<string?> actionKeys)
    {
        if (trigger?.EventAction is null) return false;
        foreach (var key in actionKeys)
        {
            var action = Action(key);
            if (action is not null && action.EmitsEvents.Contains(trigger.EventAction, StringComparer.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>Template factory: also stamps the stable localization keys so the
    /// client renders template copy from its own dictionary.</summary>
    private static AutomationTemplateDefinition Blueprint(
        string key, string name, string description, string category, string triggerKey,
        bool approvalRequired, string[] requiredFields, string safetyNote, AutomationGraph graph) =>
        new(key, name, description, category, triggerKey, approvalRequired, requiredFields, safetyNote, graph,
            $"automation.template.{key}.name",
            $"automation.template.{key}.description",
            $"automation.template.{key}.safety",
            $"automation.template.{key}.category");

    private static AutomationGraphNode TriggerNode(string triggerKey, string? time = null, string? zone = null)
    {
        var config = new Dictionary<string, string>(StringComparer.Ordinal) { ["triggerKey"] = triggerKey };
        if (time is not null) config["time"] = time;
        if (zone is not null) config["timezone"] = zone;
        return new AutomationGraphNode("trigger", "trigger", triggerKey, config, 24, 120);
    }

    private static AutomationGraphNode ActionNode(string actionKey, Dictionary<string, string> config) =>
        new("action-1", "action", actionKey, config, 224, 120);

    private static AutomationGraphNode EndNode() =>
        new("end", "end", null, new Dictionary<string, string>(), 424, 120);

    private static AutomationGraph Build(
        string triggerKey, AutomationGraphNode action, string? time = null, string? zone = null) =>
        new(
            [TriggerNode(triggerKey, time, zone), action, EndNode()],
            [
                new("e1", "trigger", "action-1", null),
                new("e2", "action-1", "end", null)
            ]);

    private static AutomationGraphNode Notification(string eventType, string category) =>
        ActionNode("notification.send", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["actionKey"] = "notification.send",
            ["recipientMembershipId"] = "{{actor.membershipId}}",
            ["eventType"] = eventType,
            ["category"] = category
        });

    private static AutomationGraphNode Task(string title, string priority) =>
        ActionNode("task.create", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["actionKey"] = "task.create",
            ["caseId"] = "{{event.resourceId}}",
            ["title"] = title,
            ["priority"] = priority
        });
}
