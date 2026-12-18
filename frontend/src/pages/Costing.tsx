import { useState } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { RefreshCw } from 'lucide-react';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import { Button, ErrorBox, Page, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';
import type { MemberOption } from '../components/costing/types';
import { CostingOverview } from '../components/costing/CostingOverview';
import { CostingDirectory } from '../components/costing/CostingDirectory';
import { CostingAnalyticsPanel } from '../components/costing/CostingAnalyticsPanel';
import { CostingSetupPanel } from '../components/costing/CostingSetupPanel';
import { CostingWorkspace } from '../components/costing/CostingWorkspace';

type TabKey = 'overview' | 'directory' | 'analytics' | 'setup';
const TABS: { key: TabKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'costing_tab_overview' },
  { key: 'directory', labelKey: 'costing_tab_directory' },
  { key: 'analytics', labelKey: 'costing_tab_analytics' },
  { key: 'setup', labelKey: 'costing_tab_setup' },
];

export function CostingPage() {
  const { orgId = '' } = useParams();
  const { t } = useLang();
  const { memberships } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const initial = searchParams.get('tab');
  const [tab, setTab] = useState<TabKey>((TABS.some((x) => x.key === initial) ? initial : 'overview') as TabKey);
  const [selectedCaseId, setSelectedCaseId] = useState<string | null>(null);
  const [refreshTick, setRefreshTick] = useState(0);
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
    if (effPerms.data) return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === permission);
    // A non-roster principal cannot read the roster-scoped effective-permission
    // projection (`users.read`); same policy as the layout shell: keep the
    // operational surface available and let each API remain the authority.
    if (effPerms.error && typeof effPerms.error === 'object' && 'problem' in effPerms.error
      && (effPerms.error as { problem?: { status?: number } }).problem?.status === 403) return true;
    return true;
  };
  const permResolved = Boolean(effPerms.data || effPerms.error);
  const canRead = hasPerm('costing.read');

  function chooseTab(next: TabKey) {
    setTab(next);
    const p = new URLSearchParams(searchParams);
    p.set('tab', next);
    setSearchParams(p, { replace: true });
  }
  function bump() { setRefreshTick((n) => n + 1); }

  if (!orgId) {
    return <Page title={t.costing_title} eyebrow={t.costing_eyebrow}><ErrorBox error={new Error(t.costing_required)} /></Page>;
  }
  if (selectedCaseId) {
    return (
      <CostingWorkspace key={selectedCaseId} orgId={orgId} caseId={selectedCaseId} can={hasPerm} members={members}
        onBack={() => { setSelectedCaseId(null); bump(); }} onMutated={bump} />
    );
  }
  return (
    <Page title={t.costing_title} eyebrow={t.costing_eyebrow} description={t.costing_desc}
      actions={(
        <Button type="button" onClick={() => window.location.reload()}>
          <RefreshCw size={14} aria-hidden="true" />{t.costing_refresh}
        </Button>
      )}>
      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.costing_title}
          className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 sm:min-w-0">
          {TABS.map((item) => {
            const selected = tab === item.key;
            const labelText = (t as unknown as Record<string, string>)[item.labelKey] ?? item.labelKey;
            return (
              <button key={item.key} type="button" role="tab" id={`costing-root-tab-${item.key}`}
                aria-selected={selected} aria-controls={`costing-root-panel-${item.key}`}
                onClick={() => chooseTab(item.key)}
                className={`inline-flex min-h-[44px] flex-1 items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none ${selected ? 'bg-[var(--accent)] text-[var(--on-accent)]' : 'hover:bg-[var(--bg)]'}`}>
                {labelText}
              </button>
            );
          })}
        </div>
      </div>
      {!permResolved ? <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4"><Skeleton lines={6} /></div> : null}
      {permResolved && !canRead ? (
        <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-6 text-sm font-semibold">{t.costing_forbidden}</div>
      ) : null}
      {permResolved && canRead ? (
        <div id={`costing-root-panel-${tab}`} role="tabpanel" aria-labelledby={`costing-root-tab-${tab}`} className="min-w-0">
          {tab === 'overview' ? <CostingOverview key={`ov-${refreshTick}`} orgId={orgId} can={hasPerm} onOpen={setSelectedCaseId} /> : null}
          {tab === 'directory' ? <CostingDirectory key={`dir-${refreshTick}`} orgId={orgId} can={hasPerm} onOpen={setSelectedCaseId} /> : null}
          {tab === 'analytics' ? <CostingAnalyticsPanel key={`an-${refreshTick}`} orgId={orgId} can={hasPerm} onOpen={setSelectedCaseId} /> : null}
          {tab === 'setup' ? <CostingSetupPanel key={`setup-${refreshTick}`} orgId={orgId} can={hasPerm} /> : null}
        </div>
      ) : null}
    </Page>
  );
}
