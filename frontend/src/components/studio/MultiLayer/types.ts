// ITEM 06 — Multi-layer scan model (state only; no rendering, no three.js).
//
// A "layer" is one loaded file with a stable ephemeral id — never a server
// layer UUID (none exists). Ids derive from the load path Studio already uses:
//   * case files  → `case:<assetId>` (matches Studio's LoadedModel.id)
//   * local files  → `local:<token>` (session token Studio assigns on import)
//   * samples      → `sample:<name>`
// Ephemeral document ids are intentional: the source file + the case↔asset
// link are the durable identity; layers are a browser-local view over them.
//
// Taxonomy (STEP A evidence):
//   * Scan type = the closed 13-value `AssetScanRole` vocabulary mirrored from
//     `src/DentalLab.Domain/Files/DigitalAsset.cs` (`AssetScanRole.All`).
//     `null` = unassigned. Anything outside the 13 (HTTP 409 from the server)
//     normalizes to `null` here — never invented, never free text.
//   * The role lives on the CaseAssetLink row (server-validated), NOT on the
//     asset and NOT on the layer. The layer only carries a read copy.
//   * Local/sample layers never have a role (no link exists) — always null.
//   * Provenance (file/case/org/branch) follows the existing Studio rules and
//     is carried read-only on every layer; layers are never mixed across
//     cases (scope wipe on case change, see store.ts).
//
// Non-destructive rule: transforms are visual-only. Source geometry and files
// are immutable; alignment output is stored separately (see
// alignmentWorkflow.ts). The reference layer never moves — enforced by the
// workflow, not by convention.

import type { RenderMode } from '../../../studio/ModelViewport';

/** Closed scan-role vocabulary — 1:1 mirror of server `AssetScanRole.All`. */
export const SCAN_ROLES: readonly string[] = [
  'upper-arch',
  'lower-arch',
  'antagonist',
  'bite-registration',
  'prepared-tooth',
  'pre-operative',
  'implant-scan-body',
  'gingival',
  'die',
  'model-scan',
  'wax-up',
  'existing-restoration',
  'reference',
];

/** Layer origin — determines id shape, role eligibility, and provenance. */
export type LayerKind = 'case' | 'local' | 'sample';

/** Visual-only transform. Never persisted to the file; never scaled here. */
export interface LayerTransform {
  position: { x: number; y: number; z: number };
  rotationY: number;
  rotationX: number;
  /** Full orientation from manual alignment (viewport path). */
  quaternion?: [number, number, number, number];
  /** Uniform scene scale (calibration/alignment only; source untouched). */
  scale?: number;
}

export const IDENTITY_TRANSFORM: LayerTransform = {
  position: { x: 0, y: 0, z: 0 },
  rotationY: 0,
  rotationX: 0,
};

/** Per-layer display state (Studio `visible/color/opacity` parity). */
export interface LayerDisplay {
  visible: boolean;
  /** sRGB hex, e.g. 0xd8dee6. */
  color: number;
  /** 0..1 (values < 1 enable transparency; the stored asset never changes). */
  opacity: number;
  /** Per-layer render mode via the existing ModelViewport path (no new engine). */
  renderMode: RenderMode;
  /** Operator label override (null = file name). Rename never touches the file. */
  label: string | null;
}

/** Read-only provenance carried from the existing Studio load path. */
export interface LayerProvenance {
  kind: LayerKind;
  caseId: string | null;
  assetId: string | null;
  orgId: string | null;
  branchId: string | null;
  fileName: string;
  sizeBytes: number;
  sha256: string | null;
  assetVersion: number | null;
  /** Import timestamp (UTC ISO) — the ONLY ordering key for before/after. */
  importedAtUtc: string;
}

/** One loaded scan file as a layer. */
export interface ScanLayer {
  /** Stable ephemeral id (`case:`/`local:`/`sample:` — never a server UUID). */
  id: string;
  provenance: LayerProvenance;
  /** Read copy of the CaseAssetLink role (null = unassigned). */
  scanRole: string | null;
  display: LayerDisplay;
  transform: LayerTransform;
  locked: boolean;
  collectionId: string | null;
}

/** Minimal host model shape the adapter accepts (subset of Studio LoadedModel). */
export interface LayerSourceModel {
  id: string;
  name: string;
  kind: LayerKind;
  assetId?: string;
  assetVersion?: number | null;
  sizeBytes: number;
  importedAtUtc: string;
  sha256?: string | null;
  role?: string | null;
  visible: boolean;
  color: number;
  opacity: number;
  renderMode: RenderMode;
  position: LayerTransform['position'];
  rotationY: number;
  rotationX: number;
  quaternion?: [number, number, number, number];
  scaleFactor?: number;
  locked?: boolean;
  collectionId?: string | null;
  caseId?: string | null;
  orgId?: string | null;
  branchId?: string | null;
}
