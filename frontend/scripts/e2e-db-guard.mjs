#!/usr/bin/env node
/**
 * E2E DATABASE GUARD — FAIL CLOSED.
 *
 * The Playwright suite seeds real accounts/orgs through the real API, so it must
 * only ever run against the dedicated isolated E2E database. This guard refuses
 * the run unless BOTH are true:
 *
 *   1. E2E_DB_NAME is set and follows the convention
 *      ^DentalLabOs_Test_E2E(_|$)   (case-insensitive), e.g.
 *      DentalLabOs_Test_E2E or DentalLabOs_Test_E2E_<runner-tag>;
 *   2. the database the API process is ACTUALLY connected to equals it.
 *
 * How the actual database is verified (read-only, no schema/DB changes):
 *   - GET /api/v1/info must identify DentalLab.Api in the Development
 *     environment (the suite's confirmation flow depends on the dev-inbox, so
 *     any other environment could never seed successfully — and a production
 *     host must never be targeted by tests);
 *   - if /api/v1/info ever grows a read-only `database` (or `databaseName`)
 *     field, that value is used as the API's self-report;
 *   - today /api/v1/info reports no database, so the guard asks SQL Server
 *     itself which database the API process has open:
 *       GET /health/ready  -> makes EF Core open a pooled connection;
 *       <listening PID>    -> resolved from the API port (netstat/lsof);
 *       SELECT DISTINCT DB_NAME(database_id)
 *         FROM sys.dm_exec_sessions
 *         WHERE host_process_id = <api pid>   -> the API's real DB name.
 *     This is metadata-only. It never creates, drops, alters, or writes to any
 *     database. It requires sqlcmd + VIEW SERVER STATE on a local SQL Server
 *     (the documented local setup); if that observation is impossible the guard
 *     refuses — it never falls back to trusting E2E_DB_NAME alone.
 *
 * Why observe instead of extending /api/v1/info here: this change is scoped to
 * test infrastructure and must not alter the production API surface. The guard
 * already accepts a future read-only info field and additionally cross-checks it
 * against the observed SQL session whenever both are available, so no production
 * behaviour is weakened either way.
 *
 * Usage:
 *   # one-off check (from frontend/)
 *   $env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'
 *   $env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
 *   node scripts/e2e-db-guard.mjs
 *
 *   # suite gate: playwright.config.ts wires this file as globalSetup
 *   npx playwright test --project=desktop-1280
 *
 * Optional overrides:
 *   E2E_DB_SERVER   SQL Server host used only for the read-only observation
 *                   (default: localhost, Windows authentication via sqlcmd -E).
 *   E2E_SQLCMD      Path to sqlcmd if it is not on PATH.
 */

import { execFile } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';

const execFileAsync = promisify(execFile);

export const E2E_DB_NAME_ENV = 'E2E_DB_NAME';
/** Required convention, exactly as documented in helpers.ts. */
export const E2E_DB_NAME_PATTERN = /^DentalLabOs_Test_E2E(_|$)/i;
/**
 * Stricter character set for the whole name. The documented pattern allows any
 * suffix after `_`; a tag containing quotes/brackets/semicolons must never
 * reach SQL tooling, so the guard rejects it instead of trusting later code.
 */
export const E2E_DB_NAME_SAFE = /^DentalLabOs_Test_E2E(?:_[A-Za-z0-9_-]{1,64})?$/i;
export const E2E_DB_NAME_EXAMPLE = 'DentalLabOs_Test_E2E';
export const DEFAULT_API_BASE_URL = 'http://127.0.0.1:5199/api/v1';

const LOOPBACK_HOSTS = new Set(['127.0.0.1', 'localhost', '::1', '[::1]']);

export class E2eDatabaseGuardError extends Error {
  constructor(message) {
    super(message);
    this.name = 'E2eDatabaseGuardError';
  }
}

const FIX_STEPS = [
  '  # from the repo root (creates the dedicated DB only if missing, then migrates it)',
  '  powershell -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1',
  '',
  '  # start the isolated stack on conflict-free ports',
  '  powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290',
  '',
  '  # declare the SAME database name the stack was started with, then run',
  "  $env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'",
  "  $env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'",
  "  $env:E2E_WEB_URL = 'http://127.0.0.1:5290'",
  '  cd frontend',
  '  node scripts/e2e-db-guard.mjs',
  '  npx playwright test --project=desktop-1280',
].join('\n');

