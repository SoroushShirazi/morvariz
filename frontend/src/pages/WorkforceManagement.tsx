// Module 06: Workforce & Skills Management workspace. One route with nine
// tabs over authoritative organization-scoped workforce APIs. The server
// remains the authorization and validation authority; the UI gates write
// controls by effective permissions and never presents a declaration as
// verified.

import { useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { useParams } from 'react-router';
import { useApi } from '../components/useApi';
import { useAuth } from '../auth/session';
import { ErrorBox, Page, SecondaryButton, Skeleton } from '../components/ui';
import { useLang } from '../i18n/lang';
import type {
  CertificationTypeView, ProficiencyFrameworkView, QualificationRequirementView,
  SkillCatalogItemView, SkillCategoryView, TechnicianDirectoryPageView,
  WorkforceOrgUnitRefView, WorkforceWorkcellRefView,
} from '../components/workforce/workforceTypes';
import { WorkforceOverviewTab } from '../components/workforce/WorkforceOverviewTab';
import { WorkforcePeopleTab } from '../components/workforce/WorkforcePeopleTab';
import { WorkforceSkillsTab } from '../components/workforce/WorkforceSkillsTab';
import { WorkforceCompetenciesTab } from '../components/workforce/WorkforceCompetenciesTab';
import { WorkforceCertificationsTab } from '../components/workforce/WorkforceCertificationsTab';
import { WorkforceAvailabilityTab } from '../components/workforce/WorkforceAvailabilityTab';
import { WorkforceInsightsTab } from '../components/workforce/WorkforceInsightsTab';
import { WorkforceDevelopmentTab } from '../components/workforce/WorkforceDevelopmentTab';
import { WorkforceSettingsTab } from '../components/workforce/WorkforceSettingsTab';

type TabKey =
  | 'overview' | 'people' | 'skills' | 'competencies' | 'certifications'
  | 'availability' | 'insights' | 'development' | 'settings';

const TABS: { key: TabKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'wf_tab_overview' },
  { key: 'people', labelKey: 'wf_tab_people' },
  { key: 'skills', labelKey: 'wf_tab_skills' },
  { key: 'competencies', labelKey: 'wf_tab_competencies' },
  { key: 'certifications', labelKey: 'wf_tab_certifications' },
  { key: 'availability', labelKey: 'wf_tab_availability' },
  { key: 'insights', labelKey: 'wf_tab_insights' },
  { key: 'development', labelKey: 'wf_tab_development' },
  { key: 'settings', labelKey: 'wf_tab_settings' },
];

