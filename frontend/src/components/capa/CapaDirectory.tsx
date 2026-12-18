// Module 08: CAPA directory with live server filters, pagination and both
// initiation paths: real source record or management-identified source.
import { useMemo, useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateOnly } from '../../i18n/format';
import {
  Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  CapaClassification, CapaDetail, CapaPage, CapaSourceCandidate, MemberOption,
} from './types';
import {
  CheckField, EXTERNAL_SOURCE_TYPES, PRIORITIES, SEVERITIES, VISIBILITIES,
  capaStatusLabel, filterCodeLabel, humanize, riskLabel, todayDate, toneFor,
} from './shared';

export function CapaDirectory({
  orgId, can, members, onOpen, onCreated,
}: {
  orgId: string;
  can: (p: string) => boolean;
  members: MemberOption[];
  onOpen: (capaId: string) => void;
  onCreated: (capaId: string) => void;
}) {
  const { t, lang } = useLang();
  const [query, setQuery] = useState('');
  const [status, setStatus] = useState('');
  const [risk, setRisk] = useState('');
  const [priority, setPriority] = useState('');
  const [classification, setClassification] = useState('');
  const [overdue, setOverdue] = useState(false);
  const [dialog, setDialog] = useState<'source' | 'management' | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);
  const [applied, setApplied] = useState({
    query: '', status: '', risk: '', priority: '', classification: '', overdue: false, page: 1,
  });
  const classifications = useApi<CapaClassification[]>(`/orgs/${orgId}/capa/classifications?activeOnly=true`);
  const path = useMemo(() => {
    const p = new URLSearchParams();
    if (applied.query.trim()) p.set('query', applied.query.trim());
    if (applied.status) p.set('status', applied.status);
    if (applied.risk) p.set('riskCategory', applied.risk);
    if (applied.priority) p.set('priority', applied.priority);
    if (applied.classification) p.set('classification', applied.classification);
    if (applied.overdue) p.set('overdueOnly', 'true');
    p.set('page', String(applied.page));
    p.set('pageSize', '25');
    return `/orgs/${orgId}/capa?${p.toString()}`;
  }, [orgId, applied]);
  const list = useApi<CapaPage>(path);
  void refreshKey;
  const classes = classifications.data ?? [];

  function applyFilters() {
    setApplied({ query, status, risk, priority, classification, overdue, page: 1 });
    list.refresh();
  }
  function resetFilters() {
    setQuery(''); setStatus(''); setRisk(''); setPriority(''); setClassification(''); setOverdue(false);
    setApplied({ query: '', status: '', risk: '', priority: '', classification: '', overdue: false, page: 1 });
  }
  function goPage(next: number) {
    setApplied((p) => ({ ...p, page: next }));
  }
  function refreshAll() {
    list.refresh();
    setRefreshKey((n) => n + 1);
  }

  const totalPages = list.data ? Math.max(1, Math.ceil(list.data.total / list.data.pageSize)) : 1;
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.capa_tab_directory} hint={t.capa_dir_hint}
        action={can('capa.manage') ? (
          <div className="flex flex-wrap gap-2">
            <Button type="button" onClick={() => setDialog('source')}>{t.capa_dir_from_source}</Button>
            <Button type="button" onClick={() => setDialog('management')}>{t.capa_dir_new}</Button>
          </div>
        ) : null}>
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label={t.capa_dir_search}>
            <TextInput value={query} onChange={(e) => setQuery(e.target.value)} maxLength={120} />
          </Field>
          <Field label={t.capa_dir_status}>
            <Select value={status} onChange={(e) => setStatus(e.target.value)}>
              <option value="">—</option>
              <option value="Open">{humanize('Open')}</option>
              {['Draft', 'Submitted', 'UnderInitialReview', 'ContainmentRequired', 'ContainmentInProgress',
                'UnderInvestigation', 'RootCauseReview', 'RootCauseApproved', 'ActionPlanning',
                'ActionPlanReview', 'ActionPlanApproved', 'ActionsInProgress', 'ActionsCompleted',
                'EffectivenessPending', 'EffectivenessMonitoring', 'EffectivenessReview', 'Closed',
                'Rejected', 'Cancelled', 'Reopened'].map((s) => (
                <option key={s} value={s}>{capaStatusLabel(t, s)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.capa_dir_risk}>
            <Select value={risk} onChange={(e) => setRisk(e.target.value)}>
              <option value="">—</option>
              {['Low', 'Moderate', 'High', 'Critical'].map((r) => <option key={r} value={r}>{riskLabel(t, r)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_dir_priority}>
            <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
              <option value="">—</option>
              {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_dir_class}>
            <Select value={classification} onChange={(e) => setClassification(e.target.value)}>
              <option value="">—</option>
              {classes.map((c) => <option key={c.classificationId} value={c.code}>{c.name}</option>)}
            </Select>
          </Field>
          <div className="flex items-end">
            <CheckField label={t.capa_dir_overdue} checked={overdue} onChange={setOverdue} />
          </div>
          <div className="flex flex-wrap items-end gap-2 sm:col-span-2">
            <Button type="button" onClick={applyFilters}>{t.capa_dir_apply}</Button>
            <Button type="button" onClick={resetFilters}>{t.capa_dir_reset}</Button>
          </div>
        </div>
        {list.error && !list.data ? <div className="mt-3"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
        {list.loading && !list.data ? <Skeleton lines={6} /> : null}
        {list.data ? (
          <p className="mt-3 text-xs st-mute">{t.capa_dir_total}: <span className="tnum">{list.data.total}</span> · {t.capa_p_version} {applied.page}/{totalPages}</p>
        ) : null}
      </Section>

      {list.data && list.data.items.length === 0 ? (
        <Section title={t.capa_tab_directory}><p className="text-sm st-mute">{t.capa_dir_none}</p></Section>
      ) : null}
      {list.data && list.data.items.length > 0 ? (
        <div className="grid min-w-0 grid-cols-1 gap-3 lg:grid-cols-2">
          {list.data.items.map((c) => (
            <article key={c.capaId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <h3 className="break-words font-display text-sm font-bold">{c.reference} — {c.title}</h3>
                  <p className="mt-0.5 text-xs break-words st-mute">{c.classificationName} · {c.ownerName ?? '—'}</p>
                </div>
                <span className={`inline-flex rounded-[var(--r-pill)] px-2 py-1 text-xs font-semibold tone-${toneFor(c.status)}`}>
                  {capaStatusLabel(t, c.status)}
                </span>
              </div>
              <div className="mt-2 flex flex-wrap gap-2 text-xs st-mute">
                <span>{t.capa_ws_priority}: {c.priority}</span>
                <span>{t.capa_ws_risk_now}: {c.currentRiskCategory ? riskLabel(t, c.currentRiskCategory) : '—'}</span>
                <span>{t.capa_dir_target}: {c.targetCompletionDate ? formatDateOnly(c.targetCompletionDate, lang) : '—'}</span>
                <span>{t.capa_dir_actions}: {c.openActions}{c.overdueActions > 0 ? ` (${c.overdueActions})` : ''}</span>
              </div>
              {c.sourceReference ? <div className="mt-1 text-xs break-words st-faint">{t.capa_dir_source_ref}: {c.sourceReference}</div> : null}
              <div className="mt-3 flex flex-wrap items-center gap-2">
                <Button type="button" onClick={() => onOpen(c.capaId)}>{t.capa_dir_open}</Button>
                {c.isOverdue ? <span className="text-xs font-semibold tone-err">{t.capa_dir_overdue_badge}</span> : null}
              </div>
            </article>
          ))}
        </div>
      ) : null}
      {list.data && list.data.total > list.data.pageSize ? (
        <div className="flex flex-wrap items-center justify-center gap-2">
          <Button type="button" disabled={applied.page <= 1} onClick={() => goPage(applied.page - 1)}>‹</Button>
          <span className="text-sm tnum">{applied.page} / {totalPages}</span>
          <Button type="button" disabled={applied.page >= totalPages} onClick={() => goPage(applied.page + 1)}>›</Button>
        </div>
      ) : null}

      {dialog === 'source' ? (
        <FromSourceDialog orgId={orgId} members={members} classifications={classes}
          onClose={() => setDialog(null)} onCreated={(id) => { setDialog(null); refreshAll(); onCreated(id); }} />
      ) : null}
      {dialog === 'management' ? (
        <ManagementDialog orgId={orgId} members={members} classifications={classes}
          onClose={() => setDialog(null)} onCreated={(id) => { setDialog(null); refreshAll(); onCreated(id); }} />
      ) : null}
    </div>
  );
}

function FromSourceDialog({
  orgId, members, classifications, onClose, onCreated,
}: {
  orgId: string;
  members: MemberOption[];
  classifications: CapaClassification[];
  onClose: () => void;
  onCreated: (capaId: string) => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [sourceType, setSourceType] = useState<string>('QualityPlanNonconformance');
  const [query, setQuery] = useState('');
  const [searchKey, setSearchKey] = useState(0);
  const [selected, setSelected] = useState<CapaSourceCandidate | null>(null);
  const [title, setTitle] = useState('');
  const [classificationCode, setClassificationCode] = useState('');
  const [priority, setPriority] = useState('High');
  const [owner, setOwner] = useState('');
  const [manager, setManager] = useState('');
  const [rationale, setRationale] = useState('');
  const [target, setTarget] = useState(todayDate(14));
  const [problemSummary, setProblemSummary] = useState('');
  const sourcePath = searchKey > 0
    ? `/orgs/${orgId}/capa/sources?sourceType=${encodeURIComponent(sourceType)}&query=${encodeURIComponent(query)}&limit=30`
    : null;
  const sources = useApi<CapaSourceCandidate[]>(sourcePath);
  void searchKey;

  // Use direct call to capture created id while preserving error display.
  async function submit() {
    if (!selected?.sourceId) return;
    await mutation.run(async () => {
      const created = await api<CapaDetail>(`/orgs/${orgId}/capa/from-source`, {
        method: 'POST',
        body: JSON.stringify({
          sourceType: selected.sourceType,
          sourceId: selected.sourceId,
          manualSourceId: null,
          title: title.trim() || selected.title,
          classificationCode: classificationCode || null,
          priority,
          ownerMembershipId: owner || null,
          responsibleManagerMembershipId: manager || null,
          rationale: rationale.trim(),
          targetCompletionDate: target || null,
          problemSummary: problemSummary.trim() || null,
          opKey: null,
        }),
      });
      onCreated(created.capaId);
    });
  }
  return (
    <Dialog title={t.capa_cs_title} onClose={onClose} wide>
      <div className="flex min-w-0 flex-col gap-3">
        <MutationStatus status={mutation.status} message={t.capa_saved} />
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.capa_cs_type}>
            <Select value={sourceType} onChange={(e) => { setSourceType(e.target.value); setSelected(null); }}>
              {EXTERNAL_SOURCE_TYPES.map((s) => <option key={s} value={s}>{humanize(s)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cs_search}>
            <div className="flex gap-2">
              <TextInput value={query} onChange={(e) => setQuery(e.target.value)} placeholder={t.capa_src_search_ph} />
              <Button type="button" onClick={() => setSearchKey((n) => n + 1)}>{t.capa_src_search_btn}</Button>
            </div>
          </Field>
        </div>
        {sources.error ? <ErrorBox error={sources.error} onRetry={sources.refresh} /> : null}
        {sources.loading ? <Skeleton lines={3} /> : null}
        {sources.data && sources.data.length === 0 ? <p className="text-sm st-mute">{t.capa_cs_no_sources}</p> : null}
        {sources.data && sources.data.length > 0 ? (
          <ul className="flex max-h-60 flex-col gap-2 overflow-y-auto pe-1">
            {sources.data.map((s) => (
              <li key={`${s.sourceType}-${s.sourceId ?? s.reference}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="min-w-0">
                    <div className="break-words text-sm font-semibold">{s.reference} — {s.title}</div>
                    <div className="text-xs break-words st-mute">{s.summary}</div>
                    <div className="text-xs st-faint">{s.category ?? '—'} · {s.severity ?? '—'} · {s.branchId ? s.branchId.slice(0, 8) : 'org'}</div>
                  </div>
                  <Button type="button" onClick={() => { setSelected(s); if (!title.trim()) setTitle(s.title); }}>
                    {selected?.sourceId === s.sourceId ? t.capa_cs_selected : t.capa_cs_pick}
                  </Button>
                </div>
              </li>
            ))}
          </ul>
        ) : null}
        {selected ? (
          <>
            <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
              <span className="font-semibold">{t.capa_cs_selected}:</span> {selected.reference} — {selected.title}
            </div>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_cm_name}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
              <Field label={t.capa_cs_class}>
                <Select value={classificationCode} onChange={(e) => setClassificationCode(e.target.value)}>
                  <option value="">{t.capa_optional}</option>
                  {classifications.map((c) => <option key={c.classificationId} value={c.code}>{c.name}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_cs_priority}>
                <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
                  {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_cs_owner}>
                <Select value={owner} onChange={(e) => setOwner(e.target.value)}>
                  <option value="">{t.capa_optional}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_cs_manager}>
                <Select value={manager} onChange={(e) => setManager(e.target.value)}>
                  <option value="">{t.capa_optional}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_cs_target}><TextInput type="date" value={target} onChange={(e) => setTarget(e.target.value)} /></Field>
            </div>
            <Field label={t.capa_cs_rationale}>
              <TextArea value={rationale} onChange={(e) => setRationale(e.target.value)} rows={2} maxLength={1000} />
              <span className="mt-1 block text-xs st-mute">{t.capa_cs_rationale_hint}</span>
            </Field>
            <Field label={t.capa_cm_what}>
              <TextArea value={problemSummary} onChange={(e) => setProblemSummary(e.target.value)} rows={2} maxLength={2000} />
            </Field>
            <div className="flex flex-wrap justify-end gap-2">
              <Button type="button" onClick={onClose}>{t.capa_cancel}</Button>
              <Button type="button" disabled={mutation.busy || !selected.sourceId || rationale.trim().length < 3} onClick={() => void submit()}>
                {t.capa_cs_create}
              </Button>
            </div>
          </>
        ) : null}
      </div>
    </Dialog>
  );
}

function ManagementDialog({
  orgId, members, classifications, onClose, onCreated,
}: {
  orgId: string;
  members: MemberOption[];
  classifications: CapaClassification[];
  onClose: () => void;
  onCreated: (capaId: string) => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [title, setTitle] = useState('');
  const [classificationCode, setClassificationCode] = useState('Other');
  const [priority, setPriority] = useState('Medium');
  const [priorityReason, setPriorityReason] = useState('');
  const [severity, setSeverity] = useState('Moderate');
  const [visibility, setVisibility] = useState('Internal');
  const [owner, setOwner] = useState('');
  const [manager, setManager] = useState('');
  const [target, setTarget] = useState(todayDate(21));
  const [what, setWhat] = useState('');
  const [expected, setExpected] = useState('');
  const [actual, setActual] = useState('');
  const [where, setWhere] = useState('');
  const [method, setMethod] = useState('');
  const [impact, setImpact] = useState('');

  async function submit() {
    await mutation.run(async () => {
      const created = await api<CapaDetail>(`/orgs/${orgId}/capa`, {
        method: 'POST',
        body: JSON.stringify({
          title: title.trim(),
          classificationCode,
          classificationId: null,
          caseId: null,
          ownerMembershipId: owner || null,
          responsibleManagerMembershipId: manager || null,
          priority,
          priorityReason: priorityReason.trim() || null,
          severity,
          visibility,
          departmentOrgUnitId: null,
          workCenterId: null,
          targetCompletionDate: target || null,
          primarySourceId: null,
          primarySourceType: null,
          whatHappened: what.trim() || null,
          expectedOutcome: expected.trim() || null,
          actualOutcome: actual.trim() || null,
          detectedWhere: where.trim() || null,
          detectionMethod: method.trim() || null,
          immediateImpact: impact.trim() || null,
          opKey: null,
        }),
      });
      onCreated(created.capaId);
    });
  }

  return (
    <Dialog title={t.capa_cm_title} onClose={onClose} wide>
      <div className="flex min-w-0 flex-col gap-3">
        <MutationStatus status={mutation.status} message={t.capa_saved} />
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        <p className="text-xs st-mute">{t.capa_cm_hint}</p>
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.capa_cm_name}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
          <Field label={t.capa_cm_class}>
            <Select value={classificationCode} onChange={(e) => setClassificationCode(e.target.value)}>
              {classifications.map((c) => <option key={c.classificationId} value={c.code}>{c.name}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_priority}>
            <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
              {PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_priority_reason}><TextInput value={priorityReason} onChange={(e) => setPriorityReason(e.target.value)} maxLength={500} /></Field>
          <Field label={t.capa_cm_severity}>
            <Select value={severity} onChange={(e) => setSeverity(e.target.value)}>
              {SEVERITIES.map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_visibility}>
            <Select value={visibility} onChange={(e) => setVisibility(e.target.value)}>
              {VISIBILITIES.map((v) => <option key={v} value={v}>{humanize(v)}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_owner}>
            <Select value={owner} onChange={(e) => setOwner(e.target.value)}>
              <option value="">{t.capa_optional}</option>
              {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_manager}>
            <Select value={manager} onChange={(e) => setManager(e.target.value)}>
              <option value="">{t.capa_optional}</option>
              {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
            </Select>
          </Field>
          <Field label={t.capa_cm_target}><TextInput type="date" value={target} onChange={(e) => setTarget(e.target.value)} /></Field>
        </div>
        <Field label={t.capa_cm_what}><TextArea value={what} onChange={(e) => setWhat(e.target.value)} rows={2} maxLength={2000} /></Field>
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.capa_cm_expected}><TextInput value={expected} onChange={(e) => setExpected(e.target.value)} maxLength={1000} /></Field>
          <Field label={t.capa_cm_actual}><TextInput value={actual} onChange={(e) => setActual(e.target.value)} maxLength={1000} /></Field>
          <Field label={t.capa_cm_where}><TextInput value={where} onChange={(e) => setWhere(e.target.value)} maxLength={300} /></Field>
          <Field label={t.capa_cm_method}><TextInput value={method} onChange={(e) => setMethod(e.target.value)} maxLength={200} /></Field>
        </div>
        <Field label={t.capa_cm_impact}><TextArea value={impact} onChange={(e) => setImpact(e.target.value)} rows={2} maxLength={1000} /></Field>
        <div className="flex flex-wrap justify-end gap-2">
          <Button type="button" onClick={onClose}>{t.capa_cancel}</Button>
          <Button type="button" disabled={mutation.busy || title.trim().length < 3} onClick={() => void submit()}>
            {t.capa_cm_create}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

// Keep helper referenced for filter-specific localized display when needed.
export function classificationOptionLabel(t: Parameters<typeof filterCodeLabel>[0], code: string): string {
  return filterCodeLabel(t, 'class', code);
}