function refuse(detail, fix = FIX_STEPS) {
  const message = [
    'E2E DATABASE GUARD REFUSED — the Playwright suite will not run.',
    '',
    detail.trim(),
    '',
    `Convention: ${E2E_DB_NAME_ENV} must match ${E2E_DB_NAME_PATTERN.source} (case-insensitive)`,
    `            and must equal the database the API process is actually connected to.`,
    `Examples:   ${E2E_DB_NAME_EXAMPLE}, ${E2E_DB_NAME_EXAMPLE}_local-5299`,
    '',
    'Fix:',
    fix,
    '',
    'Never point E2E at DentalLabOs_Dev, DentalLabOs_Test (shared), or any production database.',
  ].join('\n');
  return new E2eDatabaseGuardError(message);
}

function trimOrEmpty(value) {
  return typeof value === 'string' ? value.trim() : '';
}

/**
 * Validates E2E_DB_NAME and returns the trimmed name. Throws (never returns a
 * default) when the variable is missing or outside the isolated-DB convention.
 */
export function expectedE2eDatabaseName(env = process.env) {
  const raw = env[E2E_DB_NAME_ENV];
  const name = trimOrEmpty(raw);

  if (!name) {
    throw refuse(
      `${E2E_DB_NAME_ENV} is not set.\n` +
        'The suite must be told which isolated database the API was started with; ' +
        'there is no safe default.',
    );
  }

  if (!E2E_DB_NAME_PATTERN.test(name)) {
    throw refuse(
      `${E2E_DB_NAME_ENV}="${raw}" does not match the required convention.\n` +
        `Expected ${E2E_DB_NAME_PATTERN.source} (case-insensitive); ` +
        `"${name}" is not a dedicated E2E database.`,
    );
  }

  if (!E2E_DB_NAME_SAFE.test(name)) {
    throw refuse(
      `${E2E_DB_NAME_ENV}="${raw}" matches the required prefix but not the allowed name shape.\n` +
        'Allowed: DentalLabOs_Test_E2E or DentalLabOs_Test_E2E_<tag>, where <tag> is 1-64\n' +
        'characters from [A-Za-z0-9_-]. Quotes, brackets, spaces, dots, and semicolons are refused.',
    );
  }

  return name;
}

function normalizeApiBaseUrl(value) {
  const raw = trimOrEmpty(value) || DEFAULT_API_BASE_URL;
  let url;
  try {
    url = new URL(raw);
  } catch {
    throw refuse(`Could not parse E2E_API_URL="${raw}" (E2E_DB_NAME guard).`);
  }
  if (url.protocol !== 'http:' && url.protocol !== 'https:') {
    throw refuse(`E2E_API_URL="${raw}" must use http or https.`);
  }
  return url.toString().replace(/\/+$/, '');
}

async function readJson(response, label) {
  const text = await response.text();
  let body;
  try {
    body = text ? JSON.parse(text) : {};
  } catch {
    throw refuse(
      `${label} did not return JSON (status ${response.status}).\n` +
        `Refusing: the request may have hit a proxy/SPA fallback instead of the API.\n` +
        `First bytes: ${text.slice(0, 120)}`,
    );
  }
  return body;
}

function reportedDatabase(info) {
  for (const field of ['database', 'databaseName', 'db']) {
    const value = info?.[field];
    if (typeof value === 'string' && value.trim()) {
      return { field: `/info.${field}`, name: value.trim() };
    }
    if (value && typeof value === 'object' && typeof value.name === 'string' && value.name.trim()) {
      return { field: `/info.${field}.name`, name: value.name.trim() };
    }
  }
  return null;
}

async function fetchWithTimeout(fetchImpl, url, timeoutMs = 5000) {
  return fetchImpl(url, {
    headers: { accept: 'application/json' },
    signal: AbortSignal.timeout(timeoutMs),
  });
}

/** Resolves the PID(s) listening on `port` using OS tooling only. */
async function listenerPids(port) {
  if (process.platform === 'win32') {
    const { stdout } = await execFileAsync('netstat', ['-ano', '-p', 'tcp'], {
      windowsHide: true,
      maxBuffer: 8 * 1024 * 1024,
    });
    const pids = new Set();
    for (const line of stdout.split(/\r?\n/)) {
      const match = /^\s*TCP\s+\S+:(\d+)\s+\S+\s+LISTENING\s+(\d+)\s*$/i.exec(line);
      if (match && Number(match[1]) === port) pids.add(Number(match[2]));
    }
    return [...pids];
  }

  const { stdout } = await execFileAsync('lsof', ['-nP', `-iTCP:${port}`, '-sTCP:LISTEN', '-t'], {
    maxBuffer: 1024 * 1024,
  });
  return [...new Set(stdout.split(/\s+/).map(Number).filter((n) => Number.isInteger(n) && n > 0))];
}

