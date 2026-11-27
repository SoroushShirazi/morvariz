// B71: governance command center. Overview cards over real organization records
// with deep links into the existing members/roles/invitations/branches/audit pages.
// Each card fetches independently. The primary read and the members card render
// a calm missing-scope state; cards whose denial cannot be represented without
// leaking data stay hidden. Other errors show inline with retry.

import { Link, useParams } from 'react-router';
import { Lock } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { formatDateTime } from '../i18n/format';
import { Empty, ErrorBox, FwdArrow, Page, Pill, Section, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';
import { ApiError } from '../api/client';

interface MemberRow {
  membershipId: string;
  userId: string;
  userName: string;
  email: string;
  status: string;
  roles: string[];
}

interface InvitationRow {
  invitationId: string;
  email: string;
  state: string;
  expiresAtUtc: string;
  createdAtUtc: string;
  clinicId?: string | null;
}

interface RoleRow {
  roleId: string;
  name: string;
  permissions: string[];
  memberCount: number;
}

interface LeaveRow {
  requestId: string;
  membershipId: string;
  memberName: string;
  kind: string;
  fromDate: string;
  toDate: string;
  status: string;
  createdAtUtc: string;
}

interface AuditRow {
  id: string;
  action: string;
  actorId: string;
  outcome: string;
  occurredAtUtc: string;
}

interface OrgDetails {
  orgId: string;
  legalName: string;
  status: string;
  timeZone: string;
  ownerMembershipId: string;
}

function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

/** Calm permission state for a read the caller may not perform. Names the
 * missing scope; deliberately not the red ErrorBox reserved for failures. */
function PermissionState({ scope }: { scope: string }) {
  const { t } = useLang();
  return (
    <div
      role="status"
      className="flex items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm"
    >
      <Lock aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--ink-3)]" />
      <div className="min-w-0">
        <p className="font-semibold">{t.ctNoAccess}</p>
        <p className="mt-0.5 text-xs st-mute">
          {t.ctScope}: <span className="tnum" dir="ltr">{scope}</span>
        </p>
      </div>
    </div>
  );
}

