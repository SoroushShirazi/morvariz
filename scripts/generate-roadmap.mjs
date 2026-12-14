// Generates exactly 5000 phase records (50 domains x 10 capabilities x 10 slices).
// Usage: node scripts/generate-roadmap.mjs   (writes docs/roadmap/*, exits non-zero on mismatch)
import fs from 'node:fs';
import path from 'node:path';
import { DOMAINS, PREREQS, EPICS, epicOf } from './roadmap-data.mjs';

const ROOT = path.resolve(import.meta.dirname, '..', 'docs', 'roadmap');

const SLICES = [
  { key: 'model', title: 'Domain model', effort: 'S', risk: 'Medium',
    scope: 'entities, value objects, invariants, state rules in DentalLab.Domain',
    out: 'No persistence, API, or UI in this slice',
    acceptance: 'Invariants hold under unit tests; arch tests keep layering clean',
    tests: 'Domain unit tests (invariants, transitions, guards)', verification: 'unit suite green + arch review' },
  { key: 'persist', title: 'Persistence', effort: 'S', risk: 'High',
    scope: 'EF configurations, tables, constraints, indexes, migration, tenant filters',
    out: 'No business logic; no data loss or reinterpretation of existing rows',
    acceptance: 'Migration applies cleanly forward and rolls back; constraints proven by tests',
    tests: 'Migration + constraint + concurrency integration tests', verification: 'migrate/rollback on Test DB + suite green' },
  { key: 'service', title: 'Application service', effort: 'M', risk: 'High',
    scope: 'Application service with validation, permissions, transactions, audit events',
    out: 'No HTTP or UI concerns; no cross-module DTC',
    acceptance: 'All business rules enforced with explicit error codes; single-UoW atomicity',
    tests: 'Service-level integration tests (allow/deny/validation/races)', verification: 'service suite green' },
  { key: 'api', title: 'API contract', effort: 'S', risk: 'Medium',
    scope: 'Minimal-API endpoints, DTOs, FluentValidation filters, problem+json errors, OpenAPI',
    out: 'No business logic in handlers; no contract breaks without versioning',
    acceptance: 'Contract matches frontend client; 401/403/404-blind/409/422 proven over HTTP',
    tests: 'WAF contract + authorization tests', verification: 'WAF suite green' },
  { key: 'authz', title: 'Authorization matrix', effort: 'S', risk: 'High',
    scope: 'Perm strings, policies, tenant/branch scoping, SoD guards, negative tests',
    out: 'No frontend-only permission checks; no cross-tenant leakage',
    acceptance: 'Allow/deny matrix green for owner/admin/member/anonymous/cross-org',
    tests: 'Authorization + tenant-isolation tests', verification: 'matrix suite green' },
  { key: 'ui', title: 'User interface', effort: 'M', risk: 'Medium',
    scope: 'Routes, screens, forms, tables, loading/empty/error states, RTL, responsive',
    out: 'No fake data; unavailable capabilities show honest planned states',
    acceptance: 'Real API round-trips in Chrome; responsive matrix + RTL/LTR pass',
    tests: 'Playwright E2E (desktop + mobile projects)', verification: 'E2E green + reviewed screenshots' },
  { key: 'audit', title: 'Audit trail', effort: 'S', risk: 'Medium',
    scope: 'Same-UoW audit events, relay delivery, scoped reads, retention notes',
    out: 'No silent business mutations; no PII in action payloads beyond need',
    acceptance: 'Trail test covers the capability actions with actor + reason',
    tests: 'Audit-trail integration test via relay dispatch', verification: 'trail assertions green' },
  { key: 'testbe', title: 'Backend verification', effort: 'S', risk: 'Low',
    scope: 'Validation matrix, pagination/filter coverage, concurrency + idempotency probes',
    out: 'No weakened assertions; no test-only backdoors',
    acceptance: 'Edge cases (duplicates, races, invalid refs) covered and green',
    tests: 'Extended xUnit service + WAF tests', verification: 'full backend suite green' },
  { key: 'teste2e', title: 'End-to-end verification', effort: 'S', risk: 'Low',
    scope: 'Full journey in Chrome against Test DB: seed, act, assert persisted state',
    out: 'No mocked auth or fixtures presented as production data',
    acceptance: 'Journey green on mobile + desktop projects with zero pageerrors',
    tests: 'Playwright journey spec + screenshots', verification: 'E2E green + evidence reviewed' },
  { key: 'docsops', title: 'Docs and operability', effort: 'XS', risk: 'Low',
    scope: 'Requirements trace, KPI/definition notes, runbook lines, telemetry checks',
    out: 'No stale claims; docs updated in the same change',
    acceptance: 'Acceptance matrix + milestone status + DESIGN-SYSTEM updated and consistent',
    tests: 'Doc review checklist', verification: 'reviewer sign-off in PR' },
];

