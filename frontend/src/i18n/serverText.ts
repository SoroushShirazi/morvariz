// Server payloads that once carried a finished English sentence now carry a
// stable machine code next to the old text. The UI renders the sentence from
// the dictionary for the selected language and keeps the server text only as
// the fallback (older API responses, or a code this build does not know yet).
import type { Dict } from './strings';
import { tx } from './lang';

/** Dictionary key for a server code: `inventory.note.x` → `srv_inventory_note_x`. */
export function serverTextKey(code: string): string {
  return `srv_${code.replace(/[^A-Za-z0-9]+/g, '_')}`;
}

export function serverText(
  t: Dict,
  code: string | null | undefined,
  fallback: string,
  values?: Record<string, string | number>,
): string {
  if (!code) return fallback;
  const template = (t as unknown as Record<string, string>)[serverTextKey(code)];
  if (!template) return fallback;
  return values ? tx(template, values) : template;
}

/** Localizes a code list parallel to a fallback text list, index by index. */
export function serverTextList(
  t: Dict,
  codes: readonly string[] | null | undefined,
  fallbacks: readonly string[],
): string[] {
  if (!codes || codes.length === 0) return [...fallbacks];
  return fallbacks.map((fallback, index) => serverText(t, codes[index], fallback));
}
