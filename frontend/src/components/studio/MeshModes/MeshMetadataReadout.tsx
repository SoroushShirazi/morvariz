// Mesh metadata readout (STEP B/C+D frontend): honest numbers with definitions.
//
// Every figure is computed, never asserted: triangles/vertices from the parsed
// buffer, diagnostics from analyzeMesh, area/volume/shells from the shared
// mesh-analysis formulas, volume gated on watertightness. No quality scores,
// no manifold claims, density shown as relative-only legend.

import { useMemo } from 'react';
import { tx, useLang } from '../../../i18n/lang';
import { Empty, ErrorBox, Skeleton } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import {
  DENSITY_RELATIVE_NOTE,
  TRIANGLES_DEF,
  VERTICES_BUFFER_DEF,
  VERTICES_UNIQUE_DEF,
  VOLUME_GATE_DEF,
  type MeshMetadata,
} from './metadata';
import { makeMeshModeCopy, type MeshModeCopy } from './copy';

export interface MeshMetadataReadoutProps {
  /** Null = nothing computed yet (empty state, never zeros-as-data). */
  metadata: MeshMetadata | null;
  /** Which mesh the numbers describe (model name from the host). */
  scopeLabel?: string | null;
  /** Unit label from the host (model units unless mm was declared). */
  unitLabel?: string;
  canView?: boolean;
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  copy?: Partial<MeshModeCopy>;
}

export const BOUNDARY_CAP_NOTE =
  'Boundary pass skipped: the mesh exceeds the in-memory edge-map cap, so watertightness is unknown and volume is withheld.';

export const GROUPS_IGNORED_NOTE =
  'The file declares groups or a draw range, but the renderer never sets them: counts are not subdivided.';

function Present({ yes, label }: { yes: boolean; label: string }) {
  return (
    <span title={yes ? `${label}: present` : `${label}: absent`}>
      <span aria-hidden>{yes ? '✓' : '–'}</span>
      <span className="sr-only">{yes ? `${label}: present` : `${label}: absent`}</span>
    </span>
  );
}

export function MeshMetadataReadout({
  metadata,
  scopeLabel = null,
  unitLabel,
  canView = true,
  loading = false,
  error = null,
  onRetry,
  copy: copyOverride,
}: MeshMetadataReadoutProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMeshModeCopy(t), ...copyOverride }), [t, copyOverride]);
  const units = unitLabel ?? copy.units;

  if (loading) return <Skeleton lines={2} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canView) {
    return (
      <Empty title={copy.metadataTitle}>
        <span role="note">{copy.permissionNote}</span>
      </Empty>
    );
  }
  if (!metadata) return <Empty title={copy.metadataTitle}>{copy.readoutEmpty}</Empty>;

  const volumeUnit = `${units}³`;
  const areaUnit = `${units}²`;

  return (
    <section
      aria-label={copy.metadataTitle}
      className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
    >
      <h2 className="mb-1 text-sm font-semibold">{copy.metadataTitle}</h2>
      {scopeLabel ? <p className="mb-2 truncate text-xs st-mute" title={scopeLabel}>{scopeLabel}</p> : null}

      <div className="flex flex-wrap items-center gap-1.5" dir="ltr">
        <span title={TRIANGLES_DEF}>
          <DataReadout label={copy.triangles} value={metadata.triangles.toLocaleString('en-US')} />
        </span>
        <span title={VERTICES_BUFFER_DEF}>
          <DataReadout label={`${copy.vertices} ${copy.verticesBufferQ}`} value={metadata.verticesBuffer.toLocaleString('en-US')} />
        </span>
        <span title={`${VERTICES_UNIQUE_DEF} Tolerance ±${metadata.uniqueTolerance} ${units}.`}>
          <DataReadout label={`${copy.vertices} ${copy.verticesUniqueQ}`} value={metadata.verticesUnique.toLocaleString('en-US')} />
        </span>
        <DataReadout
          label={copy.degenerateFaces}
          value={metadata.degenerate.toLocaleString('en-US')}
        />
        <span title={metadata.boundaryEdges === null ? BOUNDARY_CAP_NOTE : copy.boundaryEdges}>
          <DataReadout
            label={copy.boundaryEdges}
            value={metadata.boundaryEdges === null ? copy.volumeUnknownNote : metadata.boundaryEdges.toLocaleString('en-US')}
          />
        </span>
        <span title={copy.normalsPresent}>
          <DataReadout label={copy.normalsPresent} value={<Present yes={metadata.hasNormals} label={copy.normalsPresent} />} />
        </span>
        <span title={copy.uvsPresent}>
          <DataReadout label={copy.uvsPresent} value={<Present yes={metadata.hasUV} label={copy.uvsPresent} />} />
        </span>
        <span title={copy.colorsPresent}>
          <DataReadout label={copy.colorsPresent} value={<Present yes={metadata.hasColor} label={copy.colorsPresent} />} />
        </span>
        <DataReadout label={copy.surfaceArea} value={metadata.area.toFixed(3)} unit={areaUnit} />
        {metadata.volume !== null ? (
          <span title={VOLUME_GATE_DEF}>
            <DataReadout label={copy.meshVolume} value={metadata.volume.toFixed(3)} unit={volumeUnit} />
          </span>
        ) : (
          <span title={VOLUME_GATE_DEF}>
            <DataReadout
              label={copy.meshVolume}
              value={metadata.volumeWithheld === 'open-mesh' ? copy.volumeOpenNote : copy.volumeUnknownNote}
            />
          </span>
        )}
        <DataReadout label={copy.shellCount} value={metadata.shells.toLocaleString('en-US')} />
      </div>

      {metadata.sample.sampled ? (
        <p className="tnum mt-1.5 text-xs st-mute" dir="ltr" role="status">
          {tx(copy.sampledTemplate, {
            shown: metadata.sample.indices.length.toLocaleString('en-US'),
            total: metadata.verticesBuffer.toLocaleString('en-US'),
            stride: metadata.sample.stride.toLocaleString('en-US'),
          })}
        </p>
      ) : null}

      <details className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
        <summary className="inline-flex min-h-[44px] cursor-pointer items-center text-xs font-semibold">
          {copy.metadataTitle}: definitions
        </summary>
        <ul className="flex flex-col gap-1 pb-1.5 text-xs st-mute">
          <li>{TRIANGLES_DEF}</li>
          <li>{VERTICES_BUFFER_DEF}</li>
          <li>{VERTICES_UNIQUE_DEF}</li>
          <li>{VOLUME_GATE_DEF}</li>
          {metadata.groupsIgnored ? <li>{GROUPS_IGNORED_NOTE}</li> : null}
          <li>{DENSITY_RELATIVE_NOTE}</li>
        </ul>
      </details>
    </section>
  );
}