async function observeApiDatabase({ pid, env, attempts = 6 }) {
  const server = trimOrEmpty(env.E2E_DB_SERVER) || 'localhost';
  const sqlcmd = trimOrEmpty(env.E2E_SQLCMD) || 'sqlcmd';
  // Read-only metadata query. `database_id > 4` excludes master/tempdb/model/msdb
  // so a transient connection-setup session can never masquerade as the app DB.
  const query =
    'SET NOCOUNT ON; ' +
    `SELECT DISTINCT DB_NAME(database_id) FROM sys.dm_exec_sessions WHERE host_process_id = ${pid} AND database_id > 4;`;
  const args = ['-S', server, '-E', '-b', '-l', '5', '-h', '-1', '-W', '-Q', query];

  let lastReason = '';
  for (let attempt = 1; attempt <= attempts; attempt += 1) {
    let stdout;
    try {
      ({ stdout } = await execFileAsync(sqlcmd, args, {
        windowsHide: true,
        timeout: 15000,
        maxBuffer: 1024 * 1024,
      }));
    } catch (error) {
      if (error?.code === 'ENOENT') {
        return {
          available: false,
          reason:
            `sqlcmd was not found (tried "${sqlcmd}"). Install sqlcmd or set E2E_SQLCMD. ` +
            'The guard will not trust E2E_DB_NAME without observing the API database.',
        };
      }
      const detail = trimOrEmpty(error?.stderr) || trimOrEmpty(error?.stdout) || String(error?.message ?? error);
      return {
        available: false,
        reason:
          `read-only SQL observation against "${server}" failed: ${detail.split(/\r?\n/)[0]}. ` +
          'Needs sqlcmd + VIEW SERVER STATE (local Trusted_Connection setup).',
      };
    }

    const names = [
      ...new Set(
        stdout
          .split(/\r?\n/)
          .map((line) => line.trim())
          .filter((line) => line.length > 0),
      ),
    ];

    if (names.length === 1) return { available: true, name: names[0], server, pid };
    if (names.length > 1) {
      throw refuse(
        `The API process (pid ${pid}) has SQL sessions on several databases:\n` +
          `  ${names.map((n) => `"${n}"`).join(', ')}\n` +
          'Cannot prove the run targets one isolated database.',
      );
    }

    lastReason = `no SQL session from API pid ${pid} on "${server}" (database_id > 4)`;
    if (attempt < attempts) await new Promise((resolve) => setTimeout(resolve, 500));
  }
  return { available: false, reason: lastReason };
}

function sameDatabase(a, b) {
  return a.toLowerCase() === b.toLowerCase();
}

/**
 * Verifies that the API behind `apiBaseUrl` is a Development host connected to
 * exactly the database named by E2E_DB_NAME. Throws E2eDatabaseGuardError on
 * any doubt. Returns the evidence used (for logs).
 */