export function OverviewPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();

  const org = useApi<OrgDetails>(`/orgs/${orgId}`);
  const members = useApi<MemberRow[]>(`/orgs/${orgId}/members`);
  const invitations = useApi<InvitationRow[]>(`/orgs/${orgId}/invitations`);
  const roles = useApi<RoleRow[]>(`/orgs/${orgId}/roles`);
  const leaves = useApi<LeaveRow[]>(`/orgs/${orgId}/leave-requests`);
  const audit = useApi<{ items: AuditRow[]; total: number }>(`/orgs/${orgId}/audit?page=1&pageSize=5`);

  const pendingInvites = (invitations.data ?? []).filter((i) => i.state === 'Pending');
  const submittedLeaves = (leaves.data ?? []).filter((r) => r.status === 'Submitted');
  const activeMembers = (members.data ?? []).filter((m) => m.status === 'Active');

  // A 403 never renders as an empty zero. The org read is the page's primary
  // read: when it is denied there is nothing to show, so the page names the
  // missing scope calmly. Cards with their own gate keep their own state.
  const orgForbidden = org.error !== null && isForbidden(org.error);
  const membersForbidden = members.error !== null && isForbidden(members.error);
  const rolesForbidden = roles.error !== null && isForbidden(roles.error);
  const auditForbidden = audit.error !== null && isForbidden(audit.error);
  const invForbidden = invitations.error !== null && isForbidden(invitations.error);
  const leavesForbidden = leaves.error !== null && isForbidden(leaves.error);
  const pendingHidden = invForbidden && leavesForbidden;
  const pendingLoading =
    (invitations.loading || leaves.loading) &&
    !invitations.data && !leaves.data &&
    !invitations.error && !leaves.error;

  const executiveAction = (
    <Link
      to={`/org/${orgId}/overview/executive`}
      className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
    >
      {t.an_executive}
      <FwdArrow className="h-3.5 w-3.5 rtl:-scale-x-100" />
    </Link>
  );

  if (orgForbidden && !org.data) {
    return (
      <Page
        title={t.governance}
        eyebrow={t.navGroupWorkspace}
        description={t.governanceHint}
        actions={executiveAction}
      >
        <PermissionState scope="organization membership" />
      </Page>
    );
  }

  return (
    <Page
      title={t.governance}
      eyebrow={t.navGroupWorkspace}
      description={t.governanceHint}
      actions={executiveAction}
    >
      <div className="flex flex-col gap-4">
        {orgForbidden && !org.data ? null : (
        <Section title={t.orgProfile} hint={t.orgProfileHint}>
          {org.loading && !org.data ? (
            <Skeleton lines={2} />
          ) : org.error || !org.data ? (
            org.error && !isForbidden(org.error) ? <ErrorBox error={org.error} onRetry={org.refresh} /> : null
          ) : (
            <div className="flex flex-wrap items-center gap-3">
              <span
                aria-hidden
                className="flex h-12 w-12 shrink-0 items-center justify-center rounded-[var(--r-md)] bg-[var(--accent-soft)] font-display text-lg font-bold text-[var(--accent-ink)]"
              >
                {(org.data.legalName || '—').slice(0, 1).toUpperCase()}
              </span>
              <div className="min-w-0 flex-1">
                <p className="truncate font-display text-lg font-bold tracking-tight">{org.data.legalName}</p>
                <div className="mt-1 flex flex-wrap items-center gap-2 text-xs st-mute">
                  <Pill tone="info">{org.data.status}</Pill>
                  <span className="tnum" dir="ltr">{org.data.timeZone}</span>
                </div>
              </div>
            </div>
          )}
        </Section>
        )}

        {pendingHidden ? null : (
        <Section title={t.pendingApprovals} hint={t.pendingApprovalsHint}>
          {pendingLoading ? (
            <Skeleton lines={3} />
          ) : pendingInvites.length + submittedLeaves.length === 0 ? (
            <Empty>{t.noPendingItems}</Empty>
          ) : (
            <ul className="grid gap-2 sm:grid-cols-2">
              {pendingInvites.slice(0, 3).map((i) => (
                <li key={i.invitationId} className="relative flex min-h-[44px] items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-3.5 text-sm">
                  <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--warn)]" />
                  <span className="min-w-0">
                    <span className="tnum block truncate font-medium">{i.email}</span>
                    <span className="mt-0.5 block text-xs st-faint">{t.invitations}</span>
                  </span>
                  <Link to={`/org/${orgId}/invitations`} className="shrink-0 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]">
                    {t.viewAll}
                  </Link>
                </li>
              ))}
              {submittedLeaves.slice(0, 3).map((r) => (
                <li key={r.requestId} className="relative flex min-h-[44px] items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-3.5 text-sm">
                  <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--warn)]" />
                  <span className="min-w-0">
                    <span className="block truncate font-medium">{r.memberName}</span>
                    <span className="tnum mt-0.5 block truncate text-xs st-faint">
                      {r.kind} · <span dir="ltr">{r.fromDate} → {r.toDate}</span>
                    </span>
                  </span>
                  <Link to={`/org/${orgId}/members`} className="shrink-0 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]">
                    {t.viewAll}
                  </Link>
                </li>
              ))}
            </ul>
          )}
          {((invitations.error && !isForbidden(invitations.error)) || (leaves.error && !isForbidden(leaves.error))) ? (
            <div className="mt-2">
              <ErrorBox error={invitations.error ?? leaves.error} onRetry={() => { invitations.refresh(); leaves.refresh(); }} />
            </div>
          ) : null}
        </Section>
        )}

        <Section title={t.members} hint={members.data && !membersForbidden ? `${activeMembers.length}` : undefined}>
          {membersForbidden ? (
            <PermissionState scope="users.read" />
          ) : members.loading && !members.data ? (
            <Skeleton lines={3} />
          ) : members.error ? (
            <ErrorBox error={members.error} onRetry={members.refresh} />
          ) : (
            <div className="relative overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-4">
              <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--ok)]" />
              <p className="text-xs font-semibold st-faint">{t.members}</p>
              <p className="mt-1 flex flex-wrap items-baseline gap-2">
                <span className="tnum text-3xl font-bold leading-none">{activeMembers.length}</span>
                <span className="tnum text-xs st-mute">/ {members.data?.length ?? 0}</span>
                <span className="ms-auto">
                  <Link to={`/org/${orgId}/members`} className="inline-flex min-h-[32px] items-center text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]">
                    {t.viewAll}
                  </Link>
                </span>
              </p>
              <div aria-hidden className="mt-2.5 h-1.5 overflow-hidden rounded-full bg-[var(--surface-2)]">
                <span
                  className="block h-full rounded-full bg-[var(--ok)] transition-[width] duration-[var(--dur-panel)] ease-[var(--ease-out)]"
                  style={{ width: `${members.data && members.data.length > 0 ? Math.round((activeMembers.length / members.data.length) * 100) : 0}%` }}
                />
              </div>
            </div>
          )}
        </Section>

        {rolesForbidden && !roles.data ? null : (
        <Section title={t.roles} hint={`${roles.data?.length ?? '—'}`}>
          {roles.loading && !roles.data ? (
            <Skeleton lines={3} />
          ) : roles.error ? (
            isForbidden(roles.error) ? null : <ErrorBox error={roles.error} onRetry={roles.refresh} />
          ) : !roles.data || roles.data.length === 0 ? (
            <Empty>{t.empty}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {roles.data.map((r) => (
                <li key={r.roleId} className="flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:bg-[var(--surface-tint)]">
                  <span className="flex min-w-0 items-center gap-2">
                    <span aria-hidden className="h-1.5 w-1.5 shrink-0 rounded-full bg-[var(--craft)]" />
                    <span className="min-w-0 truncate font-semibold">{r.name}</span>
                  </span>
                  <span className="flex shrink-0 items-center gap-2">
                    <Pill tone="mute"><span className="tnum">{r.memberCount}</span></Pill>
                    <span className="tnum text-xs st-faint" aria-hidden>{r.permissions.length}</span>
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Section>
        )}

        {auditForbidden && !audit.data ? null : (
        <Section title={t.recentActivity} hint={`${audit.data?.total ?? '—'}`}>
          {audit.loading && !audit.data ? (
            <Skeleton lines={3} />
          ) : audit.error ? (
            isForbidden(audit.error) ? null : <ErrorBox error={audit.error} onRetry={audit.refresh} />
          ) : !audit.data || audit.data.items.length === 0 ? (
            <Empty>{t.empty}</Empty>
          ) : (
            <ol className="relative ms-1 flex flex-col gap-2.5 border-s border-[var(--border)] ps-4">
              {audit.data.items.map((a) => (
                <li key={a.id} className="tnum relative flex flex-wrap items-center justify-between gap-2 text-sm">
                  <span
                    aria-hidden
                    className="absolute start-[-1.32rem] top-1.5 h-2 w-2 rounded-full bg-[var(--accent)] ring-2 ring-[var(--surface)]"
                  />
                  <span className="min-w-0 truncate">{auditActionLabel(a.action, lang)}</span>
                  <span className="shrink-0 text-xs st-faint">{formatDateTime(a.occurredAtUtc, lang)}</span>
                </li>
              ))}
            </ol>
          )}
        </Section>
        )}
      </div>
    </Page>
  );
}