const VERIFIED = {
  D01: 'M03 foundation suite (outbox/jobs/filestore/health/config)',
  D02: 'M04 org/branch/membership suites + E2E workspace flows',
  D03: 'M04 identity suites + E2E auth flows incl. server-side logout proof',
  D04: 'M04 perm-policy + SoD + cross-org suites',
  D06: 'M05 CRM suites + E2E crm journey',
  D09: 'M05 catalog/pricing suites + E2E basis assertions',
};

// Capability-scoped completions inside otherwise open domains. Only the listed
// capabilities (and, where given, slices) are VERIFIED; siblings stay PLANNED so a
// shipped slice never drags unbuilt work (e.g. D07 attachments, D45 non-API slices)
// into a false complete state.
const VERIFIED_CAPS = {
  D07: {
    caps: ['case-ids', 'prescription-capture', 'intake-validation', 'tooth-notation',
      'materials-shade', 'due-dates', 'duplicate-prevention', 'revisions', 'incomplete-flow',
      'attachments'],
    evidence: 'M06 case suites (M06CaseTests + M06ApiTests) + M07 asset suites + E2E cases/files journeys',
  },
  D10: {
    caps: ['upload-validation', 'secure-storage', 'metadata', 'checksums', 'case-links',
      'access-control', 'deletion'],
    evidence: 'M07 suite (M07AssetTests) + files.spec.ts: real bytes, sniffing, sha256, tenant isolation',
  },
  D45: {
    caps: ['rate-limits'],
    slices: ['api', 'testbe', 'docsops'],
    evidence: 'RateLimitTests 429 proof vs shipped defaults + live burst check + runbook notes',
  },
};

const capEvidence = (domainId, cap, sliceKey) => {
  if (Object.hasOwn(VERIFIED, domainId)) return VERIFIED[domainId];
  const entry = VERIFIED_CAPS[domainId];
  if (!entry || !entry.caps.includes(cap)) return null;
  if (entry.slices && !entry.slices.includes(sliceKey)) return null;
  return entry.evidence;
};

const EXT_REASON = {
  D12: 'vendor CAD/scanner license + API credentials unavailable',
  D13: 'model provider + evaluation dataset unavailable',
  D17: 'device connectivity unavailable in this environment',
  D18: 'machine/CAM vendor interface unavailable',
  D19: 'slicer/printer vendor API unavailable',
  D26: 'carrier provider credentials unavailable',
  D28: 'payment gateway credentials unavailable',
  D31: 'email/SMS provider credentials unavailable',
  D40: 'model provider + evaluation dataset unavailable',
  D41: 'speech provider unavailable',
  D42: 'model provider unavailable',
  D44: 'vendor credentials unavailable',
};

const BLOCKED_SLICES = new Set(['service', 'api', 'teste2e']);

const FIELDS = ['id', 'epic', 'domain', 'title', 'problem', 'objective', 'outcome',
  'evidence_current_state', 'dependencies', 'preconditions', 'scope', 'out_of_scope',
  'frontend', 'backend', 'persistence', 'api_contract', 'authz', 'validation',
  'integrations', 'tests', 'acceptance', 'verification', 'failure_rollback',
  'docs', 'deliverables', 'risk', 'effort', 'status', 'evidence_completion'];

