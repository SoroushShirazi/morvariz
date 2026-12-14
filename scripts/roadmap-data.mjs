// M06-roadmap data: 50 capability domains x 10 curated capabilities = 500 leaves.
// x 10 engineering slices = exactly 5000 distinct phases (verified by validate-roadmap).
// kind: core (full slice set) | ext (external credential/device/vendor blocks api+service+teste2e).
// every title below was individually curated from the product requirements + domain list;
// the generator composes the remaining fields deterministically from these + slice templates.

export const DOMAINS = [
{ id: 'D01', name: 'Platform foundation', caps: [
  ['solution-structure', 'core'], ['shared-contracts', 'core'], ['configuration', 'core'],
  ['environments', 'core'], ['di-composition', 'core'], ['error-handling', 'core'],
  ['api-conventions', 'core'], ['validation-conventions', 'core'], ['time-date', 'core'],
  ['identifier-generation', 'core']]},
{ id: 'D02', name: 'Organizations and tenancy', caps: [
  ['org-registration', 'core'], ['branches', 'core'], ['sub-scopes', 'core'],
  ['tenant-membership', 'core'], ['tenant-settings', 'core'], ['branch-overrides', 'core'],
  ['tenant-lifecycle', 'core'], ['cross-branch-assign', 'core'], ['central-admin', 'core'],
  ['data-isolation', 'core']]},
{ id: 'D03', name: 'Identity and authentication', caps: [
  ['registration', 'core'], ['sign-in', 'core'], ['sign-out', 'core'],
  ['session-lifecycle', 'core'], ['refresh-rotation', 'core'], ['password-reset', 'core'],
  ['email-verify', 'core'], ['lockout', 'core'], ['confirm-policy', 'core'], ['auth-audit', 'core']]},
{ id: 'D04', name: 'Authorization and policy', caps: [
  ['rbac-model', 'core'], ['permissions-catalog', 'core'], ['org-scopes', 'core'],
  ['branch-scopes', 'core'], ['sod', 'core'], ['delegation', 'core'],
  ['export-perms', 'core'], ['audit-perms', 'core'], ['perm-visibility', 'core'],
  ['perm-tests', 'core']]},
{ id: 'D05', name: 'Workforce and staff', caps: [
  ['staff-profiles', 'core'], ['skills', 'core'], ['qualifications', 'core'],
  ['availability', 'core'], ['teams', 'core'], ['workload-view', 'core'],
  ['delegation-rules', 'core'], ['training-records', 'core'], ['handoff', 'core'],
  ['absence', 'core']]},
{ id: 'D06', name: 'Clinics and customers', caps: [
  ['clinic-crud', 'core'], ['dentist-roster', 'core'], ['contacts-prefs', 'core'],
  ['branch-relations', 'core'], ['clinic-pricing-attach', 'core'], ['onboarding', 'core'],
  ['duplicate-detect', 'core'], ['account-notes', 'core'], ['comm-history', 'core'],
  ['deactivation-guard', 'core']]},
{ id: 'D09', name: 'Catalog and services', caps: [
  ['product-defs', 'core'], ['tech-requirements', 'core'], ['materials-defaults', 'core'],
  ['workflow-routes', 'core'], ['quality-plans', 'core'], ['pricing-rules', 'core'],
  ['lead-times', 'core'], ['asset-types', 'core'], ['customer-variants', 'core'],
  ['versioning', 'core']]},
{ id: 'D07', name: 'Case intake and prescriptions', caps: [
  ['case-ids', 'core'], ['prescription-capture', 'core'], ['intake-validation', 'core'],
  ['tooth-notation', 'core'], ['materials-shade', 'core'], ['due-dates', 'core'],
  ['attachments', 'core'], ['incomplete-flow', 'core'], ['duplicate-prevention', 'core'],
  ['revisions', 'core']]},
{ id: 'D08', name: 'Case lifecycle and workflow', caps: [
  ['state-model', 'core'], ['transitions', 'core'], ['preconditions', 'core'],
  ['assignments', 'core'], ['deadline-rules', 'core'], ['blocked-states', 'core'],
  ['rework-paths', 'core'], ['cancel-archive', 'core'], ['state-history', 'core'],
  ['concurrency', 'core']]},
{ id: 'D10', name: 'Digital asset management', caps: [
  ['upload-validation', 'core'], ['secure-storage', 'core'], ['metadata', 'core'],
  ['versions', 'core'], ['checksums', 'core'], ['case-links', 'core'],
  ['access-control', 'core'], ['retention', 'core'], ['processing-queue', 'core'],
  ['deletion', 'core']]},
{ id: 'D11', name: '3D asset inspection', caps: [
  ['model-loading', 'core'], ['orientation', 'core'], ['camera-presets', 'core'],
  ['metadata-view', 'core'], ['mesh-checks', 'core'], ['large-mesh-perf', 'core'],
  ['webgl-fallback', 'core'], ['comparison', 'core'], ['load-progress', 'core'],
  ['asset-access', 'core']]},
{ id: 'D12', name: 'CAD/CAM integration', caps: [
  ['vendor-catalog', 'core'], ['exocad-exchange', 'ext'], ['scanner-import', 'ext'],
  ['milling-export', 'ext'], ['print-export', 'ext'], ['exchange-errors', 'core'],
  ['credentials', 'core'], ['exchange-monitoring', 'core'], ['exchange-costs', 'core'],
  ['exchange-docs', 'core']]},
{ id: 'D13', name: 'AI-assisted intake', caps: [
  ['doc-extraction', 'ext'], ['missing-detect', 'core'], ['classification', 'ext'],
  ['metadata-extract', 'ext'], ['dup-detect', 'core'], ['inconsistency-detect', 'core'],
  ['categorization', 'ext'], ['confidence-report', 'core'], ['review-queue', 'core'],
  ['extraction-audit', 'core']]},
{ id: 'D14', name: 'Design coordination', caps: [
  ['design-requests', 'core'], ['design-assign', 'core'], ['design-status', 'core'],
  ['design-inputs', 'core'], ['design-revisions', 'core'], ['design-comments', 'core'],
  ['review-approval', 'core'], ['customer-feedback', 'core'], ['design-handoff', 'core'],
  ['design-history', 'core']]},
{ id: 'D15', name: 'Production planning', caps: [
  ['work-queues', 'core'], ['capacity-model', 'core'], ['priority-rules', 'core'],
  ['plan-assign', 'core'], ['plan-constraints', 'core'], ['bottlenecks', 'core'],
  ['calendars', 'core'], ['reschedule', 'core'], ['schedule-conflicts', 'core'],
  ['plan-exceptions', 'core']]},
{ id: 'D16', name: 'Work instructions and execution', caps: [
  ['task-view', 'core'], ['instruction-versioning', 'core'], ['task-inputs', 'core'],
  ['acknowledgement', 'core'], ['completion-records', 'core'], ['timestamps', 'core'],
  ['task-exceptions', 'core'], ['rework-request', 'core'], ['prod-notes', 'core'],
  ['stage-handoff', 'core']]},
{ id: 'D17', name: 'Equipment and machines', caps: [
  ['equipment-registry', 'core'], ['machine-status', 'ext'], ['maintenance', 'core'],
  ['calibration', 'core'], ['service-history', 'core'], ['consumables', 'core'],
  ['operator-authz', 'core'], ['device-monitoring', 'ext'], ['machine-config', 'core'],
  ['downtime', 'core']]},
{ id: 'D18', name: 'Milling and CAM', caps: [
  ['job-prep', 'core'], ['cam-files', 'ext'], ['material-blanks', 'core'],
  ['machine-eligibility', 'core'], ['cam-scheduling', 'core'], ['job-case-links', 'core'],
  ['mfg-status', 'core'], ['reconciliation', 'core'], ['scrap-recording', 'core'],
  ['mfg-traceability', 'core']]},
{ id: 'D19', name: 'Additive manufacturing', caps: [
  ['printer-registry', 'core'], ['print-materials', 'core'], ['print-job-prep', 'core'],
  ['slicer-exchange', 'ext'], ['batching', 'core'], ['build-scheduling', 'core'],
  ['resin-tracking', 'core'], ['printer-status', 'ext'], ['reprints', 'core'],
  ['postprocess-link', 'core']]},
{ id: 'D20', name: 'Post-processing and finishing', caps: [
  ['washing', 'core'], ['curing', 'core'], ['sintering', 'core'], ['heat-treat', 'core'],
  ['finish-polish', 'core'], ['assembly', 'core'], ['fin-instructions', 'core'],
  ['fin-completion', 'core'], ['fin-exceptions', 'core'], ['fin-traceability', 'core']]},
{ id: 'D21', name: 'Quality control', caps: [
  ['inspection-plans', 'core'], ['qc-criteria', 'core'], ['checklists', 'core'],
  ['measurements', 'core'], ['evidence-capture', 'core'], ['defect-class', 'core'],
  ['pass-fail', 'core'], ['reinspection', 'core'], ['qc-release', 'core'],
  ['qc-history', 'core']]},
{ id: 'D22', name: 'Nonconformances and remakes', caps: [
  ['nc-records', 'core'], ['nc-classification', 'core'], ['containment', 'core'],
  ['investigation', 'core'], ['corrective-actions', 'core'], ['remake-authz', 'core'],
  ['cost-impact', 'core'], ['responsibility', 'core'], ['nc-trends', 'core'],
  ['nc-closure', 'core']]},
{ id: 'D23', name: 'Material and lot traceability', caps: [
  ['material-specs', 'core'], ['lots', 'core'], ['expiry', 'core'], ['certificates', 'core'],
  ['receipt-issue', 'core'], ['reservations', 'core'], ['consumption', 'core'],
  ['waste-scrap', 'core'], ['lot-case-links', 'core'], ['trace-reports', 'core']]},
{ id: 'D24', name: 'Inventory operations', caps: [
  ['locations', 'core'], ['uom', 'core'], ['receipts', 'core'], ['issues', 'core'],
  ['transfers', 'core'], ['stock-reservations', 'core'], ['stock-counts', 'core'],
  ['thresholds', 'core'], ['adjustments', 'core'], ['movement-history', 'core']]},
{ id: 'D25', name: 'Procurement and suppliers', caps: [
  ['suppliers', 'core'], ['supplier-contacts', 'core'], ['supplier-catalogs', 'core'],
  ['purchase-requests', 'core'], ['purchase-orders', 'core'], ['po-approvals', 'core'],
  ['goods-receipt', 'core'], ['receipt-discrepancies', 'core'], ['supplier-performance', 'core'],
  ['purchase-history', 'core']]},
{ id: 'D26', name: 'Dispatch and delivery', caps: [
  ['ready-queues', 'core'], ['packaging', 'core'], ['dispatch-approvals', 'core'],
  ['shipment-ids', 'core'], ['grouping', 'core'], ['courier-exchange', 'ext'],
  ['tracking', 'ext'], ['dispatch-docs', 'core'], ['pod', 'core'], ['delivery-exceptions', 'core']]},
{ id: 'D27', name: 'Pricing and quotations', caps: [
  ['pricebooks', 'core'], ['customer-pricing', 'core'], ['cost-rules', 'core'],
  ['discounts', 'core'], ['quote-create', 'core'], ['quote-revise', 'core'],
  ['approval-thresholds', 'core'], ['quote-expiry', 'core'], ['quote-acceptance', 'core'],
  ['quote-traceability', 'core']]},
{ id: 'D28', name: 'Finance and payments', caps: [
  ['invoices', 'core'], ['credit-notes', 'core'], ['payments', 'core'],
  ['reconciliation', 'core'], ['balances', 'core'], ['statements', 'core'],
  ['adjustments', 'core'], ['periods', 'core'], ['finance-exports', 'core'],
  ['finance-audit', 'core']]},
{ id: 'D29', name: 'Costing and profitability', caps: [
  ['material-costs', 'core'], ['labor-costs', 'core'], ['machine-costs', 'core'],
  ['outsource-costs', 'core'], ['scrap-costs', 'core'], ['delivery-costs', 'core'],
  ['margins', 'core'], ['period-compare', 'core'], ['cost-estimates', 'core'],
  ['cost-reports', 'core']]},
{ id: 'D30', name: 'Customer and partner portal', caps: [
  ['portal-auth', 'core'], ['portal-submit', 'core'], ['portal-validation', 'core'],
  ['portal-uploads', 'core'], ['portal-status', 'core'], ['portal-files', 'core'],
  ['clarifications', 'core'], ['portal-approvals', 'core'], ['portal-invoices', 'core'],
  ['portal-preferences', 'core']]},
{ id: 'D31', name: 'Communication and notifications', caps: [
  ['inapp-notes', 'core'], ['email-channel', 'ext'], ['sms-channel', 'ext'],
  ['templates', 'core'], ['delivery-states', 'core'], ['retries', 'core'],
  ['notif-preferences', 'core'], ['notif-audit', 'core'], ['mentions', 'core'],
  ['tickets', 'core']]},
{ id: 'D32', name: 'Documents and records', caps: [
  ['controlled-docs', 'core'], ['doc-revisions', 'core'], ['doc-status', 'core'],
  ['doc-approvals', 'core'], ['doc-retention', 'core'], ['doc-access', 'core'],
  ['doc-generation', 'core'], ['doc-export', 'core'], ['doc-search', 'core'],
  ['doc-archival', 'core']]},
{ id: 'D33', name: 'Regulatory and quality records', caps: [
  ['procedures', 'core'], ['production-records', 'core'], ['trace-evidence', 'core'],
  ['nc-system-link', 'core'], ['supplier-quality', 'core'], ['change-control', 'core'],
  ['training-evidence', 'core'], ['complaints-link', 'core'], ['record-retention', 'core'],
  ['evidence-packs', 'core']]},
{ id: 'D34', name: 'Complaints and returns', caps: [
  ['complaint-intake', 'core'], ['complaint-class', 'core'], ['complaint-investigation', 'core'],
  ['complaint-trace', 'core'], ['complaint-corrective', 'core'], ['rework-decisions', 'core'],
  ['complaint-comms', 'core'], ['resolution', 'core'], ['escalation', 'core'],
  ['complaint-trends', 'core']]},
{ id: 'D35', name: 'Operational reporting', caps: [
  ['workload-report', 'core'], ['received-completed', 'core'], ['overdue-report', 'core'],
  ['bottleneck-report', 'core'], ['turnaround-report', 'core'], ['quality-report', 'core'],
  ['remake-report', 'core'], ['delivery-report', 'core'], ['revenue-report', 'core'],
  ['capacity-report', 'core']]},
{ id: 'D36', name: 'BI and analytics', caps: [
  ['trends', 'core'], ['period-compare', 'core'], ['forecasts', 'core'],
  ['capacity-projection', 'core'], ['bottleneck-analysis', 'core'], ['cost-trends', 'core'],
  ['supplier-analytics', 'core'], ['remake-patterns', 'core'], ['margin-analysis', 'core'],
  ['drilldown', 'core']]},
{ id: 'D37', name: 'Executive dashboard', caps: [
  ['exec-status', 'core'], ['pipeline-view', 'core'], ['volume-view', 'core'],
  ['deadline-view', 'core'], ['bottleneck-flags', 'core'], ['quality-alerts', 'core'],
  ['workload-view-dash', 'core'], ['finance-summary', 'core'], ['activity-feed', 'core'],
  ['exceptions-view', 'core']]},
{ id: 'D38', name: 'Automation and rules', caps: [
  ['triggers', 'core'], ['conditions', 'core'], ['auto-actions', 'core'],
  ['approval-gates', 'core'], ['schedules', 'core'], ['subscriptions', 'core'],
  ['assign-rules', 'core'], ['escalation-rules', 'core'], ['auto-retries', 'core'],
  ['execution-logs', 'core']]},
{ id: 'D39', name: 'Custom forms and low-code', caps: [
  ['custom-fields', 'core'], ['form-defs', 'core'], ['field-validation', 'core'],
  ['field-visibility', 'core'], ['field-perms', 'core'], ['form-templates', 'core'],
  ['form-versions', 'core'], ['form-migration', 'core'], ['form-publish', 'core'],
  ['form-audit', 'core']]},
{ id: 'D40', name: 'AI-assisted operations', caps: [
  ['ai-extraction', 'ext'], ['ai-classification', 'ext'], ['ai-search', 'ext'],
  ['ai-reporting', 'ext'], ['ai-recommendations', 'ext'], ['ai-forecasting', 'ext'],
  ['ai-summaries', 'ext'], ['ai-comms-draft', 'ext'], ['ai-analysis', 'ext'],
  ['ai-quality-checks', 'ext']]},
{ id: 'D41', name: 'Voice and conversational', caps: [
  ['speech-input', 'ext'], ['stt', 'ext'], ['intent-recognition', 'ext'], ['tts', 'ext'],
  ['voice-commands', 'ext'], ['voice-confirm', 'core'], ['voice-exec-guard', 'core'],
  ['voice-errors', 'core'], ['voice-a11y', 'core'], ['voice-audit', 'core']]},
{ id: 'D42', name: 'AI governance and evaluation', caps: [
  ['model-config', 'ext'], ['provider-abstraction', 'core'], ['prompt-versioning', 'core'],
  ['eval-sets', 'core'], ['confidence-thresholds', 'core'], ['output-validation', 'core'],
  ['human-correction', 'core'], ['cost-control', 'core'], ['model-monitoring', 'core'],
  ['model-rollback', 'core']]},
{ id: 'D43', name: 'Search and knowledge', caps: [
  ['cross-search', 'core'], ['perm-results', 'core'], ['case-search', 'core'],
  ['customer-search', 'core'], ['doc-search', 'core'], ['saved-filters', 'core'],
  ['suggestions', 'core'], ['kb-articles', 'core'], ['procedures-kb', 'core'],
  ['history-nav', 'core']]},
{ id: 'D44', name: 'External integrations', caps: [
  ['cad-connectors', 'ext'], ['file-transfer', 'ext'], ['scanner-devices', 'ext'],
  ['equipment-links', 'ext'], ['courier-links', 'ext'], ['email-provider', 'ext'],
  ['accounting-links', 'ext'], ['payment-links', 'ext'], ['identity-links', 'ext'],
  ['webhook-platform', 'core']]},
{ id: 'D45', name: 'API platform and DX', caps: [
  ['api-versioning', 'core'], ['api-scopes', 'core'], ['api-docs', 'core'],
  ['api-validation', 'core'], ['rate-limits', 'core'], ['client-registration', 'core'],
  ['webhook-registration', 'core'], ['event-retries', 'core'], ['api-deprecation', 'core'],
  ['api-diagnostics', 'core']]},
{ id: 'D46', name: 'Localization and regions', caps: [
  ['english-strings', 'core'], ['persian-strings', 'core'], ['rtl-ltr', 'core'],
  ['locale-formats', 'core'], ['timezones', 'core'], ['currency-tax', 'core'],
  ['translation-flow', 'core'], ['mixed-text', 'core'], ['locale-testing', 'core'],
  ['region-docs', 'core']]},
{ id: 'D47', name: 'UX system and design', caps: [
  ['color-tokens', 'core'], ['typography', 'core'], ['navigation-system', 'core'],
  ['form-system', 'core'], ['table-system', 'core'], ['chart-system', 'core'],
  ['dialog-system', 'core'], ['state-patterns', 'core'], ['motion-system', 'core'],
  ['a11y-components', 'core']]},
{ id: 'D48', name: 'Accessibility and devices', caps: [
  ['responsive-layouts', 'core'], ['keyboard-nav', 'core'], ['focus-management', 'core'],
  ['color-contrast', 'core'], ['screen-reader', 'core'], ['reduced-motion', 'core'],
  ['touch-targets', 'core'], ['upload-feedback', 'core'], ['accessible-dialogs', 'core'],
  ['offline-rules', 'core']]},
{ id: 'D49', name: 'Administration and ops', caps: [
  ['sys-config', 'core'], ['org-settings', 'core'], ['user-admin', 'core'],
  ['workflow-config', 'core'], ['catalog-config', 'core'], ['integration-settings', 'core'],
  ['notif-templates', 'core'], ['audit-search', 'core'], ['job-monitoring', 'core'],
  ['maintenance-mode', 'core']]},
{ id: 'D50', name: 'Security lifecycle and reliability', caps: [
  ['threat-model', 'core'], ['authz-verification', 'core'], ['secrets-management', 'core'],
  ['dependency-review', 'core'], ['data-protection', 'core'], ['security-audit-trails', 'core'],
  ['backup-restore', 'core'], ['migration-safety', 'core'], ['observability', 'core'],
  ['perf-load', 'core']]},
];

