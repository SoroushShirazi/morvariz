/**
 * Load local Social Studio secrets from the repo-root `.env.social` file into
 * `process.env`, without overriding variables already present in the process.
 * Values are never printed or logged.
 */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const REPO_ROOT = path.resolve(HERE, '..', '..', '..');
export const LOCAL_ENV_FILE = path.join(REPO_ROOT, '.env.social');

/**
 * Parse a simple KEY=VALUE dotenv file. Only keys matching the env-name shape
 * are accepted; surrounding single/double quotes are stripped.
 * @param {string} text
 * @returns {Record<string, string>}
 */
export function parseEnvText(text) {
  /** @type {Record<string, string>} */
  const out = {};
  for (const rawLine of String(text ?? '').split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line || line.startsWith('#')) continue;
    const match = /^(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$/.exec(line);
    if (!match) continue;
    const key = match[1];
    let value = match[2].trim();
    if (
      (value.startsWith('"') && value.endsWith('"')) ||
      (value.startsWith("'") && value.endsWith("'"))
    ) {
      value = value.slice(1, -1);
    }
    out[key] = value;
  }
  return out;
}

/**
 * Load `.env.social` if present. Existing process.env values win.
 * @returns {{loaded: boolean, file: string, keys: string[]}}
 */
export function loadLocalEnv() {
  if (!fs.existsSync(LOCAL_ENV_FILE)) {
    return { loaded: false, file: LOCAL_ENV_FILE, keys: [] };
  }
  const parsed = parseEnvText(fs.readFileSync(LOCAL_ENV_FILE, 'utf8'));
  const keys = [];
  for (const [key, value] of Object.entries(parsed)) {
    if (process.env[key] === undefined || process.env[key] === '') {
      process.env[key] = value;
    }
    keys.push(key);
  }
  return { loaded: true, file: LOCAL_ENV_FILE, keys };
}