export async function assertIsolatedE2eDatabase(options = {}) {
  const env = options.env ?? process.env;
  const fetchImpl = options.fetchImpl ?? globalThis.fetch;
  const expected = expectedE2eDatabaseName(env);
  const apiBase = normalizeApiBaseUrl(options.apiBaseUrl ?? env.E2E_API_URL);
  const apiUrl = new URL(apiBase);
  const port = apiUrl.port || (apiUrl.protocol === 'https:' ? '443' : '80');

  let infoResponse;
  try {
    infoResponse = await fetchWithTimeout(fetchImpl, `${apiBase}/info`);
  } catch (error) {
    throw refuse(
      `Cannot reach the API at ${apiBase}/info: ${error?.message ?? error}\n` +
        'A stopped/unreachable API must fail here, before any test runs — never be masked as a red suite.',
    );
  }
  if (!infoResponse.ok) {
    throw refuse(
      `GET ${apiBase}/info returned ${infoResponse.status}.\n` +
        'The guard needs a healthy API to verify which database it uses.',
    );
  }

  const info = await readJson(infoResponse, `GET ${apiBase}/info`);
  if (info?.service !== 'DentalLab.Api') {
    throw refuse(
      `GET ${apiBase}/info did not identify DentalLab.Api (service=${JSON.stringify(info?.service)}).\n` +
        'Check E2E_API_URL: it must point at the API, not the web dev server or a proxy fallback.',
    );
  }

  const environment = trimOrEmpty(info.environment);
  if (environment.toLowerCase() !== 'development') {
    throw refuse(
      `The API at ${apiBase} reports environment="${environment || 'unknown'}".\n` +
        'E2E requires a Development host: seeding reads confirmation tokens from the ' +
        'Development-only dev-inbox, and tests must never target production.',
    );
  }

  const reported = reportedDatabase(info);

  // Read-only readiness probe: proves the API can reach SQL and makes EF Core
  // open a pooled connection the observation below can see.
  let readyText = '';
  let readyStatus = 0;
  try {
    const readyResponse = await fetchWithTimeout(fetchImpl, `${apiUrl.origin}/health/ready`);
    readyStatus = readyResponse.status;
    readyText = (await readyResponse.text()).trim();
  } catch (error) {
    throw refuse(
      `GET ${apiUrl.origin}/health/ready failed: ${error?.message ?? error}\n` +
        'The API readiness gate must pass before the suite can seed data.',
    );
  }
  if (readyStatus !== 200) {
    throw refuse(
      `The API reports /health/ready = ${readyStatus} ${readyText || ''}`.trim() + '\n' +
        'The API cannot reach its database; the guard cannot verify the target database.',
    );
  }

  let observed;
  const loopback = LOOPBACK_HOSTS.has(apiUrl.hostname.toLowerCase());
  if (!loopback) {
    observed = {
      available: false,
      reason: `API host "${apiUrl.hostname}" is not loopback; out-of-band SQL observation is local-only`,
    };
  } else {
    try {
      const pids = await listenerPids(Number(port));
      if (pids.length === 1) {
        observed = await observeApiDatabase({ pid: pids[0], env });
      } else {
        observed = {
          available: false,
          reason:
            pids.length === 0
              ? `no process is listening on port ${port}`
              : `several processes listen on port ${port}: ${pids.join(', ')}`,
        };
      }
    } catch (error) {
      observed = {
        available: false,
        reason: `could not resolve the listening process for port ${port}: ${error?.message ?? error}`,
      };
    }
  }

  const evidence = {
    expected,
    apiBase,
    service: info.service,
    version: info.version,
    environment,
    readyStatus,
    readiness: `${readyStatus} ${readyText.split(/\r?\n/)[0] ?? ''}`.trim(),
    listeningPort: Number(port),
    observed: observed.available ? observed.name : null,
    observation: observed.available
      ? `sys.dm_exec_sessions.host_process_id = ${observed.pid} on "${observed.server}"`
      : `unavailable (${observed.reason})`,
    reported: reported ? reported.name : null,
  };

  if (reported && !sameDatabase(reported.name, expected)) {
    throw refuse(
      `The API self-reports database "${reported.name}" (${reported.field}) but ` +
        `${E2E_DB_NAME_ENV}="${expected}".`,
    );
  }
  if (observed.available && !sameDatabase(observed.name, expected)) {
    throw refuse(
      `The API process (pid ${observed.pid}, port ${port}) is connected to database ` +
        `"${observed.name}", but ${E2E_DB_NAME_ENV}="${expected}".\n` +
        'Restart the API against the isolated E2E database (scripts/start-e2e-stack.ps1 -Db E2E) ' +
        'or point E2E_API_URL at the isolated stack.',
    );
  }
  if (!reported && !observed.available) {
    throw refuse(
      `The API does not report its database on /api/v1/info and the read-only SQL ` +
        `observation failed: ${observed.reason}\n` +
        `Refusing to trust ${E2E_DB_NAME_ENV} alone.`,
    );
  }

  return evidence;
}

export function formatGuardEvidence(evidence) {
  const lines = [
    `[e2e-db-guard] OK — isolated database verified for ${evidence.apiBase}`,
    `  ${E2E_DB_NAME_ENV.padEnd(12)}: ${evidence.expected} (matches ${E2E_DB_NAME_PATTERN.source}, case-insensitive)`,
    `  API          : ${evidence.service} ${evidence.version ?? ''} environment=${evidence.environment}`,
    `  readiness    : ${evidence.readiness}`,
    `  API-reported : ${evidence.reported ?? 'not exposed by /api/v1/info'}`,
    `  observed DB  : ${evidence.observed ?? 'not observed'} — ${evidence.observation}`,
    '  result       : verified isolated database — safe to run',
  ];
  return lines.join('\n');
}

/** Playwright globalSetup entry point (playwright.config.ts). */
export default async function globalSetup() {
  const evidence = await assertIsolatedE2eDatabase();
  console.log(formatGuardEvidence(evidence));
}

const invokedDirectly =
  process.argv[1] && path.resolve(process.argv[1]) === path.resolve(fileURLToPath(import.meta.url));

if (invokedDirectly) {
  try {
    const evidence = await assertIsolatedE2eDatabase();
    console.log(formatGuardEvidence(evidence));
  } catch (error) {
    console.error(`\n${error instanceof Error ? error.message : String(error)}\n`);
    process.exitCode = 1;
  }
}
