// Module 08: source provenance links (real owning-module records or documented
// manual management sources) and reviewed related-incident candidates.
import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaRelatedIncident, CapaSourceCandidate, CapaSourceReference,
} from './types';
import {
  EXTERNAL_SOURCE_TYPES, SOURCE_TYPES, humanize, toneFor,
} from './shared';

export function CapaSourcesSection({
  orgId, capaId, can, open, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const sources = useApi<CapaSourceReference[]>(`/orgs/${orgId}/capa/${capaId}/sources`);
  const related = useApi<CapaRelatedIncident[]>(`/orgs/${orgId}/capa/${capaId}/related-incidents`);
  const mutation = useMutation();
  const [sourceType, setSourceType] = useState<string>('Management');
  const [relationship, setRelationship] = useState('Related');
  const [rationale, setRationale] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [searchKey, setSearchKey] = useState(0);
  const [selected, setSelected] = useState<CapaSourceCandidate | null>(null);
  const [manualRef, setManualRef] = useState('');
  const [manualTitle, setManualTitle] = useState('');
  const [manualSummary, setManualSummary] = useState('');
  const [manualCategory, setManualCategory] = useState('');
  const [manualSeverity, setManualSeverity] = useState('');
  const isManual = sourceType === 'Management';
  const searchPath = !isManual && searchKey > 0
    ? `/orgs/${orgId}/capa/sources?sourceType=${encodeURIComponent(sourceType)}&query=${encodeURIComponent(searchQuery)}&limit=20`
    : null;
  const candidates = useApi<CapaSourceCandidate[]>(searchPath);
  void searchKey;

  async function addSource() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/sources`, {
      method: 'POST',
      body: JSON.stringify({
        sourceType,
        sourceId: isManual ? null : selected?.sourceId ?? null,
        relationship,
        rationale: rationale.trim(),
        manualReference: isManual ? manualRef.trim() : null,
        manualTitle: isManual ? manualTitle.trim() : null,
        manualSummary: isManual ? manualSummary.trim() : null,
        caseId: null,
        category: isManual ? manualCategory.trim() || null : selected?.category ?? null,
        severity: isManual ? manualSeverity.trim() || null : selected?.severity ?? null,
      }),
    }), () => {
      sources.refresh(); related.refresh(); onChanged();
      setRationale(''); setManualRef(''); setManualTitle(''); setManualSummary('');
      setSelected(null);
    });
  }
  async function removeSource(sourceRefId: string) {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/sources/${sourceRefId}`, { method: 'DELETE' }),
      () => { sources.refresh(); onChanged(); });
  }
  async function refreshRelated() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/${capaId}/related-incidents/refresh`, { method: 'POST', body: '{}' }),
      () => { related.refresh(); onChanged(); });
  }

  const canAdd = isManual
    ? manualRef.trim().length > 0 && manualTitle.trim().length > 0 && rationale.trim().length >= 3
    : Boolean(selected?.sourceId) && rationale.trim().length >= 3;

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_ws_sources}>
        {sources.error && !sources.data ? <ErrorBox error={sources.error} onRetry={sources.refresh} /> : null}
        {sources.loading && !sources.data ? <Skeleton lines={3} /> : null}
        {sources.data && sources.data.length === 0 ? <p className="text-sm st-mute">{t.capa_src_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(sources.data ?? []).map((s) => (
            <li key={s.sourceRefId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{s.sourceReference} — {s.sourceTitle}</div>
                  <div className="mt-0.5 text-xs st-mute">{humanize(s.sourceType)} · {s.relationship} · {s.linkedByName ?? s.linkedByMembershipId.slice(0, 8)} · {formatDateTime(s.linkedAtUtc, lang)}</div>
                  <p className="mt-1 break-words text-xs st-mute">{s.rationale}</p>
                </div>
                {can('capa.manage') && open ? (
                  <Button type="button" disabled={mutation.busy} onClick={() => void removeSource(s.sourceRefId)}>{t.capa_src_remove}</Button>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
        {can('capa.manage') && open ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_src_add}</h3>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_src_type}>
                <Select value={sourceType} onChange={(e) => { setSourceType(e.target.value); setSelected(null); }}>
                  {SOURCE_TYPES.map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_src_relationship}>
                <Select value={relationship} onChange={(e) => setRelationship(e.target.value)}>
                  <option value="Related">Related</option>
                  <option value="Primary">Primary</option>
                </Select>
              </Field>
            </div>
            {!isManual ? (
              <div className="flex flex-col gap-2">
                <Field label={t.capa_cs_search}>
                  <div className="flex gap-2">
                    <TextInput value={searchQuery} onChange={(e) => setSearchQuery(e.target.value)} placeholder={t.capa_src_search_ph} />
                    <Button type="button" onClick={() => setSearchKey((n) => n + 1)}>{t.capa_src_search_btn}</Button>
                  </div>
                </Field>
                {candidates.error ? <ErrorBox error={candidates.error} onRetry={candidates.refresh} /> : null}
                {candidates.loading ? <Skeleton lines={2} /> : null}
                {candidates.data && candidates.data.length === 0 ? <p className="text-xs st-mute">{t.capa_cs_no_sources}</p> : null}
                <ul className="flex max-h-52 flex-col gap-2 overflow-y-auto pe-1">
                  {(candidates.data ?? []).map((c) => (
                    <li key={`${c.sourceType}-${c.sourceId ?? c.reference}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <div className="min-w-0">
                          <div className="break-words text-sm font-semibold">{c.reference} — {c.title}</div>
                          <div className="text-xs break-words st-mute">{c.summary}</div>
                        </div>
                        <Button type="button" onClick={() => setSelected(c)}>
                          {selected?.sourceId === c.sourceId ? t.capa_cs_selected : t.capa_src_pick}
                        </Button>
                      </div>
                    </li>
                  ))}
                </ul>
                {selected ? <p className="text-xs font-semibold">{t.capa_cs_selected}: {selected.reference} — {selected.title}</p> : null}
              </div>
            ) : (
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.capa_src_manual_ref}><TextInput value={manualRef} onChange={(e) => setManualRef(e.target.value)} maxLength={120} /></Field>
                <Field label={t.capa_src_manual_title}><TextInput value={manualTitle} onChange={(e) => setManualTitle(e.target.value)} maxLength={200} /></Field>
                <Field label={t.capa_src_manual_summary}><TextArea value={manualSummary} onChange={(e) => setManualSummary(e.target.value)} rows={2} maxLength={2000} /></Field>
                <div className="grid grid-cols-2 gap-2">
                  <Field label={t.capa_rk_category}><TextInput value={manualCategory} onChange={(e) => setManualCategory(e.target.value)} maxLength={100} /></Field>
                  <Field label={t.capa_cm_severity}><TextInput value={manualSeverity} onChange={(e) => setManualSeverity(e.target.value)} maxLength={50} /></Field>
                </div>
              </div>
            )}
            <Field label={t.capa_src_rationale}><TextArea value={rationale} onChange={(e) => setRationale(e.target.value)} rows={2} maxLength={1000} /></Field>
            <div><Button type="button" disabled={mutation.busy || !canAdd} onClick={() => void addSource()}>{t.capa_src_link}</Button></div>
          </div>
        ) : null}
      </Section>

      <Section title={t.capa_src_related}
        action={can('capa.manage') && open ? (
          <Button type="button" disabled={mutation.busy} onClick={() => void refreshRelated()}>{t.capa_src_related_refresh}</Button>
        ) : null}>
        {related.error && !related.data ? <ErrorBox error={related.error} onRetry={related.refresh} /> : null}
        {related.data && related.data.length === 0 ? <p className="text-sm st-mute">{t.capa_src_related_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(related.data ?? []).map((r) => (
            <RelatedRow key={r.relationId} orgId={orgId} row={r} canReview={can('capa.manage') && open}
              onChanged={() => { related.refresh(); onChanged(); }} />
          ))}
        </ul>
      </Section>
    </div>
  );
}

