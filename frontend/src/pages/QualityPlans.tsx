// Module 07: Quality Plans command center. One route with tabs over the
// organization-scoped advanced quality API; server remains the authority for
// every decision, permission and tenant/branch boundary.
import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { RefreshCw } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import {
  Button, Dialog, ErrorBox, Field, MutationStatus, Page, Pill, SecondaryButton,
  Section, Select, Skeleton, TableCaption, TextArea, TextInput, useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';
import {
  defaultDateInput, qualityStatusLabel, statusPillTone,
} from '../components/qualityPlans/shared';
import {
  PlanDialog, StageDialog, TemplateBuilderDialog, type PlanSavePayload, type TemplateSavePayload,
} from '../components/qualityPlans/QualityPlanDialogs';
import { InspectionWorkspace, type MemberOption } from '../components/qualityPlans/InspectionWorkspace';
import type {
  InspectionTemplateView, PlanInspectionListItemView, PlanInspectionPageView,
  PlanInspectionBatchView, QualityAnalyticsOverviewView, QualityApplicabilityResultView,
  QualityCommandCenterOverviewView, QualityPlanHoldPageView, QualityPlanHoldView,
  QualityPlanNonconformancePageView, QualityPlanNonconformanceView, QualityPlanView,
  QualityProgramSettings, QualityReleaseQueueItemView, QualityReleaseQueuePageView,
  QualityStage, ReleaseCheckView,
} from '../components/qualityPlans/types';

type TabKey = 'overview' | 'plans' | 'templates' | 'setup' | 'inspections' | 'ncrs' | 'holds' | 'releases' | 'analytics';
const TABS: { key: TabKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'qp_tab_overview' },
  { key: 'plans', labelKey: 'qp_tab_plans' },
  { key: 'templates', labelKey: 'qp_tab_templates' },
  { key: 'inspections', labelKey: 'qp_tab_inspections' },
  { key: 'ncrs', labelKey: 'qp_tab_ncrs' },
  { key: 'holds', labelKey: 'qp_tab_holds' },
  { key: 'releases', labelKey: 'qp_tab_releases' },
  { key: 'analytics', labelKey: 'qp_tab_analytics' },
  { key: 'setup', labelKey: 'qp_tab_setup' },
];

function CheckLabel({ label, checked, onChange, disabled }: {
  label: string; checked: boolean; onChange: (checked: boolean) => void; disabled?: boolean;
}) {
  return (
    <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
      <input type="checkbox" className="h-5 w-5" checked={checked} disabled={disabled}
        onChange={(e) => onChange(e.target.checked)} />
      {label}
    </label>
  );
}

function StatusPill({ code }: { code: string }) {
  const { t } = useLang();
  return <Pill tone={statusPillTone(code)}>{qualityStatusLabel(t, code)}</Pill>;
}

