// Phase 32: Equipment Intelligence Center. All operational numbers and states
// come from the server's persisted facts. The page never claims telemetry,
// capacity, utilization or actual equipment usage that the platform cannot prove.

import { useMemo, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { ApiError, api } from '../api/client';
import { usePermissions } from '../auth/usePermissions';
import { ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, Pager, Pill, ReasonDialog, SecondaryButton, Section, Select, Skeleton, TableCaption, TextInput } from '../components/ui';
import { DateTimeInput } from '../components/DateTimeInput';
import { DateInput } from '../components/DateInput';
import { Button } from '../components/ui/button';
import { useApi } from '../components/useApi';
import { formatDateOnly, formatDateTime } from '../i18n/format';

/** A 403 from an equipment endpoint is a permission denial, never a generic
 *  fetch failure. Callers render the denied copy inside an Empty instead of
 *  an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}
import { tx, useLang } from '../i18n/lang';
import type { Lang } from '../i18n/lang';
import { serverText, serverTextList } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';
import { LinkedDocs } from './Knowledge';

type Tab = 'overview' | 'registry' | 'workcells' | 'maintenance' | 'incidents' | 'calibration' | 'usage' | 'analytics';

/** The API returns its five data-limitation notes as stable English
 *  sentences (persisted contract). Render them through the active dictionary
 *  so a Persian/Arabic screen never shows English-only caveats; an unknown
 *  future note stays visible as-is rather than being dropped. */
interface ApiState<T> { data: T | null; error: unknown; loading: boolean; refresh: () => void }
interface NamedCount { key: string; count: number }
interface AvailabilityReason {
  code: string; message: string; severity: string; sourceKind: string;
  sourceId?: string | null; sinceUtc?: string | null;
  messageCode?: string | null; values?: Record<string, string> | null;
}
interface Availability {
  state: string; summary: string; reasons: AvailabilityReason[];
  dataCompleteness: string; unknowns: string[]; calculatedAtUtc: string;
  summaryCode?: string | null; summaryValues?: Record<string, string> | null;
  unknownCodes?: string[] | null;
}
interface Overview {
  totalEquipment: number; byStatus: NamedCount[]; byLifecycle: NamedCount[];
  byBranch: NamedCount[]; byCategory: NamedCount[]; byAvailability: NamedCount[];
  activeDowntime: number; openIncidents: number; openMaintenance: number;
  overdueMaintenance: number; calibrationRequired: number; calibrationDueSoon: number;
  calibrationOverdue: number; calibrationFailedOrOutOfTolerance: number;
  calibrationMissing: number; calibrationNotAssessed: number;
  awaitingReturnToService: number; incompleteMasterData: number; dataQualityNotes: number;
  calculatedAtUtc: string; dataNotes: string[]; dataNoteCodes?: string[] | null;
}
interface EquipmentRow {
  equipmentId: string; name: string; serial: string; assetTag?: string | null;
  model?: string | null; manufacturer?: string | null; category?: string | null;
  branchId?: string | null; branchName?: string | null; location?: string | null;
  lifecycle: string; status: string; criticality: string; calibrationApplicability: string;
  availabilityState: string; availabilitySummary: string; activeRestrictionCount: number;
  availabilitySummaryCode?: string | null;
  availabilitySummaryValues?: Record<string, string> | null;
  openIncidentCount: number; openMaintenanceCount: number; requiresReturnToService: boolean;
  primaryWorkcellName?: string | null; commissionedAtUtc?: string | null;
  updatedAtUtc?: string | null; createdAtUtc: string; rowVersion: string;
}
interface RegistryPage { items: EquipmentRow[]; total: number; page: number; pageSize: number; warning?: string | null }
interface WorkcellRef { workcellId: string; name: string; code?: string | null; isActive: boolean; branchId?: string | null }
interface Capability {
  capabilityId: string; operationCode: string; source: string; sourceReference?: string | null;
  approved: boolean; effectiveFrom: string; effectiveTo?: string | null; notes?: string | null;
  createdAtUtc: string; status: string;
}
interface Incident {
  incidentId: string; symptomCategory: string; description: string; severity: string; status: string;
  detectedAtUtc?: string | null; reportedAtUtc: string; reportedByMembershipId: string;
  assignedMembershipId?: string | null; diagnosis?: string | null; confirmedCause?: string | null;
  confirmedByMembershipId?: string | null; confirmedAtUtc?: string | null; resolution?: string | null;
  closedByMembershipId?: string | null; closedAtUtc?: string | null; resolutionNote?: string | null;
  updatedAtUtc: string;
}
interface Downtime {
  downtimeId: string; incidentId?: string | null; startedAtUtc: string; expectedEndAtUtc?: string | null;
  endedAtUtc?: string | null; startSource: string; reason: string; notes?: string | null;
  recordedByMembershipId: string; recordedAtUtc: string; endedByMembershipId?: string | null;
  endRecordedAtUtc?: string | null; endNote?: string | null; isOpen: boolean; adjustmentCount: number;
}
interface Maintenance {
  orderId: string; title: string; notes?: string | null; dueDate: string; status: string;
  kind: string; priority: string; policySource?: string | null; assignedMembershipId?: string | null;
  relatedIncidentId?: string | null; startedAtUtc?: string | null; completedAtUtc?: string | null;
  workPerformed?: string | null; blockedReason?: string | null; requiresReturnToService: boolean;
  closeNote?: string | null; createdByMembershipId: string; createdAtUtc: string;
  closedAtUtc?: string | null; closedByMembershipId?: string | null;
  checklistCount: number; failedChecklistCount: number; partsCount: number;
}
interface ChecklistItem {
  checklistItemId: string; orderId: string; sequence: number; instruction: string; procedureReference: string;
  required: boolean; result: string; observation?: string | null;
  completedByMembershipId?: string | null; completedAtUtc?: string | null;
}
interface Part {
  partUsageId: string; orderId: string; itemId: string; itemSku?: string | null; itemName?: string | null;
  stockMovementId: string; quantity: number; unit: string; lot?: string | null;
  note?: string | null; createdAtUtc: string;
}
interface Calibration {
  calibrationId: string; kind: string; performedAtUtc: string; performedBy: string;
  provider?: string | null; certificateReference?: string | null; certificateAssetId?: string | null;
  result: string; reviewStatus: string; measurements?: string | null;
  acceptanceCriteriaReference?: string | null; procedureVersion?: string | null;
  deviations?: string | null; validFrom?: string | null; dueAt?: string | null;
  reviewedByMembershipId?: string | null; reviewedAtUtc?: string | null; reviewNote?: string | null;
  createdByMembershipId: string; createdAtUtc: string; isCurrentApproved: boolean;
}
interface Restriction {
  restrictionId: string; kind: string; reason: string; sourceReference?: string | null;
  isActive: boolean; appliedByMembershipId: string; appliedAtUtc: string;
  releasedByMembershipId?: string | null; releasedAtUtc?: string | null; releaseNote?: string | null;
}
interface RtsDecision {
  decisionId: string; maintenanceOrderId?: string | null; outcome: string; reason: string;
  restrictions?: string | null; decidedByMembershipId: string; decidedAtUtc: string;
}
interface LocationHistory {
  historyId: string; branchId?: string | null; workcellId?: string | null; location?: string | null;
  reason: string; recordedByMembershipId: string; recordedAtUtc: string;
}
interface PlannedAllocation {
  planId: string; planName: string; planStatus: string; versionId: string; versionStatus: string;
  allocationId: string; workcellId: string; workcellName: string; taskId: string; caseId: string;
  caseNumber: string; taskTitle: string; startUtc: string; endUtc: string;
  minutes: number; durationSource: string;
}
interface EquipmentDetail {
  equipment: EquipmentRow; workcells: WorkcellRef[]; availability: Availability;
  capabilities: Capability[]; incidents: Incident[]; downtime: Downtime[];
  maintenance: Maintenance[]; calibrations: Calibration[]; restrictions: Restriction[];
  returnToService: RtsDecision[]; locationHistory: LocationHistory[];
  plannedWorkcellAllocations: PlannedAllocation[]; checklist: ChecklistItem[];
  parts: Part[]; dataNotes: string[]; dataNoteCodes?: string[] | null;
}
interface WorkOrderQueueRow { equipment: EquipmentRow; order: Maintenance }
interface IncidentQueueRow { equipment: EquipmentRow; incident: Incident; openDowntime?: Downtime | null }
interface CalibrationQueueRow { equipment: EquipmentRow; calibration: Calibration }
interface BranchRow { branchId: string; name: string; isActive: boolean }
interface WorkcellRow {
  workcellId: string; branchId?: string | null; branchName?: string | null; name: string;
  code?: string | null; category?: string | null; isActive: boolean; equipmentCount: number;
}
interface MemberRow { membershipId: string; userName: string }

const TAB_KEYS: Tab[] = ['overview', 'registry', 'workcells', 'maintenance', 'incidents', 'calibration', 'usage', 'analytics'];

function tabLabel(t: Dict, tab: Tab): string {
  const keys: Record<Tab, keyof Dict> = {
    overview: 'ecTabOverview', registry: 'ecTabRegistry', workcells: 'ecTabWorkcells',
    maintenance: 'ecTabMaintenance', incidents: 'ecTabIncidents',
    calibration: 'ecTabCalibration', usage: 'ecTabUsage', analytics: 'ecTabAnalytics',
  };
  return t[keys[tab]];
}

function stateLabel(t: Dict, state: string): string {
  const keys: Record<string, string> = {
    Available: t.ecStateAvailable, Restricted: t.ecStateRestricted,
    Unavailable: t.ecStateUnavailable, RequiresReview: t.ecStateRequiresReview,
  };
  return keys[state] ?? state;
}

/** Breakdown rows carry stable enum keys or user data (branch, category). Known
 *  enums are localized; anything else is shown as recorded. */
function countLabel(t: Dict, key: string): string {
  const keys: Record<string, string> = {
    Available: t.ecStateAvailable, Restricted: t.ecStateRestricted,
    Unavailable: t.ecStateUnavailable, RequiresReview: t.ecStateRequiresReview,
    Active: t.ecStatusActive, OutOfService: t.ecStatusOutOfService, Retired: t.ecStatusRetired,
    Registered: t.ecLifecycleRegistered, Commissioned: t.ecLifecycleCommissioned,
    Unassigned: t.ecUnassigned,
  };
  return keys[key] ?? key;
}

/** Criticality and incident severity share one four-step vocabulary. */
function levelLabel(t: Dict, level: string): string {
  const keys: Record<string, string> = {
    Low: t.ecLevelLow, Normal: t.ecLevelNormal,
    High: t.ecLevelHigh, Critical: t.ecLevelCritical,
  };
  return keys[level] ?? level;
}

function kindLabel(t: Dict, kind: string): string {
  const keys: Record<string, string> = {
    Corrective: t.ecKindCorrective, Inspection: t.ecKindInspection,
    Preventive: t.ecKindPreventive,
  };
  return keys[kind] ?? kind;
}

function stateTone(state: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (state === 'Available') return 'ok';
  if (state === 'Restricted') return 'warn';
  if (state === 'Unavailable') return 'err';
  if (state === 'RequiresReview') return 'info';
  return 'mute';
}

function severityTone(severity: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (severity === 'Blocking' || severity === 'Critical' || severity === 'High') return 'err';
  if (severity === 'Warning' || severity === 'Medium') return 'warn';
  return 'info';
}

/** Availability sentences arrive as stable codes plus values: dates, enum
 *  tokens and counts are formatted here, never printed as server English. */
function availabilityValues(
  t: Dict,
  lang: Lang,
  raw: Record<string, string> | null | undefined,
): Record<string, string> {
  const mapped: Record<string, string> = {};
  for (const [key, value] of Object.entries(raw ?? {})) {
    if (key === 'date') mapped[key] = formatDateOnly(value, lang, { dateStyle: 'medium' });
    else if (key === 'status') mapped[key] = serverText(t, `equipment.avail.status.${value.toLowerCase()}`, value);
    else if (key === 'result') mapped[key] = serverText(t, `equipment.avail.result.${value.toLowerCase()}`, value);
    else if (key === 'severity') mapped[key] = serverText(t, `equipment.avail.severity.${value.toLowerCase()}`, value);
    else mapped[key] = value;
  }
  return mapped;
}

function availabilityText(
  t: Dict,
  lang: Lang,
  code: string | null | undefined,
  fallback: string,
  values?: Record<string, string> | null,
): string {
  return serverText(t, code, fallback, availabilityValues(t, lang, values));
}

function lifecycleTone(lifecycle: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (lifecycle === 'Commissioned') return 'ok';
  if (lifecycle === 'Registered') return 'warn';
  if (lifecycle === 'Retired') return 'mute';
  return 'info';
}

function criticalityTone(value: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (value === 'Critical') return 'err';
  if (value === 'High') return 'warn';
  if (value === 'Low') return 'mute';
  return 'info';
}

function useAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);
  async function run(fn: () => Promise<unknown>, after?: () => void) {
    if (busy) return;
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      await fn();
      setSaved(true);
      after?.();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }
  return { busy, error, saved, run, setError };
}

function useEffectivePermissions(orgId: string | undefined) {
  const { can } = usePermissions(orgId);
  return can;
}

