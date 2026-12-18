// Module 08: server-side validation for structured RCA methods. The methods
// are investigation aids, never automatic proof of a cause. Five Whys allows
// branching and any evidence-driven depth; fishbone categories are explicit;
// fault trees must be acyclic and structurally coherent; cause-and-effect maps
// preserve multiple causes and contributing conditions.

using System.Text.Json;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public static class CapaRcaValidation
{
    public static readonly string[] FishboneValidationStates =
        ["Unvalidated", "Hypothesis", "Supported", "Contradictory", "Confirmed", "Rejected"];
    public static readonly string[] FaultTreeGateTypes = ["None", "And", "Or"];
    public static readonly string[] FaultTreeNodeTypes = ["TopEvent", "Intermediate", "BasicEvent"];
    public static readonly string[] CauseEffectKinds =
    [
        "Defect", "ProductionStage", "ProcessDeviation", "EquipmentCondition", "MaterialCondition",
        "HumanFactor", "DocumentationGap", "SystemConfiguration", "ContributingCondition"
    ];
    public static readonly string[] CauseEffectRelationships =
        ["ContributesTo", "Explains", "OccursAt", "AssociatedWith"];

    public static Result<(string DataJson, int MethodVersion)> Validate(
        string method, JsonElement data, IReadOnlySet<Guid> knownEvidenceIds)
    {
        if (data.ValueKind != JsonValueKind.Object)
            return Result<(string, int)>.Fail(Errors.Validation("RCA analysis data must be a JSON object."));
        var error = method switch
        {
            CapaRcaMethods.FiveWhys => ValidateFiveWhys(data, knownEvidenceIds),
            CapaRcaMethods.Fishbone => ValidateFishbone(data, knownEvidenceIds),
            CapaRcaMethods.FaultTree => ValidateFaultTree(data, knownEvidenceIds),
            CapaRcaMethods.CauseEffectMapping => ValidateCauseEffect(data, knownEvidenceIds),
            _ => Errors.Validation("Unknown RCA method.")
        };
        if (error is not null) return Result<(string, int)>.Fail(error);
        var json = JsonSerializer.Serialize(data, CapaSupport.Json);
        if (json.Length > 500_000)
            return Result<(string, int)>.Fail(Errors.Validation("RCA analysis data exceeds the 500 KB structured limit."));
        return Result<(string, int)>.Ok((json, 1));
    }

    private static bool TryProp(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (var p in obj.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        value = default;
        return false;
    }

    private static string? StringValue(JsonElement obj, string name, int min, int max, bool required = true)
    {
        if (!TryProp(obj, name, out var value)) return required ? string.Empty : null;
        if (value.ValueKind != JsonValueKind.String) return string.Empty;
        var text = (value.GetString() ?? string.Empty).Trim();
        if (required && (text.Length < min || text.Length > max)) return string.Empty;
        if (!required && text.Length == 0) return null;
        return text.Length > max ? string.Empty : text;
    }

    private static Guid? GuidValue(JsonElement obj, string name, out bool invalid)
    {
        invalid = false;
        if (!TryProp(obj, name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (value.ValueKind != JsonValueKind.String || !Guid.TryParse(value.GetString(), out var id) || id == Guid.Empty)
        {
            invalid = true; return null;
        }
        return id;
    }

    private static Error? ValidateEvidenceArray(JsonElement obj, string name, IReadOnlySet<Guid> known, out int count)
    {
        count = 0;
        if (!TryProp(obj, name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (value.ValueKind != JsonValueKind.Array) return Errors.Validation($"Field '{name}' must be an array of evidence ids.");
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || !Guid.TryParse(item.GetString(), out var id) || id == Guid.Empty)
                return Errors.Validation($"Field '{name}' contains an invalid evidence id.");
            if (!known.Contains(id)) return Errors.Validation($"Evidence {id} does not belong to this CAPA.");
            count++;
        }
        return count > 100 ? Errors.Validation($"Field '{name}' allows at most 100 evidence references.") : null;
    }

    private static Error? ValidateFiveWhys(JsonElement data, IReadOnlySet<Guid> known)
    {
        if (!TryProp(data, "chains", out var chains) || chains.ValueKind != JsonValueKind.Array)
            return Errors.Validation("Five Whys requires a chains array.");
        var chainCount = 0;
        foreach (var chain in chains.EnumerateArray())
        {
            chainCount++;
            if (chainCount > 20) return Errors.Validation("Five Whys allows at most 20 parallel chains.");
            if (StringValue(chain, "title", 1, 200) is null or "") return Errors.Validation("Each Five Whys chain requires a title.");
            if (GuidValue(chain, "chainId", out var cidInvalid) is null || cidInvalid)
                return Errors.Validation("Each Five Whys chain requires a valid chainId.");
            if (!TryProp(chain, "steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                return Errors.Validation("Each Five Whys chain requires steps.");
            var seen = new HashSet<Guid>();
            var ordered = new List<Guid>();
            var stepCount = 0;
            foreach (var step in steps.EnumerateArray())
            {
                stepCount++;
                if (stepCount > 30) return Errors.Validation("A Five Whys chain allows at most 30 steps.");
                var stepId = GuidValue(step, "stepId", out var sidInvalid);
                if (stepId is null || sidInvalid || !seen.Add(stepId.Value))
                    return Errors.Validation("Each Five Whys step requires a unique stepId.");
                if (StringValue(step, "question", 2, 500) is null or "") return Errors.Validation("Each Five Whys step requires a question.");
                if (StringValue(step, "answer", 1, 2000) is null or "") return Errors.Validation("Each Five Whys step requires an answer.");
                var parent = GuidValue(step, "parentStepId", out var pidInvalid);
                if (pidInvalid) return Errors.Validation("Five Whys parentStepId is invalid.");
                if (parent.HasValue && !ordered.Contains(parent.Value))
                    return Errors.Validation("Five Whys parentStepId must refer to an earlier step in the same chain.");
                var evidenceError = ValidateEvidenceArray(step, "evidenceIds", known, out _);
                if (evidenceError is not null) return evidenceError;
                if (StringValue(step, "assumptionNote", 1, 500, required: false) == "") return Errors.Validation("Assumption note is invalid or too long.");
                ordered.Add(stepId.Value);
            }
            if (stepCount == 0) return Errors.Validation("A Five Whys chain requires at least one evidence-driven step.");
        }
        return chainCount == 0 ? Errors.Validation("Five Whys requires at least one chain.") : null;
    }

    private static Error? ValidateFishbone(JsonElement data, IReadOnlySet<Guid> known)
    {
        if (!TryProp(data, "categories", out var categories) || categories.ValueKind != JsonValueKind.Array)
            return Errors.Validation("Fishbone analysis requires a categories array.");
        var categoryIds = new HashSet<Guid>();
        var categoryCount = 0;
        foreach (var category in categories.EnumerateArray())
        {
            categoryCount++;
            if (categoryCount > 20) return Errors.Validation("Fishbone allows at most 20 categories.");
            var id = GuidValue(category, "categoryId", out var cidInvalid);
            if (id is null || cidInvalid || !categoryIds.Add(id.Value))
                return Errors.Validation("Each fishbone category requires a unique categoryId.");
            if (StringValue(category, "name", 1, 120) is null or "") return Errors.Validation("Each fishbone category requires a name (1-120 characters).");
            if (!TryProp(category, "causes", out var causes) || causes.ValueKind != JsonValueKind.Array)
                return Errors.Validation("Each fishbone category requires a causes array.");
            var causeIds = new HashSet<Guid>();
            var causeCount = 0;
            foreach (var cause in causes.EnumerateArray())
            {
                causeCount++;
                if (causeCount > 50) return Errors.Validation("A fishbone category allows at most 50 causes.");
                var causeId = GuidValue(cause, "causeId", out var causeInvalid);
                if (causeId is null || causeInvalid || !causeIds.Add(causeId.Value))
                    return Errors.Validation("Each fishbone cause requires a unique causeId.");
                if (StringValue(cause, "description", 1, 1000) is null or "")
                    return Errors.Validation("Each fishbone cause requires a description.");
                var state = StringValue(cause, "validationState", 1, 40, required: false) ?? "Unvalidated";
                if (!FishboneValidationStates.Contains(state, StringComparer.OrdinalIgnoreCase))
                    return Errors.Validation("Fishbone validationState must be Unvalidated, Hypothesis, Supported, Contradictory, Confirmed or Rejected.");
                var evError = ValidateEvidenceArray(cause, "evidenceIds", known, out _);
                if (evError is not null) return evError;
                if (!TryProp(cause, "subCauses", out var subs) && TryProp(cause, "subcauses", out subs)) { }
                if (subs.ValueKind == JsonValueKind.Array)
                {
                    var subIds = new HashSet<Guid>();
                    var subCount = 0;
                    foreach (var sub in subs.EnumerateArray())
                    {
                        subCount++;
                        if (subCount > 30) return Errors.Validation("A fishbone cause allows at most 30 sub-causes.");
                        var subId = GuidValue(sub, "subCauseId", out var subInvalid);
                        if (subId is null || subInvalid || !subIds.Add(subId.Value))
                            return Errors.Validation("Each sub-cause requires a unique subCauseId.");
                        if (StringValue(sub, "description", 1, 1000) is null or "")
                            return Errors.Validation("Each sub-cause requires a description.");
                        var subState = StringValue(sub, "validationState", 1, 40, required: false) ?? "Unvalidated";
                        if (!FishboneValidationStates.Contains(subState, StringComparer.OrdinalIgnoreCase))
                            return Errors.Validation("Invalid fishbone sub-cause validationState.");
                        var subEv = ValidateEvidenceArray(sub, "evidenceIds", known, out _);
                        if (subEv is not null) return subEv;
                    }
                }
                else if (subs.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
                    return Errors.Validation("subCauses must be an array when supplied.");
            }
        }
        return categoryCount == 0 ? Errors.Validation("Fishbone requires at least one category.") : null;
    }

    private static Error? ValidateFaultTree(JsonElement data, IReadOnlySet<Guid> known)
    {
        if (!TryProp(data, "nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
            return Errors.Validation("Fault tree requires a nodes array.");
        var nodeIds = new HashSet<Guid>();
        var nodeKinds = new Dictionary<Guid, string>();
        var topCount = 0;
        var nodeCount = 0;
        foreach (var node in nodes.EnumerateArray())
        {
            nodeCount++;
            if (nodeCount > 150) return Errors.Validation("Fault tree allows at most 150 nodes.");
            var id = GuidValue(node, "nodeId", out var idInvalid);
            if (id is null || idInvalid || !nodeIds.Add(id.Value))
                return Errors.Validation("Each fault tree node requires a unique nodeId.");
            if (StringValue(node, "label", 1, 200) is null or "") return Errors.Validation("Each fault tree node requires a label.");
            var nodeType = StringValue(node, "nodeType", 1, 40);
            if (nodeType is null || !FaultTreeNodeTypes.Contains(nodeType, StringComparer.OrdinalIgnoreCase))
                return Errors.Validation("Fault tree nodeType must be TopEvent, Intermediate or BasicEvent.");
            nodeType = FaultTreeNodeTypes.First(t => string.Equals(t, nodeType, StringComparison.OrdinalIgnoreCase));
            var gate = StringValue(node, "gate", 1, 20, required: false) ?? "None";
            if (!FaultTreeGateTypes.Contains(gate, StringComparer.OrdinalIgnoreCase))
                return Errors.Validation("Fault tree gate must be And, Or or None.");
            gate = FaultTreeGateTypes.First(t => string.Equals(t, gate, StringComparison.OrdinalIgnoreCase));
            if (nodeType == "TopEvent") { topCount++; if (gate != "None") return Errors.Validation("The top event cannot carry a gate."); }
            if (nodeType == "Intermediate" && gate == "None") return Errors.Validation("Intermediate events require an And or Or gate.");
            if (nodeType == "BasicEvent" && gate != "None") return Errors.Validation("Basic events cannot carry a gate.");
            if (StringValue(node, "description", 1, 1000, required: false) == "") return Errors.Validation("Node description is invalid or too long.");
            var evError = ValidateEvidenceArray(node, "evidenceIds", known, out _);
            if (evError is not null) return evError;
            nodeKinds[id.Value] = nodeType;
        }
        if (nodeCount < 2 || topCount != 1) return Errors.Validation("Fault tree requires exactly one top event and at least two nodes.");
        if (!TryProp(data, "edges", out var edges) || edges.ValueKind != JsonValueKind.Array)
            return Errors.Validation("Fault tree requires an edges array.");
        var parents = nodeIds.ToDictionary(id => id, _ => new List<Guid>());
        var edgeSet = new HashSet<(Guid, Guid)>();
        var edgeCount = 0;
        foreach (var edge in edges.EnumerateArray())
        {
            edgeCount++;
            if (edgeCount > 300) return Errors.Validation("Fault tree allows at most 300 edges.");
            var from = GuidValue(edge, "fromNodeId", out var fInvalid);
            var to = GuidValue(edge, "toNodeId", out var tInvalid);
            if (from is null || to is null || fInvalid || tInvalid) return Errors.Validation("Each edge requires valid fromNodeId and toNodeId.");
            if (from == to) return Errors.Validation("Fault tree edges cannot be self-referential.");
            if (!nodeIds.Contains(from.Value) || !nodeIds.Contains(to.Value))
                return Errors.Validation("Fault tree edge references an unknown node.");
            if (!edgeSet.Add((from.Value, to.Value))) return Errors.Validation("Duplicate fault tree edge.");
            parents[to.Value].Add(from.Value);
        }
        var topId = nodeKinds.First(kv => kv.Value == "TopEvent").Key;
        if (parents[topId].Count == 0) return Errors.Validation("The top event requires at least one contributing node.");
        // Cycle detection (Kahn) across the full graph.
        var indegree = nodeIds.ToDictionary(id => id, id => parents[id].Count);
        var children = nodeIds.ToDictionary(id => id, _ => new List<Guid>());
        foreach (var (from, to) in edgeSet) children[from].Add(to);
        var queue = new Queue<Guid>(indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key));
        var visited = 0;
        while (queue.Count > 0)
        {
            var n = queue.Dequeue(); visited++;
            foreach (var child in children[n])
                if (--indegree[child] == 0) queue.Enqueue(child);
        }
        if (visited != nodeIds.Count) return Errors.Validation("Fault tree contains a circular cause relationship.");
        // Every node must be able to reach the top event (connected to top).
        var reachTop = new HashSet<Guid> { topId };
        var reverseTopDown = nodeIds.ToDictionary(id => id, _ => new List<Guid>());
        foreach (var (from, to) in edgeSet) reverseTopDown[to].Add(from);
        var stack = new Stack<Guid>([topId]);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            foreach (var child in reverseTopDown[n])
                if (reachTop.Add(child)) stack.Push(child);
        }
        if (reachTop.Count != nodeIds.Count) return Errors.Validation("Every fault tree node must contribute to the top event.");
        return null;
    }

    private static Error? ValidateCauseEffect(JsonElement data, IReadOnlySet<Guid> known)
    {
        if (!TryProp(data, "links", out var links) || links.ValueKind != JsonValueKind.Array)
            return Errors.Validation("Cause-and-effect mapping requires a links array.");
        var count = 0;
        foreach (var link in links.EnumerateArray())
        {
            count++;
            if (count > 200) return Errors.Validation("Cause-and-effect mapping allows at most 200 links.");
            var id = GuidValue(link, "linkId", out var idInvalid);
            if (id is null || idInvalid) return Errors.Validation("Each cause-and-effect link requires a valid linkId.");
            var fromKind = StringValue(link, "fromKind", 1, 40);
            var toKind = StringValue(link, "toKind", 1, 40);
            if (fromKind is null || !CauseEffectKinds.Contains(fromKind, StringComparer.OrdinalIgnoreCase)
                || toKind is null || !CauseEffectKinds.Contains(toKind, StringComparer.OrdinalIgnoreCase))
                return Errors.Validation("Cause-and-effect link kinds must be recognized cause/effect categories.");
            if (StringValue(link, "fromRef", 1, 300) is null or "") return Errors.Validation("Each cause-and-effect link requires fromRef.");
            if (StringValue(link, "toRef", 1, 300) is null or "") return Errors.Validation("Each cause-and-effect link requires toRef.");
            var relationship = StringValue(link, "relationship", 1, 40);
            if (relationship is null || !CauseEffectRelationships.Contains(relationship, StringComparer.OrdinalIgnoreCase))
                return Errors.Validation("Cause-and-effect relationship must be ContributesTo, Explains, OccursAt or AssociatedWith.");
            if (StringValue(link, "notes", 1, 1000, required: false) == "") return Errors.Validation("Link notes are invalid or too long.");
            var evError = ValidateEvidenceArray(link, "evidenceIds", known, out _);
            if (evError is not null) return evError;
        }
        return count == 0 ? Errors.Validation("Cause-and-effect mapping requires at least one link.") : null;
    }
}