function CheckList({ checks, title }: { checks: ReleaseCheckView[]; title: string }) {
  if (checks.length === 0) return null;
  return (
    <div className="mt-3 min-w-0">
      <h4 className="mb-1 text-sm font-semibold">{title}</h4>
      <ul className="flex flex-col gap-2">
        {checks.map((c, i) => (
          <li key={`${c.key}-${i}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="break-words text-sm font-semibold">{c.key}</span>
              <StatusPill code={c.status} />
            </div>
            <p className="mt-1 break-words text-xs st-mute">{c.summary}</p>
            {c.details.length > 0 ? <p className="mt-1 break-words text-xs st-faint">{c.details.join(' · ')}</p> : null}
          </li>
        ))}
      </ul>
    </div>
  );
}

function OverviewTab({ orgId, can, onNavigate }: { orgId: string; can: (scope: string) => boolean; onNavigate: (tab: TabKey) => void }) {
  const { t, lang } = useLang();
  const overview = useApi<QualityCommandCenterOverviewView>(can('quality.read') ? `/orgs/${orgId}/quality/overview` : null);
  if (overview.error && !overview.data) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (overview.loading && !overview.data) return <Skeleton lines={8} />;
  const data = overview.data;
  if (!data) return null;
  const cards: [string, number, TabKey][] = [
    [t.qp_totalPlans, data.totalPlans, 'plans'],
    [t.qp_publishedPlans, data.publishedPlans, 'plans'],
    [t.qp_publishedTemplates, data.publishedTemplates, 'templates'],
    [t.qp_draftPlans, data.draftPlans, 'plans'],
    [t.qp_totalInspections, data.totalInspections, 'inspections'],
    [t.qp_pendingInspections, data.draftInspections, 'inspections'],
    [t.qp_awaitingReview, data.awaitingReview, 'inspections'],
    [t.qp_failedInspections, data.failedInspections, 'inspections'],
    [t.qp_passedInspections, data.passedInspections, 'inspections'],
    [t.qp_activeHolds, data.activeHolds, 'holds'],
    [t.qp_openNcrs, data.openNonconformances, 'ncrs'],
    [t.qp_reworkAwaiting, data.reworkAwaitingExecution, 'ncrs'],
    [t.qp_reinspectionRequired, data.reinspectionRequired, 'ncrs'],
    [t.qp_pendingReleases, data.pendingReleases, 'releases'],
  ];
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.qp_tab_overview} hint={`${t.qp_overviewHint} · ${formatDateTime(data.generatedAtUtc, lang)}`}>
        <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {cards.map(([label, value, tab]) => (
            <button key={label} type="button" onClick={() => onNavigate(tab)}
              className="min-h-[44px] min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
              <span className="block text-xs break-words st-mute">{label}</span>
              <span className="mt-1 block font-display text-xl font-bold tnum">{value}</span>
            </button>
          ))}
        </div>
      </Section>
      <div className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-2">
        <Section title={t.qp_upcomingInspections}>
          {data.upcomingInspections.length === 0 ? <p className="text-sm st-mute">{t.qp_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.upcomingInspections.map((i) => (
                <li key={i.inspectionId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-sm">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="break-words font-semibold">{i.caseNumber ?? i.caseId} · {i.stageName}</span>
                    <StatusPill code={i.status} />
                  </div>
                  <div className="mt-1 text-xs st-mute">{i.planCode} · {i.assignedInspectorName || '—'} · {i.dueDateUtc ? formatDateTime(i.dueDateUtc, lang) : '—'}</div>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.qp_reviewQueue}>
          {data.reviewQueue.length === 0 ? <p className="text-sm st-mute">{t.qp_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.reviewQueue.map((i) => (
                <li key={i.inspectionId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-sm">
                  <span className="break-words font-semibold">{i.caseNumber ?? i.caseId} · {i.stageName}</span>
                  <StatusPill code={i.status} />
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.qp_activePlanHolds}>
          {data.activePlanHolds.length === 0 ? <p className="text-sm st-mute">{t.qp_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.activePlanHolds.map((h) => (
                <li key={h.holdId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-sm">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="break-words font-semibold">{h.caseNumber ?? h.caseId}</span>
                    <StatusPill code={h.status} />
                  </div>
                  <p className="mt-1 break-words text-xs st-mute">{h.reason}</p>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.qp_openPlanNcrs}>
          {data.openPlanNonconformances.length === 0 ? <p className="text-sm st-mute">{t.qp_none}</p> : (
            <ul className="flex flex-col gap-2">
              {data.openPlanNonconformances.map((n) => (
                <li key={n.ncrId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-sm">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="break-words font-semibold">{n.title}</span>
                    <StatusPill code={n.status} />
                  </div>
                  <p className="mt-1 text-xs st-mute">{n.caseNumber ?? n.caseId} · {n.category} · {n.severity}</p>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </div>
  );
}

function PlansTab({ orgId, can }: { orgId: string; can: (scope: string) => boolean }) {
  const { t, lang } = useLang();
  const plans = useApi<QualityPlanView[]>(`/orgs/${orgId}/quality/plans`);
  const stages = useApi<QualityStage[]>(`/orgs/${orgId}/quality/stages?includeInactive=true`);
  const templates = useApi<InspectionTemplateView[]>(`/orgs/${orgId}/quality/plan-templates`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState<{ mode: 'create' | 'edit'; plan?: QualityPlanView } | null>(null);

  function refresh() { plans.refresh(); stages.refresh(); templates.refresh(); }

  async function save(payload: PlanSavePayload): Promise<boolean> {
    const definition = {
      priority: payload.priority, isMandatory: payload.isMandatory,
      allowConditionalAcceptance: payload.allowConditionalAcceptance,
      effectiveFromUtc: payload.effectiveFromUtc, effectiveToUtc: payload.effectiveToUtc,
      changeReason: payload.changeReason || null,
      stages: payload.stages.map((s) => ({
        stageCode: s.stageCode, templateVersionId: s.templateVersionId,
        mandatory: s.mandatory, requiresReview: s.requiresReview, gateBehavior: s.gateBehavior,
      })),
      rules: payload.rules.map((r) => ({ ruleKind: r.ruleKind, matchValue: r.matchValue, matchId: r.matchId })),
    };
    const ok = await mutation.run(
      () => dialog?.mode === 'edit' && dialog.plan
        ? api(`/orgs/${orgId}/quality/plans/${dialog.plan.planId}/draft`, {
            method: 'PUT', body: JSON.stringify({ definition, expectedRowVersion: dialog.plan.rowVersion }),
          })
        : api(`/orgs/${orgId}/quality/plans`, {
            method: 'POST',
            body: JSON.stringify({ code: payload.code, name: payload.name, description: payload.description || null, ownerMembershipId: null, definition }),
          }),
      refresh,
    );
    if (ok) setDialog(null);
    return ok;
  }

  async function act(plan: QualityPlanView, action: 'submit' | 'approve' | 'publish' | 'archive' | 'version') {
    const endpoint = action === 'version' ? 'versions' : action;
    await mutation.run(
      () => api(`/orgs/${orgId}/quality/plans/${plan.planId}/${endpoint}`, {
        method: 'POST', body: action === 'version' ? '{}' : '{}',
      }),
      refresh,
    );
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_plans} hint={t.qp_plansHint}
        action={can('quality.plans.manage') ? <Button type="button" onClick={() => setDialog({ mode: 'create' })}>{t.qp_newPlan}</Button> : null}>
        <MutationStatus status={mutation.status} />
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {plans.error && !plans.data ? <ErrorBox error={plans.error} onRetry={plans.refresh} /> : null}
        {plans.loading && !plans.data ? <Skeleton lines={4} /> : null}
        {plans.data && plans.data.length === 0 ? <p className="text-sm st-mute">{t.qp_noPlans}</p> : null}
        <div className="flex flex-col gap-3">
          {(plans.data ?? []).map((plan) => {
            const version = plan.currentVersion;
            return (
              <article key={plan.planId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <h3 className="break-words font-display text-sm font-bold">{plan.name} <span className="text-xs st-mute">({plan.code})</span></h3>
                    <p className="text-xs st-mute">v{plan.currentVersionNumber} · {plan.ownerName ?? plan.ownerMembershipId} · {formatDateTime(plan.updatedAtUtc, lang)}</p>
                  </div>
                  <StatusPill code={plan.status} />
                </div>
                {version ? (
                  <div className="mt-2 flex flex-col gap-1 text-xs st-mute">
                    <div className="break-words">{t.qp_priority}: {version.priority} · {t.qp_mandatory}: {version.isMandatory ? t.wf_yes : t.wf_no} · {t.qp_conditionalAllowed}: {version.allowConditionalAcceptance ? t.wf_yes : t.wf_no}</div>
                    <div className="break-words">{t.qp_stageBindings}: {version.stages.map((s) => `${s.stageCode}→${s.templateName} v${s.templateVersionNumber}`).join(', ') || '—'}</div>
                    <div className="break-words">{t.qp_rules}: {version.rules.map((r) => `${r.ruleKind}${r.matchValue ? `=${r.matchValue}` : ''}`).join(', ') || '—'}</div>
                  </div>
                ) : null}
                <div className="mt-3 flex flex-wrap gap-2">
                  {can('quality.plans.manage') && plan.status === 'Draft' ? (
                    <>
                      <SecondaryButton type="button" onClick={() => setDialog({ mode: 'edit', plan })}>{t.wf_edit}</SecondaryButton>
                      <Button type="button" disabled={mutation.busy} onClick={() => void act(plan, 'submit')}>{t.qp_submit}</Button>
                    </>
                  ) : null}
                  {can('quality.plans.approve') && plan.status === 'InReview' ? (
                    <Button type="button" disabled={mutation.busy} onClick={() => void act(plan, 'approve')}>{t.qp_approve}</Button>
                  ) : null}
                  {can('quality.plans.approve') && plan.status === 'Approved' ? (
                    <Button type="button" disabled={mutation.busy} onClick={() => void act(plan, 'publish')}>{t.qp_publish}</Button>
                  ) : null}
                  {can('quality.plans.manage') && ['Published', 'Approved', 'InReview'].includes(plan.status) ? (
                    <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act(plan, 'version')}>{t.qp_newVersion}</SecondaryButton>
                  ) : null}
                  {can('quality.plans.manage') && plan.status !== 'Archived' ? (
                    <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act(plan, 'archive')}>{t.qp_archive}</SecondaryButton>
                  ) : null}
                </div>
              </article>
            );
          })}
        </div>
      </Section>
      {dialog ? (
        <PlanDialog key={`${dialog.mode}-${dialog.plan?.planId ?? 'new'}`} mode={dialog.mode} plan={dialog.plan}
          stages={stages.data ?? []} templates={templates.data ?? []} busy={mutation.busy} error={mutation.error}
          onClose={() => { mutation.clearError(); setDialog(null); }} onSubmit={save} />
      ) : null}
    </div>
  );
}

function TemplatesTab({ orgId, can }: { orgId: string; can: (scope: string) => boolean }) {
  const { t, lang } = useLang();
  const templates = useApi<InspectionTemplateView[]>(`/orgs/${orgId}/quality/plan-templates`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState<{ mode: 'create' | 'edit' | 'version'; template?: InspectionTemplateView } | null>(null);

  async function save(payload: TemplateSavePayload): Promise<boolean> {
    const body = {
      name: payload.name, description: payload.description || null, category: payload.category || null,
      schema: payload.schema, changeReason: payload.changeReason || null,
    };
    let ok = false;
    if (dialog?.mode === 'create') {
      ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-templates`, {
        method: 'POST', body: JSON.stringify({ code: payload.code, ...body }),
      }), templates.refresh);
    } else if (dialog?.mode === 'edit' && dialog.template) {
      ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-templates/${dialog.template!.templateId}/draft`, {
        method: 'PUT',
        body: JSON.stringify({
          ...body, expectedRowVersion: dialog.template!.currentVersion?.rowVersion ?? dialog.template!.rowVersion,
        }),
      }), templates.refresh);
    } else if (dialog?.mode === 'version' && dialog.template) {
      ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-templates/${dialog.template!.templateId}/versions`, {
        method: 'POST', body: JSON.stringify({ schema: payload.schema, changeReason: payload.changeReason || null }),
      }), templates.refresh);
    }
    if (ok) setDialog(null);
    return ok;
  }

  async function act(template: InspectionTemplateView, action: 'submit' | 'approve' | 'publish' | 'archive') {
    await mutation.run(() => api(`/orgs/${orgId}/quality/plan-templates/${template.templateId}/${action}`, {
      method: 'POST', body: '{}',
    }), templates.refresh);
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_templates} hint={t.qp_templatesHint}
        action={can('quality.plans.manage') ? <Button type="button" onClick={() => setDialog({ mode: 'create' })}>{t.qp_newTemplate}</Button> : null}>
        <MutationStatus status={mutation.status} />
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {templates.error && !templates.data ? <ErrorBox error={templates.error} onRetry={templates.refresh} /> : null}
        {templates.loading && !templates.data ? <Skeleton lines={4} /> : null}
        {templates.data && templates.data.length === 0 ? <p className="text-sm st-mute">{t.qp_noTemplates}</p> : null}
        <div className="grid min-w-0 grid-cols-1 gap-3 lg:grid-cols-2">
          {(templates.data ?? []).map((tpl) => (
            <article key={tpl.templateId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <h3 className="break-words font-display text-sm font-bold">{tpl.name} <span className="text-xs st-mute">({tpl.code})</span></h3>
                  <p className="text-xs st-mute">v{tpl.currentVersionNumber} · {tpl.category || '—'} · {formatDateTime(tpl.updatedAtUtc, lang)}</p>
                </div>
                <StatusPill code={tpl.status} />
              </div>
              {tpl.currentVersion ? (
                <p className="mt-2 break-words text-xs st-mute">
                  {tpl.currentVersion.schema.sections.length} {t.qp_sections} · {tpl.currentVersion.schema.sections.reduce((n, s) => n + s.fields.length, 0)} {t.qp_field}
                  {tpl.currentVersion.schema.reviewRequired ? ` · ${t.qp_reviewRequired}` : ''}
                </p>
              ) : null}
              <div className="mt-3 flex flex-wrap gap-2">
                {can('quality.plans.manage') && ['Draft', 'InReview'].includes(tpl.status) ? (
                  <SecondaryButton type="button" onClick={() => setDialog({ mode: 'edit', template: tpl })}>{t.wf_edit}</SecondaryButton>
                ) : null}
                {can('quality.plans.manage') && tpl.status === 'Draft' ? (
                  <Button type="button" disabled={mutation.busy} onClick={() => void act(tpl, 'submit')}>{t.qp_submit}</Button>
                ) : null}
                {can('quality.plans.approve') && tpl.status === 'InReview' ? (
                  <Button type="button" disabled={mutation.busy} onClick={() => void act(tpl, 'approve')}>{t.qp_approve}</Button>
                ) : null}
                {can('quality.plans.approve') && tpl.status === 'Approved' ? (
                  <Button type="button" disabled={mutation.busy} onClick={() => void act(tpl, 'publish')}>{t.qp_publish}</Button>
                ) : null}
                {can('quality.plans.manage') && ['Published', 'Approved'].includes(tpl.status) ? (
                  <SecondaryButton type="button" onClick={() => setDialog({ mode: 'version', template: tpl })}>{t.qp_newVersion}</SecondaryButton>
                ) : null}
                {can('quality.plans.manage') && tpl.status !== 'Archived' ? (
                  <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act(tpl, 'archive')}>{t.qp_archive}</SecondaryButton>
                ) : null}
              </div>
            </article>
          ))}
        </div>
      </Section>
      {dialog ? (
        <TemplateBuilderDialog key={`${dialog.mode}-${dialog.template?.templateId ?? 'new'}`} orgId={orgId}
          mode={dialog.mode} template={dialog.template} busy={mutation.busy} error={mutation.error}
          onClose={() => { mutation.clearError(); setDialog(null); }} onSubmit={save} />
      ) : null}
    </div>
  );
}