// Cross-domain prerequisites (earlier domains only — keeps the graph acyclic by construction).
export const PREREQS = {
  D02: ['D01'], D03: ['D01'], D04: ['D02', 'D03'], D05: ['D02'], D06: ['D02'],
  D07: ['D06', 'D09'], D08: ['D07'], D09: ['D02'], D10: ['D07'], D11: ['D10'],
  D12: ['D10'], D13: ['D07', 'D10'], D14: ['D07', 'D10'], D15: ['D08'],
  D16: ['D08', 'D15'], D17: ['D02'], D18: ['D14', 'D17'], D19: ['D14', 'D17'],
  D20: ['D18', 'D19'], D21: ['D08'], D22: ['D21'], D23: ['D09'], D24: ['D09'],
  D25: ['D02'], D26: ['D08'], D27: ['D09'], D28: ['D27'], D29: ['D23', 'D28'],
  D30: ['D03', 'D07'], D31: ['D02'], D32: ['D02'], D33: ['D21', 'D32'],
  D34: ['D22', 'D26'], D35: ['D08'], D36: ['D35'], D37: ['D35', 'D36'],
  D38: ['D08'], D39: ['D08'], D40: ['D13'], D41: ['D40'], D42: ['D40'],
  D43: ['D08'], D44: ['D10'], D45: ['D01'], D46: ['D01'], D47: ['D01'],
  D48: ['D47'], D49: ['D02'], D50: ['D01'],
};

// Epic per domain (5 domains each).
export const epicOf = (d) => 'E' + String(Math.ceil(parseInt(d.slice(1), 10) / 5)).padStart(2, '0');

export const EPICS = {
  E01: 'Platform, tenancy and access', E02: 'People, customers and cases',
  E03: 'Catalog, digital and design', E04: 'Production and equipment',
  E05: 'Quality, materials and supply', E06: 'Delivery, finance and portal',
  E07: 'Communication, records and reporting', E08: 'Automation, AI and search',
  E09: 'Integration, API and localization', E10: 'Experience, admin and assurance',
};
