// Shared FDI tooth-number validation.
// FDI (World Dental Federation) notation:
// - Permanent: quadrant 1-4 + tooth 1-8 → 11–18, 21–28, 31–38, 41–48
// - Primary: quadrant 5-8 + tooth 1-5 → 51–55, 61–65, 71–75, 81–85
// Display-only aliases (Universal 1–32, Palmer symbols) are NOT accepted as
// input — callers convert to FDI before validating. Keep this helper in sync
// with server-side `line.invalid-tooth` handling (Domain/Cases/ToothNumbering
// ByFdi does value.Trim() only — no dash/space stripping).

const FDI_RE = /^([1-4][1-8]|[5-8][1-5])$/;

export function normalizeTooth(input: string): string {
  return (input ?? '').trim();
}

export function isValidFdiTooth(input: string): boolean {
  return FDI_RE.test(normalizeTooth(input));
}