function SetupTab({ orgId, can }: { orgId: string; can: (scope: string) => boolean }) {
  const { t, lang } = useLang();
  const settings = useApi<QualityProgramSettings>(`/orgs/${orgId}/quality/settings`);
  const stages = useApi<QualityStage[]>(`/orgs/${orgId}/quality/stages?includeInactive=true`);
  const mutation = useMutation();
  const [requirePlan, setRequirePlan] = useState(false);
  const [allowConditional, setAllowConditional] = useState(false);
  const [stageDialog, setStageDialog] = useState<{ stage?: QualityStage } | null>(null);
  const [settingsInitialized, setSettingsInitialized] = useState(false);

  useEffect(() => {
    if (settings.data && !settingsInitialized) {
      setRequirePlan(settings.data.requirePublishedPlanForAcceptedCases);
      setAllowConditional(settings.data.allowConditionalAcceptance);
      setSettingsInitialized(true);
    }
  }, [settings.data, settingsInitialized]);

  async function saveSettings() {
    await mutation.run(() => api(`/orgs/${orgId}/quality/settings`, {
      method: 'PUT',
      body: JSON.stringify({
        requirePublishedPlanForAcceptedCases: requirePlan, allowConditionalAcceptance: allowConditional,
        expectedRowVersion: settings.data?.rowVersion || null,
      }),
    }), () => { settings.refresh(); stages.refresh(); });
  }

  async function saveStage(payload: Record<string, unknown>): Promise<boolean> {
    const ok = await mutation.run(() => stageDialog?.stage
      ? api(`/orgs/${orgId}/quality/stages/${stageDialog.stage.stageId}`, { method: 'PUT', body: JSON.stringify(payload) })
      : api(`/orgs/${orgId}/quality/stages`, { method: 'POST', body: JSON.stringify(payload) }), stages.refresh);
    if (ok) setStageDialog(null);
    return ok;
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.qp_settings} hint={t.qp_setupHint}>
        <MutationStatus status={mutation.status} />
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {settings.error && !settings.data ? <ErrorBox error={settings.error} onRetry={settings.refresh} /> : null}
        {settings.loading && !settings.data ? <Skeleton lines={3} /> : null}
        <div className="flex flex-col gap-2">
          <CheckLabel label={t.qp_requirePlan} checked={requirePlan} onChange={setRequirePlan} disabled={!can('quality.plans.manage')} />
          <CheckLabel label={t.qp_allowConditionalSetting} checked={allowConditional} onChange={setAllowConditional} disabled={!can('quality.plans.manage')} />
          {can('quality.plans.manage') ? (
            <div><Button type="button" disabled={mutation.busy} onClick={() => void saveSettings()}>{t.wf_save}</Button></div>
          ) : null}
          {settings.data?.updatedAtUtc ? <p className="text-xs st-mute">{formatDateTime(settings.data.updatedAtUtc, lang)}</p> : null}
        </div>
      </Section>
      <Section title={t.qp_stages}
        action={can('quality.plans.manage') ? <Button type="button" onClick={() => setStageDialog({})}>{t.qp_newStage}</Button> : null}>
        {stages.error && !stages.data ? <ErrorBox error={stages.error} onRetry={stages.refresh} /> : null}
        {stages.loading && !stages.data ? <Skeleton lines={4} /> : null}
        <div className="flex flex-col gap-2">
          {(stages.data ?? []).map((stage) => (
            <div key={stage.stageId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
              <div className="min-w-0">
                <div className="break-words text-sm font-semibold">{stage.code} · {stage.name}</div>
                <div className="text-xs st-mute">
                  #{stage.sequence} · {stage.gateBehavior} · {stage.isMandatory ? t.qp_mandatory : t.wf_optional}
                  {stage.requiredPermission ? ` · ${stage.requiredPermission}` : ''}
                </div>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <StatusPill code={stage.isActive ? 'Active' : 'Archived'} />
                {can('quality.plans.manage') ? (
                  <SecondaryButton type="button" onClick={() => setStageDialog({ stage })}>{t.wf_edit}</SecondaryButton>
                ) : null}
              </div>
            </div>
          ))}
        </div>
      </Section>
      {stageDialog ? (
        <StageDialog key={stageDialog.stage?.stageId ?? 'new'} stage={stageDialog.stage} busy={mutation.busy}
          error={mutation.error} onClose={() => { mutation.clearError(); setStageDialog(null); }} onSubmit={saveStage} />
      ) : null}
    </div>
  );
}

