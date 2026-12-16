// Batch78: Digital Manufacturing Job Pack — a read-only, case-linked
// operational package. It assembles authorized records that already exist
// (case, tasks, pinned design approval, files, reservations, movements,
// inspections, events) — no new domain, no state changes, no invented rules.
// Print-friendly: a Print button invokes the browser print flow; the page
// uses the same responsive card patterns and a `jobpack-print` marker so a
// print stylesheet can isolate it later (documented limitation: no PDF
// export — no existing PDF helper fits production context, and duplicating
// the invoice PDF helper would fork it).
import { Link, useParams } from 'react-router';
import { ArrowUpRight, FileText, Layers, Printer } from 'lucide-react';
import { tx, useLang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { formatDate, formatDateTime } from '../i18n/format';
import { Empty, ErrorBox, Pill, Section, Skeleton, StatusText } from '../components/ui';
import { Button as ModernButton } from '@/components/ui/button';
import { Breadcrumb, BreadcrumbItem, BreadcrumbLink, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator } from '@/components/ui/breadcrumb';
import { useApi } from '../components/useApi';
import { usePermissions } from '../auth/usePermissions';
import { isParsableModel } from '../studio/formats';

interface PackCase {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicName: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  notes?: string | null;
  createdAtUtc: string;
}

interface PackTask {
  taskId: string;
  caseId: string;
  kind: string;
  parentTaskId?: string | null;
  title: string;
  notes?: string | null;
  status: string;
  priority: string;
  assignedMembershipId?: string | null;
  requiredSkillId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
  createdAtUtc: string;
}

interface PackApproval {
  approvalId: string;
  caseId: string;
  assetId: string;
  assetVersion: number;
  decision: string;
  reason: string;
  createdByMembershipId: string;
  createdAtUtc: string;
}

interface PackAsset {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
  version: number;
  supersedesAssetId?: string | null;
  role?: string | null;
}

interface PackReservation {
  reservationId: string;
  itemId: string;
  itemSku: string;
  quantity: number;
  remainingQty: number;
  status: string;
  locationName: string;
}

interface PackMovement {
  movementId: string;
  type: string;
  quantity: number;
  unit: string;
  itemSku: string;
  createdAtUtc: string;
}

interface PackInspection {
  inspectionId: string;
  taskId?: string | null;
  verdict: string;
  reason?: string | null;
  createdAtUtc: string;
}

interface PackEvent {
  caseEventId: string;
  action: string;
  actorMembershipId?: string | null;
  reason?: string | null;
  createdAtUtc: string;
}

type Finding =
  | { tone: 'ok' | 'warn' | 'mute'; label: string; detail: string; to: string | null };

const READINESS_RAIL: Record<Finding['tone'], string> = {
  ok: 'border-s-[var(--ok)]',
  warn: 'border-s-[var(--warn)]',
  mute: 'border-s-[var(--border-strong)]',
};

const EVENT_DOT: Record<'ok' | 'warn' | 'err' | 'info' | 'mute', string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  mute: 'bg-[var(--ink-3)]',
};

function eventTone(action: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (action) {
    case 'case.rejected':
    case 'case.cancelled':
    case 'case.line-cancelled':
    case 'case.handoff-cancelled':
      return 'err';
    case 'case.revised':
    case 'case.handoff-superseded':
      return 'warn';
    case 'case.accepted':
    case 'case.completed':
    case 'case.handoff-created':
      return 'ok';
    default:
      return 'info';
  }
}

function PackTimeline({ items }: { items: { key: string; title: string; meta: string; tone: ReturnType<typeof eventTone> }[] }) {
  return (
    <ol className="relative flex flex-col">
      {items.map((item, index) => (
        <li key={item.key} className="relative flex gap-3 pb-3.5 last:pb-0">
          {index < items.length - 1 ? (
            <span aria-hidden className="absolute start-[6px] bottom-0 top-4 w-px bg-[var(--border)]" />
          ) : null}
          <span
            aria-hidden
            className={`relative z-[1] mt-1.5 h-3 w-3 shrink-0 rounded-full border-2 border-[var(--surface)] shadow-[0_0_0_1px_var(--border)] ${EVENT_DOT[item.tone]}`}
          />
          <div className="min-w-0 flex-1">
            <p className="text-sm font-medium leading-relaxed">{item.title}</p>
            <p className="tnum mt-0.5 text-xs st-faint">{item.meta}</p>
          </div>
        </li>
      ))}
    </ol>
  );
}