function RelatedRow({
  orgId, row, canReview, onChanged,
}: {
  orgId: string; row: CapaRelatedIncident; canReview: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [state, setState] = useState(row.state === 'Suggested' ? 'ConfirmedRelated' : row.state);
  const [rationale, setRationale] = useState(row.rationale ?? '');
  const canDecide = (row.state === 'Suggested' || row.state === 'ConfirmedRelated' || row.state === 'ConfirmedRecurrence'
    || row.state === 'ConfirmedSharedRootCause' || row.state === 'Rejected') && state !== 'Suggested';
  async function review() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/related-incidents/${row.relationId}/review`, {
      method: 'POST',
      body: JSON.stringify({ state, rationale: rationale.trim(), expectedRowVersion: null }),
    }), onChanged);
  }
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.sourceReference} — {row.sourceTitle}</div>
          <div className="text-xs st-mute">{humanize(row.sourceType)} · {row.matchedDimensions.join(', ') || '—'}</div>
          {row.reviewedAtUtc ? <div className="text-xs st-faint">{row.reviewedByName ?? row.reviewedByMembershipId?.slice(0, 8)} · {formatDateTime(row.reviewedAtUtc, lang)}</div> : null}
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.state)}`}>{row.state === 'Suggested' ? t.capa_src_state : humanize(row.state)}</span>
      </div>
      {row.rationale ? <p className="mt-1 break-words text-xs st-mute">{row.rationale}</p> : null}
      {canReview && row.state !== 'ConfirmedRecurrence' && row.state !== 'ConfirmedSharedRootCause' ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <MutationStatus status={mutation.status} message={t.capa_saved} />
          {mutation.error ? <ErrorBox error={mutation.error} /> : null}
          <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
            <Field label={t.capa_src_state}>
              <Select value={state} onChange={(e) => setState(e.target.value)}>
                <option value="Suggested">{humanize('Suggested')}</option>
                <option value="ConfirmedRelated">{t.capa_src_confirmed_related}</option>
                <option value="ConfirmedRecurrence">{t.capa_src_confirmed_recurrence}</option>
                <option value="ConfirmedSharedRootCause">{t.capa_src_confirmed_shared}</option>
                <option value="Rejected">{t.capa_src_rejected}</option>
              </Select>
            </Field>
            <Field label={t.capa_src_review_note}><TextInput value={rationale} onChange={(e) => setRationale(e.target.value)} maxLength={1000} /></Field>
          </div>
          <div><Button type="button" disabled={mutation.busy || !canDecide || rationale.trim().length < 3} onClick={() => void review()}>{t.capa_src_review}</Button></div>
        </div>
      ) : null}
    </li>
  );
}

// Keep capaId referenced by caller contract even if route doesn't need it.
export const externalSourceTypes = EXTERNAL_SOURCE_TYPES;
