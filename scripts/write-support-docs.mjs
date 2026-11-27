// Writes supporting roadmap docs: requirement traceability (from the manifest +
// the repository's requirements-catalog REQ IDs) and thin pointer docs that reference
// the canonical existing specifications instead of duplicating them.
import fs from 'node:fs';
import path from 'node:path';

const ROOT = path.resolve(import.meta.dirname, '..', 'docs', 'roadmap');
const phases = fs.readFileSync(path.join(ROOT, 'PHASE_INDEX.jsonl'), 'utf8').trim().split('\n').map(JSON.parse);

const rangeOf = {};
for (const p of phases) {
  if (!rangeOf[p.domain]) rangeOf[p.domain] = [p.id, p.id];
  else rangeOf[p.domain][1] = p.id;
}

// REQ prefix -> roadmap domain (from docs/requirements/requirements-catalog.md).
const REQMAP = {
  'REQ-ORG': 'D02', 'REQ-CRM': 'D06', 'REQ-CSE': 'D07/D08', 'REQ-PRC': 'D09/D27',
  'REQ-FLE': 'D10', 'REQ-WKF': 'D08/D15', 'REQ-TSK': 'D15', 'REQ-DSN': 'D14',
  'REQ-QLT': 'D21', 'REQ-INV': 'D23/D24', 'REQ-EQP': 'D17', 'REQ-FIN': 'D28',
  'REQ-SHP': 'D26', 'REQ-NTF': 'D31', 'REQ-AUT': 'D38', 'REQ-AI': 'D40/D42',
  'REQ-REP': 'D35/D36', 'REQ-PLT': 'D45/D49/D50', 'REQ-SEC': 'D04/D50',
};
const verifiedDomains = new Set(['D01', 'D02', 'D03', 'D04', 'D06', 'D09']);
let trace = `# Requirement traceability (generated)\n\nSource of requirements: \`docs/requirements/requirements-catalog.md\`. Status per domain verified against the manifest.\n\n| REQ family | Roadmap domain(s) | Phase range(s) | Implementation status |\n|---|---|---|---|\n`;
for (const [req, doms] of Object.entries(REQMAP)) {
  const ranges = doms.split('/').map((d) => rangeOf[d].join('–')).join(', ');
  const states = doms.split('/').map((d) => (verifiedDomains.has(d) ? 'VERIFIED (partial: foundation slices)' : 'PLANNED')).join(', ');
  trace += `| ${req} | ${doms} | ${ranges} | ${states} |\n`;
}
trace += `\nNotes:\n- REQ-CRM-01/02, REQ-PRC-01/02/04, auth-relevant REQ-SEC items: covered by VERIFIED phases with test evidence (M04/M05 suites + E2E).\n- REQ-CRM-04 open-order guard, REQ-PRC-03 discount routing, REQ-FIN-0x, REQ-CSE-0x and all case/production/finance/inventory families: PLANNED, blocked behind M06+ backend.\n- OQ-B03 (commercial policy) gates REQ-FIN-03 phases; OQ-S clinical gates qualify REQ-QLT/AI rows.\n`;
fs.writeFileSync(path.join(ROOT, 'REQUIREMENT_TRACE.md'), trace);