export function JobPackPage() {
  const { t, lang } = useLang();
  const { orgId, caseId } = useParams();
  const permissions = usePermissions(orgId);
  const can = permissions.can;
  const kase = useApi<PackCase>(`/cases/${caseId}`);
  const tasks = useApi<{ items: PackTask[]; total: number }>(
    permissions.ready && can('tasks.read') ? `/cases/${caseId}/tasks?page=1&pageSize=100` : null,
  );
  const approvals = useApi<{ items: PackApproval[]; pinnedApprovalId: string | null }>(`/cases/${caseId}/approvals`);
  const files = useApi<PackAsset[]>(
    permissions.ready && can('assets.read') ? `/cases/${caseId}/attachments` : null,
  );
  const reservations = useApi<{ items: PackReservation[]; total: number }>(
    permissions.ready && can('inventory.read')
      ? `/orgs/${orgId}/inventory/reservations?caseId=${caseId}&page=1&pageSize=50` : null);
  const movements = useApi<{ items: PackMovement[]; total: number }>(
    permissions.ready && can('inventory.read')
      ? `/orgs/${orgId}/inventory/movements?caseId=${caseId}&page=1&pageSize=20` : null);
  const inspections = useApi<PackInspection[]>(
    permissions.ready && can('quality.read') ? `/cases/${caseId}/inspections` : null,
  );
  const events = useApi<PackEvent[]>(`/cases/${caseId}/events`);
  const roster = useApi<{ membershipId: string; userName: string }[]>(
    permissions.ready && can('users.read') ? `/orgs/${orgId}/members` : null,
  );
  const memberName = (id?: string | null) =>
    (roster.data ?? []).find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : t.unassigned);
  // Lifecycle codes render as translated labels (same contract as the case
  // page); task/file/QC codes keep server text with the reason carrying the
  // meaning. Unknown codes fall back to raw text — never a blank row.
  const eventLabel = (action: string): string => {
    switch (action) {
      case 'case.created': return t.evCreated;
      case 'case.submitted': return t.evSubmitted;
      case 'case.accepted': return t.evAccepted;
      case 'case.rejected': return t.evRejected;
      case 'case.cancelled': return t.evCancelled;
      case 'case.completed': return t.evCompleted;
      case 'case.revised': return t.evRevised;
      case 'case.draft-updated': return t.evDraftUpdated;
      case 'case.assigned': return t.evAssigned;
      case 'case.task-created': return t.pvEvTaskCreated;
      case 'case.task-started': return t.pvEvTaskStarted;
      case 'case.task-completed': return t.pvEvTaskCompleted;
      case 'case.task-blocked': return t.taskBlocked;
      case 'case.task-cancelled': return t.taskCancelled;
      case 'case.asset-uploaded': return t.pvEvAssetUploaded;
      case 'case.asset-versioned': return t.pvEvAssetVersioned;
      case 'case.asset-attached': return t.pvEvAssetAttached;
      case 'case.qc-failed': return t.pvEvQcFailed;
      case 'case.qc-passed': return t.pvEvQcPassed;
      case 'case.rework-created': return t.pvEvReworkCreated;
      case 'case.operation-recorded': return t.pvEvOperationRecorded;
      case 'case.operation-started': return t.pvEvOperationStarted;
      case 'case.operation-completed': return t.pvEvOperationCompleted;
      case 'case.operation-skipped': return t.pvEvOperationSkipped;
      case 'case.line-added': return t.evLineAdded;
      case 'case.line-cancelled': return t.evLineCancelled;
      case 'case.handoff-created': return t.evHandoffCreated;
      case 'case.handoff-superseded': return t.evHandoffSuperseded;
      case 'case.handoff-cancelled': return t.evHandoffCancelled;
      default: return auditActionLabel(action, lang);
    }
  };

  const pinned = (approvals.data?.items ?? []).find((a) => a.approvalId === approvals.data?.pinnedApprovalId) ?? null;
  const pinnedFile = pinned ? (files.data ?? []).find((f) => f.assetId === pinned.assetId) ?? null : null;
  const openTasks = (tasks.data?.items ?? []).filter((x) => ['Open', 'InProgress', 'Blocked'].includes(x.status));
  const activeRes = (reservations.data?.items ?? []).filter((r) => r.status === 'Active');
  const eventItems = events.data ?? [];
  const timelineShown = Math.min(eventItems.length, 20);

  // Rule-backed readiness: every finding names its source rule; labels are
  // presentation-only (never new domain states) and nothing here mutates
  // case or task state.
  const findings: Finding[] = [
    pinned && pinned.decision === 'Approved'
      ? { tone: 'ok', label: t.jobPinnedDesign, detail: `v${pinned.assetVersion}`, to: `/org/${orgId}/cases/${caseId}#case-approvals` }
      : { tone: 'warn', label: t.jobPinnedDesign, detail: t.jobMissing, to: `/org/${orgId}/cases/${caseId}#case-approvals` },
    openTasks.length === 0 && (tasks.data?.items.length ?? 0) > 0
      ? { tone: 'ok', label: t.jobTasksDone, detail: `${tasks.data!.items.length}`, to: null }
      : { tone: 'mute', label: t.jobTasksDone, detail: tasks.data ? `${tasks.data.items.length - openTasks.length}/${tasks.data.items.length}` : '—', to: `/org/${orgId}/cases/${caseId}#case-production` },
    activeRes.length > 0
      ? { tone: 'ok', label: t.jobMaterials, detail: `${activeRes.length}`, to: `/org/${orgId}/inventory?moveItem=` }
      : { tone: 'mute', label: t.jobMaterials, detail: t.jobNotApplicable, to: null },
    (inspections.data ?? []).some((i) => i.verdict === 'Fail')
      ? { tone: 'warn', label: t.jobQc, detail: t.jobReview, to: `/org/${orgId}/cases/${caseId}#case-production` }
      : (inspections.data?.length ?? 0) === 0
        // No inspection is not a pass: absence of evidence must not read green.
        ? { tone: 'mute', label: t.jobQc, detail: t.jobNotApplicable, to: `/org/${orgId}/cases/${caseId}#case-production` }
        : { tone: 'ok', label: t.jobQc, detail: t.jobNoFail, to: null },
  ];

  const refreshAll = () => { kase.refresh(); tasks.refresh(); approvals.refresh(); files.refresh(); reservations.refresh(); movements.refresh(); inspections.refresh(); events.refresh(); };

  return (
    <div className="mx-auto w-full max-w-6xl p-4 sm:p-6 lg:p-8">
      <Breadcrumb className="mb-3">
        <BreadcrumbList>
          <BreadcrumbItem>
            <BreadcrumbLink asChild>
              <Link to={`/org/${orgId}/cases/${caseId}`} className="tnum" dir="ltr">
                {kase.data?.caseNumber ?? t.openCase}
              </Link>
            </BreadcrumbLink>
          </BreadcrumbItem>
          <BreadcrumbSeparator />
          <BreadcrumbItem>
            <BreadcrumbPage>{t.jobPack}</BreadcrumbPage>
          </BreadcrumbItem>
        </BreadcrumbList>
      </Breadcrumb>

      <header className="relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
        <span aria-hidden className="absolute inset-x-0 top-0 h-1 bg-[linear-gradient(90deg,var(--accent)_0%,var(--accent-2)_100%)] rtl:bg-[linear-gradient(270deg,var(--accent)_0%,var(--accent-2)_100%)]" />
        <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3 p-4 pt-5 sm:p-5">
          <div className="min-w-0">
            <p className="eyebrow">{t.production}</p>
            <h1 className="mt-1 font-display text-2xl font-bold tracking-tight">{t.jobPack}</h1>
            {kase.data ? (
              <p className="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm st-mute">
                <span className="tnum font-semibold" dir="ltr">{kase.data.caseNumber}</span>
                <span aria-hidden className="st-faint">·</span>
                <span>{kase.data.clinicName}</span>
                <span aria-hidden className="st-faint">·</span>
                <span className="tnum" dir="ltr">{kase.data.patientRef}</span>
              </p>
            ) : null}
          </div>
          {kase.data ? (
            <div className="flex flex-wrap items-center justify-end gap-1.5">
              <Pill tone={kase.data.status === 'Accepted' ? 'ok' : 'mute'}><StatusText code={kase.data.status} /></Pill>
              <ModernButton asChild variant="outline" size="sm">
                <Link to={`/org/${orgId}/cases/${caseId}`}>
                  {t.openCase}
                  <ArrowUpRight className="h-4 w-4" aria-hidden />
                </Link>
              </ModernButton>
              <ModernButton type="button" size="sm" onClick={() => window.print()}>
                <Printer className="h-4 w-4" aria-hidden />
                {t.print}
              </ModernButton>
            </div>
          ) : null}
        </div>
      </header>

      <div className="jobpack-print mt-4 flex flex-col gap-4">
        {kase.loading && !kase.data ? <Skeleton lines={4} /> : kase.error && !kase.data ? (
          <ErrorBox error={kase.error} onRetry={refreshAll} />
        ) : !kase.data ? <Empty>{t.recordUnavailable}</Empty> : (
          <>
            {kase.error ? <ErrorBox error={kase.error} onRetry={kase.refresh} /> : null}
            <Section title={t.jobReadiness} hint={t.jobReadinessHint}>
              <ul className="grid gap-2 sm:grid-cols-2">
                {findings.map((f) => (
                  <li
                    key={f.label}
                    className={`rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] bg-[var(--surface-tint)] px-3 py-2.5 text-sm ${READINESS_RAIL[f.tone]}`}
                  >
                    <span className="flex items-center justify-between gap-2">
                      <span className="font-semibold">{f.label}</span>
                      <Pill tone={f.tone}>{f.detail}</Pill>
                    </span>
                    {f.to ? (
                      <Link to={f.to} className="mt-1 inline-flex min-h-[36px] items-center text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]">
                        {t.viewDetails}
                      </Link>
                    ) : null}
                  </li>
                ))}
              </ul>
            </Section>

            {can('tasks.read') ? (
            <Section title={t.tasks} hint={`${tasks.data?.total ?? '—'}`}>
              {tasks.loading && !tasks.data ? <Skeleton lines={2} /> : tasks.error && !tasks.data ? (
                <ErrorBox error={tasks.error} onRetry={tasks.refresh} />
              ) : (
                <>
                {tasks.error ? <div className="mb-2"><ErrorBox error={tasks.error} onRetry={tasks.refresh} /></div> : null}
                {(tasks.data?.items ?? []).length === 0 ? <Empty>{t.noQueueTasks}</Empty> : (
                  <ul className="flex flex-col gap-1.5">
                    {(tasks.data?.items ?? []).map((x) => (
                      <li key={x.taskId} className="rounded-[var(--r-md)] border border-[var(--border)] border-s-[3px] border-s-[var(--accent)] bg-[var(--surface)] px-3 py-2 text-sm shadow-[var(--shadow-1)]">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <Link to={`/org/${orgId}/cases/${caseId}#task-${x.taskId}`} className="inline-flex min-h-[36px] items-center font-semibold underline-offset-4 hover:underline">
                            {x.parentTaskId ? `↳ ${x.title}` : x.title}
                          </Link>
                          <Pill tone={x.status === 'Completed' ? 'ok' : x.status === 'Blocked' ? 'err' : x.status === 'InProgress' ? 'info' : 'mute'}>
                            <StatusText code={x.status} />
                          </Pill>
                        </div>
                        <span className="tnum mt-0.5 flex flex-wrap items-center gap-1.5 text-xs st-faint">
                          <span><StatusText code={x.priority} /></span>
                          <span aria-hidden>·</span>
                          <span>{memberName(x.assignedMembershipId)}</span>
                          {x.kind === 'Rework' ? <><span aria-hidden>·</span><span>{t.kindRework}</span></> : null}
                          {x.dueDate ? <><span aria-hidden>—</span><span className="tnum">{formatDate(x.dueDate, lang)}</span></> : null}
                        </span>
                        {x.notes ? <p className="mt-1 text-xs leading-relaxed">{x.notes}</p> : null}
                      </li>
                    ))}
                  </ul>
                )}
                </>
              )}
            </Section>
            ) : null}

            <Section title={t.jobDesign} hint={pinned ? `v${pinned.assetVersion}` : t.jobMissing}>
              {approvals.loading && !approvals.data ? <Skeleton lines={2} /> : approvals.error && !approvals.data ? (
                <ErrorBox error={approvals.error} onRetry={approvals.refresh} />
              ) : (
                <>
                {approvals.error ? <div className="mb-2"><ErrorBox error={approvals.error} onRetry={approvals.refresh} /></div> : null}
                {!pinned ? <Empty>{t.jobNoPinned}</Empty> : (
                  <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <div className="flex min-w-0 items-start gap-2.5">
                      <span aria-hidden className="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface)] st-faint">
                        <Layers className="h-4 w-4" />
                      </span>
                      <div className="tnum min-w-0 text-sm">
                        <p className="truncate font-semibold" dir="ltr">{pinnedFile?.fileName ?? pinned.assetId.slice(0, 8)} · v{pinned.assetVersion}</p>
                        <p className="mt-0.5 text-xs st-faint">
                          <StatusText code={pinned.decision} /> · {formatDateTime(pinned.createdAtUtc, lang)}
                        </p>
                        <p className="mt-2 flex flex-wrap gap-2">
                          {pinnedFile ? (
                            <Link
                              to={`/org/${orgId}/studio?caseId=${caseId}&assetId=${pinned.assetId}`}
                              className="inline-flex min-h-[36px] items-center text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
                            >
                              {t.openInStudio}
                            </Link>
                          ) : null}
                          <Link
                            to={`/org/${orgId}/cases/${caseId}#case-approvals`}
                            className="inline-flex min-h-[36px] items-center text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
                          >
                            {t.designApprovals}
                          </Link>
                        </p>
                        {(approvals.data?.items.length ?? 0) > 1 ? (
                          <p className="mt-1 text-xs st-faint">{t.jobOtherVersions}: {(approvals.data!.items.length - 1)}</p>
                        ) : null}
                      </div>
                    </div>
                  </div>
                )}
                </>
              )}
            </Section>

            {can('assets.read') ? (
            <Section title={t.jobFiles} hint={`${files.data?.length ?? '—'}`}>
              {files.loading && !files.data ? <Skeleton lines={2} /> : files.error && !files.data ? (
                <ErrorBox error={files.error} onRetry={files.refresh} />
              ) : (files.data ?? []).length === 0 ? <Empty>{t.noFiles}</Empty> : (
                <>
                {files.error ? <div className="mb-2"><ErrorBox error={files.error} onRetry={files.refresh} /></div> : null}
                <ul className="flex flex-col gap-1.5">
                  {(files.data ?? []).map((f) => (
                    <li key={f.assetId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2">
                      <span className="flex min-w-0 items-center gap-2">
                        <span aria-hidden className="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface-tint)] st-faint">
                          <FileText className="h-4 w-4" />
                        </span>
                        <span className="tnum min-w-0 text-xs">
                          <span className="block truncate font-semibold" dir="ltr" title={`${f.fileName} · v${f.version}`}>{f.fileName}</span>
                          <span className="block text-[0.68rem] st-faint" dir="ltr">v{f.version}</span>
                        </span>
                      </span>
                      {isParsableModel(f.fileName) ? (
                        <Link
                          to={`/org/${orgId}/studio?caseId=${caseId}&assetId=${f.assetId}`}
                          className="inline-flex min-h-[36px] items-center text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
                        >
                          {t.openInStudio}
                        </Link>
                      ) : (
                        <span className="text-xs st-faint">{t.notAModel}</span>
                      )}
                    </li>
                  ))}
                </ul>
                </>
              )}
            </Section>
            ) : null}

            {can('inventory.read') ? (
            <Section title={t.jobMaterials} hint={`${reservations.data?.total ?? '—'}`}>
              {reservations.loading && !reservations.data ? <Skeleton lines={2} /> : reservations.error && !reservations.data ? (
                <ErrorBox error={reservations.error} onRetry={reservations.refresh} />
              ) : (
                <>
                {reservations.error ? <div className="mb-2"><ErrorBox error={reservations.error} onRetry={reservations.refresh} /></div> : null}
                {activeRes.length === 0 ? <Empty>{t.noReservations}</Empty> : (
                  <ul className="flex flex-col gap-1.5">
                    {activeRes.map((r) => (
                      <li key={r.reservationId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                        <Link to={`/org/${orgId}/catalog/${r.itemId}`} className="tnum font-semibold underline-offset-4 hover:underline" dir="ltr">
                          {r.itemSku}
                        </Link>
                        <span className="tnum st-faint">{r.remainingQty}/{r.quantity} · {r.locationName}</span>
                      </li>
                    ))}
                  </ul>
                )}
                </>
              )}
              {movements.loading && !movements.data ? <Skeleton lines={1} /> : null}
              {(movements.data?.items.length ?? 0) > 0 ? (
                <p className="tnum mt-2 text-xs st-mute">{t.movements}: {movements.data!.total} · {t.jobLatest}: <StatusText code={movements.data!.items[0].type} /> {movements.data!.items[0].quantity}</p>
              ) : null}
              {movements.error ? <div className="mt-2"><ErrorBox error={movements.error} onRetry={movements.refresh} /></div> : null}
            </Section>
            ) : null}

            {can('quality.read') ? (
            <Section title={t.jobQc} hint={`${inspections.data?.length ?? '—'}`}>
              {inspections.loading && !inspections.data ? <Skeleton lines={2} /> : inspections.error && !inspections.data ? (
                <ErrorBox error={inspections.error} onRetry={inspections.refresh} />
              ) : (inspections.data ?? []).length === 0 ? <Empty>{t.noInspections}</Empty> : (
                <>
                {inspections.error ? <div className="mb-2"><ErrorBox error={inspections.error} onRetry={inspections.refresh} /></div> : null}
                <ul className="flex flex-col gap-1.5">
                  {(inspections.data ?? []).map((i) => (
                    <li
                      key={i.inspectionId}
                      className={`rounded-[var(--r-sm)] border border-[var(--border)] border-s-[3px] bg-[var(--surface)] px-2.5 py-2 text-xs ${
                        i.verdict === 'Pass' ? 'border-s-[var(--ok)]' : 'border-s-[var(--err)]'
                      }`}
                    >
                      <span className="flex flex-wrap items-center gap-1.5">
                        <Pill tone={i.verdict === 'Pass' ? 'ok' : 'err'}>
                          {i.verdict === 'Pass' ? t.verdictPass : t.verdictFail}
                        </Pill>
                        {i.reason ? <span>{i.reason}</span> : null}
                        <span className="tnum ms-auto st-faint">{formatDateTime(i.createdAtUtc, lang)}</span>
                      </span>
                    </li>
                  ))}
                </ul>
                </>
              )}
            </Section>
            ) : null}

            <Section title={t.jobTimeline} hint={t.jobTimelineHint}>
              {events.loading && !events.data ? <Skeleton lines={2} /> : events.error && !events.data ? (
                <ErrorBox error={events.error} onRetry={events.refresh} />
              ) : eventItems.length === 0 ? <Empty>{t.noRecords}</Empty> : (
                <>
                {events.error ? <div className="mb-2"><ErrorBox error={events.error} onRetry={events.refresh} /></div> : null}
                {eventItems.length > timelineShown ? (
                  <p className="tnum mb-2 text-xs st-faint">
                    {tx(t.pvShowing, {
                      from: eventItems.length - timelineShown + 1,
                      to: eventItems.length,
                      total: eventItems.length,
                    })}
                  </p>
                ) : null}
                <div tabIndex={0} role="region" aria-label={t.jobTimeline} className="max-h-[40vh] overflow-y-auto pe-1">
                  <PackTimeline
                    items={eventItems.slice(-20).reverse().map((e) => ({
                      key: e.caseEventId,
                      title: e.reason ? `${eventLabel(e.action)} — ${e.reason}` : eventLabel(e.action),
                      meta: formatDateTime(e.createdAtUtc, lang),
                      tone: eventTone(e.action),
                    }))}
                  />
                </div>
                <Link to={`/org/${orgId}/cases/${caseId}#case-history`} className="mt-2 inline-flex min-h-[44px] items-center text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]">
                  {t.history}
                </Link>
                </>
              )}
            </Section>
          </>
        )}
      </div>
    </div>
  );
}
