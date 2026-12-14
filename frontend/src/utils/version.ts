/**
 * Presentation-only version label.
 *
 * The API/manifest keep the full build identity (`1.1.0+<sha>`) for support and
 * provenance. The product UI must show the released semantic version only.
 */
export function displayVersion(version: string | null | undefined): string {
  if (!version) return '—';
  const plus = version.indexOf('+');
  return plus >= 0 ? version.slice(0, plus) : version;
}
