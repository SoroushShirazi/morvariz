// Batch94: central metric-definition catalog. Every number the analytics
// surface cites one of these entries: meaning, unit, sources, period basis,
// currency rule, exclusions, permissions, and the catalog version that
// introduced it. No hardcoded calculations in React.

namespace DentalLab.Application.Analytics;

public sealed record MetricDefinition(
    string Key, string Name, string Meaning, string Unit, string Sources,
    string PeriodBasis, string CurrencyRule, string Exclusions, string Permissions,
    int SinceVersion);

public static class MetricCatalog
{
    // Feature 44: one version source of truth. Saved reports, executed results
    // and the catalog itself must never disagree about which semantics apply.
    public const int Version = DentalLab.Domain.Analytics.MetricVersions.Current;

    public static readonly IReadOnlyList<MetricDefinition> All = new List<MetricDefinition>
    {
        new("cases.active", "Active cases", "Cases not in a terminal state (Draft/Submitted/Accepted).",
            "cases", "cases.Cases (Status)", "current snapshot", "n/a", "excludes Rejected/Cancelled/Completed", "cases.read", 1),
        new("cases.completed", "Completed cases", "Cases with Status=Completed inside the window.",
            "cases", "cases.Cases (Status, DecidedAtUtc/UpdatedAtUtc)", "decision timestamp in window", "n/a", "decision timestamp may be null on legacy rows (excluded, counted)", "cases.read", 1),
        new("tasks.by-state", "Production tasks by state", "Task rows grouped by Status; Rework kind counted separately.",
            "tasks", "cases.ProductionTasks (Status, Kind)", "current snapshot", "n/a", "terminal included with label", "tasks.read", 1),
        new("units.completed", "Completed restoration units", "Sum of line Quantity on cases Completed in the window.",
            "restoration units", "cases.Cases + cases.CaseLines (Quantity)", "case decision timestamp in window", "n/a", "unit counts never mixed with case/task counts", "cases.read", 1),
        new("ops.completed", "Completed operations", "ProductionOperation rows with Status=Done and CompletedAtUtc in the window.",
            "operations", "cases.ProductionOperations", "CompletedAtUtc in window", "n/a", "operations without CompletedAtUtc excluded (counted)", "tasks.read", 1),
        new("cycle.case-to-delivery", "Intake-to-delivery elapsed", "DeliveredAtUtc minus case CreatedAtUtc, calendar elapsed (never business days).",
            "days (elapsed)", "cases.Cases + dispatch.Shipments", "both timestamps required", "n/a", "missing timestamps excluded (counted); no working-hours invention", "cases.read + shipping.read", 1),
        new("inspections.total", "Inspections recorded", "QualityInspection rows in the window.",
            "inspections", "cases.QualityInspections (CreatedAtUtc)", "CreatedAtUtc in window", "n/a", "capped scans disclosed", "quality.read", 1),
        new("inspections.fail-rate", "Fail rate", "Failed inspections ÷ total inspections in the window.",
            "percent", "cases.QualityInspections (Verdict)", "CreatedAtUtc in window", "n/a", "n/a when denominator is 0; failed inspections ≠ defective products (one product may carry several)", "quality.read", 1),
        new("ncr.open", "Open nonconformances", "Nonconformance rows not in a terminal state (cap disclosed).",
            "nonconformances", "quality.Nonconformances (Status)", "current snapshot", "n/a", "closed history needs case scans (stated)", "quality.read", 1),
        new("stock.onhand", "On-hand stock", "Ledger sum per item/location; AvailableNet = OnHand − active reservations.",
            "declared units", "inventory.StockMovements + Reservations", "current snapshot", "n/a", "no hidden netting; in-transit posts immediately", "inventory.read", 1),
        new("material.consumed", "Recorded consumption", "Sum of Consume+Waste movement quantities in the window.",
            "declared units", "inventory.StockMovements (Type, CreatedAtUtc)", "CreatedAtUtc in window", "n/a", "unit-mixed sums labeled informational", "inventory.read", 1),
        new("invoices.by-status", "Invoices by status", "Invoice rows grouped by Status; cancelled shown, never silently dropped.",
            "invoices", "billing.Invoices (Status)", "current snapshot (+ IssuedAtUtc for aging)", "per-currency buckets, never converted", "forecast amounts labeled separately", "finance.read", 1),
        new("finance.outstanding", "Outstanding balance", "Sum(Total − paid) for Issued|PartiallyPaid invoices, per currency.",
            "currency units", "billing.Invoices + Payments", "current snapshot", "per-currency, never converted/mixed", "cancelled excluded; paid derived, never stored", "finance.read", 1),
        new("clinics.active-cases", "Active cases by clinic", "Non-closed cases per clinic; repeat ordering = clinics with >1 case in window.",
            "cases", "cases.Cases (ClinicId)", "window for repeat flag", "n/a", "volume is not satisfaction; no churn inference", "crm.read + cases.read", 1),
        new("supplier.received", "Received quantity by supplier", "Sum of matched receipt quantities per supplier.",
            "declared units", "procurement.PurchaseOrders + Receipts", "all history (caps disclosed)", "priced lines only for spend, per currency", "no performance ratings; no on-time claims without promised dates", "procurement.request", 1),
        new("branches.cases", "Cases by branch", "Non-closed cases per processing branch; NULL = legacy unassigned scope.",
            "cases", "cases.Cases (BranchId)", "current snapshot", "n/a", "raw counts not comparable across differently-sized branches (stated)", "cases.read", 1),
        new("data-quality.findings", "Data-quality findings", "Integrity-check hits by rule; observations, never repairs.",
            "findings", "governance + module tables (read-only scans)", "detection timestamp", "n/a", "checks are bounded scans (stated)", "users.read", 1),
    }.AsReadOnly();

    public static MetricDefinition? Find(string key) =>
        All.FirstOrDefault(m => m.Key == key);
}
