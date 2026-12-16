// ITEM 06 — stable ephemeral layer ids + closed scan-role taxonomy.
//
// No server layer UUID exists for ephemeral case loads (`case:<assetId>` is a
// client-side view key, documented here so no future change mistakes it for a
// durable id). Local loads use Studio's `local:` session token; samples use
// `sample:<name>`. All three shapes are opaque strings once created — the
// store keys by id and never reparses them, so no consumer can drift.

import { SCAN_ROLES, type LayerSourceModel, type ScanLayer } from './types';

/** True only for the closed 13-value server vocabulary (409 outside → null). */
export function isSupportedScanRole(value: string | null | undefined): boolean {
  return value != null && (SCAN_ROLES as readonly string[]).includes(value);
}

/**
 * Normalize an untrusted role (server link row, deep link, restored state).
 * Anything outside the closed 13 becomes `null` (unassigned) — never
 * invented, never free text, never "Other".
 */
export function normalizeScanRole(value: unknown): string | null {
  return typeof value === 'string' && isSupportedScanRole(value) ? value : null;
}

/** Build one layer view over a host model. Display prefs come from the host. */
export function toScanLayer(model: LayerSourceModel): ScanLayer {
  return {
    id: model.id,
    provenance: {
      kind: model.kind,
      caseId: model.caseId ?? null,
      assetId: model.assetId ?? null,
      orgId: model.orgId ?? null,
      branchId: model.branchId ?? null,
      fileName: model.name,
      sizeBytes: model.sizeBytes,
      sha256: model.sha256 ?? null,
      assetVersion: model.assetVersion ?? null,
      importedAtUtc: model.importedAtUtc,
    },
    // Local/sample layers have no CaseAssetLink row: role is always null.
    scanRole: model.kind === 'case' ? normalizeScanRole(model.role) : null,
    display: {
      visible: model.visible,
      color: model.color,
      opacity: model.opacity,
      renderMode: model.renderMode,
      label: null,
    },
    transform: {
      position: { ...model.position },
      rotationY: model.rotationY,
      rotationX: model.rotationX,
      ...(model.quaternion ? { quaternion: model.quaternion } : {}),
      ...(model.scaleFactor !== undefined ? { scale: model.scaleFactor } : {}),
    },
    locked: model.locked ?? false,
    collectionId: model.collectionId ?? null,
  };
}

/** Scope key: any case/model-set change wipes layer UI state (never mixed). */
export function layerScopeKey(caseId: string | null, ids: string[]): string {
  return `${caseId ?? 'local'}::${[...ids].sort().join(',')}`;
}

/** Before/after ordering key: import metadata date ONLY (never filename). */
export function importedAtOf(layer: ScanLayer): number {
  const t = Date.parse(layer.provenance.importedAtUtc);
  return Number.isFinite(t) ? t : 0;
}