function InspectionRowButton({ row, onOpen }: { row: PlanInspectionListItemView; onOpen: () => void }) {
  const { t, lang } = useLang();
  return (
    <button type="button" onClick={onOpen}
      className="block min-h-[44px] w-full min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
      <span className="flex min-w-0 flex-wrap items-center justify-between gap-2">
        <span className="break-words text-sm font-semibold">
          {row.caseNumber ?? row.caseId} · {row.stageName} <span className="text-xs st-mute">({row.stageCode})</span>
        </span>
        <span className="flex flex-wrap gap-1.5">
          <StatusPill code={row.status} />
        </span>
      </span>
      <span className="mt-1 block break-words text-xs st-mute">
        {row.planCode} v{row.planVersionNumber} · {row.templateName} v{row.templateVersionNumber}
        {row.assignedInspectorName ? ` · ${row.assignedInspectorName}` : ''}
        {row.dueDateUtc ? ` · ${formatDateTime(row.dueDateUtc, lang)}` : ''}
      </span>
      {row.decisionSummary ? <span className="mt-1 block break-words text-xs st-mute">{t.qp_decisionSummary}: {row.decisionSummary}</span> : null}
    </button>
  );
}

function InspectionsTab({ orgId, can, members }: { orgId: string; can: (scope: string) => boolean; members: MemberOption[] }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [caseId, setCaseId] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [applicability, setApplicability] = useState<QualityApplicabilityResultView | null>(null);
  const [generated, setGenerated] = useState<PlanInspectionBatchView | null>(null);
  const list = useApi<PlanInspectionPageView>(
    `/orgs/${orgId}/quality/plan-inspections?page=1&pageSize=100${statusFilter ? `&status=${encodeURIComponent(statusFilter)}` : ''}`,
  );

  async function evaluate() {
    if (!caseId.trim()) return;
    await mutation.run(async () => {
      const result = await api<QualityApplicabilityResultView>(`/orgs/${orgId}/quality/applicability/evaluate`, {
        method: 'POST', body: JSON.stringify({ caseId: caseId.trim() }),
      });
      setApplicability(result);
      setGenerated(null);
    });
  }

  async function generate() {
    if (!caseId.trim()) return;
    await mutation.run(async () => {
      const result = await api<PlanInspectionBatchView>(`/orgs/${orgId}/quality/applicability/generate`, {
        method: 'POST', body: JSON.stringify({ caseId: caseId.trim() }),
      });
      setGenerated(result);
      setApplicability(result.applicability);
      list.refresh();
    });
  }

  if (selectedId && can('quality.read')) {
    return (
      <InspectionWorkspace orgId={orgId} inspectionId={selectedId} members={members} can={can}
        onBack={() => { setSelectedId(null); list.refresh(); }}
        onOpenInspection={(id) => { setSelectedId(id); list.refresh(); }} />
    );
  }

  const decisionLabel = applicability
    ? applicability.decision === 'Applicable' ? t.qp_applicable
      : applicability.decision === 'None' ? t.qp_noPlan
        : applicability.decision === 'MissingPlan' ? t.qp_missingPlan
          : t.qp_conflict
    : '';

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_inspections} hint={t.qp_inspectionsHint}>
        <MutationStatus status={mutation.status} />
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-[1fr_auto_auto] sm:items-end">
          <Field label={t.qp_caseId}>
            <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} placeholder="00000000-0000-0000-0000-000000000000" />
          </Field>
          <SecondaryButton type="button" disabled={mutation.busy || !caseId.trim()} onClick={() => void evaluate()}>
            {t.qp_evaluate}
          </SecondaryButton>
          {can('quality.inspect') ? (
            <Button type="button" disabled={mutation.busy || !caseId.trim()} onClick={() => void generate()}>
              {t.qp_generate}
            </Button>
          ) : null}
        </div>
        {applicability ? (
          <div className="mt-3 min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-semibold">{t.qp_applicability}: {decisionLabel}</span>
              <Pill tone={applicability.decision === 'Applicable' ? 'ok' : applicability.decision === 'None' ? 'mute' : 'warn'}>
                {applicability.decision}
              </Pill>
            </div>
            <p className="mt-1 break-words text-xs st-mute">{applicability.summary}</p>
            {applicability.plans.length > 0 ? (
              <ul className="mt-2 space-y-1 text-xs">
                {applicability.plans.map((p) => (
                  <li key={p.planVersionId} className="break-words">
                    {p.code} v{p.versionNumber} · {p.name} · {p.stages.map((s) => s.stageCode).join(', ')}
                  </li>
                ))}
              </ul>
            ) : null}
            {applicability.conflicts.length > 0 ? (
              <ul className="mt-2 list-disc space-y-1 ps-5 text-xs st-err">
                {applicability.conflicts.map((c, i) => <li key={i}>{c.message}</li>)}
              </ul>
            ) : null}
            {generated ? (
              <p className="mt-2 text-xs st-mute">{t.qp_generate}: {generated.createdCount} / {generated.existingCount}</p>
            ) : null}
          </div>
        ) : null}
      </Section>
      <Section title={t.qp_tab_inspections}
        action={(
          <div className="flex flex-wrap items-end gap-2">
            <Field label={t.wf_filter}>
              <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
                <option value="">{t.wf_all}</option>
                {['Incomplete', 'AwaitingReview', 'Failed', 'Passed', 'UnderReview', 'ConditionallyAccepted', 'Cancelled'].map((s) => (
                  <option key={s} value={s}>{qualityStatusLabel(t, s)}</option>
                ))}
              </Select>
            </Field>
            <SecondaryButton type="button" onClick={list.refresh}>{t.wf_refresh}</SecondaryButton>
          </div>
        )}>
        {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
        {list.loading && !list.data ? <Skeleton lines={5} /> : null}
        {list.data && list.data.items.length === 0 ? <p className="text-sm st-mute">{t.qp_noInspections}</p> : null}
        <div className="flex flex-col gap-2">
          {(list.data?.items ?? []).map((row) => (
            <InspectionRowButton key={row.inspectionId} row={row} onOpen={() => setSelectedId(row.inspectionId)} />
          ))}
        </div>
      </Section>
    </div>
  );
}