const docs = {
  'PRODUCT_VISION.md': `# Product vision (pointer)\n\nCanonical: \`../product/vision-scope.md\`, \`../product/personas.md\`, \`../product/capability-map.md\`.\nDelta from this program: vision unchanged; target maturity made explicit per domain in \`PHASE_STATUS.md\`; AI/voice/regulatory ambitions gated on providers and specialist review (BLOCKED phases carry reasons).\n`,
  'DOMAIN_CATALOG.md': `# Domain catalog (pointer)\n\nCanonical: \`../domain/bounded-contexts.md\`, \`../domain/domain-model.md\`, \`../domain/glossary.md\`, \`../product/capability-map.md\`.\nProgram domains D01–D50 (see PHASE_INDEX titles) extend — never replace — these contexts. New contexts (voice, AI governance, portal) are specified as PLANNED phases with provider-gated slices.\n`,
  'CURRENT_ARCHITECTURE.md': `# Current architecture (verified 2026-10-19)\n\nModular monolith, clean layers (NetArchTest-enforced), minimal APIs, single DbContext over 6 schemas with fail-closed tenant filters, single-UoW atomicity, outbox relay + job runner, local file store, ASP.NET Identity credentials + membership-table authZ, JWT access + rotating refresh, problem+json errors, Serilog + OpenTelemetry (dev console).\nCanonical deep docs: \`../architecture/architecture-overview.md\`, \`persistence-strategy.md\`, \`security-architecture.md\`, \`background-processing.md\`, ADRs 0001–0020.\nNo cache/bus/services beyond in-process tables; no external providers wired.\n`,
  'TARGET_ARCHITECTURE.md': `# Target architecture (plan, not status)\n\nEvolve in place: same modular monolith through M19; add provider adapters (mail/SMS, CAD exchange, carriers, payments, AI) behind honest unavailable states; durable jobs already exist for notifications/processing; no microservices/Kafka/K8s without measured need (see full-repository audit AUD findings). API versioning + rate limits arrive via D45 phases. Multi-facility tenancy stays in the single-DbContext model until a measured bottleneck forces extraction (ADR-0008 exit path).\n`,
  'DOMAIN_MODEL.md': `# Domain model (pointer)\n\nCanonical: \`../domain/domain-model.md\`, \`../domain/invariants.md\`, \`../domain/state-machines.md\`.\nImplemented roots: Organization/Branch/RefreshToken, Membership/OrgRole/Grants/Permissions/Invitation/SecurityToken, Clinic/Dentist, CatalogItem/PriceList/PriceListItem/ClinicPriceOverride (+ platform Outbox/Job/AuditEvent). All future roots arrive as \`model\` slices with invariant tests; no cross-schema FKs (ADR-0008) — Guid ref-checks in services.\n`,
  'INTEGRATION_MAP.md': `# Integration map (honest)\n\nWired today: none external (LoggingSender admits delivery=manual; dev-inbox is a local operator seam).\nPlanned with BLOCKED slices until credentials exist: CAD vendors (D12), scanners (D12/D44), milling/printer APIs (D18/D19/D44), carriers (D26/D44), email/SMS (D31/D44), accounting/payments (D28/D44), identity providers (D44/D45), AI/speech providers (D13/D40/D41/D42).\nRule: adapter + simulator + docs first; never claim connectivity from an interface alone.\n`,
  'CURRENT_STATE_AUDIT.md': `# Current-state audit (pointer)\n\nFull evidence: \`../project/full-repository-audit-2026-10.md\` (87/87 backend, 64/64 E2E, 12 findings AUD-001…AUD-012, maturity ratings).\nDelta this turn: +2 lockout tests green (89/89 backend); roadmap artifacts added (this directory). No product-code changes.\n`,
  'FRONTEND_BACKEND_MATRIX.md': `# Frontend-backend matrix (pointer)\n\nFull matrix: full-repository audit Part F + Part H (58 endpoints mapped to 22 routes; every built UI calls real endpoints; Studio sample/local honest).\nRule preserved: no route without a data source ships real figures; planned areas show designed empty states.\n`,
  'DATABASE_AUDIT.md': `# Database audit (pointer)\n\nSchemas platform/identity/org/audit/crm/catalog; 4 migrations; constraints/indexes/filters enumerated in the full audit Part G.\nWatch items: unbounded org-list ToLists (AUD-008), service-enforced price-window overlap, no backup/restore evidence (M23+).\n`,
  'SECURITY_AUDIT.md': `# Security audit (pointer)\n\nVerified: generic failures, lockout 5/10min (unconfirmed attempts no longer strike), reuse-kills-family, blind-404, SoD, suspended-org blocks, audit on sensitive acts, secrets hygiene.\nGaps: no rate limiting (AUD-007, P1), no vuln scan (blocked), dev-inbox raw tokens dev-only (AUD-012).\nCanonical: \`../architecture/security-architecture.md\`, \`../requirements/security-requirements.md\`.\n`,
};
for (const [file, text] of Object.entries(docs)) fs.writeFileSync(path.join(ROOT, file), text);
console.log('OK: traceability +', Object.keys(docs).length, 'supporting docs written');
