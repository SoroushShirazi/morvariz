// Shared client-side CSV builder for every JSON→CSV export (audit history,
// finance forecast, reports). One convention everywhere: cells whose string
// form starts with = + - @ (or tab/CR) are single-quote guarded so spreadsheet
// apps never evaluate them as formulas; quoting/escaping is identical
// otherwise. Numbers pass through unquoted (never formulas when bare) so
// numeric columns keep working in Excel. Output carries a UTF-8 BOM.

export function csvCell(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return '';
  if (typeof value === 'number') return Number.isFinite(value) ? String(value) : '';
  const guarded = /^[=+\-@\t\r]/.test(value) ? `'${value}` : value;
  return /[",\n]/.test(guarded) ? `"${guarded.replace(/"/g, '""')}"` : guarded;
}

export function saveBlob(name: string, blob: Blob): void {
  const url = URL.createObjectURL(blob);
  try {
    const a = document.createElement('a');
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
  } finally {
    window.setTimeout(() => URL.revokeObjectURL(url), 5000);
  }
}

export function downloadCsvFile(
  name: string,
  header: string[],
  rows: (string | number | null | undefined)[][],
): void {
  const lines = [header, ...rows].map((r) => r.map(csvCell).join(',')).join('\n');
  const blob = new Blob(['\uFEFF' + lines], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  try {
    const a = document.createElement('a');
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
  } finally {
    window.setTimeout(() => URL.revokeObjectURL(url), 5000);
  }
}
