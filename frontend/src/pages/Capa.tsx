// Module 08: CAPA & Root Cause Analysis command center. One org-scoped route
// with tabs over real backend endpoints; server remains the authority for
// permissions, separation of duties, tenant/branch scope and every decision.
import { useState } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { RefreshCw } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import {
  Button, ErrorBox, Page, Skeleton,
} from '../components/ui';
import { useApi } from '../components/useApi';
import type { MemberOption } from '../components/capa/types';
import { CapaOverview } from '../components/capa/CapaOverview';
import { CapaDirectory } from '../components/capa/CapaDirectory';
import { CapaWorkspace } from '../components/capa/CapaWorkspace';
import { CapaAnalyticsPanel } from '../components/capa/CapaAnalyticsPanel';
import { CapaSetupPanel } from '../components/capa/CapaSetupPanel';

type TabKey = 'overview' | 'directory' | 'analytics' | 'setup';
const TABS: { key: TabKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'capa_tab_overview' },
  { key: 'directory', labelKey: 'capa_tab_directory' },
  { key: 'analytics', labelKey: 'capa_tab_analytics' },
  { key: 'setup', labelKey: 'capa_tab_setup' },
];

export function CapaPage() {
  const { orgId = '' } = useParams();
  const { t } = useLang();
  const { memberships } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const initial = searchParams.get('tab');
  const [tab, setTab] = useState<TabKey>((TABS.some((x) => x.key === initial) ? initial : 'overview') as TabKey);
  const [selectedCapaId, setSelectedCapaId] = useState<string | null>(null);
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
    if (effPerms.data) {
      return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === permission);
    }
    if (effPerms.error && typeof effPerms.error === 'object' && 'status' in effPerms.error
      && (effPerms.error as { status?: number }).status === 403) return false;
    return true;
  };
  const permResolved = Boolean(effPerms.data || effPerms.error);
  const canRead = hasPerm('capa.read');

  function chooseTab(next: TabKey) {
    setTab(next);
    const p = new URLSearchParams(searchParams);
    p.set('tab', next);
    setSearchParams(p, { replace: true });
  }
  function openCapa(id: string) {
    setSelectedCapaId(id);
  }
  function backToDirectory() {
    setSelectedCapaId(null);
    setRefreshTick((n) => n + 1);
  }
  function bump() {
    setRefreshTick((n) => n + 1);
  }

  if (!orgId) {
    return <Page title={t.capa_title} eyebrow={t.capa_eyebrow}><ErrorBox error={new Error(t.capa_required)} /></Page>;
  }
  if (selectedCapaId) {
    return (
      <CapaWorkspace orgId={orgId} capaId={selectedCapaId} can={hasPerm} members={members}
        onBack={backToDirectory} onMutated={bump} />
    );
  }
  return (
    <Page title={t.capa_title} eyebrow={t.capa_eyebrow} description={t.capa_desc}
      actions={(
        <div className="flex flex-wrap gap-2">
          <Button type="button" onClick={() => window.location.reload()}>
            <RefreshCw size={14} aria-hidden="true" />{t.capa_refresh}
          </Button>
        </div>
      )}>
      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.capa_title}
          className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 sm:min-w-0">
          {TABS.map((item) => {
            const selected = tab === item.key;
            const labelText = (t as unknown as Record<string, string>)[item.labelKey] ?? item.labelKey;
            return (
              <button key={item.key} type="button" role="tab" id={`capa-root-tab-${item.key}`}
                aria-selected={selected} aria-controls={`capa-root-panel-${item.key}`}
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
        <div role="alert" className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-6 text-sm font-semibold">
          {t.capa_forbidden}
        </div>
      ) : null}
      {permResolved && canRead ? (
        <div id={`capa-root-panel-${tab}`} role="tabpanel" aria-labelledby={`capa-root-tab-${tab}`} className="min-w-0">
          {tab === 'overview' ? <CapaOverview orgId={orgId} can={hasPerm} onOpen={openCapa} refreshKey={refreshTick} /> : null}
          {tab === 'directory' ? <CapaDirectory orgId={orgId} can={hasPerm} members={members} onOpen={openCapa} onCreated={openCapa} /> : null}
          {tab === 'analytics' ? <CapaAnalyticsPanel orgId={orgId} can={hasPerm} onOpen={openCapa} /> : null}
          {tab === 'setup' ? <CapaSetupPanel orgId={orgId} can={hasPerm} /> : null}
        </div>
      ) : null}
    </Page>
  );
}

// Keep api referenced for callers importing shared client behavior.
export const capaPageApi = api;
