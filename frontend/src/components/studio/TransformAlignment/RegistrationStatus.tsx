// ITEM 09 — registration status + history (presentational).
//
// RegistrationStatus: manual-rigid is the only live path; ICP renders the
// honest deferred panel (requirements listed, no fake controls, no implied
// capability). HistoryControl: committed entries with undo/redo + dirty
// flag; temporary-only rationale is surfaced when the host does not merge
// into its SceneSnapshot stack.

import { SecondaryButton } from '../../ui';
import type { TransformAlignmentCopy } from './copy';
import { ICP_REQUIREMENTS, TEMPORARY_ONLY_NOTE } from './integration';
import type { TA_RegistrationStatus } from './types';

export interface RegistrationStatusProps {
  copy: TransformAlignmentCopy;
  manual: TA_RegistrationStatus;
  detail?: string;
}

export function RegistrationStatus({ copy, manual, detail }: RegistrationStatusProps) {
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <h3 className="mb-2 text-sm font-semibold">{copy.manualTitle}</h3>
      <p role="status" className="tnum text-xs st-mute" dir="ltr">
        manual-rigid: {manual.state}
        {detail ? ` — ${detail}` : ''}
      </p>
      <div className="mt-2 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-2">
        <p className="text-xs font-semibold">{copy.icpTitle}: deferred</p>
        <p className="mt-0.5 text-xs st-mute">{copy.icpBody}</p>
        <ul className="mt-1 flex flex-col gap-0.5 text-xs st-faint">
          {ICP_REQUIREMENTS.map((req) => (
            <li key={req} className="flex gap-1.5">
              <span aria-hidden>·</span>
              <span>{req}</span>
            </li>
          ))}
        </ul>
        <p className="mt-1 text-xs st-faint">
          Automatic registration (ICP) is not implemented. This panel states the
          deferral plainly; no controls here imply otherwise.
        </p>
      </div>
    </div>
  );
}

export interface TA_HistoryViewEntry {
  id: string;
  label: string;
  modelId: string;
  atUtc: string;
}

export interface HistoryControlProps {
  copy: TransformAlignmentCopy;
  entries: TA_HistoryViewEntry[];
  canUndo: boolean;
  canRedo: boolean;
  dirty: boolean;
  mergedIntoHost: boolean;
  onUndo: () => void;
  onRedo: () => void;
}

export function HistoryControl(props: HistoryControlProps) {
  const { copy } = props;
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="mb-2 flex items-center justify-between gap-2">
        <h3 className="text-sm font-semibold">{copy.history}</h3>
        {props.dirty ? (
          <span role="status" className="rounded-[var(--r-pill)] bg-[var(--warn-soft)] px-2 py-0.5 text-xs font-semibold text-[var(--warn)]">
            {copy.preview}
          </span>
        ) : null}
      </div>
      {!props.mergedIntoHost ? (
        <p className="mb-2 text-xs st-faint">{TEMPORARY_ONLY_NOTE}</p>
      ) : null}
      <div className="mb-2 flex flex-wrap gap-1.5">
        <SecondaryButton
          type="button"
          disabled={!props.canUndo}
          title="Undo the last committed transform (commits push; drag ticks group)"
          onClick={props.onUndo}
        >
          {copy.undo}
        </SecondaryButton>
        <SecondaryButton
          type="button"
          disabled={!props.canRedo}
          title="Redo the undone transform"
          onClick={props.onRedo}
        >
          {copy.redo}
        </SecondaryButton>
      </div>
      {props.entries.length === 0 ? (
        <p className="text-xs st-mute">{copy.empty}</p>
      ) : (
        <ol className="tnum flex max-h-44 flex-col gap-1 overflow-auto" dir="ltr">
          {props.entries.map((e) => (
            <li
              key={e.id}
              className="truncate rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5 text-xs"
              title={`${e.label} · ${e.modelId} · ${e.atUtc}`}
            >
              {e.label} · {e.atUtc}
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}