function NcrsTab({ orgId, can, members }: { orgId: string; can: (scope: string) => boolean; members: MemberOption[] }) {
  const { t, lang } = useLang();
  const list = useApi<QualityPlanNonconformancePageView>(`/orgs/${orgId}/quality/plan-nonconformances?page=1&pageSize=100`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState<{ kind: 'create' | 'disposition' | 'rework' | 'close'; ncr?: QualityPlanNonconformanceView } | null>(null);
  const [caseId, setCaseId] = useState('');
  const [inspectionId, setInspectionId] = useState('');
  const [category, setCategory] = useState('Other');
  const [severity, setSeverity] = useState('Major');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [assignedTo, setAssignedTo] = useState('');
  const [disposition, setDisposition] = useState('Rework');
  const [note, setNote] = useState('');
  const [reworkTitle, setReworkTitle] = useState('');
  const [dueDate, setDueDate] = useState(defaultDateInput());

  function openDialog(next: NonNullable<typeof dialog>) {
    mutation.clearError();
    setDialog(next);
    setNote('');
    setDisposition('Rework');
    setReworkTitle(next.ncr?.title ?? '');
    setAssignedTo(next.ncr?.assignedToMembershipId ?? '');
    setDueDate(defaultDateInput());
    if (next.kind === 'create') {
      setCaseId(''); setInspectionId(''); setCategory('Other'); setSeverity('Major'); setTitle(''); setDescription('');
    }
  }

  async function createNcr() {
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-nonconformances`, {
      method: 'POST',
      body: JSON.stringify({
        caseId: caseId.trim(), inspectionId: inspectionId.trim() || null, category, severity,
        title: title.trim(), description: description.trim(), evidenceId: null,
        assignedToMembershipId: assignedTo || null, opKey: null,
      }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function dispositionNcr() {
    if (!dialog?.ncr) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-nonconformances/${dialog.ncr!.ncrId}/disposition`, {
      method: 'POST',
      body: JSON.stringify({
        disposition, note: note.trim(), assignedToMembershipId: assignedTo || null,
        expectedRowVersion: dialog.ncr!.rowVersion,
      }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function requestRework() {
    if (!dialog?.ncr) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-nonconformances/${dialog.ncr!.ncrId}/request-rework`, {
      method: 'POST',
      body: JSON.stringify({
        title: reworkTitle.trim(), notes: note.trim() || null,
        assignedMembershipId: assignedTo || null, dueDate: dueDate || null,
        requiredSkillId: null, priority: 'Normal', expectedRowVersion: dialog.ncr!.rowVersion,
      }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function closeNcr() {
    if (!dialog?.ncr) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-nonconformances/${dialog.ncr!.ncrId}/close`, {
      method: 'POST',
      body: JSON.stringify({ resolutionNote: note.trim(), expectedRowVersion: dialog.ncr!.rowVersion }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_ncrs} hint={t.qp_ncrsHint}
        action={can('quality.inspect') ? <Button type="button" onClick={() => openDialog({ kind: 'create' })}>{t.qp_newNcr}</Button> : null}>
        <MutationStatus status={mutation.status} />
        {mutation.error && !dialog ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
        {list.loading && !list.data ? <Skeleton lines={5} /> : null}
        {list.data && list.data.items.length === 0 ? <p className="text-sm st-mute">{t.qp_noNcrs}</p> : null}
        <div className="flex flex-col gap-2">
          {(list.data?.items ?? []).map((ncr) => (
            <article key={ncr.ncrId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <h3 className="break-words text-sm font-bold">{ncr.title}</h3>
                  <p className="text-xs st-mute">{ncr.caseNumber ?? ncr.caseId} · {ncr.category} · {ncr.severity} · {formatDateTime(ncr.createdAtUtc, lang)}</p>
                </div>
                <StatusPill code={ncr.status} />
              </div>
              <p className="mt-1 break-words text-xs st-mute">{ncr.description}</p>
              {ncr.failedCriteria.length > 0 ? <p className="mt-1 break-words text-xs st-mute">{t.qp_failedCriteria}: {ncr.failedCriteria.join(', ')}</p> : null}
              <p className="mt-1 break-words text-xs st-mute">
                {t.qp_disposition}: {ncr.disposition}{ncr.dispositionNote ? ` — ${ncr.dispositionNote}` : ''}
                {ncr.assignedToName ? ` · ${ncr.assignedToName}` : ''}
                {ncr.reworkTaskId ? ` · ${t.qp_reworkTask}: ${ncr.reworkTaskId}` : ''}
                {ncr.reinspectionId ? ` · ${t.qp_reinspection}: ${ncr.reinspectionId}` : ''}
              </p>
              {ncr.resolutionNote ? <p className="mt-1 break-words text-xs st-mute">{t.qp_ncrResolution}: {ncr.resolutionNote}</p> : null}
              <div className="mt-2 flex flex-wrap gap-2">
                {!['Closed', 'Cancelled'].includes(ncr.status) && (can('quality.review') || can('quality.release') || can('quality.override')) ? (
                  <SecondaryButton type="button" onClick={() => openDialog({ kind: 'disposition', ncr })}>{t.qp_disposition}</SecondaryButton>
                ) : null}
                {!['Closed', 'Cancelled'].includes(ncr.status) && !ncr.reworkTaskId && (can('quality.inspect') || can('quality.review')) ? (
                  <SecondaryButton type="button" onClick={() => openDialog({ kind: 'rework', ncr })}>{t.qp_requestRework}</SecondaryButton>
                ) : null}
                {!['Closed', 'Cancelled'].includes(ncr.status) && (can('quality.review') || can('quality.release') || can('quality.override')) ? (
                  <SecondaryButton type="button" onClick={() => openDialog({ kind: 'close', ncr })}>{t.qp_closeNcr}</SecondaryButton>
                ) : null}
              </div>
            </article>
          ))}
        </div>
      </Section>

      {dialog ? (
        <Dialog title={
          dialog.kind === 'create' ? t.qp_newNcr
            : dialog.kind === 'disposition' ? t.qp_disposition
              : dialog.kind === 'rework' ? t.qp_requestRework : t.qp_closeNcr
        } onClose={() => setDialog(null)} wide>
          <div className="flex max-h-[75dvh] flex-col gap-3 overflow-y-auto pe-1">
            {mutation.error ? <ErrorBox error={mutation.error} /> : null}
            {dialog.kind === 'create' ? (
              <>
                <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                  <Field label={t.qp_caseId}>
                    <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} />
                  </Field>
                  <Field label={t.qp_inspection}>
                    <TextInput value={inspectionId} onChange={(e) => setInspectionId(e.target.value)} />
                  </Field>
                  <Field label={t.qp_category}>
                    <TextInput value={category} onChange={(e) => setCategory(e.target.value)} maxLength={64} />
                  </Field>
                  <Field label={t.qp_severity}>
                    <Select value={severity} onChange={(e) => setSeverity(e.target.value)}>
                      {['Low', 'Moderate', 'Major', 'High', 'Critical'].map((s) => <option key={s} value={s}>{s}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.qp_titleLabel}>
                    <TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} />
                  </Field>
                  <Field label={t.qp_assignedTo}>
                    <Select value={assignedTo} onChange={(e) => setAssignedTo(e.target.value)}>
                      <option value="">—</option>
                      {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                    </Select>
                  </Field>
                </div>
                <Field label={t.wf_description}>
                  <TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={3} maxLength={4000} />
                </Field>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || !caseId.trim() || title.trim().length < 2 || description.trim().length < 5}
                    onClick={() => void createNcr()}>{t.wf_save}</Button>
                </div>
              </>
            ) : null}
            {dialog.kind === 'disposition' ? (
              <>
                <Field label={t.qp_disposition}>
                  <Select value={disposition} onChange={(e) => setDisposition(e.target.value)}>
                    {['Rework', 'Repair', 'Reinspect', 'Reject', 'Scrap', 'ReturnForClarification', 'Other'].map((d) => <option key={d} value={d}>{d}</option>)}
                  </Select>
                </Field>
                <Field label={t.wf_note}>
                  <TextArea value={note} onChange={(e) => setNote(e.target.value)} rows={2} maxLength={1000} />
                </Field>
                <Field label={t.qp_assignedTo}>
                  <Select value={assignedTo} onChange={(e) => setAssignedTo(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void dispositionNcr()}>{t.wf_save}</Button>
                </div>
              </>
            ) : null}
            {dialog.kind === 'rework' ? (
              <>
                <Field label={t.qp_reworkTitle}>
                  <TextInput value={reworkTitle} onChange={(e) => setReworkTitle(e.target.value)} maxLength={200} />
                </Field>
                <Field label={t.qp_reworkNotes}>
                  <TextArea value={note} onChange={(e) => setNote(e.target.value)} rows={2} maxLength={1000} />
                </Field>
                <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                  <Field label={t.qp_assignedTo}>
                    <Select value={assignedTo} onChange={(e) => setAssignedTo(e.target.value)}>
                      <option value="">—</option>
                      {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.qp_dueDate}>
                    <TextInput type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
                  </Field>
                </div>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || reworkTitle.trim().length < 2} onClick={() => void requestRework()}>{t.wf_save}</Button>
                </div>
              </>
            ) : null}
            {dialog.kind === 'close' ? (
              <>
                <Field label={t.qp_ncrResolution}>
                  <TextArea value={note} onChange={(e) => setNote(e.target.value)} rows={3} maxLength={2000} />
                </Field>
                <p className="text-xs st-mute">{t.qp_afterSubmit}</p>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void closeNcr()}>{t.qp_closeNcr}</Button>
                </div>
              </>
            ) : null}
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

function HoldsTab({ orgId, can, members }: { orgId: string; can: (scope: string) => boolean; members: MemberOption[] }) {
  const { t, lang } = useLang();
  const list = useApi<QualityPlanHoldPageView>(`/orgs/${orgId}/quality/plan-holds?page=1&pageSize=100`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState<{ kind: 'create' | 'assign' | 'request' | 'release'; hold?: QualityPlanHoldView } | null>(null);
  const [caseId, setCaseId] = useState('');
  const [scopeKind, setScopeKind] = useState('Case');
  const [reason, setReason] = useState('');
  const [requiredAction, setRequiredAction] = useState('');
  const [assignedTo, setAssignedTo] = useState('');
  const [note, setNote] = useState('');

  function openDialog(next: NonNullable<typeof dialog>) {
    mutation.clearError();
    setDialog(next);
    setNote('');
    setAssignedTo(next.hold?.assignedToMembershipId ?? '');
    if (next.kind === 'create') { setCaseId(''); setScopeKind('Case'); setReason(''); setRequiredAction(''); }
  }

  async function createHold() {
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-holds`, {
      method: 'POST',
      body: JSON.stringify({
        caseId: caseId.trim(), inspectionId: null, ncrId: null, scopeKind,
        scopeId: null, reason: reason.trim(), requiredAction: requiredAction.trim(),
        assignedToMembershipId: assignedTo || null,
      }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function assignHold() {
    if (!dialog?.hold) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-holds/${dialog.hold!.holdId}/assign`, {
      method: 'POST',
      body: JSON.stringify({ membershipId: assignedTo, note: note.trim() || null, expectedRowVersion: dialog.hold!.rowVersion }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function requestRelease() {
    if (!dialog?.hold) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-holds/${dialog.hold!.holdId}/request-release`, {
      method: 'POST', body: JSON.stringify({ note: note.trim() || null, expectedRowVersion: dialog.hold!.rowVersion }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  async function releaseHold() {
    if (!dialog?.hold) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/quality/plan-holds/${dialog.hold!.holdId}/release`, {
      method: 'POST', body: JSON.stringify({ note: note.trim() || null, expectedRowVersion: dialog.hold!.rowVersion }),
    }), list.refresh);
    if (ok) setDialog(null);
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_holds} hint={t.qp_holdsHint}
        action={can('quality.inspect') ? <Button type="button" onClick={() => openDialog({ kind: 'create' })}>{t.qp_newHold}</Button> : null}>
        <MutationStatus status={mutation.status} />
        {mutation.error && !dialog ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
        {list.loading && !list.data ? <Skeleton lines={5} /> : null}
        {list.data && list.data.items.length === 0 ? <p className="text-sm st-mute">{t.qp_noHolds}</p> : null}
        <div className="flex flex-col gap-2">
          {(list.data?.items ?? []).map((hold) => (
            <article key={hold.holdId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <h3 className="break-words text-sm font-bold">{hold.caseNumber ?? hold.caseId} · {hold.scopeKind}</h3>
                  <p className="text-xs st-mute">{formatDateTime(hold.createdAtUtc, lang)}{hold.assignedToName ? ` · ${hold.assignedToName}` : ''}</p>
                </div>
                <StatusPill code={hold.status} />
              </div>
              <p className="mt-1 break-words text-sm">{hold.reason}</p>
              <p className="mt-1 break-words text-xs st-mute">{t.qp_requiredAction}: {hold.requiredAction}</p>
              {hold.releaseNote ? <p className="mt-1 break-words text-xs st-mute">{t.qp_releaseNote}: {hold.releaseNote}</p> : null}
              <p className="mt-1 break-words text-xs st-faint">{hold.trigger}{hold.legacyHoldId ? ` · ${t.qp_legacyHold}: ${hold.legacyHoldId}` : ''}</p>
              <div className="mt-2 flex flex-wrap gap-2">
                {!['Released', 'Cancelled'].includes(hold.status) && (can('quality.review') || can('quality.inspect')) ? (
                  <SecondaryButton type="button" onClick={() => openDialog({ kind: 'assign', hold })}>{t.qp_assignHold}</SecondaryButton>
                ) : null}
                {!['Released', 'Cancelled'].includes(hold.status) && (can('quality.inspect') || can('quality.review') || can('quality.release')) ? (
                  <SecondaryButton type="button" onClick={() => openDialog({ kind: 'request', hold })}>{t.qp_requestRelease}</SecondaryButton>
                ) : null}
                {!['Released', 'Cancelled'].includes(hold.status) && (can('quality.release') || can('quality.override')) ? (
                  <Button type="button" onClick={() => openDialog({ kind: 'release', hold })}>{t.qp_releaseHold}</Button>
                ) : null}
              </div>
            </article>
          ))}
        </div>
      </Section>
      {dialog ? (
        <Dialog title={
          dialog.kind === 'create' ? t.qp_newHold
            : dialog.kind === 'assign' ? t.qp_assignHold
              : dialog.kind === 'request' ? t.qp_requestRelease : t.qp_releaseHold
        } onClose={() => setDialog(null)} wide>
          <div className="flex max-h-[75dvh] flex-col gap-3 overflow-y-auto pe-1">
            {mutation.error ? <ErrorBox error={mutation.error} /> : null}
            {dialog.kind === 'create' ? (
              <>
                <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                  <Field label={t.qp_caseId}>
                    <TextInput value={caseId} onChange={(e) => setCaseId(e.target.value)} />
                  </Field>
                  <Field label={t.qp_scope}>
                    <Select value={scopeKind} onChange={(e) => setScopeKind(e.target.value)}>
                      {['Case', 'Inspection', 'Task', 'ProductionOrder'].map((s) => <option key={s} value={s}>{s}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.qp_assignedTo}>
                    <Select value={assignedTo} onChange={(e) => setAssignedTo(e.target.value)}>
                      <option value="">—</option>
                      {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                    </Select>
                  </Field>
                </div>
                <Field label={t.qp_holdReason}>
                  <TextArea value={reason} onChange={(e) => setReason(e.target.value)} rows={2} maxLength={1000} />
                </Field>
                <Field label={t.qp_requiredAction}>
                  <TextArea value={requiredAction} onChange={(e) => setRequiredAction(e.target.value)} rows={2} maxLength={1000} />
                </Field>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || !caseId.trim() || reason.trim().length < 3 || requiredAction.trim().length < 3}
                    onClick={() => void createHold()}>{t.wf_save}</Button>
                </div>
              </>
            ) : null}
            {dialog.kind === 'assign' ? (
              <>
                <Field label={t.qp_assignedTo}>
                  <Select value={assignedTo} onChange={(e) => setAssignedTo(e.target.value)}>
                    <option value="">—</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                  </Select>
                </Field>
                <Field label={t.wf_note}>
                  <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
                </Field>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy || !assignedTo} onClick={() => void assignHold()}>{t.wf_save}</Button>
                </div>
              </>
            ) : null}
            {dialog.kind === 'request' || dialog.kind === 'release' ? (
              <>
                <Field label={t.qp_releaseNote}>
                  <TextArea value={note} onChange={(e) => setNote(e.target.value)} rows={2} maxLength={1000} />
                </Field>
                <div className="flex flex-wrap justify-end gap-2">
                  <SecondaryButton type="button" onClick={() => setDialog(null)}>{t.wf_cancel}</SecondaryButton>
                  <Button type="button" disabled={mutation.busy}
                    onClick={() => dialog.kind === 'request' ? void requestRelease() : void releaseHold()}>
                    {dialog.kind === 'request' ? t.qp_requestRelease : t.qp_releaseHold}
                  </Button>
                </div>
              </>
            ) : null}
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

function ReleasesTab({ orgId, can }: { orgId: string; can: (scope: string) => boolean }) {
  const { t, lang } = useLang();
  const list = useApi<QualityReleaseQueuePageView>(`/orgs/${orgId}/quality/releases?page=1&pageSize=100`);
  const mutation = useMutation();
  const [selected, setSelected] = useState<QualityReleaseQueueItemView | null>(null);
  const [action, setAction] = useState<'approve' | 'reject' | 'restrict' | null>(null);
  const [note, setNote] = useState('');

  function openAction(next: 'approve' | 'reject' | 'restrict', item: QualityReleaseQueueItemView) {
    mutation.clearError();
    setSelected(item); setAction(next); setNote('');
  }

  async function decide(kind: 'approve' | 'reject') {
    if (!selected) return;
    const ok = await mutation.run(() => api(`/quality/releases/${selected.releaseId}/decision`, {
      method: 'POST', body: JSON.stringify({ decision: kind === 'approve' ? 'Approve' : 'Reject', note: note.trim() || null }),
    }), list.refresh);
    if (ok) { setAction(null); setSelected(null); }
  }

  async function restrict() {
    if (!selected) return;
    const ok = await mutation.run(() => api(`/quality/releases/${selected.releaseId}/restrict`, {
      method: 'POST', body: JSON.stringify({ reason: note.trim() }),
    }), list.refresh);
    if (ok) { setAction(null); setSelected(null); }
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.qp_tab_releases} hint={t.qp_releasesHint}
        action={<SecondaryButton type="button" onClick={list.refresh}>{t.wf_refresh}</SecondaryButton>}>
        <MutationStatus status={mutation.status} />
        {mutation.error && !action ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
        {list.loading && !list.data ? <Skeleton lines={5} /> : null}
        {list.data && list.data.items.length === 0 ? <p className="text-sm st-mute">{t.qp_noReleases}</p> : null}
        <div className="flex flex-col gap-2">
          {(list.data?.items ?? []).map((release) => (
            <article key={release.releaseId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <h3 className="break-words text-sm font-bold">{release.caseNumber}</h3>
                  <p className="text-xs st-mute">
                    {t.wf_status}: <StatusPill code={release.status} /> · {release.requestedByName || release.requestedByMembershipId} · {formatDateTime(release.requestedAtUtc, lang)}
                  </p>
                </div>
              </div>
              {release.requestNote ? <p className="mt-1 break-words text-xs st-mute">{release.requestNote}</p> : null}
              {release.decisionNote ? <p className="mt-1 break-words text-xs st-mute">{release.decidedByName || release.decidedByMembershipId}: {release.decisionNote}</p> : null}
              <div className="mt-2 flex flex-wrap gap-2">
                <SecondaryButton type="button" onClick={() => setSelected(selected?.releaseId === release.releaseId ? null : release)}>
                  {t.qp_detail}
                </SecondaryButton>
                {release.status === 'Pending' && can('quality.override') ? (
                  <>
                    <Button type="button" onClick={() => openAction('approve', release)}>{t.qp_approveRelease}</Button>
                    <SecondaryButton type="button" onClick={() => openAction('reject', release)}>{t.qp_rejectRelease}</SecondaryButton>
                  </>
                ) : null}
                {release.status === 'Approved' && can('quality.override') ? (
                  <SecondaryButton type="button" onClick={() => openAction('restrict', release)}>{t.qp_restrictRelease}</SecondaryButton>
                ) : null}
              </div>
              {selected?.releaseId === release.releaseId ? (
                <div className="mt-2 border-t border-[var(--border)] pt-2">
                  <CheckList checks={release.requestChecks} title={t.qp_requestChecks} />
                  <CheckList checks={release.decisionChecks} title={t.qp_decisionChecks} />
                </div>
              ) : null}
            </article>
          ))}
        </div>
      </Section>
      {action && selected ? (
        <Dialog title={action === 'approve' ? t.qp_approveRelease : action === 'reject' ? t.qp_rejectRelease : t.qp_restrictRelease}
          onClose={() => setAction(null)}>
          <div className="flex flex-col gap-3">
            {mutation.error ? <ErrorBox error={mutation.error} /> : null}
            <Field label={action === 'restrict' ? t.qp_releaseRestriction : t.qp_releaseNote}>
              <TextArea value={note} onChange={(e) => setNote(e.target.value)} rows={3} maxLength={1000} />
            </Field>
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setAction(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="button" disabled={mutation.busy || (action !== 'approve' && note.trim().length < 3)}
                onClick={() => action === 'approve' ? void decide('approve') : action === 'reject' ? void decide('reject') : void restrict()}>
                {action === 'approve' ? t.qp_approveRelease : action === 'reject' ? t.qp_rejectRelease : t.qp_restrictRelease}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

function AnalyticsTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [query, setQuery] = useState('');
  const params = new URLSearchParams();
  if (query.startsWith('from=')) {
    const [from, to] = query.slice(5).split('|');
    if (from) params.set('fromUtc', new Date(`${from}T00:00:00Z`).toISOString());
    if (to) params.set('toUtc', new Date(`${to}T23:59:59Z`).toISOString());
  }
  const suffix = params.toString() ? `?${params.toString()}` : '';
  const analytics = useApi<QualityAnalyticsOverviewView>(`/orgs/${orgId}/quality/analytics${suffix}`);

  function applyRange() {
    setQuery(`from=${fromDate}|${toDate}`);
  }

  if (analytics.error && !analytics.data) return <ErrorBox error={analytics.error} onRetry={analytics.refresh} />;
  if (analytics.loading && !analytics.data) return <Skeleton lines={8} />;
  const data = analytics.data;
  if (!data) return null;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.qp_tab_analytics} hint={t.qp_analyticsHint}
        action={(
          <div className="flex flex-wrap items-end gap-2">
            <Field label={t.wf_from}>
              <TextInput type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
            </Field>
            <Field label={t.wf_to}>
              <TextInput type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
            </Field>
            <SecondaryButton type="button" onClick={applyRange}>{t.wf_apply}</SecondaryButton>
          </div>
        )}>
        <p className="mb-3 text-xs st-mute">
          {formatDateTime(data.fromUtc, lang)} — {formatDateTime(data.toUtc, lang)}
        </p>
        <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {data.metrics.map((m) => (
            <div key={m.code} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="break-words text-xs st-mute">{m.labelCode.replace(/^analytics\.metric\./, '')}</div>
              <div className="mt-1 text-xl font-bold tnum">{m.value} <span className="text-xs font-normal st-mute">{m.unitCode}</span></div>
              <div className="mt-1 break-words text-[11px] st-faint">{m.calculationRule}</div>
            </div>
          ))}
        </div>
      </Section>
      <div className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-2">
        <Section title={t.qp_byStage}>
          {data.inspectionsByStage.length === 0 ? <p className="text-sm st-mute">{t.qp_noData}</p> : (
            <div className="min-w-0 overflow-x-auto" tabIndex={0} role="region" aria-label={t.qp_byStage}>
              <table className="w-full min-w-[560px] border-collapse text-sm">
                <TableCaption>{t.qp_byStage}</TableCaption>
                <thead><tr className="border-b border-[var(--border)]">
                  <th scope="col" className="p-2 text-start">{t.qp_stage}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_samples}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_st_Passed}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_st_Failed}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_passRate}</th>
                </tr></thead>
                <tbody>{data.inspectionsByStage.map((row) => (
                  <tr key={row.stageCode} className="border-b border-[var(--border)]">
                    <td className="p-2">{row.stageName} <span className="text-xs st-mute">{row.stageCode}</span></td>
                    <td className="p-2 tnum">{row.total}</td>
                    <td className="p-2 tnum">{row.passed}</td>
                    <td className="p-2 tnum">{row.failed}</td>
                    <td className="p-2 tnum">{row.passRate ?? '—'}{row.passRate !== null && row.passRate !== undefined ? '%' : ''}</td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
          )}
        </Section>
        <Section title={t.qp_measurements}>
          {data.measurementStatistics.length === 0 ? <p className="text-sm st-mute">{t.qp_noData}</p> : (
            <div className="min-w-0 overflow-x-auto" tabIndex={0} role="region" aria-label={t.qp_measurements}>
              <table className="w-full min-w-[620px] border-collapse text-sm">
                <TableCaption>{t.qp_measurements}</TableCaption>
                <thead><tr className="border-b border-[var(--border)]">
                  <th scope="col" className="p-2 text-start">{t.qp_field}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_samples}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_average}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_median}</th>
                  <th scope="col" className="p-2 text-start">{t.qp_outOfTolerance}</th>
                </tr></thead>
                <tbody>{data.measurementStatistics.map((row) => (
                  <tr key={`${row.fieldCode}-${row.unit}`} className="border-b border-[var(--border)]">
                    <td className="p-2">{row.fieldLabel} <span className="text-xs st-mute">{row.unit}</span></td>
                    <td className="p-2 tnum">{row.sampleCount}</td>
                    <td className="p-2 tnum">{row.average ?? '—'}</td>
                    <td className="p-2 tnum">{row.median ?? '—'}</td>
                    <td className="p-2 tnum">{row.outOfToleranceCount}</td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
          )}
        </Section>
        <Section title={t.qp_coverage}>
          {data.planCoverage.length === 0 ? <p className="text-sm st-mute">{t.qp_noData}</p> : (
            <ul className="flex flex-col gap-2 text-sm">
              {data.planCoverage.map((p) => (
                <li key={p.planId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                  <div className="break-words font-semibold">{p.planName} <span className="text-xs st-mute">({p.planCode})</span></div>
                  <div className="mt-1 text-xs st-mute">{t.qp_stageBindings}: {p.publishedVersions} · {t.qp_totalInspections}: {p.assignedInspections} · {t.qp_st_Passed}: {p.passedInspections} · {t.qp_activeHolds}: {p.activeHolds} · NCR: {p.openNonconformances}</div>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.qp_definitions}>
          <ul className="list-disc space-y-1 ps-5 text-xs st-mute">
            {data.definitions.map((d, i) => <li key={i}>{d}</li>)}
          </ul>
        </Section>
      </div>
    </div>
  );
}

export function QualityPlansPage() {
  const { orgId = '' } = useParams();
  const { t } = useLang();
  const { memberships } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const initial = searchParams.get('tab');
  const [tab, setTab] = useState<TabKey>((TABS.some((x) => x.key === initial) ? initial : 'overview') as TabKey);
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const membersApi = useApi<{ membershipId: string; userName?: string; displayName?: string; email?: string }[]>(
    orgId ? `/orgs/${orgId}/members` : null,
  );
  const members: MemberOption[] = (membersApi.data ?? []).map((m) => ({
    membershipId: m.membershipId,
    userName: m.displayName || m.userName || m.email || m.membershipId.slice(0, 8),
  }));
  const hasPerm = (permission: string) => {
    if (effPerms.data) {
      return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === permission);
    }
    if (effPerms.error && typeof effPerms.error === 'object' && 'status' in effPerms.error
      && (effPerms.error as { status?: number }).status === 403) return false;
    return true;
  };
  const permResolved = Boolean(effPerms.data || effPerms.error);
  const canRead = hasPerm('quality.read');

  function chooseTab(next: TabKey) {
    setTab(next);
    const p = new URLSearchParams(searchParams);
    p.set('tab', next);
    setSearchParams(p, { replace: true });
  }

  return (
    <Page title={t.qp_title} eyebrow={t.qp_eyebrow} description={t.qp_desc}
      actions={(
        <div className="flex flex-wrap gap-2">
          <Link to={`/org/${orgId}/quality-center`}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3.5 py-2 text-sm font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
            {t.qualityCenter}
          </Link>
          <SecondaryButton type="button" onClick={() => window.location.reload()}>
            <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
          </SecondaryButton>
        </div>
      )}>
      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.qp_title}
          className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 sm:min-w-0">
          {TABS.map((item) => {
            const selected = tab === item.key;
            const label = (t as unknown as Record<string, string>)[item.labelKey] ?? item.labelKey;
            return (
              <button key={item.key} type="button" role="tab" id={`qp-tab-${item.key}`}
                aria-selected={selected} aria-controls={`qp-panel-${item.key}`}
                onClick={() => chooseTab(item.key)}
                className={`inline-flex min-h-[44px] flex-1 items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none ${
                  selected ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]' : 'text-[var(--ink)] hover:bg-[var(--bg)]'
                }`}>
                {label}
              </button>
            );
          })}
        </div>
      </div>
      {!orgId ? <ErrorBox error={new Error(t.wf_required)} /> : null}
      {orgId && !permResolved ? <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4"><Skeleton lines={6} /></div> : null}
      {orgId && permResolved && !canRead ? <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-6 text-sm font-semibold">{t.wf_forbidden}</div> : null}
      {orgId && permResolved && canRead ? (
        <div id={`qp-panel-${tab}`} role="tabpanel" aria-labelledby={`qp-tab-${tab}`} className="min-w-0">
          {tab === 'overview' ? <OverviewTab orgId={orgId} can={hasPerm} onNavigate={chooseTab} /> : null}
          {tab === 'plans' ? <PlansTab orgId={orgId} can={hasPerm} /> : null}
          {tab === 'templates' ? <TemplatesTab orgId={orgId} can={hasPerm} /> : null}
          {tab === 'setup' ? <SetupTab orgId={orgId} can={hasPerm} /> : null}
          {tab === 'inspections' ? <InspectionsTab orgId={orgId} can={hasPerm} members={members} /> : null}
          {tab === 'ncrs' ? <NcrsTab orgId={orgId} can={hasPerm} members={members} /> : null}
          {tab === 'holds' ? <HoldsTab orgId={orgId} can={hasPerm} members={members} /> : null}
          {tab === 'releases' ? <ReleasesTab orgId={orgId} can={hasPerm} /> : null}
          {tab === 'analytics' ? <AnalyticsTab orgId={orgId} /> : null}
        </div>
      ) : null}
    </Page>
  );
}