export function WorkforceManagementPage() {
  const { orgId = '' } = useParams();
  const { t } = useLang();
  const [tab, setTab] = useState<TabKey>('overview');
  const [refreshEpoch, setRefreshEpoch] = useState(0);

  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const hasPerm = (permission: string) => {
    if (effPerms.data) {
      return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === permission);
    }
    if (effPerms.error && typeof effPerms.error === 'object' && 'status' in effPerms.error
      && (effPerms.error as { status?: number }).status === 403) return false;
    return true;
  };
  const permResolved = Boolean(effPerms.data || effPerms.error);
  const canRead = hasPerm('workforce.read');
  const canManage = hasPerm('workforce.manage');
  const canManageSkills = hasPerm('workforce.skills.manage');
  const canAssess = hasPerm('workforce.assess');
  const canVerify = hasPerm('workforce.verify');
  const canAvailability = hasPerm('workforce.availability.manage');
  const canDevelopment = hasPerm('workforce.development.manage');

  const wfBase = orgId && canRead ? `/orgs/${orgId}/workforce` : null;
  const members = useApi<TechnicianDirectoryPageView>(wfBase ? `${wfBase}/technicians?page=1&pageSize=100` : null);
  const skills = useApi<SkillCatalogItemView[]>(wfBase ? `${wfBase}/skills` : null);
  const categories = useApi<SkillCategoryView[]>(wfBase ? `${wfBase}/skills/categories` : null);
  const frameworks = useApi<ProficiencyFrameworkView[]>(wfBase ? `${wfBase}/proficiency-frameworks` : null);
  const requirements = useApi<QualificationRequirementView[]>(wfBase ? `${wfBase}/requirements` : null);
  const certTypes = useApi<CertificationTypeView[]>(wfBase ? `${wfBase}/certification-types` : null);
  const workcells = useApi<WorkforceWorkcellRefView[]>(wfBase ? `${wfBase}/work-cells` : null);
  const orgUnits = useApi<WorkforceOrgUnitRefView[]>(wfBase ? `${wfBase}/org-units` : null);

  function refreshShared() {
    members.refresh();
    skills.refresh();
    categories.refresh();
    frameworks.refresh();
    requirements.refresh();
    certTypes.refresh();
    workcells.refresh();
    orgUnits.refresh();
  }

  function refreshAll() {
    refreshShared();
    setRefreshEpoch((n) => n + 1);
  }

  const memberOpts = (members.data?.items ?? []).map((m) => ({
    membershipId: m.membershipId, displayName: m.displayName,
  }));
  const skillList = skills.data ?? [];
  const fwList = frameworks.data ?? [];
  const workcellList = workcells.data ?? [];
  const orgUnitList = orgUnits.data ?? [];
  const certTypeList = certTypes.data ?? [];

  return (
    <Page
      title={t.wf_title}
      eyebrow={t.wf_eyebrow}
      description={t.wf_desc}
      actions={(
        <SecondaryButton type="button" onClick={refreshAll}>
          <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
        </SecondaryButton>
      )}
    >
      {!orgId ? <ErrorBox error={new Error(t.wf_required)} /> : null}

      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.wf_title}
          className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 sm:min-w-0">
          {TABS.map((item) => {
            const selected = tab === item.key;
            const text = t[item.labelKey as keyof typeof t];
            return (
              <button key={item.key} type="button" role="tab" id={`wf-tab-${item.key}`}
                aria-selected={selected} aria-controls={`wf-panel-${item.key}`}
                onClick={() => setTab(item.key)}
                className={`inline-flex min-h-[44px] flex-1 items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none ${
                  selected
                    ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                    : 'text-[var(--ink)] hover:bg-[var(--bg)]'
                }`}>
                {text}
              </button>
            );
          })}
        </div>
      </div>

      {orgId && !permResolved ? (
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4">
          <Skeleton lines={6} />
        </div>
      ) : null}

      {orgId && permResolved && !canRead ? (
        <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-6 text-sm font-semibold">
          {t.wf_forbidden}
        </div>
      ) : null}

      {orgId && permResolved && canRead ? (
        <div id={`wf-panel-${tab}`} role="tabpanel" aria-labelledby={`wf-tab-${tab}`}
          className="min-w-0" key={`${tab}-${refreshEpoch}`}>
          {tab === 'overview' ? (
            <WorkforceOverviewTab orgId={orgId} onOpenTab={(next) => setTab(next)} />
          ) : null}
          {tab === 'people' ? (
            <WorkforcePeopleTab orgId={orgId} canManage={canManage} orgUnits={orgUnitList}
              workcells={workcellList} onSharedChanged={refreshShared} />
          ) : null}
          {tab === 'skills' ? (
            <WorkforceSkillsTab orgId={orgId} canManage={canManageSkills} skills={skills}
              categories={categories} frameworks={frameworks} requirements={requirements}
              certTypes={certTypeList} workcells={workcellList} onRefresh={refreshShared} />
          ) : null}
          {tab === 'competencies' ? (
            <WorkforceCompetenciesTab orgId={orgId} canManage={canManage} canAssess={canAssess}
              canVerify={canVerify} skills={skillList} frameworks={fwList} members={memberOpts}
              onSharedChanged={refreshShared} />
          ) : null}
          {tab === 'certifications' ? (
            <WorkforceCertificationsTab orgId={orgId} canManage={canManage}
              canManageSkills={canManageSkills} canVerify={canVerify} certTypes={certTypeList}
              members={memberOpts} onSharedChanged={refreshShared} />
          ) : null}
          {tab === 'availability' ? (
            <WorkforceAvailabilityTab orgId={orgId} canManage={canManage}
              canAvailabilityManage={canAvailability} members={memberOpts}
              onSharedChanged={refreshShared} />
          ) : null}
          {tab === 'insights' ? <WorkforceInsightsTab orgId={orgId} /> : null}
          {tab === 'development' ? (
            <WorkforceDevelopmentTab orgId={orgId} canManage={canDevelopment}
              skills={skillList} members={memberOpts} onSharedChanged={refreshShared} />
          ) : null}
          {tab === 'settings' ? (
            <WorkforceSettingsTab orgId={orgId} canManage={canManage} onSharedChanged={refreshShared} />
          ) : null}
        </div>
      ) : null}
    </Page>
  );
}
