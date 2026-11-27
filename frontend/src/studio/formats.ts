// Format capability registry: honest about what the viewer can actually parse IN-BROWSER.
// Case assets arrive through the authorized M07 download route; SAMPLE geometry is bundled and
// explicitly labeled (never a patient case); local files are previewed locally, never uploaded.
// User-facing copy lives in the i18n dictionary — `note` here is a developer hint only.

export type FormatSupport = 'parse' | 'unsupported';

export interface FormatInfo {
  extension: string;
  label: string;
  support: FormatSupport;
  note: string;
}

export const FORMATS: FormatInfo[] = [
  { extension: 'stl', label: 'STL', support: 'parse', note: 'ASCII + binary via STLLoader' },
  { extension: 'obj', label: 'OBJ', support: 'parse', note: 'via OBJLoader (materials ignored)' },
  { extension: 'ply', label: 'PLY', support: 'parse', note: 'via PLYLoader (vertex colors rendered when present)' },
  { extension: 'glb', label: 'glTF', support: 'parse', note: 'Self-contained binary glTF via GLTFLoader (geometry only; external buffers/textures cannot resolve from a lone file)' },
  { extension: 'gltf', label: 'glTF', support: 'parse', note: 'Local preview of self-contained JSON glTF only (geometry only; no external buffers). Case assets accept self-contained GLB — the server allowlist is sniff-verifiable types only.' },
  { extension: '3mf', label: '3MF', support: 'parse', note: '3D Manufacturing Format via bundled loader (mesh geometry; production extensions such as slices/materials are not interpreted)' },
  { extension: 'pdf', label: 'PDF', support: 'unsupported', note: 'Documents open in the file list, not the viewport' },
  { extension: 'png', label: 'Images', support: 'unsupported', note: 'Reference photos open in the file list' },
];

export function formatOf(filename: string): FormatInfo | null {
  const ext = filename.split('.').pop()?.toLowerCase() ?? '';
  return FORMATS.find((f) => f.extension === ext) ?? null;
}

/** Registry-backed model check: parse-capable extensions only. */
export function isParsableModel(name: string): boolean {
  const info = formatOf(name);
  return !!info && info.support === 'parse';
}