let n = 0;
const phases = [];
const lastOfDomain = {};
for (const domain of DOMAINS) {
  for (const [cap, kind] of domain.caps) {
    const chain = [];
    for (const slice of SLICES) {
      n += 1;
      const id = 'P' + String(n).padStart(4, '0');
      const title = `[${slice.title}] ${cap} (${domain.id} ${domain.name})`;
      const deps = [];
      if (n > 1 && (chain.length > 0 || domain.caps.findIndex((c) => c[0] === cap) > 0)) {
        deps.push('P' + String(n - 1).padStart(4, '0'));
      } else if (n > 1) {
        for (const pre of (PREREQS[domain.id] ?? [])) deps.push(lastOfDomain[pre]);
      }
      const domainEvidence = Object.hasOwn(VERIFIED, domain.id) ? VERIFIED[domain.id] : null;
      const capEv = capEvidence(domain.id, cap, slice.key);
      const isVerified = domainEvidence !== null || capEv !== null;
      const evidence = domainEvidence ?? capEv;
      const isBlocked = kind === 'ext' && BLOCKED_SLICES.has(slice.key);
      const status = isVerified ? 'VERIFIED' : isBlocked ? 'BLOCKED' : 'PLANNED';
      const preconditions = deps.length === 0
        ? 'Repository builds cleanly (dotnet build 0/0)'
        : `Phases ${deps.join(', ')} VERIFIED`;
      const frontend = slice.key === 'ui' || slice.key === 'teste2e'
        ? `React route + components for ${cap}; RTL + responsive + reduced-motion`
        : 'N/A — no UI in this slice (backend/domain work only)';
      const backend = ['service', 'api', 'authz', 'testbe'].includes(slice.key)
        ? `Application service + endpoint wiring for ${cap} in the existing modular monolith`
        : slice.key === 'model' ? `Domain modeling only; services arrive in later slices` : 'N/A — no backend change in this slice';
      const persistence = slice.key === 'persist'
        ? `EF configuration + migration for ${cap}; constraints, indexes, tenant filter, no data loss`
        : 'N/A — no schema change in this slice';
      const api_contract = slice.key === 'api'
        ? `Versioned routes + DTOs + problem+json for ${cap}; frontend client aligned`
        : 'N/A — no contract change in this slice';
      const authz = slice.key === 'authz'
        ? `perm strings + tenant/branch scoping + negative tests for ${cap}`
        : slice.key === 'service' || slice.key === 'api'
          ? `Enforce existing perm model; no frontend-only checks for ${cap}`
          : 'N/A — no authorization surface in this slice';
      const integrations = kind === 'ext'
        ? `External dependency for ${cap}: ${(EXT_REASON[domain.id] ?? 'vendor/provider unavailable')} — adapter behind an honest unavailable state`
        : 'N/A — no external integration in this slice';
      phases.push({
        id, epic: epicOf(domain.id), domain: domain.id, title,
        problem: `${domain.name} cannot operate ${cap} reliably today: no verified end-to-end path exists for this slice.`,
        objective: `Deliver the ${slice.title.toLowerCase()} slice of ${cap} for ${domain.name} to a verifiable done state.`,
        outcome: `Operators obtain a working, tested ${slice.title.toLowerCase()} for ${cap}; nothing fabricated, nothing silently skipped.`,
        evidence_current_state: isVerified
          ? `Implemented and green in this repository (${evidence}).`
          : `Not implemented: requirements-catalog + roadmap reference only; no endpoints/entities/UI for ${cap}.`,
        dependencies: deps, preconditions,
        scope: slice.scope + ` — capability: ${cap}`,
        out_of_scope: slice.out,
        frontend, backend, persistence, api_contract, authz,
        validation: `FluentValidation + service guards for ${cap}; safe generic client errors, diagnostic server logs`,
        integrations,
        tests: slice.tests,
        acceptance: slice.acceptance + ` — capability: ${cap}`,
        verification: slice.verification,
        failure_rollback: slice.key === 'persist'
          ? 'Migration rolls back cleanly; tested down-path before merge'
          : 'N/A — additive change behind existing contracts; revert the commit on failure',
        docs: 'Acceptance matrix + milestone status + runbook notes updated in the same change',
        deliverables: `Code + tests + docs for the ${slice.title.toLowerCase()} slice of ${cap}`,
        risk: slice.risk, effort: slice.effort, status,
        evidence_completion: isVerified ? evidence : isBlocked
          ? `Blocked: ${(EXT_REASON[domain.id] ?? 'external dependency unavailable')}.`
          : 'N/A — not yet implemented',
      });
      chain.push(id);
    }
    void chain;
  }
  lastOfDomain[domain.id] = 'P' + String(n).padStart(4, '0');
}

