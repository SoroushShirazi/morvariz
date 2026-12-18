// Module 06: workforce policy settings, schedule revalidation markers and
// idempotent expiry/maintenance scan (synchronous + queued background job).

import { useEffect, useState } from 'react';
import { Play, RefreshCw, Save } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateTime } from '../../i18n/format';
import type {
  WorkforceExpiryScanResult, WorkforceRevalidationView, WorkforceSettingsView,
} from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, WfError } from './workforceBits';
import { settingsPayload } from './workforceUi';

interface Props {
  orgId: string;
  canManage: boolean;
  onSharedChanged: () => void;
}

export function WorkforceSettingsTab({ orgId, canManage, onSharedChanged }: Props) {
  const { t, lang } = useLang();
  const base = `/orgs/${orgId}/workforce`;
  const settings = useApi<WorkforceSettingsView>(`${base}/settings`);
  const revalidations = useApi<WorkforceRevalidationView[]>(`${base}/schedule-revalidations`);
  const [notice, setNotice] = useState('');

  // ---- settings form ----
  const [ready, setReady] = useState(false);
  const [form, setForm] = useState({
    separationOfDutiesEnabled: true, allowSelfApprovalException: false, expiryWarningDaysCsv: '30,7',
    underutilizedPercent: 40, highWorkloadPercent: 85, overloadedPercent: 100,
    enforceStrictVerificationOnAssignment: false,
  });
  const [saveBusy, setSaveBusy] = useState(false);
  const [saveError, setSaveError] = useState<unknown>(null);
  const [saveTouched, setSaveTouched] = useState(false);
  useEffect(() => {
    const s = settings.data;
    if (!s || ready) return;
    setForm({
      separationOfDutiesEnabled: s.separationOfDutiesEnabled,
      allowSelfApprovalException: s.allowSelfApprovalException,
      expiryWarningDaysCsv: s.expiryWarningDaysCsv,
      underutilizedPercent: s.underutilizedPercent,
      highWorkloadPercent: s.highWorkloadPercent,
      overloadedPercent: s.overloadedPercent,
      enforceStrictVerificationOnAssignment: s.enforceStrictVerificationOnAssignment,
    });
    setReady(true);
  }, [settings.data, ready]);

  const numericValid = [form.underutilizedPercent, form.highWorkloadPercent, form.overloadedPercent]
    .every((n) => Number.isInteger(n) && n >= 0 && n <= 500)
    && form.underutilizedPercent <= form.highWorkloadPercent
    && form.highWorkloadPercent <= form.overloadedPercent;
  const csvValid = form.expiryWarningDaysCsv.trim().split(',').every((part) => {
    const value = part.trim();
    return value !== '' && Number.isInteger(Number(value)) && Number(value) >= 0 && Number(value) <= 3650;
  });

  async function saveSettings() {
    setSaveTouched(true); setSaveError(null);
    if (!settings.data || !numericValid || !csvValid) return;
    setSaveBusy(true);
    try {
      const payload = settingsPayload(settings.data, {
        separationOfDutiesEnabled: form.separationOfDutiesEnabled,
        allowSelfApprovalException: form.allowSelfApprovalException,
        expiryWarningDaysCsv: form.expiryWarningDaysCsv.trim(),
        underutilizedPercent: form.underutilizedPercent,
        highWorkloadPercent: form.highWorkloadPercent,
        overloadedPercent: form.overloadedPercent,
        enforceStrictVerificationOnAssignment: form.enforceStrictVerificationOnAssignment,
      });
      await api(`${base}/settings`, { method: 'PUT', body: JSON.stringify(payload) });
      setNotice(t.wf_saved);
      settings.refresh();
      onSharedChanged();
    } catch (e) { setSaveError(e); } finally { setSaveBusy(false); }
  }

  // ---- revalidation resolve ----
  const [resolveTarget, setResolveTarget] = useState<WorkforceRevalidationView | null>(null);
  const [resolveStatus, setResolveStatus] = useState('Resolved');
  const [resolveNote, setResolveNote] = useState('');
  const [resolveBusy, setResolveBusy] = useState(false);
  const [resolveError, setResolveError] = useState<unknown>(null);
  async function resolveMarker() {
    if (!resolveTarget) return;
    setResolveBusy(true); setResolveError(null);
    try {
      await api(`${base}/schedule-revalidations/${resolveTarget.revalidationId}/resolve`, {
        method: 'POST',
        body: JSON.stringify({
          status: resolveStatus, note: resolveNote.trim() || null,
          expectedRowVersion: resolveTarget.rowVersion,
        }),
      });
      setResolveTarget(null); setResolveNote(''); setNotice(t.wf_saved);
      revalidations.refresh(); onSharedChanged();
    } catch (e) { setResolveError(e); } finally { setResolveBusy(false); }
  }

  // ---- maintenance scan ----
  const [scanBusy, setScanBusy] = useState(false);
  const [scanError, setScanError] = useState<unknown>(null);
  const [scanResult, setScanResult] = useState<WorkforceExpiryScanResult | null>(null);
  const [queueBusy, setQueueBusy] = useState(false);
  const [queueError, setQueueError] = useState<unknown>(null);
  const [queuedJobId, setQueuedJobId] = useState<string | null>(null);
  async function runScan() {
    setScanBusy(true); setScanError(null);
    try {
      const result = await api<WorkforceExpiryScanResult>(`${base}/maintenance/scan`, { method: 'POST' });
      setScanResult(result);
      revalidations.refresh();
      onSharedChanged();
    } catch (e) { setScanError(e); } finally { setScanBusy(false); }
  }
  async function queueScan() {
    setQueueBusy(true); setQueueError(null); setQueuedJobId(null);
    try {
      const res = await api<{ jobId: string }>(`${base}/maintenance/scan-job`, { method: 'POST' });
      setQueuedJobId(res.jobId);
    } catch (e) { setQueueError(e); } finally { setQueueBusy(false); }
  }

  const s = settings.data;
  const markers = revalidations.data ?? [];

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>

      <Section title={t.wf_set_title} hint={t.wf_set_hint}>
        {settings.loading && !s ? <Skeleton lines={4} /> : null}
        {settings.error ? <ErrorBox error={settings.error} onRetry={settings.refresh} /> : null}
        {s ? (
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveSettings(); }}>
            <div className="flex flex-col gap-1">
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" disabled={!canManage}
                  checked={form.separationOfDutiesEnabled}
                  onChange={(e) => setForm({ ...form, separationOfDutiesEnabled: e.target.checked })} />
                {t.wf_set_sod}
              </label>
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" disabled={!canManage}
                  checked={form.allowSelfApprovalException}
                  onChange={(e) => setForm({ ...form, allowSelfApprovalException: e.target.checked })} />
                {t.wf_set_selfApproval}
              </label>
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" disabled={!canManage}
                  checked={form.enforceStrictVerificationOnAssignment}
                  onChange={(e) => setForm({ ...form, enforceStrictVerificationOnAssignment: e.target.checked })} />
                {t.wf_set_strict}
              </label>
            </div>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <Field label={t.wf_set_warningDays}>
                <TextInput value={form.expiryWarningDaysCsv} disabled={!canManage}
                  onChange={(e) => setForm({ ...form, expiryWarningDaysCsv: e.target.value })} />
              </Field>
              <Field label={t.wf_set_underutilized}>
                <TextInput type="number" min={0} max={500} value={String(form.underutilizedPercent)} disabled={!canManage}
                  onChange={(e) => setForm({ ...form, underutilizedPercent: Number(e.target.value) })} />
              </Field>
              <Field label={t.wf_set_high}>
                <TextInput type="number" min={0} max={500} value={String(form.highWorkloadPercent)} disabled={!canManage}
                  onChange={(e) => setForm({ ...form, highWorkloadPercent: Number(e.target.value) })} />
              </Field>
              <Field label={t.wf_set_overloaded}>
                <TextInput type="number" min={0} max={500} value={String(form.overloadedPercent)} disabled={!canManage}
                  onChange={(e) => setForm({ ...form, overloadedPercent: Number(e.target.value) })} />
              </Field>
            </div>
            <p className="text-xs st-mute">{t.wf_set_thresholdsHint}</p>
            <p className="text-xs st-mute tnum">{t.wf_set_lastUpdated}: {formatDateTime(s.updatedAtUtc, lang)}</p>
            {saveTouched && (!numericValid || !csvValid) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {saveError ? <WfError error={saveError} /> : null}
            {canManage ? (
              <div className="flex justify-end">
                <Button type="submit" disabled={saveBusy}>
                  <Save size={14} aria-hidden="true" />{saveBusy ? t.wf_saving : t.wf_save}
                </Button>
              </div>
            ) : null}
          </form>
        ) : null}
      </Section>

      <Section title={t.wf_scan_title} hint={t.wf_scan_hint}
        action={canManage ? (
          <div className="flex flex-wrap items-center gap-2">
            <Button type="button" disabled={scanBusy} onClick={() => void runScan()}>
              <Play size={14} aria-hidden="true" />{scanBusy ? t.wf_saving : t.wf_scan_run}
            </Button>
            <SecondaryButton type="button" disabled={queueBusy} onClick={() => void queueScan()}>
              {queueBusy ? t.wf_saving : t.wf_scan_runJob}
            </SecondaryButton>
          </div>
        ) : undefined}>
        {queuedJobId ? <InlineNotice>{t.wf_scan_queued}</InlineNotice> : null}
        {queueError ? <WfError error={queueError} /> : null}
        {scanError ? <WfError error={scanError} /> : null}
        {scanResult ? (
          <div className="mt-2 min-w-0">
            <p className="mb-1.5 text-xs font-semibold st-mute tnum">
              {t.wf_scan_result} · {formatDateTime(scanResult.scannedAtUtc, lang)}
            </p>
            <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
              {([
                [t.wf_scan_certsExpired, scanResult.certificationsExpired],
                [t.wf_scan_warningsSent, scanResult.certificationWarningsSent],
                [t.wf_scan_milestones, scanResult.milestonesReminderSent],
                [t.wf_scan_plansOverdue, scanResult.plansOverdueNotified],
                [t.wf_scan_revalidations, scanResult.revalidationsCreated],
                [t.wf_scan_skipped, scanResult.notificationsSkipped],
                [t.wf_scan_competenciesExpired, scanResult.competenciesExpired],
              ] as [string, number][]).map(([label, value]) => (
                <div key={label} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                  <dt className="break-words text-[0.68rem] st-mute">{label}</dt>
                  <dd className="text-lg font-bold tnum">{formatCount(value, lang)}</dd>
                </div>
              ))}
            </dl>
          </div>
        ) : (
          <p className="text-sm st-mute">{t.wf_scan_hint}</p>
        )}
      </Section>

      <Section title={t.wf_reval_title} hint={t.wf_reval_hint}
        action={(
          <SecondaryButton type="button" onClick={() => { revalidations.refresh(); onSharedChanged(); }}>
            <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
          </SecondaryButton>
        )}>
        {revalidations.loading && !revalidations.data ? <Skeleton lines={3} /> : null}
        {revalidations.error ? <ErrorBox error={revalidations.error} onRetry={revalidations.refresh} /> : null}
        {revalidations.data && markers.length === 0 ? <Empty>{t.wf_reval_empty}</Empty> : null}
        {markers.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {markers.map((m) => (
              <li key={m.revalidationId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-bold" dir="auto">{m.memberName}</span>
                      <StatusPill code={m.status} />
                      <Pill tone="info">{m.triggerEvent}</Pill>
                    </div>
                    <p className="mt-1 break-words text-xs" dir="auto">{m.reason}</p>
                    <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                      <span className="tnum">{t.wf_reval_detected}: {formatDateTime(m.detectedAtUtc, lang)}</span>
                      {m.taskId ? <span className="break-words tnum">{t.wf_reval_task}: {m.taskId}</span> : null}
                      {m.resolvedByName ? <span>{t.wf_reval_resolvedBy}: {m.resolvedByName}</span> : null}
                    </div>
                    {m.resolutionNote ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{m.resolutionNote}</p> : null}
                  </div>
                  {canManage && m.status !== 'Resolved' ? (
                    <SecondaryButton type="button"
                      onClick={() => { setResolveTarget(m); setResolveStatus('Resolved'); setResolveNote(''); setResolveError(null); }}>
                      {t.wf_reval_resolve}
                    </SecondaryButton>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </Section>

      {resolveTarget ? (
        <Dialog title={t.wf_reval_resolveTitle} onClose={() => setResolveTarget(null)}>
          <div className="flex min-w-0 flex-col gap-3">
            <p className="break-words text-sm font-semibold" dir="auto">{resolveTarget.memberName}</p>
            <p className="break-words text-xs st-mute" dir="auto">{resolveTarget.reason}</p>
            <Field label={t.wf_reval_status}>
              <Select value={resolveStatus} onChange={(e) => setResolveStatus(e.target.value)}>
                <option value="Resolved">{t.wf_st_Resolved}</option>
                <option value="Acknowledged">{t.wf_st_Acknowledged}</option>
              </Select>
            </Field>
            <Field label={t.wf_reval_resolutionNote}>
              <TextArea value={resolveNote} maxLength={1000} onChange={(e) => setResolveNote(e.target.value)} />
            </Field>
            {resolveError ? <WfError error={resolveError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setResolveTarget(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="button" disabled={resolveBusy} onClick={() => void resolveMarker()}>
                {resolveBusy ? t.wf_saving : t.wf_apply}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
