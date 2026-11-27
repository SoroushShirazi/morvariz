// Validates docs/roadmap/PHASE_INDEX.jsonl + epic files.
// Usage: node scripts/validate-roadmap.mjs  (exit 0 = valid, 1 = violations listed)
import fs from 'node:fs';
import path from 'node:path';

const ROOT = path.resolve(import.meta.dirname, '..', 'docs', 'roadmap');
const errors = [];
const fail = (m) => errors.push(m);

const FIELDS = ['id', 'epic', 'domain', 'title', 'problem', 'objective', 'outcome',
  'evidence_current_state', 'dependencies', 'preconditions', 'scope', 'out_of_scope',
  'frontend', 'backend', 'persistence', 'api_contract', 'authz', 'validation',
  'integrations', 'tests', 'acceptance', 'verification', 'failure_rollback',
  'docs', 'deliverables', 'risk', 'effort', 'status', 'evidence_completion'];

let lines = [];
try {
  lines = fs.readFileSync(path.join(ROOT, 'PHASE_INDEX.jsonl'), 'utf8').trim().split('\n');
} catch {
  fail('PHASE_INDEX.jsonl missing — run generate-roadmap first');
}
if (lines.length !== 5000) fail(`record count = ${lines.length}, expected 5000`);

const phases = [];
const seen = new Set();
lines.forEach((line, i) => {
  let p;
  try {
    p = JSON.parse(line);
  } catch {
    fail(`line ${i + 1}: invalid JSON`); return;
  }
  phases.push(p);
  const want = 'P' + String(i + 1).padStart(4, '0');
  if (p.id !== want) fail(`line ${i + 1}: id ${p.id} breaks sequence (want ${want})`);
  if (seen.has(p.id)) fail(`duplicate id ${p.id}`);
  seen.add(p.id);
  for (const f of FIELDS) {
    if (!(f in p)) fail(`${p.id}: missing field ${f}`);
    else if (typeof p[f] !== 'string' && !Array.isArray(p[f])) fail(`${p.id}: field ${f} has wrong type`);
    else if (typeof p[f] === 'string' && p[f].trim() === '') fail(`${p.id}: field ${f} is empty`);
  }
  if (typeof p.title !== 'string' || p.title.length < 12) fail(`${p.id}: title too short/generic`);
  if (!/^E(0[1-9]|10)$/.test(p.epic ?? '')) fail(`${p.id}: bad epic ${p.epic}`);
  if (!/^D(0[1-9]|[1-4][0-9]|50)$/.test(p.domain ?? '')) fail(`${p.id}: bad domain ${p.domain}`);
  if (!['DISCOVERED', 'PLANNED', 'READY', 'IN_PROGRESS', 'BLOCKED', 'IMPLEMENTED', 'TESTED', 'VERIFIED', 'DEFERRED', 'NOT_APPLICABLE'].includes(p.status)) fail(`${p.id}: bad status ${p.status}`);
  if (p.status === 'VERIFIED' && (p.evidence_completion === 'N/A — not yet implemented' || !p.evidence_completion)) fail(`${p.id}: VERIFIED without evidence`);
  if (!Array.isArray(p.dependencies)) fail(`${p.id}: dependencies not an array`);
});

// Titles unique (no disguised duplicates).
const titles = new Set(phases.map((p) => p.title));
if (titles.size !== phases.length) fail(`duplicate titles: ${phases.length - titles.size}`);

// Dependencies reference valid IDs, never self, always lower (acyclic by construction).
const ids = new Set(phases.map((p) => p.id));
for (const p of phases) {
  for (const d of p.dependencies ?? []) {
    if (!ids.has(d)) fail(`${p.id}: unknown dependency ${d}`);
    if (d === p.id) fail(`${p.id}: self-dependency`);
    if (d > p.id) fail(`${p.id}: forward dependency ${d} (must point backwards)`);
  }
}

// Kahn topological check (redundant given backward-only edges, but explicit per spec).
{
  const indeg = new Map(phases.map((p) => [p.id, 0]));
  const adj = new Map(phases.map((p) => [p.id, []]));
  for (const p of phases) for (const d of p.dependencies) { adj.get(d).push(p.id); indeg.set(p.id, indeg.get(p.id) + 1); }
  const queue = [...indeg.entries()].filter(([, v]) => v === 0).map(([k]) => k);
  let done = 0;
  while (queue.length > 0) {
    const cur = queue.pop(); done += 1;
    for (const nxt of adj.get(cur)) { indeg.set(nxt, indeg.get(nxt) - 1); if (indeg.get(nxt) === 0) queue.push(nxt); }
  }
  if (done !== phases.length) fail(`dependency cycle detected (${done}/${phases.length} resolvable)`);
}

// Coverage: 50 domains x 10 capabilities (parsed from titles), 10 epics.
{
  const domCaps = new Map();
  for (const p of phases) {
    const m = /^\[(.+?)\] (.+?) \((D\d+) /.exec(p.title);
    if (!m) { fail(`${p.id}: title does not match [slice] cap (domain) pattern`); continue; }
    const key = `${m[3]}|${m[2]}`;
    if (!domCaps.has(m[3])) domCaps.set(m[3], new Set());
    domCaps.get(m[3]).add(key);
  }
  if (domCaps.size !== 50) fail(`domains covered = ${domCaps.size}, want 50`);
  for (const [d, set] of domCaps) if (set.size !== 10) fail(`domain ${d} has ${set.size} capabilities, want 10`);
  const epics = new Set(phases.map((p) => p.epic));
  if (epics.size !== 10) fail(`epics = ${epics.size}, want 10`);
}

// Epic files agree with the manifest.
{
  const dir = path.join(ROOT, 'epics');
  let files = [];
  try {
    files = fs.readdirSync(dir).filter((f) => f.endsWith('.md'));
  } catch { fail('epics/ directory missing'); }
  if (files.length !== 10) fail(`epic files = ${files.length}, want 10`);
  let rows = 0;
  for (const f of files) {
    const text = fs.readFileSync(path.join(dir, f), 'utf8');
    rows += text.split('\n').filter((l) => l.startsWith('| P')).length;
  }
  if (rows !== 5000) fail(`epic table rows = ${rows}, want 5000`);
}

if (errors.length > 0) {
  console.error(`INVALID: ${errors.length} violation(s)`);
  for (const e of errors.slice(0, 40)) console.error(' - ' + e);
  process.exit(1);
}
console.log('VALID: 5000 phases, sequence + fields + titles + deps(acyclic) + coverage + epic files all check out.');