if (n !== 5000) {
  console.error(`FATAL: generated ${n} phases, expected exactly 5000`);
  process.exit(1);
}

// Preserve the hand-written journal BEFORE rmSync wipes the tree: regeneration must
// never silently drop implementation history.
let checkpointJournal = '';
try {
  const existing = fs.readFileSync(path.join(ROOT, 'EXECUTION_CHECKPOINT.md'), 'utf8');
  const marker = 'in dependency order.';
  const at = existing.indexOf(marker);
  if (at >= 0) checkpointJournal = existing.slice(at + marker.length);
} catch { /* first generation: no journal yet */ }

fs.rmSync(ROOT, { recursive: true, force: true });
fs.mkdirSync(path.join(ROOT, 'epics'), { recursive: true });
const indexLines = phases.map((p) => JSON.stringify(p));
fs.writeFileSync(path.join(ROOT, 'PHASE_INDEX.jsonl'), indexLines.join('\n') + '\n');

const byEpic = new Map();
for (const p of phases) {
  if (!byEpic.has(p.epic)) byEpic.set(p.epic, []);
  byEpic.get(p.epic).push(p);
}
for (const [epic, list] of [...byEpic.entries()].sort()) {
  const { EPICS: names } = await import('./roadmap-data.mjs');
  const head = `# ${epic} — ${names[epic]} (${list.length} phases)\n\nFull 29-field records live in \`../PHASE_INDEX.jsonl\`; this file is the readable index.\n\n| ID | Title | Status | Dependencies | Acceptance |\n|---|---|---|---|---|\n`;
  const rows = list.map((p) =>
    `| ${p.id} | ${p.title} | ${p.status} | ${p.dependencies.join(', ') || '—'} | ${p.acceptance} |`).join('\n');
  fs.writeFileSync(path.join(ROOT, 'epics', `${epic}.md`), head + rows + '\n');
}

const counts = {};
for (const p of phases) counts[p.status] = (counts[p.status] ?? 0) + 1;
fs.writeFileSync(path.join(ROOT, 'PHASE_STATUS.md'),
  `# Phase status ledger (generated)\n\nTotal: ${phases.length}\n\n` +
  Object.entries(counts).map(([s, c]) => `- ${s}: ${c}`).join('\n') +
  `\n\nVERIFIED evidence strings are embedded per record (\`evidence_completion\`).\n`);

const depLines = phases.filter((p) => p.dependencies.length > 0)
  .map((p) => `${p.id} <- ${p.dependencies.join(', ')}`);
fs.writeFileSync(path.join(ROOT, 'PHASE_DEPENDENCIES.md'),
  `# Dependency graph (generated)\n\nRules: sequential chain inside each capability; first phase of a capability chains from the previous capability; first phase of a domain chains from the last phase of each prereq domain (${Object.keys(PREREQS).length} domains declare prereqs; D01 is the root). Acyclic by construction (every edge points to a lower ID) and machine-checked by validate-roadmap.\n\nTotal edges: ${depLines.length}\n\nFull edge list ships in PHASE_INDEX.jsonl (\`dependencies\`). First 20 edges:\n\n` +
  depLines.slice(0, 20).map((l) => `- ${l}`).join('\n') + '\n');

const checkpointHead =
  `# Execution checkpoint (generated)\n\n- Generated records: ${phases.length} (P0001–P5000)\n- VERIFIED: ${counts.VERIFIED ?? 0} (domains D01–D04, D06, D09 + D07 case/attachment capabilities, D10 7/10 asset capabilities, D45 rate-limit API slices — with embedded evidence)\n- BLOCKED: ${counts.BLOCKED ?? 0} (external credential/device/vendor gates with reasons)\n- PLANNED: ${counts.PLANNED ?? 0}\n- Next: run \`node scripts/validate-roadmap.mjs\`; then implement lowest-ID READY/PLANNED phases in dependency order.\n`;
fs.writeFileSync(path.join(ROOT, 'EXECUTION_CHECKPOINT.md'), checkpointHead + checkpointJournal);

console.log(`OK: 5000 phases written to ${ROOT}`);
console.log('Status:', JSON.stringify(counts));