function CountList({ title, items }: { title: string; items: NamedCount[] }) {
  const { t } = useLang();
  const max = Math.max(1, ...items.map((i) => i.count));
  return (
    <div className="min-w-0">
      <p className="mb-1.5 text-xs font-semibold st-mute">{title}</p>
      {items.length === 0 ? <p className="text-xs st-faint">{t.ecNoData}</p> : (
        <ul className="flex flex-col gap-1.5">
          {items.map((i) => (
            <li key={i.key} className="grid grid-cols-[minmax(0,1fr)_4.5rem] items-center gap-2 text-xs">
              <span className="flex min-w-0 items-center gap-2">
                <span className="truncate" title={countLabel(t, i.key)}>{countLabel(t, i.key)}</span>
                <span className="h-1.5 min-w-[1rem] flex-1 overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg)]">
                  <span className="block h-full rounded-[var(--r-pill)] bg-[var(--accent)]" style={{ width: `${Math.round((i.count / max) * 100)}%` }} />
                </span>
              </span>
              <span className="tnum text-end font-semibold">{i.count}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function Metric({ label, value, tone, onClick }: { label: string; value: number | string; tone?: 'ok' | 'warn' | 'err' | 'info'; onClick?: () => void }) {
  const valueTone =
    tone === 'err' ? 'text-[var(--err)]'
      : tone === 'warn' ? 'text-[var(--warn)]'
        : tone === 'ok' ? 'text-[var(--ok)]'
          : tone === 'info' ? 'text-[var(--info)]'
            : '';
  const dot = tone === 'err' ? 'bg-[var(--err)]' : tone === 'warn' ? 'bg-[var(--warn)]' : tone === 'ok' ? 'bg-[var(--ok)]' : 'bg-[var(--info)]';
  const body = (
    <>
      <span className="flex items-start justify-between gap-2">
        <span className="block text-[0.6875rem] font-semibold uppercase tracking-[0.06em] st-faint">{label}</span>
        {tone ? <span aria-hidden className={`mt-1 h-1.5 w-1.5 shrink-0 rounded-full ${dot}`} /> : null}
      </span>
      <span className={`tnum mt-1.5 block font-display text-2xl leading-none font-bold ${valueTone}`}>{value}</span>
    </>
  );
  const cls = `min-w-0 min-h-[44px] rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-start shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] ease-[var(--ease-out)] ${onClick ? 'hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]' : ''}`;
  return onClick
    ? <button type="button" onClick={onClick} className={cls}>{body}</button>
    : <div className={cls}>{body}</div>;
}

export function EquipmentCenterPage() {
  const { orgId, equipmentId } = useParams();
  if (equipmentId) return <EquipmentDetailPage orgId={orgId ?? ''} equipmentId={equipmentId} />;
  return <EquipmentCenterHome orgId={orgId ?? ''} />;
}

function EquipmentCenterHome({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const tabParam = params.get('tab');
  const tab: Tab = TAB_KEYS.includes(tabParam as Tab) ? (tabParam as Tab) : 'overview';
  const overview = useApi<Overview>(`/orgs/${orgId}/equipment-center`);
  const branches = useApi<BranchRow[]>(`/orgs/${orgId}/branches`);
  const workcells = useApi<WorkcellRow[]>(`/orgs/${orgId}/enterprise/workcells`);
  const can = useEffectivePermissions(orgId);
  const [registerOpen, setRegisterOpen] = useState(false);

  function setTab(next: Tab) {
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p);
  }

  return (
    <Page
      title={t.ecTitle}
      eyebrow={t.ecEyebrow}
      description={t.ecDescription}
      actions={can('equipment.manage') ? <Button type="button" onClick={() => setRegisterOpen(true)}>{t.ecRegister}</Button> : null}
    >
      <div className="flex flex-col gap-4">
        <div role="group" aria-label={t.ecTitle} className="flex flex-wrap gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1">
          {TAB_KEYS.map((key) => (
            <button
              key={key}
              type="button"
              aria-pressed={tab === key}
              onClick={() => setTab(key)}
              className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] px-3 text-sm font-semibold transition-colors duration-[var(--dur-std)] ${tab === key ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]' : 'st-mute hover:bg-[var(--surface)] hover:text-[var(--ink)]'}`}
            >
              {tabLabel(t, key)}
            </button>
          ))}
        </div>

        {tab === 'overview' ? (
          <OverviewTab overview={overview} onOpenTab={setTab} />
        ) : tab === 'registry' ? (
          <RegistryTab orgId={orgId} branches={branches.data ?? []} canManage={can('equipment.manage')} onRegister={() => setRegisterOpen(true)} />
        ) : tab === 'workcells' ? (
          <WorkcellsTab workcells={workcells} />
        ) : tab === 'maintenance' ? (
          <MaintenanceQueueTab orgId={orgId} canExecute={can('maintenance.execute')} />
        ) : tab === 'incidents' ? (
          <IncidentQueueTab orgId={orgId} />
        ) : tab === 'calibration' ? (
          <CalibrationQueueTab orgId={orgId} canApprove={can('equipment.calibrate.approve')} />
        ) : tab === 'usage' ? (
          <UsageTab orgId={orgId} />
        ) : (
          <AnalyticsTab overview={overview} onOpenTab={setTab} />
        )}
      </div>

      {registerOpen ? (
        <RegisterEquipmentDialog
          orgId={orgId}
          branches={branches.data ?? []}
          onClose={() => setRegisterOpen(false)}
          onDone={(id) => navigate(`/org/${orgId}/equipment-center/${id}`)}
        />
      ) : null}
    </Page>
  );
}

function OverviewTab({ overview, onOpenTab }: {
  overview: ApiState<Overview>;
  onOpenTab: (tab: Tab) => void;
}) {
  const { t, lang } = useLang();
  if (overview.loading) return <Skeleton lines={8} />;
  if (overview.error) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (!overview.data) return <Empty>{t.ecNoData}</Empty>;
  const o = overview.data;
  const unavailable = o.byAvailability.find((x) => x.key === 'Unavailable')?.count ?? 0;
  const restricted = o.byAvailability.find((x) => x.key === 'Restricted')?.count ?? 0;
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-6">
        <Metric label={t.ecTotal} value={o.totalEquipment} onClick={() => onOpenTab('registry')} />
        <Metric label={t.ecStateUnavailable} value={unavailable} tone="err" onClick={() => onOpenTab('registry')} />
        <Metric label={t.ecStateRestricted} value={restricted} tone="warn" onClick={() => onOpenTab('registry')} />
        <Metric label={t.ecActiveDowntime} value={o.activeDowntime} tone="err" onClick={() => onOpenTab('incidents')} />
        <Metric label={t.ecOpenIncidents} value={o.openIncidents} tone="warn" onClick={() => onOpenTab('incidents')} />
        <Metric label={t.ecAwaitingRts} value={o.awaitingReturnToService} tone="warn" onClick={() => onOpenTab('maintenance')} />
        <Metric label={t.ecOpenMaintenance} value={o.openMaintenance} onClick={() => onOpenTab('maintenance')} />
        <Metric label={t.ecOverdueMaintenance} value={o.overdueMaintenance} tone="warn" onClick={() => onOpenTab('maintenance')} />
        <Metric label={t.ecCalibrationDueSoon} value={o.calibrationDueSoon} tone="warn" onClick={() => onOpenTab('calibration')} />
        <Metric label={t.ecCalibrationOverdue} value={o.calibrationOverdue} tone="err" onClick={() => onOpenTab('calibration')} />
        <Metric label={t.ecCalibrationMissing} value={o.calibrationMissing} tone="err" onClick={() => onOpenTab('calibration')} />
        <Metric label={t.ecIncompleteData} value={o.incompleteMasterData} onClick={() => onOpenTab('registry')} />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.ecByAvailability} hint={t.ecByAvailabilityHint}>
          <CountList title={t.ecByAvailability} items={o.byAvailability} />
          <div className="mt-3 grid gap-4 sm:grid-cols-2">
            <CountList title={t.ecByStatus} items={o.byStatus} />
            <CountList title={t.ecByLifecycle} items={o.byLifecycle} />
            <CountList title={t.ecByBranch} items={o.byBranch} />
            <CountList title={t.ecByCategory} items={o.byCategory} />
          </div>
        </Section>
        <Section title={t.ecDataNotes} hint={formatDateTime(o.calculatedAtUtc, lang)}>
          {o.dataNotes.length === 0 ? <Empty>{t.ecNoData}</Empty> : (
            <ul className="flex list-disc flex-col gap-2 ps-5 text-xs st-mute">
              {serverTextList(t, o.dataNoteCodes, o.dataNotes).map((note, i) => <li key={i}>{note}</li>)}
            </ul>
          )}
          <div className="mt-4 grid gap-2 sm:grid-cols-2">
            <Metric label={t.ecCalibrationRequired} value={o.calibrationRequired} />
            <Metric label={t.ecCalibrationNotAssessed} value={o.calibrationNotAssessed} tone="warn" />
            <Metric label={t.ecCalibrationFailed} value={o.calibrationFailedOrOutOfTolerance} tone="err" />
            <Metric label={t.ecDataQualityNotes} value={o.dataQualityNotes} tone="warn" />
          </div>
        </Section>
      </div>
    </div>
  );
}

function RegistryTab({ orgId, branches, canManage, onRegister }: {
  orgId: string; branches: BranchRow[]; canManage: boolean; onRegister: () => void;
}) {
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const [q, setQ] = useState(params.get('ecq') ?? '');
  const [branchId, setBranchId] = useState(params.get('ecbranch') ?? '');
  const [category, setCategory] = useState(params.get('eccategory') ?? '');
  const [status, setStatus] = useState(params.get('ecstatus') ?? '');
  const [lifecycle, setLifecycle] = useState(params.get('eclifecycle') ?? '');
  const [availability, setAvailability] = useState(params.get('ecavailability') ?? '');
  const [page, setPage] = useState(Number(params.get('ecpage') ?? '1') || 1);
  const [size, setSize] = useState(25);
  const pageSize = size;
  const applied = useMemo(() => ({
    q: params.get('ecq') ?? '', branch: params.get('ecbranch') ?? '',
    category: params.get('eccategory') ?? '', status: params.get('ecstatus') ?? '',
    lifecycle: params.get('eclifecycle') ?? '', availability: params.get('ecavailability') ?? '',
  }), [params]);
  const path = `/orgs/${orgId}/equipment-center/registry?` + new URLSearchParams({
    page: String(page), pageSize: String(pageSize),
    ...(applied.q ? { q: applied.q } : {}),
    ...(applied.branch ? { branchId: applied.branch } : {}),
    ...(applied.category ? { category: applied.category } : {}),
    ...(applied.status ? { status: applied.status } : {}),
    ...(applied.lifecycle ? { lifecycle: applied.lifecycle } : {}),
    ...(applied.availability ? { availability: applied.availability } : {}),
  }).toString();
  const list = useApi<RegistryPage>(path);
  const pages = list.data ? Math.max(1, Math.ceil(list.data.total / pageSize)) : 1;

  function apply(event?: FormEvent) {
    event?.preventDefault();
    const next = new URLSearchParams(params);
    if (q.trim()) next.set('ecq', q.trim()); else next.delete('ecq');
    if (branchId) next.set('ecbranch', branchId); else next.delete('ecbranch');
    if (category.trim()) next.set('eccategory', category.trim()); else next.delete('eccategory');
    if (status) next.set('ecstatus', status); else next.delete('ecstatus');
    if (lifecycle) next.set('eclifecycle', lifecycle); else next.delete('eclifecycle');
    if (availability) next.set('ecavailability', availability); else next.delete('ecavailability');
    next.set('ecpage', '1');
    next.set('tab', 'registry');
    setPage(1);
    setParams(next);
  }

  function clear() {
    setQ(''); setBranchId(''); setCategory(''); setStatus(''); setLifecycle(''); setAvailability('');
    const next = new URLSearchParams(params);
    ['ecq', 'ecbranch', 'eccategory', 'ecstatus', 'eclifecycle', 'ecavailability', 'ecpage'].forEach((k) => next.delete(k));
    next.set('tab', 'registry');
    setPage(1);
    setParams(next);
  }

  function changePage(next: number) {
    const p = new URLSearchParams(params);
    p.set('ecpage', String(next));
    p.set('tab', 'registry');
    setPage(next);
    setParams(p);
  }

  function changeSize(next: number) {
    const p = new URLSearchParams(params);
    p.set('ecpage', '1');
    p.set('tab', 'registry');
    setSize(next);
    setPage(1);
    setParams(p);
  }

  return (
    <Section
      title={t.ecTabRegistry}
      hint={list.data ? tx(t.ecRows, { rows: list.data.total }) : undefined}
      action={canManage ? <Button type="button" onClick={onRegister}>{t.ecRegister}</Button> : null}
    >
      <form onSubmit={apply} className="mb-3 grid gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3 lg:grid-cols-6">
        <Field label={t.ecSearch}>
          <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} />
        </Field>
        <Field label={t.ecBranch}>
          <Select value={branchId} onChange={(e) => setBranchId(e.target.value)}>
            <option value="">{t.ecAll}</option>
            {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
          </Select>
        </Field>
        <Field label={t.ecCategory}>
          <TextInput value={category} onChange={(e) => setCategory(e.target.value)} maxLength={80} />
        </Field>
        <Field label={t.ecStatus}>
          <Select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">{t.ecAllStatuses}</option>
            <option value="Active">{t.ecStatusActive}</option>
            <option value="OutOfService">{t.ecStatusOutOfService}</option>
            <option value="Retired">{t.ecStatusRetired}</option>
          </Select>
        </Field>
        <Field label={t.ecLifecycle}>
          <Select value={lifecycle} onChange={(e) => setLifecycle(e.target.value)}>
            <option value="">{t.ecAll}</option>
            <option value="Registered">{t.ecLifecycleRegistered}</option>
            <option value="Commissioned">{t.ecLifecycleCommissioned}</option>
            <option value="Retired">{t.ecStatusRetired}</option>
          </Select>
        </Field>
        <Field label={t.ecAvailability}>
          <Select value={availability} onChange={(e) => setAvailability(e.target.value)}>
            <option value="">{t.ecAll}</option>
            <option value="Available">{t.ecStateAvailable}</option>
            <option value="Restricted">{t.ecStateRestricted}</option>
            <option value="Unavailable">{t.ecStateUnavailable}</option>
            <option value="RequiresReview">{t.ecStateRequiresReview}</option>
          </Select>
        </Field>
        <div className="flex items-end gap-2 sm:col-span-3 lg:col-span-6">
          <Button type="submit">{t.ecApplyFilters}</Button>
          <SecondaryButton type="button" onClick={clear}>{t.ecClearFilters}</SecondaryButton>
        </div>
      </form>

      {list.loading ? <Skeleton lines={5} /> : list.error ? (
        isForbidden(list.error) ? (
          <Empty title={t.ecTabRegistry}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty title={t.ecTabRegistry}>{t.ecNoEquipment}</Empty>
      ) : (
        <>
          {list.data.warning ? <p className="mb-2 text-xs text-[var(--warn)]" role="status">{list.data.warning}</p> : null}
          <ul className="flex flex-col gap-2 md:hidden">
            {list.data.items.map((e) => (
              <li key={e.equipmentId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <p className="flex min-w-0 items-start gap-2">
                  <span aria-hidden className={`mt-1 h-8 w-1 shrink-0 rounded-[var(--r-pill)] ${stateTone(e.availabilityState) === 'ok' ? 'bg-[var(--ok)]' : stateTone(e.availabilityState) === 'err' ? 'bg-[var(--err)]' : stateTone(e.availabilityState) === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`} />
                  <span className="min-w-0 flex-1">
                    <Link className="font-semibold underline-offset-4 hover:underline min-h-[44px] inline-flex items-center" to={`/org/${orgId}/equipment-center/${e.equipmentId}`}>
                      {e.name}
                    </Link>
                    <span className="tnum block text-xs st-faint">{e.serial}{e.model ? ` · ${e.model}` : ''}</span>
                  </span>
                  <Pill tone={stateTone(e.availabilityState)}>{stateLabel(t, e.availabilityState)}</Pill>
                </p>
                <p className="mt-1 text-xs st-mute">{e.branchName ?? '—'} · {e.primaryWorkcellName ?? '—'}</p>
                <p className="mt-1 flex flex-wrap gap-1.5"><Pill tone={lifecycleTone(e.lifecycle)}>{e.lifecycle}</Pill><span className="text-xs st-faint">{e.status}</span></p>
              </li>
            ))}
          </ul>
          <div className="table-scroll hidden md:block" role="region" aria-label={t.ecTabRegistry} tabIndex={0}>
            <table className="w-full min-w-[52rem] border-collapse text-start text-sm">
              <TableCaption>{t.ecTabRegistry}</TableCaption>
              <thead>
                <tr>
                  <th scope="col" className="p-2 text-start">{t.ecEquipment}</th>
                  <th scope="col" className="p-2 text-start">{t.ecBranch} / {t.ecWorkcell}</th>
                  <th scope="col" className="p-2 text-start">{t.ecLifecycle}</th>
                  <th scope="col" className="p-2 text-start">{t.ecCalibrationApp}</th>
                  <th scope="col" className="p-2 text-start">{t.ecAvailability}</th>
                  <th scope="col" className="p-2 text-start">{t.ecUpdated}</th>
                </tr>
              </thead>
              <tbody>
                {list.data.items.map((e) => (
                  <tr key={e.equipmentId}>
                    <td className="p-2 align-top">
                      <span className="flex items-start gap-2">
                        <span aria-hidden className={`mt-1 h-8 w-1 shrink-0 rounded-[var(--r-pill)] ${stateTone(e.availabilityState) === 'ok' ? 'bg-[var(--ok)]' : stateTone(e.availabilityState) === 'err' ? 'bg-[var(--err)]' : stateTone(e.availabilityState) === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`} />
                        <span className="min-w-0">
                          <Link className="font-semibold underline-offset-4 hover:underline" to={`/org/${orgId}/equipment-center/${e.equipmentId}`}>
                            {e.name}
                          </Link>
                          <span className="tnum block text-xs st-faint">{e.serial}{e.model ? ` · ${e.model}` : ''}</span>
                          <span className="block text-xs st-faint">{[e.category, e.manufacturer].filter(Boolean).join(' · ')}</span>
                        </span>
                      </span>
                    </td>
                    <td className="p-2 align-top text-xs">
                      <span className="block">{e.branchName ?? '—'}</span>
                      <span className="block st-faint">{e.primaryWorkcellName ?? '—'}</span>
                      {e.location ? <span className="block st-faint">{e.location}</span> : null}
                    </td>
                    <td className="p-2 align-top">
                      <Pill tone={lifecycleTone(e.lifecycle)}>{e.lifecycle}</Pill>
                      <span className="mt-1 block text-xs st-faint"><Pill tone="mute">{e.status}</Pill></span>
                    </td>
                    <td className="p-2 align-top text-xs">{e.calibrationApplicability}</td>
                    <td className="p-2 align-top">
                      <Pill tone={stateTone(e.availabilityState)}>{stateLabel(t, e.availabilityState)}</Pill>
                      <span className="mt-1 block max-w-[16rem] text-xs st-faint">{availabilityText(t, lang, e.availabilitySummaryCode, e.availabilitySummary, e.availabilitySummaryValues)}</span>
                      <span className="mt-1 block text-xs st-faint">
                        {e.openIncidentCount > 0 ? `${t.ecOpenIncidents}: ${e.openIncidentCount}` : ''}
                        {e.openMaintenanceCount > 0 ? `${e.openIncidentCount > 0 ? ' · ' : ''}${t.ecOpenMaintenance}: ${e.openMaintenanceCount}` : ''}
                      </span>
                    </td>
                    <td className="p-2 align-top text-xs tnum">{formatDateTime(e.updatedAtUtc ?? e.createdAtUtc, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager
            page={page} pages={pages} size={pageSize} prevLabel={t.ecBack} nextLabel={t.ecNext}
            sizeLabel={t.ecRows} onPrev={() => changePage(Math.max(1, page - 1))}
            onNext={() => changePage(Math.min(pages, page + 1))}
            onSizeChange={changeSize}
          />
        </>
      )}
    </Section>
  );
}

function WorkcellsTab({ workcells }: { workcells: ReturnType<typeof useApi<WorkcellRow[]>> }) {
  const { t } = useLang();
  if (workcells.loading) return <Skeleton lines={4} />;
  if (workcells.error) return <ErrorBox error={workcells.error} onRetry={workcells.refresh} />;
  const rows = workcells.data ?? [];
  return (
    <Section title={t.ecWorkcells} hint={t.ecWorkcellsHint}>
      {rows.length === 0 ? <Empty>{t.ecNoWorkcells}</Empty> : (
        <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-3">
          {rows.map((w) => (
            <div
              key={w.workcellId}
              className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-std)] hover:border-[var(--accent)]"
            >
              <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${w.isActive ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
              <div className="ps-1.5">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <span className="min-w-0">
                    <p className="truncate font-semibold">{w.name}</p>
                    <p className="tnum mt-0.5 truncate text-[0.6875rem] st-faint">{[w.code, w.branchName, w.category].filter(Boolean).join(' · ') || '—'}</p>
                  </span>
                  <Pill tone={w.isActive ? 'ok' : 'mute'}>{w.isActive ? t.ecWorkcellActive : t.ecInactive}</Pill>
                </div>
                <p className="mt-2 flex items-center justify-between gap-2 border-t border-[var(--border)] pt-2 text-[0.6875rem] st-faint">
                  {t.ecEquipmentCount}
                  <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-bold text-[var(--ink)]">
                    {w.equipmentCount}
                  </span>
                </p>
              </div>
            </div>
          ))}
        </div>
      )}
    </Section>
  );
}

function MaintenanceQueueTab({ orgId, canExecute }: { orgId: string; canExecute: boolean }) {
  const { t, lang } = useLang();
  const [status, setStatus] = useState('');
  const [onlyMe, setOnlyMe] = useState(false);
  const path = `/orgs/${orgId}/equipment-center/work-orders?` + new URLSearchParams({
    ...(status ? { status } : {}), ...(onlyMe ? { assignedToMe: 'true' } : {}),
  }).toString();
  const list = useApi<WorkOrderQueueRow[]>(path);
  return (
    <Section title={t.ecTabMaintenance} hint={t.ecQueueMaintenanceHint}
      action={<div className="flex flex-wrap items-center gap-2">
        <label className="flex min-h-[44px] items-center gap-1.5 text-xs"><input type="checkbox" checked={onlyMe} onChange={(e) => setOnlyMe(e.target.checked)} />{t.ecAssignedToMe}</label>
        <Select value={status} onChange={(e) => setStatus(e.target.value)} aria-label={t.ecStatus}>
          <option value="">{t.ecAllStatuses}</option>
          {['Open', 'InProgress', 'Blocked', 'AwaitingParts', 'AwaitingService', 'AwaitingReturnToService', 'Done', 'Cancelled'].map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
      </div>}>
      {list.loading ? <Skeleton lines={4} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? (
        <Empty>{t.ecNoItems}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.map((row) => (
            <li key={row.order.orderId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${row.order.priority === 'Critical' ? 'bg-[var(--err)]' : row.order.priority === 'High' ? 'bg-[var(--warn)]' : row.order.status === 'Done' ? 'bg-[var(--ok)]' : 'bg-[var(--accent)]'}`}
              />
              <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                <div className="min-w-0">
                  <Link to={`/org/${orgId}/equipment-center/${row.equipment.equipmentId}`} className="font-semibold underline-offset-4 hover:underline">
                    {row.order.title}
                  </Link>
                  <p className="tnum text-xs st-faint">{row.equipment.name} · {row.equipment.serial}</p>
                  <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-[0.6875rem]">
                    <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 font-semibold">{row.order.kind}</span>
                    <span className={`inline-flex items-center rounded-[var(--r-pill)] px-1.5 py-0.5 font-semibold ${row.order.priority === 'Critical' ? 'bg-[var(--err-soft)] text-[var(--err)]' : row.order.priority === 'High' ? 'bg-[var(--warn-soft)] text-[var(--warn)]' : 'bg-[var(--surface-tint)] st-mute'}`}>
                      {row.order.priority}
                    </span>
                    <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                      {t.ecDueDate}: {formatDateOnly(row.order.dueDate, lang)}
                    </span>
                  </div>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={row.order.status === 'Done' ? 'ok' : row.order.status === 'Cancelled' ? 'mute' : row.order.status === 'AwaitingReturnToService' ? 'warn' : 'info'}>{row.order.status}</Pill>
                  <Pill tone={stateTone(row.equipment.availabilityState)}>{stateLabel(t, row.equipment.availabilityState)}</Pill>
                  {canExecute ? (
                    <Link
                      className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 text-xs font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
                      to={`/org/${orgId}/equipment-center/${row.equipment.equipmentId}`}
                    >
                      {t.ecView}
                    </Link>
                  ) : null}
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function IncidentQueueTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [status, setStatus] = useState('');
  const [severity, setSeverity] = useState('');
  const path = `/orgs/${orgId}/equipment-center/incidents?` + new URLSearchParams({
    ...(status ? { status } : {}), ...(severity ? { severity } : {}),
  }).toString();
  const list = useApi<IncidentQueueRow[]>(path);
  return (
    <Section title={t.ecTabIncidents} hint={t.ecQueueIncidentsHint}
      action={<div className="flex flex-wrap items-center gap-2">
        <Select value={status} onChange={(e) => setStatus(e.target.value)} aria-label={t.ecStatus}>
          <option value="">{t.ecAllStatuses}</option>
          {['New', 'Triaged', 'Assigned', 'Investigating', 'AwaitingParts', 'AwaitingService', 'UnderVerification', 'Resolved', 'Closed', 'Cancelled'].map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
        <Select value={severity} onChange={(e) => setSeverity(e.target.value)} aria-label={t.ecSeverity}>
          <option value="">{t.ecAllSeverities}</option>
          {['Low', 'Medium', 'High', 'Critical'].map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
      </div>}>
      {list.loading ? <Skeleton lines={4} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? (
        <Empty>{t.ecNoItems}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.map((row) => (
            <li key={row.incident.incidentId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${severityTone(row.incident.severity) === 'err' ? 'bg-[var(--err)]' : severityTone(row.incident.severity) === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`}
              />
              <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                <div className="min-w-0">
                  <Link to={`/org/${orgId}/equipment-center/${row.equipment.equipmentId}`} className="font-semibold underline-offset-4 hover:underline">
                    {row.equipment.name} · {row.incident.symptomCategory}
                  </Link>
                  <p className="mt-1 text-xs st-mute">{row.incident.description}</p>
                  <p className="tnum mt-1 text-[0.6875rem] st-faint">{formatDateTime(row.incident.reportedAtUtc, lang)}</p>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={severityTone(row.incident.severity)}>{row.incident.severity}</Pill>
                  <Pill tone={row.incident.status === 'Closed' || row.incident.status === 'Resolved' ? 'ok' : 'warn'}>{row.incident.status}</Pill>
                  {row.openDowntime ? <Pill tone="err">{t.ecOpenDowntime}</Pill> : null}
                </div>
              </div>
              {row.openDowntime ? (
                <p className="tnum mt-2 border-t border-[var(--border)] pt-2 text-[0.6875rem] st-faint ps-1.5">
                  {t.ecSince}: {formatDateTime(row.openDowntime.startedAtUtc, lang)}
                  {row.openDowntime.expectedEndAtUtc ? ` · ${t.ecExpectedReturn}: ${formatDateTime(row.openDowntime.expectedEndAtUtc, lang)}` : ''}
                </p>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function CalibrationQueueTab({ orgId, canApprove }: { orgId: string; canApprove: boolean }) {
  const { t, lang } = useLang();
  const [reviewStatus, setReviewStatus] = useState('');
  const [result, setResult] = useState('');
  const path = `/orgs/${orgId}/equipment-center/calibrations?` + new URLSearchParams({
    ...(reviewStatus ? { reviewStatus } : {}), ...(result ? { result } : {}),
  }).toString();
  const list = useApi<CalibrationQueueRow[]>(path);
  return (
    <Section title={t.ecTabCalibration} hint={t.ecQueueCalibrationHint}
      action={<div className="flex flex-wrap items-center gap-2">
        <Select value={reviewStatus} onChange={(e) => setReviewStatus(e.target.value)} aria-label={t.ecPendingReview}>
          <option value="">{t.ecAllStatuses}</option>
          <option value="Pending">{t.ecCalibrationPending}</option>
          <option value="Approved">{t.ecCalibrationApproved}</option>
          <option value="Rejected">{t.ecCalibrationRejected}</option>
        </Select>
        <Select value={result} onChange={(e) => setResult(e.target.value)} aria-label={t.ecResult}>
          <option value="">{t.ecAll}</option>
          {['Pending', 'Passed', 'Failed', 'OutOfTolerance', 'Incomplete'].map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
      </div>}>
      {list.loading ? <Skeleton lines={4} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? (
        <Empty>{t.ecNoItems}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {list.data.map((row) => (
            <li key={row.calibration.calibrationId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${row.calibration.result === 'Passed' ? 'bg-[var(--ok)]' : row.calibration.result === 'Failed' || row.calibration.result === 'OutOfTolerance' ? 'bg-[var(--err)]' : 'bg-[var(--warn)]'}`}
              />
              <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                <div className="min-w-0">
                  <Link to={`/org/${orgId}/equipment-center/${row.equipment.equipmentId}`} className="font-semibold underline-offset-4 hover:underline">
                    {row.equipment.name} · {row.calibration.kind}
                  </Link>
                  <p className="tnum mt-1 text-xs st-faint">{formatDateTime(row.calibration.performedAtUtc, lang)} · {row.calibration.performedBy}</p>
                  <p className="tnum mt-1 inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-faint">
                    {t.ecDueAt}: {row.calibration.dueAt ? formatDateOnly(row.calibration.dueAt, lang) : '—'}
                  </p>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={row.calibration.reviewStatus === 'Approved' ? 'ok' : row.calibration.reviewStatus === 'Rejected' ? 'err' : 'warn'}>{row.calibration.reviewStatus}</Pill>
                  <Pill tone={row.calibration.result === 'Passed' ? 'ok' : row.calibration.result === 'Failed' || row.calibration.result === 'OutOfTolerance' ? 'err' : 'mute'}>{row.calibration.result}</Pill>
                  {canApprove && row.calibration.reviewStatus === 'Pending' ? (
                    <Link
                      className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 text-xs font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
                      to={`/org/${orgId}/equipment-center/${row.equipment.equipmentId}`}
                    >
                      {t.ecView}
                    </Link>
                  ) : null}
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function UsageTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<RegistryPage>(`/orgs/${orgId}/equipment-center/registry?page=1&pageSize=100`);
  return (
    <Section title={t.ecUsageTitle} hint={t.ecUsageHint}>
      <div className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 text-xs">
        <p className="font-semibold text-[var(--warn)]">{t.ecActualUsageUnavailable}</p>
        <p className="mt-1 st-mute">{t.ecPlannedNote}</p>
      </div>
      <div className="mt-3">
        {list.loading ? <Skeleton lines={4} /> : list.error ? (
          isForbidden(list.error) ? (
            <Empty title={t.ecUsageTitle}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          )
        ) : !list.data || list.data.items.length === 0 ? (
          <Empty title={t.ecUsageTitle}>{t.ecNoEquipment}</Empty>
        ) : (
          <>
          <ul className="flex flex-col gap-2 md:hidden">
            {list.data.items.map((e) => (
              <li key={e.equipmentId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <p className="flex min-w-0 items-center justify-between gap-2">
                  <Link className="font-semibold underline-offset-4 hover:underline min-h-[44px] inline-flex items-center truncate" to={`/org/${orgId}/equipment-center/${e.equipmentId}`}>{e.name}</Link>
                  <Pill tone={stateTone(e.availabilityState)}>{stateLabel(t, e.availabilityState)}</Pill>
                </p>
                <p className="tnum mt-1 block text-xs st-faint">{e.serial} · {e.primaryWorkcellName ?? '—'}</p>
                <p className="tnum mt-1 text-xs st-mute">{formatDateTime(e.updatedAtUtc ?? e.createdAtUtc, lang)}</p>
              </li>
            ))}
          </ul>
          <div className="table-scroll hidden md:block" role="region" aria-label={t.ecUsageTitle} tabIndex={0}>
            <table className="w-full min-w-[36rem] border-collapse text-sm">
              <TableCaption>{t.ecUsageTitle}</TableCaption>
              <thead><tr>
                <th scope="col" className="p-2 text-start">{t.ecEquipment}</th>
                <th scope="col" className="p-2 text-start">{t.ecWorkcell}</th>
                <th scope="col" className="p-2 text-start">{t.ecAvailability}</th>
                <th scope="col" className="p-2 text-start">{t.ecUpdated}</th>
              </tr></thead>
              <tbody>
                {list.data.items.map((e) => (
                  <tr key={e.equipmentId}>
                    <td className="p-2"><Link className="font-semibold underline-offset-4 hover:underline" to={`/org/${orgId}/equipment-center/${e.equipmentId}`}>{e.name}</Link><span className="tnum block text-xs st-faint">{e.serial}</span></td>
                    <td className="p-2 text-xs">{e.primaryWorkcellName ?? '—'}</td>
                    <td className="p-2"><Pill tone={stateTone(e.availabilityState)}>{stateLabel(t, e.availabilityState)}</Pill></td>
                    <td className="p-2 text-xs tnum">{formatDateTime(e.updatedAtUtc ?? e.createdAtUtc, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          </>
        )}
      </div>
    </Section>
  );
}

function AnalyticsTab({ overview, onOpenTab }: {
  overview: ApiState<Overview>; onOpenTab: (tab: Tab) => void;
}) {
  const { t, lang } = useLang();
  if (overview.loading) return <Skeleton lines={6} />;
  if (overview.error) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (!overview.data) return <Empty>{t.ecNoData}</Empty>;
  const o = overview.data;
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.ecAnalyticsTitle} hint={`${t.ecAnalyticsHint} · ${formatDateTime(o.calculatedAtUtc, lang)}`}>
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <CountList title={t.ecAvailabilityBreakdown} items={o.byAvailability} />
          <CountList title={t.ecMaintenanceBacklog} items={[
            { key: t.ecOpen, count: Math.max(0, o.openMaintenance - o.overdueMaintenance - o.awaitingReturnToService) },
            { key: t.ecOverdueMaintenance, count: o.overdueMaintenance },
            { key: t.ecAwaitingRts, count: o.awaitingReturnToService },
          ]} />
          <CountList title={t.ecCalibrationStatus} items={[
            { key: t.ecCalibrationDueSoon, count: o.calibrationDueSoon },
            { key: t.ecCalibrationOverdue, count: o.calibrationOverdue },
            { key: t.ecCalibrationFailed, count: o.calibrationFailedOrOutOfTolerance },
            { key: t.ecCalibrationMissing, count: o.calibrationMissing },
            { key: t.ecCalibrationNotAssessed, count: o.calibrationNotAssessed },
          ]} />
        </div>
        <div className="mt-4 grid gap-2 sm:grid-cols-2">
          <button type="button" onClick={() => onOpenTab('maintenance')} className="min-h-[44px] rounded border border-[var(--border)] p-3 text-start text-xs hover:border-[var(--accent)]">{t.ecCapacityNotCalculated}</button>
          <button type="button" onClick={() => onOpenTab('usage')} className="min-h-[44px] rounded border border-[var(--border)] p-3 text-start text-xs hover:border-[var(--accent)]">{t.ecUtilizationNotCalculated}</button>
        </div>
        <ul className="mt-4 flex list-disc flex-col gap-2 ps-5 text-xs st-mute">
          {serverTextList(t, o.dataNoteCodes, o.dataNotes).map((note, i) => <li key={i}>{note}</li>)}
        </ul>
      </Section>
    </div>
  );
}

// ---------- Registration wizard ----------

function RegisterEquipmentDialog({ orgId, branches, onClose, onDone }: {
  orgId: string; branches: BranchRow[]; onClose: () => void; onDone: (id: string) => void;
}) {
  const { t } = useLang();
  const [step, setStep] = useState(1);
  const [form, setForm] = useState({
    name: '', model: '', serial: '', assetTag: '', category: '', manufacturer: '',
    branchId: '', location: '', criticality: 'Normal', vendor: '', warrantyEndDate: '',
    calibrationApplicability: 'NotAssessed', requiresReturnToService: false, reason: '',
  });
  const action = useAction();
  const [fieldError, setFieldError] = useState<string | null>(null);

  function set<K extends keyof typeof form>(key: K, value: typeof form[K]) {
    setForm((f) => ({ ...f, [key]: value }));
  }

  async function submit() {
    if (!form.name.trim() || !form.serial.trim()) {
      setFieldError(t.ecFieldRequired);
      setStep(1);
      return;
    }
    setFieldError(null);
    await action.run(async () => {
      const created = await api<EquipmentRow>(`/orgs/${orgId}/equipment-center/equipment`, {
        method: 'POST',
        body: JSON.stringify({
          name: form.name.trim(), model: form.model.trim() || null,
          serial: form.serial.trim(), assetTag: form.assetTag.trim() || null,
          category: form.category.trim() || null, manufacturer: form.manufacturer.trim() || null,
          branchId: form.branchId || null, location: form.location.trim() || null,
          criticality: form.criticality, vendor: form.vendor.trim() || null,
          warrantyEndDate: form.warrantyEndDate || null,
          calibrationApplicability: form.calibrationApplicability,
          requiresReturnToService: form.requiresReturnToService,
          reason: form.reason.trim() || null,
        }),
      });
      onDone(created.equipmentId);
    });
  }

  return (
    <Dialog title={t.ecRegisterTitle} onClose={onClose}>
      <div className="flex flex-col gap-3">
        <ol className="grid grid-cols-2 gap-1.5 text-xs sm:grid-cols-4" aria-label={t.ecRegisterTitle}>
          {[t.ecStepIdentity, t.ecStepScope, t.ecStepPolicy, t.ecStepReview].map((label, i) => (
            <li key={label} className={`rounded px-2 py-1.5 ${step === i + 1 ? 'bg-[var(--accent-soft)] font-semibold text-[var(--accent-ink)]' : 'bg-[var(--surface-tint)] st-mute'}`}>
              {i + 1}. {label}
            </li>
          ))}
        </ol>
        {fieldError ? <p className="text-xs text-[var(--err)]" role="alert">{fieldError}</p> : null}
        {action.error ? <ErrorBox error={action.error} /> : null}

        {step === 1 ? (
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={`${t.ecName} *`}><TextInput value={form.name} onChange={(e) => set('name', e.target.value)} maxLength={200} required /></Field>
            <Field label={t.ecSerial + ' *'}><TextInput value={form.serial} onChange={(e) => set('serial', e.target.value)} maxLength={100} required className="tnum" /></Field>
            <Field label={t.ecModel}><TextInput value={form.model} onChange={(e) => set('model', e.target.value)} maxLength={100} /></Field>
            <Field label={t.ecAssetTag}><TextInput value={form.assetTag} onChange={(e) => set('assetTag', e.target.value)} maxLength={64} className="tnum" /></Field>
            <Field label={t.ecCategory}><TextInput value={form.category} onChange={(e) => set('category', e.target.value)} maxLength={80} /></Field>
            <Field label={t.ecManufacturer}><TextInput value={form.manufacturer} onChange={(e) => set('manufacturer', e.target.value)} maxLength={120} /></Field>
            <p className="text-xs st-mute sm:col-span-2">{t.ecRegisterHint}</p>
          </div>
        ) : step === 2 ? (
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={t.ecBranch}>
              <Select value={form.branchId} onChange={(e) => set('branchId', e.target.value)}>
                <option value="">{t.ecAll}</option>
                {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
              </Select>
            </Field>
            <Field label={t.ecLocation}><TextInput value={form.location} onChange={(e) => set('location', e.target.value)} maxLength={200} /></Field>
            <Field label={t.ecCriticality}>
              <Select value={form.criticality} onChange={(e) => set('criticality', e.target.value)}>
                {['Low', 'Normal', 'High', 'Critical'].map((s) => <option key={s} value={s}>{levelLabel(t, s)}</option>)}
              </Select>
            </Field>
            <Field label={t.ecVendor}><TextInput value={form.vendor} onChange={(e) => set('vendor', e.target.value)} maxLength={120} /></Field>
            <Field label={t.ecWarrantyEnd}><DateInput  value={form.warrantyEndDate} onChange={(e) => set('warrantyEndDate', e.target.value)} dir="ltr" /></Field>
          </div>
        ) : step === 3 ? (
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={t.ecCalibrationApp}>
              <Select value={form.calibrationApplicability} onChange={(e) => set('calibrationApplicability', e.target.value)}>
                <option value="NotAssessed">{t.ecCalNotAssessed}</option>
                <option value="NotRequired">{t.ecCalNotRequired}</option>
                <option value="Required">{t.ecCalRequired}</option>
              </Select>
            </Field>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={form.requiresReturnToService} onChange={(e) => set('requiresReturnToService', e.target.checked)} />
              {t.ecRequiresRts}
            </label>
            <div className="sm:col-span-2"><Field label={t.ecReason}><TextInput value={form.reason} onChange={(e) => set('reason', e.target.value)} maxLength={1000} /></Field></div>
            <p className="text-xs st-mute sm:col-span-2">{t.ecRequiresRtsHint}</p>
          </div>
        ) : (
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
            <p className="font-semibold">{form.name || '—'} · <span className="tnum">{form.serial || '—'}</span></p>
            <p className="mt-1 text-xs st-mute">{[form.category, form.manufacturer, form.model].filter(Boolean).join(' · ')}</p>
            <p className="mt-1 text-xs st-mute">{branches.find((b) => b.branchId === form.branchId)?.name ?? '—'} · {form.location || '—'}</p>
            <p className="mt-1 text-xs st-mute">{t.ecCalibrationApp}: {form.calibrationApplicability === 'Required' ? t.ecCalRequired : form.calibrationApplicability === 'NotRequired' ? t.ecCalNotRequired : form.calibrationApplicability === 'NotAssessed' ? t.ecCalNotAssessed : form.calibrationApplicability} · {t.ecCriticality}: {levelLabel(t, form.criticality)}</p>
            <p className="mt-2 text-xs st-mute">{t.ecReviewHint}</p>
          </div>
        )}

        <div className="flex flex-wrap items-center justify-end gap-2 border-t border-[var(--border)] pt-3">
          <SecondaryButton type="button" onClick={onClose}>{t.ecCancel}</SecondaryButton>
          {step > 1 ? <SecondaryButton type="button" onClick={() => setStep(step - 1)}>{t.ecBack}</SecondaryButton> : null}
          {step < 4 ? <Button type="button" onClick={() => {
            if (step === 1 && (!form.name.trim() || !form.serial.trim())) {
              setFieldError(t.ecFieldRequired);
              return;
            }
            setFieldError(null);
            setStep(step + 1);
          }}>{t.ecNext}</Button> : <Button type="button" disabled={action.busy} onClick={() => void submit()}>{t.ecSubmit}</Button>}
        </div>
      </div>
    </Dialog>
  );
}

// ---------- Equipment detail workspace ----------

function MemberName({ id, roster }: { id?: string | null; roster: MemberRow[] }) {
  if (!id) return <>—</>;
  return <>{roster.find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8)}</>;
}

function KeyValue({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs st-mute">{label}</dt>
      <dd className="mt-0.5 break-words text-sm">{children}</dd>
    </div>
  );
}

function EquipmentDetailPage({ orgId, equipmentId }: { orgId: string; equipmentId: string }) {
  const { t, lang } = useLang();
  const detail = useApi<EquipmentDetail>(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}`);
  const roster = useApi<MemberRow[]>(`/orgs/${orgId}/members`);
  const branches = useApi<BranchRow[]>(`/orgs/${orgId}/branches`);
  const workcells = useApi<WorkcellRow[]>(`/orgs/${orgId}/enterprise/workcells`);
  const can = useEffectivePermissions(orgId);
  const canManage = can('equipment.manage');
  const canMaintain = can('maintenance.execute');
  const canDowntime = can('downtime.record');
  const canRetire = can('equipment.retire');
  const canApproveCalibration = can('equipment.calibrate.approve');
  const canRts = can('equipment.return-to-service');

  if (detail.loading) return <Page title={t.ecTitle}><Skeleton lines={10} /></Page>;
  if (detail.error) return <Page title={t.ecTitle}><ErrorBox error={detail.error} onRetry={detail.refresh} /></Page>;
  if (!detail.data) return <Page title={t.ecTitle}><Empty>{t.ecNoEquipment}</Empty></Page>;
  const data = detail.data;
  const eq = data.equipment;
  const refresh = () => detail.refresh();

  return (
    <Page
      title={eq.name}
      eyebrow={<span className="tnum">{t.ecEquipment} · {eq.serial}</span>}
      description={[eq.category, eq.manufacturer, eq.model, eq.branchName, eq.location].filter(Boolean).join(' · ')}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <Link to={`/org/${orgId}/equipment-center?tab=registry`} className="text-sm underline-offset-4 hover:underline">{t.ecBackToRegistry}</Link>
          <Link to={`/org/${orgId}/audit?resourceKind=equipment&resourceId=${eq.equipmentId}`} className="text-sm underline-offset-4 hover:underline">{t.ecAudit}</Link>
        </div>
      }
    >
      <div className="grid gap-4 lg:grid-cols-[minmax(0,2fr)_minmax(17rem,1fr)]">
        <div className="flex min-w-0 flex-col gap-4">
          <AvailabilityPanel availability={data.availability} />
          <IdentityPanel equipment={eq} />
          <LocationPanel data={data} workcells={workcells.data ?? []} branches={branches.data ?? []} roster={roster.data ?? []} canManage={canManage} />
          <AvailabilityCalendarPanel data={data} />
          <CapabilitiesPanel orgId={orgId} equipmentId={equipmentId} capabilities={data.capabilities} canManage={canManage} onChanged={refresh} />
          <IncidentsPanel orgId={orgId} equipmentId={equipmentId} data={data} roster={roster.data ?? []} canRecord={canDowntime} onChanged={refresh} />
          <MaintenancePanel orgId={orgId} data={data} roster={roster.data ?? []} canManage={canManage} canExecute={canMaintain} onChanged={refresh} />
          <CalibrationPanel orgId={orgId} equipmentId={equipmentId} calibrations={data.calibrations} canManage={canManage} canApprove={canApproveCalibration} onChanged={refresh} />
          <RestrictionsPanel orgId={orgId} equipmentId={equipmentId} restrictions={data.restrictions} canManage={canManage} onChanged={refresh} />
          <RtsPanel orgId={orgId} equipmentId={equipmentId} data={data} canDecide={canRts} onChanged={refresh} />
          <UsagePanelDetail data={data} />
          <EligibilityPanel orgId={orgId} equipmentId={equipmentId} roster={roster.data ?? []} />
          <Section title={t.ecDocuments} hint={t.ecDocumentsHint}>
            <LinkedDocs targetKind="Equipment" targetId={equipmentId} />
            <p className="mt-2 text-xs st-faint">
              <Link to={`/org/${orgId}/equipment?eqq=${encodeURIComponent(eq.serial)}`} className="underline">{t.ecOpenLegacyEquipment}</Link>
            </p>
          </Section>
        </div>

        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.ecAvailability} hint={t.ecAvailabilityHint}>
            <div className="flex flex-wrap items-center gap-2">
              <Pill tone={stateTone(data.availability.state)}>{stateLabel(t, data.availability.state)}</Pill>
              <Pill tone={lifecycleTone(eq.lifecycle)}>{eq.lifecycle}</Pill>
              <Pill tone={criticalityTone(eq.criticality)}>{eq.criticality}</Pill>
            </div>
            <p className="mt-2 text-xs st-mute">{availabilityText(t, lang, data.availability.summaryCode, data.availability.summary, data.availability.summaryValues)}</p>
            <p className="tnum mt-2 text-xs st-faint">{t.ecDataCompleteness}: {data.availability.dataCompleteness}</p>
            <p className="tnum mt-1 text-xs st-faint">{formatDateTime(data.availability.calculatedAtUtc, lang)}</p>
          </Section>

          <LifecycleActions orgId={orgId} detail={data} workcells={workcells.data ?? []} branches={branches.data ?? []} canManage={canManage} canRetire={canRetire} onChanged={refresh} />

          <Section title={t.ecDataNotes} hint={t.ecDataNotesHint}>
            {data.dataNotes.length === 0 ? <Empty>{t.ecNoData}</Empty> : (
              <ul className="flex list-disc flex-col gap-2 ps-5 text-xs st-mute">
                {serverTextList(t, data.dataNoteCodes, data.dataNotes).map((n, i) => <li key={i}>{n}</li>)}
              </ul>
            )}
          </Section>
        </div>
      </div>
    </Page>
  );
}

function AvailabilityPanel({ availability }: { availability: Availability }) {
  const { t, lang } = useLang();
  return (
    <Section title={t.ecAvailability} hint={t.ecAvailabilityHint}>
      <div className="flex flex-wrap items-center gap-2">
        <Pill tone={stateTone(availability.state)}>{stateLabel(t, availability.state)}</Pill>
        <span className="text-xs st-faint">{t.ecDataCompleteness}: {availability.dataCompleteness}</span>
        <span className="tnum text-xs st-faint">{formatDateTime(availability.calculatedAtUtc, lang)}</span>
      </div>
      <p className="mt-2 text-sm st-mute">{availabilityText(t, lang, availability.summaryCode, availability.summary, availability.summaryValues)}</p>
      {availability.reasons.length > 0 ? (
        <ul className="mt-3 flex flex-col gap-1.5">
          {availability.reasons.map((r, i) => (
            <li key={`${r.code}-${i}`} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 ps-3 text-xs shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${severityTone(r.severity) === 'err' ? 'bg-[var(--err)]' : severityTone(r.severity) === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`}
              />
              <div className="flex flex-wrap items-center gap-1.5">
                <Pill tone={severityTone(r.severity)}>{r.severity}</Pill>
                <span className="tnum font-semibold" dir="ltr">{r.code}</span>
                {r.sinceUtc ? <span className="tnum st-faint">{t.ecSince}: {formatDateTime(r.sinceUtc, lang)}</span> : null}
              </div>
              <p className="mt-1 st-mute">{availabilityText(t, lang, r.messageCode, r.message, r.values)}</p>
            </li>
          ))}
        </ul>
      ) : <p className="mt-2 text-xs st-faint">{t.ecNoData}</p>}
      {availability.unknowns.length > 0 ? (
        <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2 text-xs">
          <p className="font-semibold text-[var(--warn)]">{t.ecUnknowns}</p>
          <ul className="mt-1 list-disc ps-4">{availability.unknowns.map((u, i) => <li key={i}>{serverText(t, availability.unknownCodes?.[i], u)}</li>)}</ul>
        </div>
      ) : null}
    </Section>
  );
}

function IdentityPanel({ equipment }: { equipment: EquipmentRow }) {
  const { t, lang } = useLang();
  return (
    <Section title={t.ecIdentity} hint={t.ecIdentityHint}>
      <dl className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <KeyValue label={t.ecName}>{equipment.name}</KeyValue>
        <KeyValue label={t.ecSerial}><span className="tnum" dir="ltr">{equipment.serial}</span></KeyValue>
        <KeyValue label={t.ecAssetTag}><span className="tnum" dir="ltr">{equipment.assetTag ?? '—'}</span></KeyValue>
        <KeyValue label={t.ecModel}>{equipment.model ?? '—'}</KeyValue>
        <KeyValue label={t.ecManufacturer}>{equipment.manufacturer ?? '—'}</KeyValue>
        <KeyValue label={t.ecCategory}>{equipment.category ?? '—'}</KeyValue>
        <KeyValue label={t.ecBranch}>{equipment.branchName ?? '—'}</KeyValue>
        <KeyValue label={t.ecLocation}>{equipment.location ?? '—'}</KeyValue>
        <KeyValue label={t.ecCriticality}><Pill tone={criticalityTone(equipment.criticality)}>{levelLabel(t, equipment.criticality)}</Pill></KeyValue>
        <KeyValue label={t.ecStatus}>{countLabel(t, equipment.status)}</KeyValue>
        <KeyValue label={t.ecCalibrationApp}>{equipment.calibrationApplicability === 'Required' ? t.ecCalRequired : equipment.calibrationApplicability === 'NotRequired' ? t.ecCalNotRequired : equipment.calibrationApplicability === 'NotAssessed' ? t.ecCalNotAssessed : equipment.calibrationApplicability}</KeyValue>
        <KeyValue label={t.ecRequiresRts}>{equipment.requiresReturnToService ? t.ecRequired : t.ecOptional}</KeyValue>
        <KeyValue label={t.ecCreatedAt}>{formatDateTime(equipment.createdAtUtc, lang)}</KeyValue>
        <KeyValue label={t.ecCommissionedAt}>{equipment.commissionedAtUtc ? formatDateTime(equipment.commissionedAtUtc, lang) : '—'}</KeyValue>
        <KeyValue label={t.ecUpdated}>{formatDateTime(equipment.updatedAtUtc ?? equipment.createdAtUtc, lang)}</KeyValue>
      </dl>
    </Section>
  );
}

function LifecycleActions({ orgId, detail, workcells, branches, canManage, canRetire, onChanged }: {
  orgId: string; detail: EquipmentDetail; workcells: WorkcellRow[]; branches: BranchRow[];
  canManage: boolean; canRetire: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const mutation = useAction();
  const eq = detail.equipment;
  const [commissionNote, setCommissionNote] = useState('');
  const [cellId, setCellId] = useState('');
  const [cellReason, setCellReason] = useState('');
  const [relocateBranch, setRelocateBranch] = useState(eq.branchId ?? '');
  const [relocateLocation, setRelocateLocation] = useState(eq.location ?? '');
  const [relocateReason, setRelocateReason] = useState('');
  const [retireReason, setRetireReason] = useState('');
  const [retireConfirm, setRetireConfirm] = useState(false);

  if (!canManage && !canRetire) return null;
  return (
    <Section title={t.ecActions} hint={t.ecActionsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {mutation.saved ? <p className="mb-2 text-xs st-mute" role="status">{t.ecSaved}</p> : null}
      <div className="flex flex-col gap-4">
        {eq.lifecycle === 'Registered' && canManage ? (
          <details>
            <summary className="flex min-h-[44px] cursor-pointer items-center text-sm font-semibold">{t.ecCommission}</summary>
            <div className="mt-2 flex flex-col gap-2">
              <Field label={t.ecCommissionNote}><TextInput value={commissionNote} onChange={(e) => setCommissionNote(e.target.value)} maxLength={1000} /></Field>
              <Button type="button" disabled={mutation.busy} onClick={() => void mutation.run(
                () => api(`/orgs/${orgId}/equipment-center/equipment/${eq.equipmentId}/commission`, { method: 'POST', body: JSON.stringify({ note: commissionNote.trim() || null }) }),
                onChanged,
              )}>{t.ecCommission}</Button>
            </div>
          </details>
        ) : null}
        {canManage && eq.lifecycle !== 'Retired' ? (
          <details>
            <summary className="flex min-h-[44px] cursor-pointer items-center text-sm font-semibold">{t.ecAssignWorkcell}</summary>
            <p className="mt-1 text-xs st-faint">{t.ecAssignWorkcellHint}</p>
            <div className="mt-2 flex flex-col gap-2">
              <Select value={cellId} onChange={(e) => setCellId(e.target.value)} aria-label={t.ecWorkcell}>
                <option value="">{t.ecAll}</option>
                {workcells.filter((w) => w.isActive).map((w) => <option key={w.workcellId} value={w.workcellId}>{w.name}</option>)}
              </Select>
              <TextInput value={cellReason} onChange={(e) => setCellReason(e.target.value)} placeholder={t.ecReason} maxLength={1000} />
              <Button type="button" disabled={mutation.busy || cellReason.trim().length < 3} onClick={() => void mutation.run(
                () => api(`/orgs/${orgId}/equipment-center/equipment/${eq.equipmentId}/workcell`, { method: 'POST', body: JSON.stringify({ workcellId: cellId || null, reason: cellReason.trim() }) }),
                onChanged,
              )}>{t.ecAssignWorkcell}</Button>
            </div>
          </details>
        ) : null}
        {canManage && eq.lifecycle !== 'Retired' ? (
          <details>
            <summary className="flex min-h-[44px] cursor-pointer items-center text-sm font-semibold">{t.ecRelocate}</summary>
            <div className="mt-2 flex flex-col gap-2">
              <Select value={relocateBranch} onChange={(e) => setRelocateBranch(e.target.value)} aria-label={t.ecNewBranch}>
                <option value="">{t.ecAll}</option>
                {branches.map((b) => <option key={b.branchId} value={b.branchId}>{b.name}</option>)}
              </Select>
              <TextInput value={relocateLocation} onChange={(e) => setRelocateLocation(e.target.value)} placeholder={t.ecNewLocation} maxLength={200} />
              <TextInput value={relocateReason} onChange={(e) => setRelocateReason(e.target.value)} placeholder={t.ecReason} maxLength={1000} />
              <Button type="button" disabled={mutation.busy || relocateReason.trim().length < 3} onClick={() => void mutation.run(
                () => api(`/orgs/${orgId}/equipment-center/equipment/${eq.equipmentId}/relocate`, { method: 'POST', body: JSON.stringify({ branchId: relocateBranch || null, location: relocateLocation.trim() || null, reason: relocateReason.trim() }) }),
                onChanged,
              )}>{t.ecRelocate}</Button>
            </div>
          </details>
        ) : null}
        {canRetire && eq.lifecycle !== 'Retired' ? (
          <details>
            <summary className="flex min-h-[44px] cursor-pointer items-center text-sm font-semibold text-[var(--err)]">{t.ecRetire}</summary>
            <p className="mt-1 text-xs st-faint">{t.ecRetireHint}</p>
            <div className="mt-2 flex flex-col gap-2">
              <TextInput value={retireReason} onChange={(e) => setRetireReason(e.target.value)} placeholder={t.ecReason} maxLength={1000} />
              <Button type="button" disabled={mutation.busy || retireReason.trim().length < 3} onClick={() => setRetireConfirm(true)}>{t.ecRetire}</Button>
            </div>
          </details>
        ) : null}
        {retireConfirm ? (
          <ConfirmDialog
            title={t.ecRetire}
            body={<span className="tnum">{retireReason.trim()}</span>}
            confirmLabel={t.ecRetire}
            cancelLabel={t.ecCancel}
            busy={mutation.busy}
            onConfirm={() => {
              const reason = retireReason.trim();
              setRetireConfirm(false);
              void mutation.run(
                () => api(`/orgs/${orgId}/equipment-center/equipment/${eq.equipmentId}/retire`, { method: 'POST', body: JSON.stringify({ reason }) }),
                onChanged,
              );
            }}
            onCancel={() => setRetireConfirm(false)}
          />
        ) : null}
      </div>
    </Section>
  );
}

function LocationPanel({ data, workcells, branches, roster, canManage }: {
  data: EquipmentDetail; workcells: WorkcellRow[]; branches: BranchRow[];
  roster: MemberRow[]; canManage: boolean;
}) {
  const { t, lang } = useLang();
  return (
    <Section title={t.ecLocationAndWorkcell} hint={t.ecLocationWorkcellHint}>
      <div className="flex flex-wrap gap-1.5">
        {data.workcells.length === 0 ? <span className="text-xs st-faint">{t.ecNoWorkcells}</span> : data.workcells.map((w) => (
          <Pill key={w.workcellId} tone={w.isActive ? 'ok' : 'mute'}>{w.name}{w.code ? ` · ${w.code}` : ''}</Pill>
        ))}
      </div>
      <dl className="mt-3 grid gap-3 sm:grid-cols-2">
        <KeyValue label={t.ecBranch}>{data.equipment.branchName ?? '—'}</KeyValue>
        <KeyValue label={t.ecLocation}>{data.equipment.location ?? '—'}</KeyValue>
      </dl>
      {data.locationHistory.length === 0 ? (
        <p className="mt-3 text-xs st-faint" role="status">{t.ecNoItems}</p>
      ) : (
        <div className="mt-3 overflow-x-auto" role="region" aria-label={t.ecLocationHistory} tabIndex={0}>
          <table className="w-full min-w-[30rem] border-collapse text-xs">
            <TableCaption>{t.ecLocationHistory}</TableCaption>
            <thead><tr className="border-b border-[var(--border)] st-mute">
              <th scope="col" className="p-1.5 text-start">{t.ecChangedAt}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecBranch}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecWorkcell}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecLocation}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecReason}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecChangedBy}</th>
            </tr></thead>
            <tbody>
              {data.locationHistory.map((h) => (
                <tr key={h.historyId} className="border-b border-[var(--border)] last:border-0">
                  <td className="p-1.5 tnum">{formatDateTime(h.recordedAtUtc, lang)}</td>
                  <td className="p-1.5">{branches.find((b) => b.branchId === h.branchId)?.name ?? '—'}</td>
                  <td className="p-1.5">{workcells.find((w) => w.workcellId === h.workcellId)?.name ?? '—'}</td>
                  <td className="p-1.5">{h.location ?? '—'}</td>
                  <td className="p-1.5">{h.reason}</td>
                  <td className="p-1.5"><MemberName id={h.recordedByMembershipId} roster={roster} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {!canManage ? <p className="mt-2 text-xs st-faint">{t.ecForbidden}</p> : null}
    </Section>
  );
}

function AvailabilityCalendarPanel({ data }: { data: EquipmentDetail }) {
  const { t, lang } = useLang();
  const today = new Date();
  today.setUTCHours(0, 0, 0, 0);
  const days = Array.from({ length: 28 }, (_, i) => {
    const d = new Date(today.getTime() + i * 86400_000);
    return d.toISOString().slice(0, 10);
  });
  const todayIso = today.toISOString().slice(0, 10);
  const windows: { kind: string; label: string; from: string; to: string; source: string; open: boolean }[] = [];
  for (const d of data.downtime) {
    windows.push({
      kind: t.ecDowntimeWindow, label: d.reason,
      from: d.startedAtUtc.slice(0, 10),
      to: (d.endedAtUtc ?? new Date().toISOString()).slice(0, 10),
      source: d.downtimeId, open: d.isOpen,
    });
  }
  for (const m of data.maintenance) {
    if (m.status === 'Cancelled') continue;
    windows.push({
      kind: t.ecMaintenanceWindow, label: m.title,
      from: (m.startedAtUtc ?? `${m.dueDate}T00:00:00Z`).slice(0, 10),
      to: (m.completedAtUtc ?? (m.status === 'Open' ? `${m.dueDate}T00:00:00Z` : new Date().toISOString())).slice(0, 10),
      source: m.orderId, open: m.status === 'InProgress' || m.status === 'Blocked' || m.status === 'AwaitingParts' || m.status === 'AwaitingService',
    });
  }
  for (const c of data.calibrations.filter((x) => x.isCurrentApproved && x.dueAt)) {
    windows.push({ kind: t.ecCalibrationDueWindow, label: `${c.kind} · ${formatDateOnly(c.dueAt!, lang)}`, from: c.dueAt!, to: c.dueAt!, source: c.calibrationId, open: false });
  }
  for (const a of data.plannedWorkcellAllocations) {
    windows.push({ kind: t.ecPlannedWorkcellWindow, label: `${a.workcellName} · ${a.planName}`, from: a.startUtc.slice(0, 10), to: a.endUtc.slice(0, 10), source: a.allocationId, open: false });
  }
  const visible = windows.filter((w) => w.to >= days[0] && w.from <= days[days.length - 1]);
  const byDay = new Map<string, typeof visible>();
  for (const day of days) {
    byDay.set(day, visible.filter((w) => w.from <= day && w.to >= day));
  }
  return (
    <Section title={t.ecCalendar} hint={t.ecCalendarHint}>
      <div className="mb-2 flex flex-wrap gap-1.5 text-xs">
        <Pill tone="err">{t.ecDowntimeWindow}</Pill>
        <Pill tone="warn">{t.ecMaintenanceWindow}</Pill>
        <Pill tone="info">{t.ecCalibrationDueWindow}</Pill>
        <Pill tone="mute">{t.ecPlannedWorkcellWindow}</Pill>
      </div>
      {visible.length === 0 ? <Empty>{t.ecNoIntervals}</Empty> : (
        <>
          <div className="grid grid-cols-4 gap-1.5 sm:grid-cols-7" aria-hidden>
            {days.map((day) => {
              const items = byDay.get(day) ?? [];
              const weekday = new Date(`${day}T00:00:00Z`).getUTCDay();
              const weekend = weekday === 0 || weekday === 6;
              const isToday = day === todayIso;
              const dotFor = (kind: string) =>
                kind === t.ecDowntimeWindow ? 'bg-[var(--err)]'
                  : kind === t.ecMaintenanceWindow ? 'bg-[var(--warn)]'
                    : kind === t.ecCalibrationDueWindow ? 'bg-[var(--info)]'
                      : 'bg-[var(--ink-3)]';
              return (
                <div
                  key={day}
                  title={items.length > 0 ? `${formatDateOnly(day, lang)} · ${items.length}` : formatDateOnly(day, lang)}
                  className={`relative min-h-[4rem] rounded-[var(--r-sm)] border p-1.5 text-[0.65rem] transition-[border-color,box-shadow] duration-[var(--dur-std)] ${isToday ? 'border-[var(--accent)] bg-[var(--accent-soft)] shadow-[var(--shadow-1)]' : weekend ? 'border-[var(--border)] bg-[var(--bg)]' : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'}`}
                >
                  <span className="flex items-center justify-between gap-1">
                    <span className="tnum block font-bold">{day.slice(8)}</span>
                    {isToday ? (
                      <span className="rounded-[var(--r-pill)] bg-[var(--accent)] px-1 text-[0.55rem] font-bold text-[var(--on-accent)]">
                        {t.ecToday}
                      </span>
                    ) : (
                      <span className="tnum text-[0.55rem] st-faint">{day.slice(5, 7)}</span>
                    )}
                  </span>
                  <span className="mt-1 flex flex-wrap items-center gap-0.5">
                    {items.slice(0, 3).map((w, i) => (
                      <span key={`${day}-${i}`} title={`${w.kind}: ${w.label}`} className={`inline-block h-1.5 w-1.5 rounded-full ${dotFor(w.kind)}`} />
                    ))}
                    {items.length > 3 ? <span className="tnum text-[0.55rem] font-semibold st-mute">+{items.length - 3}</span> : null}
                  </span>
                  {items.length > 0 ? (
                    <span className="tnum absolute end-1 bottom-1 inline-flex h-3.5 min-w-[0.875rem] items-center justify-center rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-1 text-[0.55rem] font-semibold st-mute">
                      {items.length}
                    </span>
                  ) : null}
                </div>
              );
            })}
          </div>
          <details className="mt-3">
            <summary className="flex min-h-[44px] cursor-pointer items-center text-xs font-semibold">{t.ecCalendarText}</summary>
            <ul className="mt-1 flex flex-col gap-1 text-xs">
              {visible.map((w, i) => (
                <li key={`${w.source}-${i}`} className="rounded border border-[var(--border)] p-1.5">
                  <span className="font-semibold">{w.kind}</span>
                  <span className="tnum ms-2">{formatDateOnly(w.from, lang)} → {formatDateOnly(w.to, lang)}{w.open ? ` (${t.ecOpenEnded})` : ''}</span>
                  <span className="ms-2 st-mute">{w.label}</span>
                  <span className="tnum ms-2 st-faint">{t.ecSourceLabel}: {w.source.slice(0, 8)}</span>
                </li>
              ))}
            </ul>
          </details>
        </>
      )}
    </Section>
  );
}

function CapabilitiesPanel({ orgId, equipmentId, capabilities, canManage, onChanged }: {
  orgId: string; equipmentId: string; capabilities: Capability[]; canManage: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [open, setOpen] = useState(false);
  const [operationCode, setOperationCode] = useState('');
  const [source, setSource] = useState('');
  const [sourceReference, setSourceReference] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(new Date().toISOString().slice(0, 10));
  const [effectiveTo, setEffectiveTo] = useState('');
  const [approved, setApproved] = useState(false);
  const mutation = useAction();

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!operationCode.trim() || source.trim().length < 3) return;
    void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/capabilities`, {
      method: 'POST',
      body: JSON.stringify({
        operationCode: operationCode.trim(), source: source.trim(),
        sourceReference: sourceReference.trim() || null, approved,
        effectiveFrom, effectiveTo: effectiveTo || null, notes: null,
      }),
    }), () => { setOpen(false); setOperationCode(''); setSource(''); setSourceReference(''); setEffectiveTo(''); setApproved(false); onChanged(); });
  }

  return (
    <Section title={t.ecCapabilities} hint={t.ecCapabilitiesHint} action={canManage ? <SecondaryButton type="button" onClick={() => setOpen(!open)}>{t.ecAddCapability}</SecondaryButton> : null}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {open ? (
        <form onSubmit={submit} className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
          <Field label={t.ecOperationCode}><TextInput value={operationCode} onChange={(e) => setOperationCode(e.target.value)} maxLength={100} required /></Field>
          <Field label={t.ecSource}><TextInput value={source} onChange={(e) => setSource(e.target.value)} maxLength={200} required /></Field>
          <Field label={t.ecSourceReference}><TextInput value={sourceReference} onChange={(e) => setSourceReference(e.target.value)} maxLength={500} /></Field>
          <Field label={t.ecEffectiveFrom}><DateInput  value={effectiveFrom} onChange={(e) => setEffectiveFrom(e.target.value)} dir="ltr" /></Field>
          <Field label={t.ecEffectiveTo}><DateInput  value={effectiveTo} onChange={(e) => setEffectiveTo(e.target.value)} dir="ltr" /></Field>
          <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={approved} onChange={(e) => setApproved(e.target.checked)} />{t.ecApproved}</label>
          <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy}>{t.ecAddCapability}</Button></div>
        </form>
      ) : null}
      {capabilities.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-2">
          {capabilities.map((c) => (
            <li key={c.capabilityId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 text-xs shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="min-w-0">
                  <p className="font-semibold"><span className="tnum" dir="ltr">{c.operationCode}</span> · {c.source}</p>
                  <p className="tnum mt-0.5 st-faint">{formatDateOnly(c.effectiveFrom, lang)} → {c.effectiveTo ? formatDateOnly(c.effectiveTo, lang) : '—'} · {c.sourceReference ?? '—'}</p>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={c.status === 'Effective' ? 'ok' : c.status === 'NotApproved' ? 'warn' : 'mute'}>{c.status}</Pill>
                  {canManage ? (
                    <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void mutation.run(
                      () => api(`/orgs/${orgId}/equipment-center/capabilities/${c.capabilityId}/approval`, { method: 'POST', body: JSON.stringify({ approved: !c.approved, note: null }) }),
                      onChanged,
                    )}>{c.approved ? t.ecRevoke : t.ecApprove}</SecondaryButton>
                  ) : null}
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function incidentNext(status: string): string[] {
  switch (status) {
    case 'New': return ['Triaged', 'Cancelled'];
    case 'Triaged': return ['Investigating', 'Cancelled'];
    case 'Assigned': return ['Investigating', 'AwaitingParts', 'AwaitingService', 'Cancelled'];
    case 'Investigating': return ['UnderVerification', 'AwaitingParts', 'AwaitingService', 'Resolved', 'Cancelled'];
    case 'AwaitingParts': return ['Investigating', 'AwaitingService', 'Cancelled'];
    case 'AwaitingService': return ['Investigating', 'AwaitingParts', 'Cancelled'];
    case 'UnderVerification': return ['Resolved', 'Cancelled'];
    case 'Resolved': return ['Closed', 'Investigating'];
    case 'Closed': return ['Investigating'];
    case 'Cancelled': return ['Investigating'];
    default: return [];
  }
}

function IncidentsPanel({ orgId, equipmentId, data, roster, canRecord, onChanged }: {
  orgId: string; equipmentId: string; data: EquipmentDetail; roster: MemberRow[];
  canRecord: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [symptomCategory, setSymptomCategory] = useState('');
  const [description, setDescription] = useState('');
  const [severity, setSeverity] = useState('Medium');
  const [detectedAt, setDetectedAt] = useState('');
  const [startDowntime, setStartDowntime] = useState(true);
  const [expectedEnd, setExpectedEnd] = useState('');
  const [downtimeNotes, setDowntimeNotes] = useState('');

  function report(event: FormEvent) {
    event.preventDefault();
    if (symptomCategory.trim().length < 2 || description.trim().length < 5) return;
    void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/incidents`, {
      method: 'POST',
      body: JSON.stringify({
        symptomCategory: symptomCategory.trim(), description: description.trim(),
        severity, detectedAtUtc: detectedAt ? new Date(detectedAt).toISOString() : null,
        startDowntime, expectedEndAtUtc: expectedEnd ? new Date(expectedEnd).toISOString() : null,
        downtimeNotes: downtimeNotes.trim() || null,
      }),
    }), () => {
      setSymptomCategory(''); setDescription(''); setDetectedAt(''); setExpectedEnd(''); setDowntimeNotes(''); onChanged();
    });
  }

  const open = data.downtime.find((d) => d.isOpen);

  return (
    <Section title={t.ecIncidents} hint={t.ecQueueIncidentsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {canRecord ? (
        <details className="mb-3">
          <summary className="flex min-h-[44px] cursor-pointer items-center text-sm font-semibold">{t.ecReportIncident}</summary>
          <form onSubmit={report} className="mt-2 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
            <Field label={t.ecSymptom}><TextInput value={symptomCategory} onChange={(e) => setSymptomCategory(e.target.value)} maxLength={80} required /></Field>
            <Field label={t.ecSeverity}>
              <Select value={severity} onChange={(e) => setSeverity(e.target.value)}>
                {['Low', 'Medium', 'High', 'Critical'].map((s) => <option key={s} value={s}>{s}</option>)}
              </Select>
            </Field>
            <div className="sm:col-span-2"><Field label={t.ecIncidentDescription}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={4000} required /></Field></div>
            <Field label={t.ecDetectedAt}><DateTimeInput  value={detectedAt} onChange={(e) => setDetectedAt(e.target.value)} dir="ltr" /></Field>
            <Field label={t.ecExpectedEnd}><DateTimeInput  value={expectedEnd} onChange={(e) => setExpectedEnd(e.target.value)} dir="ltr" /></Field>
            <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={startDowntime} onChange={(e) => setStartDowntime(e.target.checked)} />{t.ecStartDowntime}</label>
            <Field label={t.ecDowntimeNotes}><TextInput value={downtimeNotes} onChange={(e) => setDowntimeNotes(e.target.value)} maxLength={2000} /></Field>
            <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy}>{t.ecReport}</Button></div>
          </form>
        </details>
      ) : null}

      {data.incidents.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-2">
          {data.incidents.map((i) => (
            <IncidentCard key={i.incidentId} orgId={orgId} incident={i} roster={roster} canRecord={canRecord} onChanged={onChanged} />
          ))}
        </ul>
      )}

      <div className="mt-4 border-t border-[var(--border)] pt-3">
        <p className="mb-2 text-sm font-semibold">{t.ecDowntime}</p>
        {open ? <OpenDowntimeForm orgId={orgId} downtime={open} canRecord={canRecord} onChanged={onChanged} /> : <p className="text-xs st-faint">{t.ecNoItems}</p>}
        {data.downtime.filter((d) => !d.isOpen).length > 0 ? (
          <ul className="mt-2 flex flex-col gap-1.5">
            {data.downtime.filter((d) => !d.isOpen).map((d) => (
              <li key={d.downtimeId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                <span className="tnum">{formatDateTime(d.startedAtUtc, lang)} → {d.endedAtUtc ? formatDateTime(d.endedAtUtc, lang) : '—'}</span>
                <span className="ms-2 st-faint">{d.reason}</span>
                {d.adjustmentCount > 0 ? <span className="tnum ms-2 st-faint">{t.ecAdjustments}: {d.adjustmentCount}</span> : null}
              </li>
            ))}
          </ul>
        ) : null}
      </div>
    </Section>
  );
}

function IncidentCard({ orgId, incident, roster, canRecord, onChanged }: {
  orgId: string; incident: Incident; roster: MemberRow[]; canRecord: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [memberId, setMemberId] = useState('');
  const [reason, setReason] = useState('');
  const [pendingStatus, setPendingStatus] = useState<string | null>(null);
  const next = incidentNext(incident.status);
  const needsReason = (s: string) => s === 'Resolved' || s === 'Closed' || s === 'Cancelled';

  function setStatus(status: string, note?: string) {
    return api(`/orgs/${orgId}/equipment-center/incidents/${incident.incidentId}/status`, {
      method: 'POST',
      body: JSON.stringify({ status, note: note ?? null }),
    });
  }

  return (
    <li className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="font-semibold">{incident.symptomCategory}</p>
          <p className="mt-1 st-mute">{incident.description}</p>
          <p className="tnum mt-1 st-faint">{formatDateTime(incident.reportedAtUtc, lang)} · {t.ecSeverity}: {incident.severity}</p>
          {incident.diagnosis ? <p className="mt-1"><strong>{t.ecDiagnosis}:</strong> {incident.diagnosis}</p> : null}
          {incident.confirmedCause ? <p className="mt-1"><strong>{t.ecConfirmedCause}:</strong> {incident.confirmedCause}</p> : null}
          <p className="mt-1 st-faint">{t.ecAssignedTo}: <MemberName id={incident.assignedMembershipId} roster={roster} /></p>
        </div>
        <div className="flex flex-col items-end gap-1.5">
          <Pill tone={severityTone(incident.severity)}>{incident.severity}</Pill>
          <Pill tone={incident.status === 'Closed' || incident.status === 'Resolved' ? 'ok' : 'warn'}>{incident.status}</Pill>
        </div>
      </div>
      {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      {canRecord && next.length > 0 ? (
        <div className="mt-2 flex flex-wrap items-center gap-1.5">
          {next.map((s) => (
            <SecondaryButton key={s} type="button" disabled={mutation.busy} onClick={() => {
              if (needsReason(s)) { setReason(''); setPendingStatus(s); }
              else void mutation.run(() => setStatus(s), onChanged);
            }}>{s}</SecondaryButton>
          ))}
        </div>
      ) : null}
      {canRecord && incident.status !== 'Closed' && incident.status !== 'Cancelled' ? (
        <div className="mt-2 grid gap-1.5 sm:grid-cols-[1fr_auto]">
          <Select value={memberId} onChange={(e) => setMemberId(e.target.value)} aria-label={t.ecAssignedTo}>
            <option value="">{t.ecUnassigned}</option>
            {roster.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
          <SecondaryButton type="button" disabled={mutation.busy || !memberId} onClick={() => void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/incidents/${incident.incidentId}/assign`, { method: 'POST', body: JSON.stringify({ membershipId: memberId, note: null }) }),
            onChanged,
          )}>{t.ecAssignedTo}</SecondaryButton>
        </div>
      ) : null}
      {pendingStatus ? (
        <ReasonDialog
          title={pendingStatus}
          reasonLabel={t.ecObservation}
          tooShortLabel={t.ecFieldRequired}
          reason={reason}
          onReasonChange={setReason}
          confirmLabel={t.ecConfirm}
          cancelLabel={t.ecCancel}
          busy={mutation.busy}
          onConfirm={() => {
            const target = pendingStatus;
            setPendingStatus(null);
            void mutation.run(() => setStatus(target, reason.trim()), onChanged);
          }}
          onCancel={() => setPendingStatus(null)}
        />
      ) : null}
    </li>
  );
}

function OpenDowntimeForm({ orgId, downtime, canRecord, onChanged }: {
  orgId: string; downtime: Downtime; canRecord: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [expectedEnd, setExpectedEnd] = useState('');
  const [extendReason, setExtendReason] = useState('');
  const [endNote, setEndNote] = useState('');
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-xs">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="font-semibold">{t.ecOpenDowntime} · {downtime.reason}</p>
        <Pill tone="err">{t.ecOpen}</Pill>
      </div>
      <p className="tnum mt-1 st-faint">{formatDateTime(downtime.startedAtUtc, lang)} → {downtime.expectedEndAtUtc ? formatDateTime(downtime.expectedEndAtUtc, lang) : '—'}</p>
      {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      {canRecord ? (
        <div className="mt-2 grid gap-1.5 sm:grid-cols-2">
          <DateTimeInput  value={expectedEnd} onChange={(e) => setExpectedEnd(e.target.value)} dir="ltr" aria-label={t.ecExpectedEnd} />
          <TextInput value={extendReason} onChange={(e) => setExtendReason(e.target.value)} placeholder={t.ecReason} maxLength={1000} />
          <SecondaryButton type="button" disabled={mutation.busy || extendReason.trim().length < 3} onClick={() => void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/downtime/${downtime.downtimeId}/extend`, {
              method: 'POST',
              body: JSON.stringify({ expectedEndAtUtc: expectedEnd ? new Date(expectedEnd).toISOString() : null, reason: extendReason.trim() }),
            }), onChanged,
          )}>{t.ecExtend}</SecondaryButton>
          <TextInput value={endNote} onChange={(e) => setEndNote(e.target.value)} placeholder={t.ecEndNote} maxLength={1000} />
          <SecondaryButton type="button" disabled={mutation.busy || endNote.trim().length < 3} onClick={() => void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/downtime/${downtime.downtimeId}/end`, {
              method: 'POST', body: JSON.stringify({ endedAtUtc: null, note: endNote.trim() }),
            }), onChanged,
          )}>{t.ecEndDowntime}</SecondaryButton>
        </div>
      ) : null}
    </div>
  );
}

interface InventoryItemOption { itemId: string; sku: string; name: string; unit: string }
interface InventoryMovementOption {
  movementId: string; itemId: string; type: string; quantity: number; unit: string;
  lot?: string | null; createdAtUtc: string;
}

function MaintenancePanel({ orgId, data, roster, canManage, canExecute, onChanged }: {
  orgId: string; data: EquipmentDetail; roster: MemberRow[]; canManage: boolean;
  canExecute: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const mutation = useAction();
  const [open, setOpen] = useState(false);
  const [title, setTitle] = useState('');
  const [kind, setKind] = useState('Corrective');
  const [priority, setPriority] = useState('Normal');
  const [dueDate, setDueDate] = useState(new Date().toISOString().slice(0, 10));
  const [policySource, setPolicySource] = useState('');
  const [incidentId, setIncidentId] = useState('');
  const [assignedMembershipId, setAssignedMembershipId] = useState('');
  const [requiresRts, setRequiresRts] = useState(false);
  const [notes, setNotes] = useState('');

  function create(event: FormEvent) {
    event.preventDefault();
    if (!title.trim() || !dueDate) return;
    void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${data.equipment.equipmentId}/work-orders`, {
      method: 'POST',
      body: JSON.stringify({
        title: title.trim(), notes: notes.trim() || null, dueDate, kind, priority,
        policySource: policySource.trim() || null, incidentId: incidentId || null,
        assignedMembershipId: assignedMembershipId || null, requiresReturnToService: requiresRts,
      }),
    }), () => { setOpen(false); setTitle(''); setPolicySource(''); setIncidentId(''); setAssignedMembershipId(''); setRequiresRts(false); setNotes(''); onChanged(); });
  }

  return (
    <Section title={t.ecMaintenance} hint={t.ecQueueMaintenanceHint}
      action={canManage ? <SecondaryButton type="button" onClick={() => setOpen(!open)}>{t.ecCreateWorkOrder}</SecondaryButton> : null}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {open ? (
        <form onSubmit={create} className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
          <Field label={t.ecWorkOrder}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} required /></Field>
          <Field label={t.ecKind}>
            <Select value={kind} onChange={(e) => setKind(e.target.value)}>
              {['Corrective', 'Inspection', 'Preventive'].map((s) => <option key={s} value={s}>{kindLabel(t, s)}</option>)}
            </Select>
          </Field>
          <Field label={t.ecPriority}>
            <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
              {['Low', 'Normal', 'High', 'Critical'].map((s) => <option key={s} value={s}>{levelLabel(t, s)}</option>)}
            </Select>
          </Field>
          <Field label={t.ecDueDate}><DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} dir="ltr" required /></Field>
          <Field label={t.ecPolicySource}><TextInput value={policySource} onChange={(e) => setPolicySource(e.target.value)} maxLength={300} /></Field>
          <Field label={t.ecAssignedTo}>
            <Select value={assignedMembershipId} onChange={(e) => setAssignedMembershipId(e.target.value)}>
              <option value="">{t.ecUnassigned}</option>
              {roster.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
            </Select>
          </Field>
          <Field label={t.ecIncidents}>
            <Select value={incidentId} onChange={(e) => setIncidentId(e.target.value)}>
              <option value="">—</option>
              {data.incidents.map((i) => <option key={i.incidentId} value={i.incidentId}>{i.symptomCategory} · {i.status}</option>)}
            </Select>
          </Field>
          <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={requiresRts} onChange={(e) => setRequiresRts(e.target.checked)} />{t.ecRequiresRts}</label>
          <div className="sm:col-span-2"><Field label={t.ecCompletionNote}><TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} /></Field></div>
          <p className="text-xs st-mute sm:col-span-2">{t.ecPolicySourceHint}</p>
          <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy}>{t.ecCreateWorkOrder}</Button></div>
        </form>
      ) : null}

      {data.maintenance.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-2">
          {data.maintenance.map((o) => (
            <OrderCard key={o.orderId} orgId={orgId} order={o} roster={roster} canExecute={canExecute}
              checklist={data.checklist.filter((c) => c.orderId === o.orderId)}
              parts={data.parts.filter((p) => p.orderId === o.orderId)}
              onChanged={onChanged} />
          ))}
        </ul>
      )}
    </Section>
  );
}

function OrderCard({ orgId, order, roster, canExecute, checklist, parts, onChanged }: {
  orgId: string; order: Maintenance; roster: MemberRow[]; canExecute: boolean;
  checklist: ChecklistItem[]; parts: Part[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [memberId, setMemberId] = useState(order.assignedMembershipId ?? '');
  const [pending, setPending] = useState<null | 'block' | 'complete'>(null);
  const [reason, setReason] = useState('');
  const [instruction, setInstruction] = useState('');
  const [procedureReference, setProcedureReference] = useState('');
  const [required, setRequired] = useState(true);
  const closed = order.status === 'Done' || order.status === 'Cancelled';

  function start() {
    return api(`/orgs/${orgId}/equipment-center/work-orders/${order.orderId}/start`, { method: 'POST' });
  }

  return (
    <li className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
      <span
        aria-hidden
        className={`absolute inset-y-0 start-0 w-1 ${order.status === 'Done' ? 'bg-[var(--ok)]' : order.status === 'Cancelled' ? 'bg-[var(--border-strong)]' : order.status === 'Blocked' ? 'bg-[var(--err)]' : order.status === 'AwaitingReturnToService' ? 'bg-[var(--warn)]' : 'bg-[var(--info)]'}`}
      />
      <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
        <div className="min-w-0">
          <p className="font-semibold">{order.title}</p>
          <div className="mt-1 flex flex-wrap items-center gap-1.5 text-[0.6875rem]">
            <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 font-semibold">{order.kind}</span>
            <span className={`inline-flex items-center rounded-[var(--r-pill)] px-1.5 py-0.5 font-semibold ${order.priority === 'Critical' ? 'bg-[var(--err-soft)] text-[var(--err)]' : order.priority === 'High' ? 'bg-[var(--warn-soft)] text-[var(--warn)]' : 'bg-[var(--surface-tint)] st-mute'}`}>
              {order.priority}
            </span>
            <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
              {t.ecDueDate}: {formatDateOnly(order.dueDate, lang)}
            </span>
          </div>
          <p className="tnum mt-1 st-faint">{t.ecAssignedTo}: <MemberName id={order.assignedMembershipId} roster={roster} /></p>
          {order.policySource ? <p className="mt-1 st-faint">{t.ecPolicySource}: {order.policySource}</p> : null}
          {order.workPerformed ? <p className="mt-1"><strong>{t.ecWorkPerformed}:</strong> {order.workPerformed}</p> : null}
          {order.blockedReason ? <p className="mt-1 text-[var(--warn)]"><strong>{t.ecBlock}:</strong> {order.blockedReason}</p> : null}
          <p className="tnum mt-1 flex flex-wrap items-center gap-1.5 st-faint">
            <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">{t.ecChecklist}: {checklist.length}</span>
            <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">{t.ecParts}: {parts.length}</span>
          </p>
        </div>
        <div className="flex flex-col items-end gap-1.5">
          <Pill tone={order.status === 'Done' ? 'ok' : order.status === 'Cancelled' ? 'mute' : order.status === 'AwaitingReturnToService' ? 'warn' : 'info'}>{order.status}</Pill>
          {order.requiresReturnToService ? <Pill tone="warn">{t.ecRequiresRts}</Pill> : null}
        </div>
      </div>
      {mutation.error ? <div className="mt-2"><ErrorBox error={mutation.error} /></div> : null}
      {canExecute && !closed ? (
        <div className="mt-2 flex flex-wrap gap-1.5">
          {order.status !== 'InProgress' ? <Button variant="secondary" size="sm" type="button" disabled={mutation.busy} onClick={() => void mutation.run(start, onChanged)}>{t.ecStartWork}</Button> : null}
          <Button variant="outline" size="sm" type="button" disabled={mutation.busy} onClick={() => { setReason(''); setPending('block'); }}>{t.ecBlock}</Button>
          <Button size="sm" type="button" disabled={mutation.busy} onClick={() => { setReason(''); setPending('complete'); }}>{t.ecCompleteWork}</Button>
        </div>
      ) : null}
      {canExecute && !closed ? (
        <div className="mt-2 grid gap-1.5 sm:grid-cols-[1fr_auto]">
          <Select value={memberId} onChange={(e) => setMemberId(e.target.value)} aria-label={t.ecAssignedTo}>
            <option value="">{t.ecUnassigned}</option>
            {roster.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
          <SecondaryButton type="button" disabled={mutation.busy || !memberId} onClick={() => void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/work-orders/${order.orderId}/assign`, {
              method: 'POST', body: JSON.stringify({ membershipId: memberId, note: null }),
            }), onChanged,
          )}>{t.ecAssignedTo}</SecondaryButton>
        </div>
      ) : null}

      <details className="mt-2 border-t border-[var(--border)] pt-2">
        <summary className="flex min-h-[44px] cursor-pointer items-center font-semibold">{t.ecChecklist}</summary>
        {checklist.length === 0 ? <p className="mt-1 st-faint">{t.ecNoItems}</p> : (
          <ul className="mt-1 flex flex-col gap-1.5">
            {checklist.map((c) => <ChecklistRow key={c.checklistItemId} orgId={orgId} item={c} canExecute={canExecute && !closed} onChanged={onChanged} />)}
          </ul>
        )}
        {canExecute && !closed ? (
          <form className="mt-2 grid gap-1.5 sm:grid-cols-2" onSubmit={(e) => {
            e.preventDefault();
            if (instruction.trim().length < 2 || procedureReference.trim().length < 2) return;
            void mutation.run(() => api(`/orgs/${orgId}/equipment-center/work-orders/${order.orderId}/checklist`, {
              method: 'POST',
              body: JSON.stringify({ instruction: instruction.trim(), procedureReference: procedureReference.trim(), required }),
            }), () => { setInstruction(''); setProcedureReference(''); onChanged(); });
          }}>
            <TextInput value={instruction} onChange={(e) => setInstruction(e.target.value)} placeholder={t.ecInstruction} maxLength={2000} />
            <TextInput value={procedureReference} onChange={(e) => setProcedureReference(e.target.value)} placeholder={t.ecProcedureReference} maxLength={300} />
            <label className="flex items-center gap-2"><input type="checkbox" checked={required} onChange={(e) => setRequired(e.target.checked)} />{t.ecRequiredStep}</label>
            <SecondaryButton type="submit" disabled={mutation.busy}>{t.ecAddChecklist}</SecondaryButton>
          </form>
        ) : null}
      </details>

      <details className="mt-2 border-t border-[var(--border)] pt-2">
        <summary className="flex min-h-[44px] cursor-pointer items-center font-semibold">{t.ecParts}</summary>
        <p className="mt-1 text-xs st-faint">{t.ecPartsHint}</p>
        {parts.length === 0 ? <p className="mt-1 st-faint">{t.ecNoItems}</p> : (
          <ul className="mt-1 flex flex-col gap-1.5">
            {parts.map((p) => (
              <li key={p.partUsageId} className="rounded border border-[var(--border)] p-1.5">
                <span className="tnum block font-semibold">{p.itemSku ?? p.itemId} · {p.quantity} {p.unit}</span>
                <span className="tnum block st-faint">{t.ecMovement}: {p.stockMovementId}{p.lot ? ` · ${t.ecLot}: ${p.lot}` : ''}</span>
              </li>
            ))}
          </ul>
        )}
        {canExecute && !closed ? <PartsEditor orgId={orgId} orderId={order.orderId} onChanged={onChanged} /> : null}
      </details>

      {pending === 'block' ? (
        <ReasonDialog title={t.ecBlock} reasonLabel={t.ecReason} tooShortLabel={t.ecFieldRequired}
          reason={reason} onReasonChange={setReason} confirmLabel={t.ecBlock} cancelLabel={t.ecCancel}
          busy={mutation.busy}
          onConfirm={() => { const note = reason.trim(); setPending(null); void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/work-orders/${order.orderId}/block`, {
              method: 'POST', body: JSON.stringify({ status: 'Blocked', reason: note }),
            }), onChanged); }}
          onCancel={() => setPending(null)} />
      ) : null}
      {pending === 'complete' ? (
        <ReasonDialog title={t.ecCompleteWork} reasonLabel={t.ecWorkPerformed} tooShortLabel={t.ecFieldRequired}
          reason={reason} onReasonChange={setReason} confirmLabel={t.ecCompleteWork} cancelLabel={t.ecCancel}
          busy={mutation.busy}
          onConfirm={() => { const note = reason.trim(); setPending(null); void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/work-orders/${order.orderId}/complete`, {
              method: 'POST', body: JSON.stringify({ workPerformed: note, note: null }),
            }), onChanged); }}
          onCancel={() => setPending(null)} />
      ) : null}
    </li>
  );
}

function ChecklistRow({ orgId, item, canExecute, onChanged }: {
  orgId: string; item: ChecklistItem; canExecute: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const mutation = useAction();
  const [result, setResult] = useState(item.result === 'Pending' ? 'Completed' : item.result);
  const [observation, setObservation] = useState(item.observation ?? '');
  return (
    <li className="rounded border border-[var(--border)] p-1.5">
      <p className="font-semibold">{item.sequence}. {item.instruction}</p>
      <p className="tnum st-faint">{item.procedureReference} · {item.required ? t.ecRequiredStep : t.ecOptional}</p>
      <p className="mt-0.5">{item.result}{item.observation ? ` · ${item.observation}` : ''}</p>
      {canExecute ? (
        <div className="mt-1 grid gap-1.5 sm:grid-cols-[8rem_1fr_auto]">
          <Select value={result} onChange={(e) => setResult(e.target.value)} aria-label={t.ecChecklistResult}>
            {['Completed', 'NotApplicable', 'Failed', 'RequiresAttention'].map((s) => <option key={s} value={s}>{s}</option>)}
          </Select>
          <TextInput value={observation} onChange={(e) => setObservation(e.target.value)} placeholder={t.ecObservation} maxLength={2000} />
          <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/checklist/${item.checklistItemId}/result`, {
              method: 'POST', body: JSON.stringify({ result, observation: observation.trim() || null }),
            }), onChanged,
          )}>{t.ecConfirm}</SecondaryButton>
        </div>
      ) : null}
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
    </li>
  );
}

function PartsEditor({ orgId, orderId, onChanged }: { orgId: string; orderId: string; onChanged: () => void }) {
  const { t } = useLang();
  const mutation = useAction();
  const items = useApi<{ items: InventoryItemOption[]; total: number }>(`/orgs/${orgId}/inventory/items?page=1&pageSize=100&isActive=true`);
  const [itemId, setItemId] = useState('');
  const movements = useApi<{ items: InventoryMovementOption[]; total: number }>(
    itemId ? `/orgs/${orgId}/inventory/movements?itemId=${itemId}&type=Consume&page=1&pageSize=50` : null,
  );
  const [movementId, setMovementId] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [lot, setLot] = useState('');
  const [note, setNote] = useState('');
  const selectedMovement = movements.data?.items.find((m) => m.movementId === movementId);
  return (
    <form className="mt-2 grid gap-1.5 sm:grid-cols-2" onSubmit={(e) => {
      e.preventDefault();
      if (!itemId || !movementId || Number(quantity) <= 0) return;
      void mutation.run(() => api(`/orgs/${orgId}/equipment-center/work-orders/${orderId}/parts`, {
        method: 'POST',
        body: JSON.stringify({
          itemId, stockMovementId: movementId, quantity: Number(quantity),
          lot: lot.trim() || null, note: note.trim() || null,
        }),
      }), () => { setQuantity('1'); setLot(''); setNote(''); onChanged(); });
    }}>
      <Select value={itemId} onChange={(e) => { setItemId(e.target.value); setMovementId(''); }} aria-label={t.ecItem}>
        <option value="">{t.ecItem}</option>
        {items.data?.items.map((i) => <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>)}
      </Select>
      <Select value={movementId} onChange={(e) => setMovementId(e.target.value)} aria-label={t.ecMovement}>
        <option value="">{t.ecMovement}</option>
        {movements.data?.items.map((m) => <option key={m.movementId} value={m.movementId}>{m.quantity} {m.unit} · {m.movementId.slice(0, 8)}</option>)}
      </Select>
      <TextInput value={quantity} onChange={(e) => setQuantity(e.target.value)} inputMode="decimal" aria-label={t.ecQuantity} dir="ltr" />
      <TextInput value={lot} onChange={(e) => setLot(e.target.value)} placeholder={t.ecLot} maxLength={50} />
      <TextInput value={note} onChange={(e) => setNote(e.target.value)} placeholder={t.ecPartNote} maxLength={500} />
      <SecondaryButton type="submit" disabled={mutation.busy || !selectedMovement}>{t.ecAddPart}</SecondaryButton>
      {items.error ? <div className="sm:col-span-2"><ErrorBox error={items.error} onRetry={items.refresh} /></div> : null}
      {movements.error ? <div className="sm:col-span-2"><ErrorBox error={movements.error} onRetry={movements.refresh} /></div> : null}
      {mutation.error ? <div className="sm:col-span-2"><ErrorBox error={mutation.error} /></div> : null}
    </form>
  );
}

/** Format a Date as the local `datetime-local` input value (no UTC shift). */
function localDateTimeInput(d: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`;
}

function CalibrationPanel({ orgId, equipmentId, calibrations, canManage, canApprove, onChanged }: {
  orgId: string; equipmentId: string; calibrations: Calibration[]; canManage: boolean;
  canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [open, setOpen] = useState(false);
  const [kind, setKind] = useState('ExternalCalibration');
  const [performedAt, setPerformedAt] = useState(() => localDateTimeInput(new Date()));
  const [performedBy, setPerformedBy] = useState('');
  const [provider, setProvider] = useState('');
  const [certificateReference, setCertificateReference] = useState('');
  const [result, setResult] = useState('Passed');
  const [acceptanceCriteriaReference, setAcceptanceCriteriaReference] = useState('');
  const [procedureVersion, setProcedureVersion] = useState('');
  const [measurements, setMeasurements] = useState('');
  const [deviations, setDeviations] = useState('');
  const [validFrom, setValidFrom] = useState('');
  const [dueAt, setDueAt] = useState('');
  const [rejectTarget, setRejectTarget] = useState<Calibration | null>(null);
  const [reason, setReason] = useState('');

  function record(event: FormEvent) {
    event.preventDefault();
    if (performedBy.trim().length < 2) return;
    void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/calibrations`, {
      method: 'POST',
      body: JSON.stringify({
        kind, performedAtUtc: new Date(performedAt).toISOString(), performedBy: performedBy.trim(),
        provider: provider.trim() || null, certificateReference: certificateReference.trim() || null,
        certificateAssetId: null, result, measurements: measurements.trim() || null,
        acceptanceCriteriaReference: acceptanceCriteriaReference.trim() || null,
        procedureVersion: procedureVersion.trim() || null, deviations: deviations.trim() || null,
        validFrom: validFrom || null, dueAt: dueAt || null,
      }),
    }), () => { setOpen(false); setPerformedAt(localDateTimeInput(new Date())); setPerformedBy(''); setProvider(''); setCertificateReference(''); setMeasurements(''); setDeviations(''); setDueAt(''); onChanged(); });
  }

  return (
    <Section title={t.ecCalibrationEvidence} hint={t.ecQueueCalibrationHint}
      action={canManage ? <SecondaryButton type="button" onClick={() => setOpen(!open)}>{t.ecCalibrationRecord}</SecondaryButton> : null}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {open ? (
        <form onSubmit={record} className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
          <Field label={t.ecKind}>
            <Select value={kind} onChange={(e) => setKind(e.target.value)}>
              {['ExternalCalibration', 'InternalVerification', 'ManufacturerService'].map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <Field label={t.ecResult}>
            <Select value={result} onChange={(e) => setResult(e.target.value)}>
              {['Passed', 'Failed', 'OutOfTolerance', 'Incomplete', 'Pending'].map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <Field label={t.ecPerformedAt}><DateTimeInput  step={1} value={performedAt} onChange={(e) => setPerformedAt(e.target.value)} dir="ltr" required /></Field>
          <Field label={t.ecPerformedBy}><TextInput value={performedBy} onChange={(e) => setPerformedBy(e.target.value)} maxLength={200} required /></Field>
          <Field label={t.ecProvider}><TextInput value={provider} onChange={(e) => setProvider(e.target.value)} maxLength={200} /></Field>
          <Field label={t.ecCertificateRef}><TextInput value={certificateReference} onChange={(e) => setCertificateReference(e.target.value)} maxLength={200} /></Field>
          <Field label={t.ecAcceptanceCriteria}><TextInput value={acceptanceCriteriaReference} onChange={(e) => setAcceptanceCriteriaReference(e.target.value)} maxLength={300} /></Field>
          <Field label={t.ecProcedureVersion}><TextInput value={procedureVersion} onChange={(e) => setProcedureVersion(e.target.value)} maxLength={100} /></Field>
          <Field label={t.ecValidFrom}><DateInput  value={validFrom} onChange={(e) => setValidFrom(e.target.value)} dir="ltr" /></Field>
          <Field label={t.ecDueAt}><DateInput  value={dueAt} onChange={(e) => setDueAt(e.target.value)} dir="ltr" /></Field>
          <div className="sm:col-span-2"><Field label={t.ecMeasurements}><TextInput value={measurements} onChange={(e) => setMeasurements(e.target.value)} maxLength={4000} /></Field></div>
          <div className="sm:col-span-2"><Field label={t.ecDeviations}><TextInput value={deviations} onChange={(e) => setDeviations(e.target.value)} maxLength={2000} /></Field></div>
          <p className="text-xs st-mute sm:col-span-2">{t.ecCauseHint}</p>
          <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy}>{t.ecCalibrationRecord}</Button></div>
        </form>
      ) : null}
      {calibrations.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-2">
          {calibrations.map((c) => (
            <li key={c.calibrationId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2 ps-3 text-xs shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${c.result === 'Passed' ? 'bg-[var(--ok)]' : c.result === 'Failed' || c.result === 'OutOfTolerance' ? 'bg-[var(--err)]' : 'bg-[var(--warn)]'}`}
              />
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <p className="font-semibold">{c.kind} · {c.result}</p>
                  <p className="tnum mt-0.5 st-faint">{formatDateTime(c.performedAtUtc, lang)} · {c.performedBy}{c.provider ? ` · ${c.provider}` : ''}</p>
                  <p className="tnum mt-0.5 st-faint">{t.ecDueAt}: {c.dueAt ? formatDateOnly(c.dueAt, lang) : '—'} · {t.ecCertificateRef}: {c.certificateReference ?? '—'}</p>
                  {c.reviewNote ? <p className="mt-1 st-mute">{t.ecReviewNote}: {c.reviewNote}</p> : null}
                  {c.certificateAssetId ? <p className="tnum mt-1 st-faint">asset: {c.certificateAssetId}</p> : null}
                </div>
                <div className="flex flex-col items-end gap-1.5">
                  <Pill tone={c.reviewStatus === 'Approved' ? 'ok' : c.reviewStatus === 'Rejected' ? 'err' : 'warn'}>{c.reviewStatus}</Pill>
                  {c.isCurrentApproved ? <Pill tone="info">{t.ecCalibrationApproved}</Pill> : null}
                </div>
              </div>
              {canApprove && c.reviewStatus === 'Pending' ? (
                <div className="mt-2 flex flex-wrap gap-1.5">
                  <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void mutation.run(
                    () => api(`/orgs/${orgId}/equipment-center/calibrations/${c.calibrationId}/review`, {
                      method: 'POST', body: JSON.stringify({ decision: 'Approved', note: null }),
                    }), onChanged,
                  )}>{t.ecApproveCalibration}</SecondaryButton>
                  <SecondaryButton type="button" disabled={mutation.busy} onClick={() => { setReason(''); setRejectTarget(c); }}>{t.ecRejectCalibration}</SecondaryButton>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      {rejectTarget ? (
        <ReasonDialog title={t.ecRejectCalibration} reasonLabel={t.ecReviewNote} tooShortLabel={t.ecFieldRequired}
          reason={reason} onReasonChange={setReason} confirmLabel={t.ecRejectCalibration} cancelLabel={t.ecCancel}
          busy={mutation.busy}
          onConfirm={() => { const note = reason.trim(); const target = rejectTarget; setRejectTarget(null); void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/calibrations/${target.calibrationId}/review`, {
              method: 'POST', body: JSON.stringify({ decision: 'Rejected', note }),
            }), onChanged); }}
          onCancel={() => setRejectTarget(null)} />
      ) : null}
    </Section>
  );
}

function RestrictionsPanel({ orgId, equipmentId, restrictions, canManage, onChanged }: {
  orgId: string; equipmentId: string; restrictions: Restriction[]; canManage: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [kind, setKind] = useState('Operational');
  const [reason, setReason] = useState('');
  const [sourceReference, setSourceReference] = useState('');
  const [releaseTarget, setReleaseTarget] = useState<Restriction | null>(null);
  const [releaseNote, setReleaseNote] = useState('');

  return (
    <Section title={t.ecRestrictions} hint={t.ecRestrictionsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {canManage ? (
        <form className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-4" onSubmit={(e) => {
          e.preventDefault();
          if (reason.trim().length < 3) return;
          void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/restrictions`, {
            method: 'POST',
            body: JSON.stringify({ kind, reason: reason.trim(), sourceReference: sourceReference.trim() || null }),
          }), () => { setReason(''); setSourceReference(''); onChanged(); });
        }}>
          <Field label={t.ecRestrictionKind}>
            <Select value={kind} onChange={(e) => setKind(e.target.value)}>
              {['Operational', 'Calibration', 'Quality', 'Other'].map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <Field label={t.ecReason}><TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} required /></Field>
          <Field label={t.ecSourceRef}><TextInput value={sourceReference} onChange={(e) => setSourceReference(e.target.value)} maxLength={300} /></Field>
          <div className="flex items-end"><Button type="submit" disabled={mutation.busy}>{t.ecApplyRestriction}</Button></div>
        </form>
      ) : null}
      {restrictions.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {restrictions.map((r) => (
            <li key={r.restrictionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 text-xs shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <p className="font-semibold">{r.kind} · {r.reason}</p>
                  <p className="tnum mt-0.5 st-faint">{formatDateTime(r.appliedAtUtc, lang)} · {r.sourceReference ?? '—'}</p>
                  {r.releaseNote ? <p className="mt-0.5 st-faint">{t.ecReleaseNote}: {r.releaseNote}</p> : null}
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={r.isActive ? 'err' : 'mute'}>{r.isActive ? t.ecActive : t.ecReleased}</Pill>
                  {canManage && r.isActive ? <SecondaryButton type="button" disabled={mutation.busy} onClick={() => { setReleaseNote(''); setReleaseTarget(r); }}>{t.ecReleaseRestriction}</SecondaryButton> : null}
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
      {releaseTarget ? (
        <ReasonDialog title={t.ecReleaseRestriction} reasonLabel={t.ecReleaseNote} tooShortLabel={t.ecFieldRequired}
          reason={releaseNote} onReasonChange={setReleaseNote} confirmLabel={t.ecReleaseRestriction} cancelLabel={t.ecCancel}
          busy={mutation.busy}
          onConfirm={() => { const note = releaseNote.trim(); const target = releaseTarget; setReleaseTarget(null); void mutation.run(
            () => api(`/orgs/${orgId}/equipment-center/restrictions/${target.restrictionId}/release`, {
              method: 'POST', body: JSON.stringify({ note }),
            }), onChanged); }}
          onCancel={() => setReleaseTarget(null)} />
      ) : null}
    </Section>
  );
}

function RtsPanel({ orgId, equipmentId, data, canDecide, onChanged }: {
  orgId: string; equipmentId: string; data: EquipmentDetail; canDecide: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useAction();
  const [outcome, setOutcome] = useState('Approved');
  const [orderId, setOrderId] = useState('');
  const [reason, setReason] = useState('');
  const [restrictions, setRestrictions] = useState('');
  const eligibleOrders = data.maintenance.filter((o) => o.status === 'AwaitingReturnToService' || o.status === 'Done');

  return (
    <Section title={t.ecRtsTitle} hint={t.ecRtsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {canDecide ? (
        <form className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2" onSubmit={(e) => {
          e.preventDefault();
          if (reason.trim().length < 3) return;
          void mutation.run(() => api(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/return-to-service`, {
            method: 'POST',
            body: JSON.stringify({
              orderId: orderId || null, outcome, reason: reason.trim(),
              restrictions: restrictions.trim() || null,
            }),
          }), () => { setReason(''); setRestrictions(''); setOrderId(''); onChanged(); });
        }}>
          <Field label={t.ecRtsOutcome}>
            <Select value={outcome} onChange={(e) => setOutcome(e.target.value)}>
              {['Approved', 'ApprovedWithRestrictions', 'Rejected', 'RequiresWork', 'AwaitingEvidence'].map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <Field label={t.ecWorkOrder}>
            <Select value={orderId} onChange={(e) => setOrderId(e.target.value)}>
              <option value="">—</option>
              {eligibleOrders.map((o) => <option key={o.orderId} value={o.orderId}>{o.title} · {o.status}</option>)}
            </Select>
          </Field>
          <div className="sm:col-span-2"><Field label={t.ecRtsReason}><TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={2000} required /></Field></div>
          <div className="sm:col-span-2"><Field label={t.ecRtsRestrictions}><TextInput value={restrictions} onChange={(e) => setRestrictions(e.target.value)} maxLength={2000} /></Field></div>
          <div className="sm:col-span-2"><Button type="submit" disabled={mutation.busy}>{t.ecRtsDecision}</Button></div>
        </form>
      ) : null}
      {data.returnToService.length === 0 ? <Empty>{t.ecNoItems}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {data.returnToService.map((d) => (
            <li key={d.decisionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 text-xs shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="font-semibold">{d.outcome}</p>
                <span className="tnum st-faint">{formatDateTime(d.decidedAtUtc, lang)}</span>
              </div>
              <p className="mt-1 st-mute">{d.reason}</p>
              {d.restrictions ? <p className="mt-1 text-[var(--warn)]">{t.ecRtsRestrictions}: {d.restrictions}</p> : null}
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function UsagePanelDetail({ data }: { data: EquipmentDetail }) {
  const { t, lang } = useLang();
  return (
    <Section title={t.ecUsageTitle} hint={t.ecUsageHint}>
      <div className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 text-xs">
        <p className="font-semibold text-[var(--warn)]">{t.ecActualUsageUnavailable}</p>
        <p className="mt-1 st-mute">{t.ecPlannedNote}</p>
      </div>
      <p className="mb-2 mt-3 text-sm font-semibold">{t.ecPlannedWorkcell}</p>
      {data.plannedWorkcellAllocations.length === 0 ? <Empty title={t.ecPlannedWorkcell}>{t.ecNoItems}</Empty> : (
        <div className="overflow-x-auto" role="region" aria-label={t.ecPlannedWorkcell} tabIndex={0}>
          <table className="w-full min-w-[36rem] border-collapse text-xs">
            <TableCaption>{t.ecPlannedWorkcell}</TableCaption>
            <thead><tr className="border-b border-[var(--border)] st-mute">
              <th scope="col" className="p-1.5 text-start">{t.ecPlan}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecWorkcell}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecTask}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecTimeWindow}</th>
              <th scope="col" className="p-1.5 text-start">{t.ecDurationSource}</th>
            </tr></thead>
            <tbody>
              {data.plannedWorkcellAllocations.map((a) => (
                <tr key={a.allocationId} className="border-b border-[var(--border)] last:border-0">
                  <td className="p-1.5">{a.planName}<span className="block st-faint">{a.versionStatus}</span></td>
                  <td className="p-1.5">{a.workcellName}</td>
                  <td className="p-1.5 tnum" dir="ltr">{a.taskId.slice(0, 8)}</td>
                  <td className="p-1.5 tnum">{formatDateTime(a.startUtc, lang)} → {formatDateTime(a.endUtc, lang)}</td>
                  <td className="p-1.5">{a.durationSource}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Section>
  );
}

interface EligibilityResult {
  equipmentId: string; operationCode: string; decision: string;
  reasons: AvailabilityReason[]; capabilitySources: string[];
  qualificationState?: string | null; evaluatedAtUtc: string; equipmentRowVersion: string;
}

function EligibilityPanel({ orgId, equipmentId, roster }: {
  orgId: string; equipmentId: string; roster: MemberRow[];
}) {
  const { t, lang } = useLang();
  const [operation, setOperation] = useState('');
  const [operatorMembershipId, setOperatorMembershipId] = useState('');
  const [path, setPath] = useState<string | null>(null);
  const result = useApi<EligibilityResult>(path);
  return (
    <Section title={t.ecEligibility} hint={t.ecEligibilityHint}>
      <form className="grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[1fr_1fr_auto]" onSubmit={(e) => {
        e.preventDefault();
        if (operation.trim().length < 2) return;
        const params = new URLSearchParams({ operation: operation.trim() });
        if (operatorMembershipId) params.set('operatorMembershipId', operatorMembershipId);
        setPath(`/orgs/${orgId}/equipment-center/equipment/${equipmentId}/eligibility?${params.toString()}`);
      }}>
        <Field label={t.ecOperationCode}><TextInput value={operation} onChange={(e) => setOperation(e.target.value)} maxLength={100} required /></Field>
        <Field label={t.ecQualificationState}>
          <Select value={operatorMembershipId} onChange={(e) => setOperatorMembershipId(e.target.value)}>
            <option value="">—</option>
            {roster.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
        </Field>
        <div className="flex items-end"><Button type="submit">{t.ecEvaluate}</Button></div>
      </form>
      {result.loading ? <Skeleton lines={2} /> : result.error ? <ErrorBox error={result.error} onRetry={result.refresh} /> : result.data ? (
        <div className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs">
          <div className="flex flex-wrap items-center gap-2">
            <Pill tone={result.data.decision === 'Eligible' ? 'ok' : result.data.decision === 'Restricted' ? 'warn' : result.data.decision === 'Ineligible' ? 'err' : 'info'}>{result.data.decision}</Pill>
            <span className="tnum st-faint">{result.data.operationCode}</span>
            <span className="tnum st-faint">{formatDateTime(result.data.evaluatedAtUtc, lang)}</span>
            {result.data.qualificationState ? <span className="st-faint">{t.ecQualificationState}: {result.data.qualificationState}</span> : null}
          </div>
          {result.data.capabilitySources.length > 0 ? <p className="mt-2 st-mute">{result.data.capabilitySources.join(' · ')}</p> : null}
          {result.data.reasons.length > 0 ? (
            <ul className="mt-2 flex flex-col gap-1">
              {result.data.reasons.map((r, i) => (
                <li key={`${r.code}-${i}`} className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={severityTone(r.severity)}>{r.severity}</Pill>
                  <span className="tnum" dir="ltr">{r.code}</span>
                  <span className="st-mute">{r.message}</span>
                </li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : null}
    </Section>
  );
}
