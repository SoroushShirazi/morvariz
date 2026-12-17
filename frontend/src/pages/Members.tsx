// Members: roster, invite, suspend/remove/reactivate, branch assignment.
// Every mutation refreshes the roster; server problems surface with code + correlation.

import { Fragment, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { tx, useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import { Button, ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, Pager, Pill, ReasonDialog, SecondaryButton, Section, Select, Skeleton, StatusText, TextInput, parsePageSize, useMutation } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button as UiButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { EmailDeliveryNotice, useDeliveryCapabilities } from '../delivery/capabilities';

// Sticky table chrome: solid surface header so rows scroll beneath it with no
// translucency tricks (backdrop blur is reserved for hero-scale surfaces).
const TH = 'bg-[var(--surface)] px-3 py-2.5 font-semibold';
const TD = 'px-3 py-2.5';
const INVALID_INPUT = 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!';

interface Member {
  membershipId: string;
  userId: string;
  userName: string;
  email: string;
  status: string;
  branchId?: string | null;
  roles: string[];
}

interface RoleRef {
  roleId: string;
  name: string;
  permissions: string[];
}

interface BranchRef {
  branchId: string;
  name: string;
  isActive: boolean;
}

export function MembersPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const { memberships } = useAuth();
  const delivery = useDeliveryCapabilities();
  const ownMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const [params, setParams] = useSearchParams();
  // Server-side name/email search + status filter (bounded org query); the
  // applied values live in the URL so the view is refresh- and share-safe.
  const appliedQ = params.get('mq') ?? '';
  const appliedStatus = params.get('mstatus') ?? '';
  const roster = useApi<Member[]>(
    `/orgs/${orgId}/members` +
    (appliedQ ? `?q=${encodeURIComponent(appliedQ)}` : '') +
    (appliedStatus ? `${appliedQ ? '&' : '?'}status=${encodeURIComponent(appliedStatus)}` : ''),
  );
  const [email, setEmail] = useState('');
  const [inviteSent, setInviteSent] = useState(false);
  const { error: actionError, busy, run } = useMutation();
  const [suspendId, setSuspendId] = useState<string | null>(null);
  const [suspendReason, setSuspendReason] = useState('');
  const [removeId, setRemoveId] = useState<string | null>(null);
  const [removeReason, setRemoveReason] = useState('');
  const [reactivateId, setReactivateId] = useState<string | null>(null);
  // URL-persisted directory filters (Cases/Queue/Desk pattern): share-safe.
  const [q, setQ] = useState(() => params.get('mq') ?? '');
  const [statusFilter, setStatusFilter] = useState(() => params.get('mstatus') ?? '');
  const [roleFilter, setRoleFilter] = useState(() => params.get('mrole') ?? '');
  const [size, setSize] = useState(() => parsePageSize(params.get('msize')));
  const page = Math.max(1, Number(params.get('mpage') ?? 1) || 1);
  // Back/forward navigation rewrites the URL without touching drafts — mirror
  // it so the inputs always describe the actually applied filter.
  useEffect(() => {
    setQ(params.get('mq') ?? '');
    setStatusFilter(params.get('mstatus') ?? '');
    setRoleFilter(params.get('mrole') ?? '');
    setSize(parsePageSize(params.get('msize')));
  }, [params]);
  const [openCaps, setOpenCaps] = useState<string | null>(null);
  const rolesList = useApi<RoleRef[]>(`/orgs/${orgId}/roles`);
  const branchesList = useApi<BranchRef[]>(`/orgs/${orgId}/branches`);
  // Pending-invitation badges (roster-gated separately; states only, never secrets).
  const invites = useApi<{ invitationId: string; email: string; state: string }[]>(
    `/orgs/${orgId}/invitations`,
  );
  const clinicsList = useApi<{ items: { clinicId: string; name: string }[]; total: number }>(
    `/orgs/${orgId}/clinics?q=&includeInactive=0&page=1&pageSize=100`);
  const [rolesEditorId, setRolesEditorId] = useState<string | null>(null);
  const [rolesChecked, setRolesChecked] = useState<string[]>([]);
  // G06-S1: optional clinic binding turns the invite into a dentist-portal
  // login (Dentist role + portal scope). The server validates the roster match.
  const [inviteClinic, setInviteClinic] = useState('');
  const [inviteRoleIds, setInviteRoleIds] = useState<string[]>([]);
  const memberRoleId = (rolesList.data ?? []).find((r) => r.name === 'Member')?.roleId ?? '';
  // Default staff invitations to the least-privilege built-in Member role so
  // the form can never submit a zero-permission invitation; the inviter can
  // still choose different roles explicitly.
  useEffect(() => {
    if (memberRoleId && inviteRoleIds.length === 0) setInviteRoleIds([memberRoleId]);
  }, [memberRoleId, inviteRoleIds.length]);
  const [branchEditorId, setBranchEditorId] = useState<string | null>(null);
  const [branchValue, setBranchValue] = useState('');

  function suspendTarget() {
    return rows.find((m) => m.membershipId === suspendId) ?? null;
  }
  function reactivateTarget() {
    return rows.find((m) => m.membershipId === reactivateId) ?? null;
  }

  function rolesTarget() {
    return rows.find((m) => m.membershipId === rolesEditorId) ?? null;
  }
  function branchTarget() {
    return rows.find((m) => m.membershipId === branchEditorId) ?? null;
  }

  function openRolesEditor(m: Member) {
    const ids = (rolesList.data ?? [])
      .filter((r) => m.roles.includes(r.name))
      .map((r) => r.roleId);
    setRolesChecked(ids);
    setRolesEditorId(m.membershipId);
  }

  function toggleRole(roleId: string) {
    setRolesChecked((prev) => (prev.includes(roleId) ? prev.filter((id) => id !== roleId) : [...prev, roleId]));
  }

  async function saveRoles() {
    const target = rolesTarget();
    if (!target || busy) return;
    await run(
      () => api(`/memberships/${target.membershipId}/roles`, { method: 'PUT', body: JSON.stringify({ roleIds: rolesChecked }) }),
      roster.refresh,
    ).then((ok) => {
      if (ok) setRolesEditorId(null);
    });
  }

  function openBranchEditor(m: Member) {
    setBranchValue(m.branchId ?? '');
    setBranchEditorId(m.membershipId);
  }

  async function saveBranch() {
    const target = branchTarget();
    if (!target || busy) return;
    await run(
      () => api(`/memberships/${target.membershipId}/branch`, { method: 'PATCH', body: JSON.stringify({ branchId: branchValue || null }) }),
      roster.refresh,
    ).then((ok) => {
      if (ok) setBranchEditorId(null);
    });
  }

  async function invite(event: FormEvent) {
    event.preventDefault();
    // The capability gate is the source of truth: never post an invitation the
    // server has already reported it cannot deliver.
    if (!email.trim() || busy || delivery.emailAvailable !== true) return;
    setInviteSent(false);
    const dentistRoleId = (rolesList.data ?? []).find((r) => r.name === 'Dentist')?.roleId;
    const ok = await run(
      () =>
        api(`/orgs/${orgId}/invitations`, {
          method: 'POST',
          body: JSON.stringify({
            email: email.trim(),
            roleIds: inviteClinic ? (dentistRoleId ? [dentistRoleId] : []) : inviteRoleIds,
            clinicId: inviteClinic || null,
          }),
        }),
      // Pending badges read the invitations list — refresh it too, otherwise
      // the new invite stays invisible until a manual reload.
      () => {
        roster.refresh();
        invites.refresh();
      },
    );
    if (ok) {
      setEmail('');
      setInviteClinic('');
      setInviteRoleIds(memberRoleId ? [memberRoleId] : []);
      setInviteSent(true);
    }
  }

  if (roster.loading)
    return (
      <Page title={t.members} eyebrow={t.navGroupOrganization}>
        <Skeleton lines={4} />
      </Page>
    );
  if (roster.error)
    return (
      <Page title={t.members} eyebrow={t.navGroupOrganization}>
        {/* Roster is the primary permission surface; render one honest error
            instead of stacking duplicate 403 boxes from secondary reads. */}
        <ErrorBox error={roster.error} onRetry={() => { roster.refresh(); invites.refresh(); }} />
      </Page>
    );
  const rows = roster.data ?? [];
  // Pending invitations by email: invited-but-not-joined members are visible.
  const pendingEmails = new Set(
    (invites.data ?? []).filter((i) => i.state === 'Pending').map((i) => i.email.trim().toLowerCase()),
  );
  const filtered = rows.filter((m) => {
    if (roleFilter && !m.roles.includes(roleFilter)) return false;
    return true;
  });
  const pages = Math.max(1, Math.ceil(filtered.length / size));
  const safePage = Math.min(page, pages);
  const pageRows = filtered.slice((safePage - 1) * size, safePage * size);
  // The members endpoint is unpaginated (no page/pageSize/role params, no
  // total), so role filtering and slicing happen here over the fetched roster.
  // This range states exactly which slice is on screen — never a server total.
  const firstRow = filtered.length === 0 ? 0 : (safePage - 1) * size + 1;
  const lastRow = Math.min(filtered.length, safePage * size);

  function commitFilters(nextPage = 1, nextSize?: number) {
    const s = nextSize ?? size;
    const next = new URLSearchParams();
    if (q.trim()) next.set('mq', q.trim());
    if (statusFilter) next.set('mstatus', statusFilter);
    if (roleFilter) next.set('mrole', roleFilter);
    if (s !== 25) next.set('msize', String(s));
    if (nextPage > 1) next.set('mpage', String(nextPage));
    setParams(next);
  }

  function clearFilters() {
    setQ('');
    setStatusFilter('');
    setRoleFilter('');
    setParams(new URLSearchParams());
  }

  function removeTarget() {
    return rows.find((m) => m.membershipId === removeId) ?? null;
  }
  const memberStatus = (status: string) =>
    status === 'Active' ? t.memberActive
      : status === 'Suspended' ? t.memberSuspended
        : status === 'Removed' ? t.memberRemoved : status;

  return (
    <Page
      title={t.members}
      eyebrow={t.navGroupOrganization}
      description={<span className="tnum">{formatCount(filtered.length, lang)} / {formatCount(rows.length, lang)}</span>}
    >
      <div className="flex flex-col gap-4">
        <Section title={t.invite} hint={t.inviteEmail}>
          {delivery.emailAvailable === true ? (
            <InviteForm
              email={email} setEmail={setEmail} invite={invite} busy={busy} t={t} sent={inviteSent}
              clinics={clinicsList.data?.items ?? []} inviteClinic={inviteClinic} setInviteClinic={setInviteClinic}
              roles={rolesList.data ?? []} inviteRoleIds={inviteRoleIds} setInviteRoleIds={setInviteRoleIds}
            />
          ) : (
            <EmailDeliveryNotice
              loading={delivery.loading}
              failed={delivery.failed}
              reason={delivery.capabilities?.email.reason}
              onRetry={delivery.refresh}
            />
          )}
          {clinicsList.error ? <ErrorBox error={clinicsList.error} onRetry={clinicsList.refresh} /> : null}
        </Section>
        <SkillsSection orgId={orgId ?? ''} />
        <Section title={t.filters} hint={t.filtersHint}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              commitFilters(1);
            }}
            className="grid max-w-3xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3"
          >
            <Field label={t.search}>
              <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} placeholder={t.search} aria-label={t.search} />
            </Field>
            <Field label={t.status}>
              <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)} aria-label={t.status}>
                <option value="">{t.allStatuses}</option>
                {['Active', 'Suspended', 'Removed'].map((s) => (
                  <option key={s} value={s}>{memberStatus(s)}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.roles}>
              <Select value={roleFilter} onChange={(e) => setRoleFilter(e.target.value)} aria-label={t.roles}>
                <option value="">{t.all}</option>
                {(rolesList.data ?? []).map((r) => (
                  <option key={r.roleId} value={r.name}>{r.name}</option>
                ))}
              </Select>
            </Field>
            <div className="flex flex-wrap items-stretch gap-2 [&>button]:grow">
              <Button type="submit" disabled={roster.loading}>{t.apply}</Button>
              <SecondaryButton type="button" onClick={clearFilters}>{t.clearFilters}</SecondaryButton>
            </div>
          </form>
            {rolesList.error ? <ErrorBox error={rolesList.error} onRetry={rolesList.refresh} /> : null}
        </Section>
        {actionError ? <ErrorBox error={actionError} /> : null}
        {invites.error ? <ErrorBox error={invites.error} onRetry={invites.refresh} /> : null}
        {filtered.length === 0 ? (
          <Empty>{t.noMembers}</Empty>
        ) : (
          <>
            {/* Mobile: stacked records with the same chrome as the desktop sheet. */}
            <ul className="flex flex-col gap-2.5 md:hidden">
              {pageRows.map((m) => (
                <li
                  key={m.membershipId}
                  className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
                >
                  <div className="flex items-start justify-between gap-2.5">
                    <div className="min-w-0 flex-1">
                      <strong className="block break-words text-sm font-semibold leading-6">{m.userName}</strong>
                      <span dir="ltr" className="tnum block break-all text-start text-xs st-mute" title={m.email}>{m.email}</span>
                    </div>
                    <span className="shrink-0">
                      <Pill tone={m.status === 'Active' ? 'ok' : m.status === 'Suspended' ? 'warn' : 'mute'}>{memberStatus(m.status)}</Pill>
                    </span>
                  </div>
                  <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
                    {m.roles.length === 0 ? <span className="text-xs st-faint">—</span> : m.roles.map((r) => (
                      <Pill key={r} tone="craft">{r}</Pill>
                    ))}
                    {pendingEmails.has(m.email.trim().toLowerCase()) ? (
                      <Pill tone="info">{t.invitePending}</Pill>
                    ) : null}
                  </div>
                  <div className="mt-3 grid grid-cols-2 gap-1.5 [&>button]:min-w-0 [&>button]:break-words [&>button]:px-2 [&>button:last-child:nth-child(odd)]:col-span-2">
                    {m.status === 'Active' ? (
                      <SecondaryButton
                        disabled={busy || m.membershipId === ownMembershipId}
                        title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                        onClick={() => {
                          setSuspendId(m.membershipId);
                          setSuspendReason('');
                        }}
                      >
                        {t.suspend}
                      </SecondaryButton>
                    ) : (
                      <>
                        <SecondaryButton
                          disabled={busy || m.membershipId === ownMembershipId}
                          title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                          onClick={() => setReactivateId(m.membershipId)}
                        >
                          {t.reactivate}
                        </SecondaryButton>
                        {m.status === 'Suspended' ? (
                          <SecondaryButton
                            disabled={busy || m.membershipId === ownMembershipId}
                            title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                            onClick={() => {
                              setRemoveId(m.membershipId);
                              setRemoveReason('');
                            }}
                          >
                            {t.remove}
                          </SecondaryButton>
                        ) : null}
                      </>
                    )}
                    <SecondaryButton
                      onClick={() => setOpenCaps(openCaps === m.membershipId ? null : m.membershipId)}
                      aria-expanded={openCaps === m.membershipId}
                    >
                      {t.skills}
                    </SecondaryButton>
                    <SecondaryButton disabled={busy} onClick={() => openRolesEditor(m)}>
                      {t.memberRoles}
                    </SecondaryButton>
                    <SecondaryButton disabled={busy} onClick={() => openBranchEditor(m)}>
                      {t.branch}
                    </SecondaryButton>
                  </div>
                  {openCaps === m.membershipId ? (
                    <MemberCapabilities orgId={orgId ?? ''} membershipId={m.membershipId} />
                  ) : null}
                </li>
              ))}
            </ul>
            {/* Desktop: dense sheet with a sticky, blurred header. */}
            <div tabIndex={0} className="table-scroll hidden md:block">
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={`${TH} text-start`}>{t.userName}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.email}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.status}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.roles}</th>
                    <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.quickActions}</span></th>
                  </tr>
                </thead>
                <tbody>
                  {pageRows.map((m) => (
                    <Fragment key={m.membershipId}>
                    <tr className="group align-middle transition-colors duration-[var(--dur-micro)]">
                      <td className={`${TD} tnum max-w-[12rem] truncate font-medium`} title={m.userName}>
                        {m.userName}
                        {pendingEmails.has(m.email.trim().toLowerCase()) ? (
                          <span className="ms-1.5 inline-flex items-center rounded-[var(--r-pill)] bg-[var(--info-soft)] px-2 py-0.5 text-[0.6875rem] font-semibold text-[var(--info)]">{t.invitePending}</span>
                        ) : null}
                      </td>
                      <td dir="ltr" className={`${TD} tnum max-w-[16rem] truncate text-start st-mute`} title={m.email}>{m.email}</td>
                      <td className={TD}>
                        <Pill tone={m.status === 'Active' ? 'ok' : m.status === 'Suspended' ? 'warn' : 'mute'}>{memberStatus(m.status)}</Pill>
                      </td>
                      <td className={`${TD} max-w-[14rem] truncate st-mute`} title={m.roles.join(', ')}>{m.roles.join(', ') || '—'}</td>
                      <td className={TD}>
                        <div className="flex items-center justify-end gap-0.5">
                          {m.status === 'Active' ? (
                            <UiButton
                              size="sm"
                              variant="ghost"
                              className="text-[var(--err)] hover:bg-[var(--err-soft)]"
                              disabled={busy || m.membershipId === ownMembershipId}
                              title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                              onClick={() => {
                                setSuspendId(m.membershipId);
                                setSuspendReason('');
                              }}
                            >
                              {t.suspend}
                            </UiButton>
                          ) : (
                            <>
                              <UiButton
                                size="sm"
                                variant="ghost"
                                className="text-[var(--accent-ink)]"
                                disabled={busy || m.membershipId === ownMembershipId}
                                title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                                onClick={() => setReactivateId(m.membershipId)}
                              >
                                {t.reactivate}
                              </UiButton>
                              {m.status === 'Suspended' ? (
                                <UiButton
                                  size="sm"
                                  variant="ghost"
                                  className="text-[var(--err)] hover:bg-[var(--err-soft)]"
                                  disabled={busy || m.membershipId === ownMembershipId}
                                  title={m.membershipId === ownMembershipId ? t.cannotSuspendSelf : undefined}
                                  onClick={() => {
                                    setRemoveId(m.membershipId);
                                    setRemoveReason('');
                                  }}
                                >
                                  {t.remove}
                                </UiButton>
                              ) : null}
                            </>
                          )}
                          <UiButton
                            size="sm"
                            variant="ghost"
                            onClick={() => setOpenCaps(openCaps === m.membershipId ? null : m.membershipId)}
                            aria-expanded={openCaps === m.membershipId}
                          >
                            {t.skills}
                          </UiButton>
                          <UiButton size="sm" variant="ghost" disabled={busy} onClick={() => openRolesEditor(m)}>
                            {t.memberRoles}
                          </UiButton>
                          <UiButton size="sm" variant="ghost" disabled={busy} onClick={() => openBranchEditor(m)}>
                            {t.branch}
                          </UiButton>
                        </div>
                      </td>
                    </tr>
                    {openCaps === m.membershipId ? (
                      <tr>
                        <td colSpan={5} className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-3">
                          <MemberCapabilities orgId={orgId ?? ''} membershipId={m.membershipId} />
                        </td>
                      </tr>
                    ) : null}
                    </Fragment>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager
              page={safePage}
              pages={pages}
              size={size}
              prevLabel={t.prevPage}
              nextLabel={t.nextPage}
              sizeLabel={t.pageSize}
              onPrev={() => commitFilters(safePage - 1)}
              onNext={() => commitFilters(safePage + 1)}
              onSizeChange={(next) => {
                setSize(next);
                commitFilters(1, next);
              }}
            />
            {/* Honest range for a client-sliced roster: the endpoint returns
                every membership, so this is a real "n of total", not a page of
                an unknown server total. */}
            <p className="tnum mt-1 text-center text-xs st-mute" role="status">
              {tx(t.pvShowing, {
                from: formatCount(firstRow, lang),
                to: formatCount(lastRow, lang),
                total: formatCount(filtered.length, lang),
              })}
            </p>
          </>
        )}
        {suspendTarget() ? (
          <ReasonDialog
            title={t.suspend}
            reasonLabel={t.reason}
            tooShortLabel={t.reasonTooShort}
            reason={suspendReason}
            onReasonChange={setSuspendReason}
            confirmLabel={t.suspend}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(
                () =>
                  api(`/memberships/${suspendTarget()!.membershipId}/suspend`, {
                    method: 'PATCH',
                    body: JSON.stringify({ reason: suspendReason.trim() }),
                  }),
                () => {
                  roster.refresh();
                  invites.refresh();
                },
              ).then((ok) => {
                if (ok) setSuspendId(null);
              })
            }
            onCancel={() => setSuspendId(null)}
          />
        ) : null}
        {removeTarget() ? (
          <ReasonDialog
            title={t.remove}
            reasonLabel={t.reason}
            tooShortLabel={t.reasonTooShort}
            reason={removeReason}
            onReasonChange={setRemoveReason}
            confirmLabel={t.remove}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(
                () =>
                  api(`/memberships/${removeTarget()!.membershipId}/remove`, {
                    method: 'PATCH',
                    body: JSON.stringify({ reason: removeReason.trim() }),
                  }),
                () => {
                  roster.refresh();
                  invites.refresh();
                },
              ).then((ok) => {
                if (ok) setRemoveId(null);
              })
            }
            onCancel={() => setRemoveId(null)}
          />
        ) : null}
        {reactivateTarget() ? (
          <ConfirmDialog
            title={t.reactivate}
            body={<span className="tnum">{reactivateTarget()!.userName}</span>}
            confirmLabel={t.reactivate}
            cancelLabel={t.cancel}
            danger={false}
            busy={busy}
            onConfirm={() =>
              void run(
                () => api(`/memberships/${reactivateTarget()!.membershipId}/reactivate`, { method: 'PATCH' }),
                () => {
                  roster.refresh();
                  invites.refresh();
                },
              ).then((ok) => {
                if (ok) setReactivateId(null);
              })
            }
            onCancel={() => setReactivateId(null)}
          />
        ) : null}
        {rolesTarget() ? (
          <Dialog title={t.memberRoles} onClose={() => setRolesEditorId(null)} wide>
            <div className="mb-4 flex items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
              <span aria-hidden className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)]">
                {rolesTarget()!.userName.trim().slice(0, 2)}
              </span>
              <span className="min-w-0">
                <span className="block truncate text-sm font-semibold">{rolesTarget()!.userName}</span>
                <span dir="ltr" className="tnum block truncate text-start text-xs st-faint">{rolesTarget()!.email}</span>
              </span>
            </div>
            {rolesList.loading ? (
              <Skeleton lines={2} />
            ) : rolesList.error ? (
              <ErrorBox error={rolesList.error} onRetry={rolesList.refresh} />
            ) : (rolesList.data ?? []).length === 0 ? (
              <Empty>{t.noRoles}</Empty>
            ) : (
              <div className="flex max-h-64 flex-col overflow-y-auto rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)]">
                {(rolesList.data ?? []).map((role, index) => (
                  <label
                    key={role.roleId}
                    className="flex min-h-[44px] cursor-pointer items-center gap-2.5 border-b border-[var(--border)] px-3 text-sm transition-colors last:border-0 hover:bg-[var(--surface-tint)]"
                  >
                    <input
                      type="checkbox"
                      className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                      checked={rolesChecked.includes(role.roleId)}
                      onChange={() => toggleRole(role.roleId)}
                      autoFocus={index === 0}
                    />
                    <span className="min-w-0 truncate">{role.name}</span>
                  </label>
                ))}
              </div>
            )}
            <div className="mt-4 flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
              <UiButton variant="secondary" disabled={busy} onClick={() => setRolesEditorId(null)}>
                {t.cancel}
              </UiButton>
              <UiButton
                disabled={busy || rolesList.loading || !!rolesList.error || (rolesList.data ?? []).length === 0}
                onClick={saveRoles}
              >
                {t.save}
              </UiButton>
            </div>
          </Dialog>
        ) : null}
        {branchTarget() ? (
          <Dialog title={t.branch} onClose={() => setBranchEditorId(null)}>
            <div className="mb-4 flex items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
              <span aria-hidden className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)]">
                {branchTarget()!.userName.trim().slice(0, 2)}
              </span>
              <span className="min-w-0">
                <span className="block truncate text-sm font-semibold">{branchTarget()!.userName}</span>
                <span dir="ltr" className="tnum block truncate text-start text-xs st-faint">{branchTarget()!.email}</span>
              </span>
            </div>
            {branchesList.loading ? (
              <Skeleton lines={1} />
            ) : branchesList.error ? (
              <ErrorBox error={branchesList.error} onRetry={branchesList.refresh} />
            ) : (branchesList.data ?? []).length === 0 ? (
              <Empty>{t.noBranches}</Empty>
            ) : (
              <Field label={t.branch}>
                <Select value={branchValue} onChange={(e) => setBranchValue(e.target.value)} autoFocus>
                  <option value="">{t.noBranch}</option>
                  {(branchesList.data ?? []).map((b) => (
                    <option key={b.branchId} value={b.branchId} disabled={!b.isActive}>
                      {b.name}
                    </option>
                  ))}
                </Select>
              </Field>
            )}
            <div className="mt-4 flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
              <UiButton variant="secondary" disabled={busy} onClick={() => setBranchEditorId(null)}>
                {t.cancel}
              </UiButton>
              <UiButton
                disabled={busy || branchesList.loading || !!branchesList.error || (branchesList.data ?? []).length === 0}
                onClick={saveBranch}
              >
                {t.save}
              </UiButton>
            </div>
          </Dialog>
        ) : null}
        <TimeOffSection orgId={orgId ?? ''} />
      </div>
    </Page>
  );
}

interface LeaveRequest {
  requestId: string;
  membershipId: string;
  memberName: string;
  kind: string;
  fromDate: string;
  toDate: string;
  days: number;
  reason: string | null;
  status: string;
  reviewedByMembershipId: string | null;
  reviewNote: string | null;
  canReview: boolean;
  createdAtUtc: string;
}

// G31: time-off self-service on the Members page (every active member can read
// it — the roster needs users.read, which the default Member role holds).
// Members create their own requests; approve/reject buttons render only when
// the server reports canReview (permission-aware, never guessed client-side).
// Submit/Cancel show on own non-final rows AND on others' rows for managers
// (Administrator ⇒ users.manage; the backend OwnOrManagedAsync permits it and
// still enforces every transition, so self-approval stays impossible).
// G31-R: roster visibility — approved absences overlapping the device-local
// today, derived from the already-fetched list (no new endpoint). Scoped to
// what the viewer may see (managers see the roster, members their own rows),
// so the empty state says "visible", never "everyone".
function AwayTodayStrip({ rows }: { rows: LeaveRequest[] }) {
  const { t, lang } = useLang();
  const d = new Date();
  const today = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  const away = rows.filter((r) => r.status === 'Approved' && r.fromDate <= today && r.toDate >= today);
  return (
    <div className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5">
      <p className="mb-1.5 text-[0.8125rem] font-semibold">
        {t.awayToday} <span className="tnum st-faint">· {formatCount(away.length, lang)}</span>
      </p>
      {away.length === 0 ? (
        <p className="text-xs st-mute">{t.noAwayToday}</p>
      ) : (
        <ul className="flex flex-col gap-1">
          {away.map((r) => (
            <li key={r.requestId} className="break-words text-xs">
              <span className="font-semibold">{r.memberName}</span>
              <span className="st-faint"> · {r.kind === 'Sick' ? t.kindSick : t.kindLeave} · <span dir="ltr" className="tnum">{r.fromDate} → {r.toDate}</span></span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function TimeOffSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  // Managers (Administrator role ⇒ users.manage) may act on others' drafts;
  // the server still enforces the real permission on every transition.
  const canManageRoster = (me?.roles ?? []).includes('Administrator');
  const list = useApi<LeaveRequest[]>(`/orgs/${orgId}/leave-requests`);
  const mutation = useMutation();
  const [kind, setKind] = useState('Leave');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [reason, setReason] = useState('');
  const [approveId, setApproveId] = useState<string | null>(null);
  const [approveNote, setApproveNote] = useState('');
  const [rejectFor, setRejectFor] = useState<LeaveRequest | null>(null);
  const [rejectNote, setRejectNote] = useState('');
  const [cancelFor, setCancelFor] = useState<LeaveRequest | null>(null);

  const kindLabel = (k: string) => (k === 'Sick' ? t.kindSick : t.kindLeave);
  const [leaveStatus, setLeaveStatus] = useState('');
  const [leaveQ, setLeaveQ] = useState('');

  const leaveRows = (list.data ?? []).filter((r) => {
    if (leaveStatus && r.status !== leaveStatus) return false;
    const needle = leaveQ.trim().toLowerCase();
    return needle === '' || r.memberName.toLowerCase().includes(needle);
  });
  const rangeInvalid = from !== '' && to !== '' && from > to;

  function create(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy) return;
    if (rangeInvalid) return;
    void mutation.run(
      () =>
        api(`/orgs/${orgId}/leave-requests`, {
          method: 'POST',
          body: JSON.stringify({
            kind,
            fromDate: from || null,
            toDate: to || null,
            reason: reason.trim() || null,
          }),
        }).then(() => {
          setFrom('');
          setTo('');
          setReason('');
        }),
      list.refresh,
    );
  }

  function transition(id: string, path: 'submit' | 'approve' | 'reject' | 'cancel', note?: string) {
    if (mutation.busy) return Promise.resolve(false);
    return mutation.run(
      () =>
        api(`/leave-requests/${id}/${path}`, {
          method: 'POST',
          body: path === 'approve' || path === 'reject' ? JSON.stringify({ note: note ?? null }) : undefined,
        }),
      list.refresh,
    );
  }

  return (
    <Section title={t.timeOff} hint={t.timeOffHint}>
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <form onSubmit={create} className="mb-3 grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
        <Field label={t.timeOff}>
          <Select value={kind} onChange={(e) => setKind(e.target.value)} aria-label={t.timeOff}>
            <option value="Leave">{t.kindLeave}</option>
            <option value="Sick">{t.kindSick}</option>
          </Select>
        </Field>
        <Field label={t.reason}>
          <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
        </Field>
        <Field label={t.leaveFrom}>
          <DateInput
            
            dir="ltr"
            className={`tnum ${rangeInvalid ? INVALID_INPUT : ''}`}
            value={from}
            onChange={(e) => setFrom(e.target.value)}
            aria-invalid={rangeInvalid ? true : undefined}
            required
          />
        </Field>
        <Field label={t.leaveTo}>
          <DateInput
            
            dir="ltr"
            className={`tnum ${rangeInvalid ? INVALID_INPUT : ''}`}
            value={to}
            onChange={(e) => setTo(e.target.value)}
            aria-invalid={rangeInvalid ? true : undefined}
            required
          />
        </Field>
        <div className="grid sm:col-span-2 sm:block">
          <Button type="submit" disabled={mutation.busy || rangeInvalid}>{t.create}</Button>
        </div>
        {rangeInvalid ? (
          <p role="alert" className="flex items-center gap-1.5 text-xs st-err sm:col-span-2">
            <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
            {t.invalidDateRange}
          </p>
        ) : null}
      </form>
      {list.loading ? (
        <Skeleton lines={3} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.length === 0 ? (
        <Empty>{t.empty}</Empty>
      ) : (
        <AwayTodayStrip rows={list.data} />
      )}
      {!list.loading && !list.error && list.data && list.data.length > 0 ? (
        <form
          onSubmit={(e) => e.preventDefault()}
          className="mb-2 grid max-w-2xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3"
        >
          <Field label={t.search}>
            <TextInput value={leaveQ} onChange={(e) => setLeaveQ(e.target.value)} maxLength={100} placeholder={t.search} aria-label={t.search} />
          </Field>
          <Field label={t.status}>
            <Select value={leaveStatus} onChange={(e) => setLeaveStatus(e.target.value)} aria-label={t.status}>
              <option value="">{t.allStatuses}</option>
              {[
                { value: 'Draft', label: t.stDraft },
                { value: 'Submitted', label: t.stSubmitted },
                { value: 'Approved', label: t.stApproved },
                { value: 'Rejected', label: t.stRejected },
                { value: 'Cancelled', label: t.stCancelled },
              ].map((s) => (
                <option key={s.value} value={s.value}>{s.label}</option>
              ))}
            </Select>
          </Field>
          <div className="flex items-end">
            <SecondaryButton
              type="button"
              className="w-full sm:w-auto"
              onClick={() => {
                setLeaveQ('');
                setLeaveStatus('');
              }}
            >
              {t.clearFilters}
            </SecondaryButton>
          </div>
        </form>
      ) : null}
      {!list.loading && !list.error && list.data && list.data.length > 0 ? (
        leaveRows.length === 0 ? (
          <Empty>{t.empty}</Empty>
        ) : (
        <ul className="mt-3 flex flex-col gap-2">
          {leaveRows.map((r) => (
            <li key={r.requestId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-3 text-sm shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]">
              <div className="flex flex-wrap items-start justify-between gap-x-2 gap-y-1.5">
                <div className="flex min-w-0 flex-wrap items-baseline gap-x-2">
                  <span className="break-words font-semibold">{r.memberName}</span>
                  <span className="text-xs st-faint">{kindLabel(r.kind)}</span>
                </div>
                <Pill tone={r.status === 'Approved' ? 'ok' : r.status === 'Rejected' || r.status === 'Cancelled' ? 'mute' : r.status === 'Submitted' ? 'info' : 'craft'}>
                  <StatusText code={r.status} />
                </Pill>
              </div>
              <div className="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs st-mute">
                <span dir="ltr" className="tnum">{r.fromDate} → {r.toDate}</span>
                <span dir="ltr" className="tnum rounded-[var(--r-pill)] bg-[var(--bg)] px-2 py-0.5 font-semibold">{r.days}d</span>
              </div>
              {r.reason ? (
                <p className="mt-1.5 break-words text-xs leading-6 st-mute">{r.reason}</p>
              ) : null}
              {r.reviewNote ? (
                <p className="mt-1 break-words text-xs leading-6 st-faint">{t.reviewNote}: {r.reviewNote}</p>
              ) : null}
              <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
                {/* Own non-final rows: submit/cancel. Managers (users.manage) may
                    also submit/cancel OTHERS' drafts — the backend permits it
                    via OwnOrManagedAsync; the approve/reject buttons below
                    still render only when the server reports canReview, so
                    self-approval stays impossible. */}
                {r.status === 'Draft' && me && (r.membershipId === me.membershipId || canManageRoster) ? (
                  <SecondaryButton disabled={mutation.busy} onClick={() => void transition(r.requestId, 'submit')}>
                    {t.submitRequest}
                  </SecondaryButton>
                ) : null}
                {(r.status === 'Draft' || r.status === 'Submitted') && me && (r.membershipId === me.membershipId || canManageRoster) ? (
                  <SecondaryButton disabled={mutation.busy} onClick={() => setCancelFor(r)}>
                    {t.cancel}
                  </SecondaryButton>
                ) : null}
                {r.canReview ? (
                  <>
                    <SecondaryButton disabled={mutation.busy} onClick={() => { setApproveId(r.requestId); setApproveNote(''); }}>
                      {t.approveRequest}
                    </SecondaryButton>
                    <SecondaryButton disabled={mutation.busy} onClick={() => { setRejectFor(r); setRejectNote(''); }}>
                      {t.rejectRequest}
                    </SecondaryButton>
                  </>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
        )
      ) : null}
      {cancelFor ? (
        <ConfirmDialog
          title={t.cancel}
          body={
            <span>{cancelFor.memberName} · <span dir="ltr" className="tnum">{cancelFor.fromDate} → {cancelFor.toDate}</span></span>
          }
          confirmLabel={t.confirm}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() =>
            void transition(cancelFor.requestId, 'cancel').then((ok) => {
              if (ok) setCancelFor(null);
            })
          }
          onCancel={() => setCancelFor(null)}
        />
      ) : null}
      {approveId ? (
        <ConfirmDialog
          title={t.approveRequest}
          body={
            <Field label={t.reviewNote}>
              <TextInput value={approveNote} onChange={(e) => setApproveNote(e.target.value)} maxLength={500} />
            </Field>
          }
          confirmLabel={t.approveRequest}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() =>
            void transition(approveId, 'approve', approveNote.trim() || undefined).then((ok) => {
              if (ok) setApproveId(null);
            })
          }
          onCancel={() => setApproveId(null)}
        />
      ) : null}
      {rejectFor ? (
        <ReasonDialog
          title={t.rejectRequest}
          reasonLabel={t.reason}
          tooShortLabel={t.reasonTooShort}
          reason={rejectNote}
          onReasonChange={setRejectNote}
          confirmLabel={t.rejectRequest}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() =>
            void transition(rejectFor.requestId, 'reject', rejectNote.trim()).then((ok) => {
              if (ok) setRejectFor(null);
            })
          }
          onCancel={() => setRejectFor(null)}
        />
      ) : null}
    </Section>
  );
}

interface Skill {
  skillId: string;
  name: string;
}

interface MemberSkill {
  membershipId: string;
  skillId: string;
  skillName: string;
  level: string | null;
}

interface MemberCredential {
  credentialId: string;
  membershipId: string;
  name: string;
  expiresAt: string | null;
  expiry: string;
}

interface Capabilities {
  membershipId: string;
  skills: MemberSkill[];
  credentials: MemberCredential[];
}

// G12-S1: skill catalog management (writes need users.manage server-side).
function SkillsSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [name, setName] = useState('');
  const list = useApi<Skill[]>(`/orgs/${orgId}/skills`);

  function create(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy || !name.trim()) return;
    const value = name.trim();
    void mutation.run(
      () =>
        api(`/orgs/${orgId}/skills`, {
          method: 'POST',
          body: JSON.stringify({ name: value }),
        }).then(() => setName('')),
      list.refresh,
    );
  }

  return (
    <Section title={t.skills} hint={list.data ? formatCount(list.data.length, lang) : '—'}>
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <form onSubmit={create} className="mb-3 flex max-w-lg flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.skills}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={100} />
          </Field>
        </div>
        <Button type="submit" disabled={mutation.busy || !name.trim()}>
          {t.create}
        </Button>
      </form>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.length === 0 ? (
        <Empty>{t.empty}</Empty>
      ) : (
        <ul className="flex flex-wrap gap-1.5">
          {list.data.map((s) => (
            <li key={s.skillId}>
              <Pill tone="craft">{s.name}</Pill>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

// G12-S1: per-member capabilities (skills + credentials with expiry facts).
// Plus the effective permission set, explained by the server: every permission
// with the roles that grant it and whether ownership alone grants it — so an
// admin sees WHY the member can act, not just a flat permission string.
interface EffectiveGrant {
  roleId: string;
  roleName: string;
}
interface EffectiveEntry {
  permission: string;
  grantedBy: EffectiveGrant[];
  viaOwner: boolean;
}
interface EffectivePermissions {
  membershipId: string;
  isOwner: boolean;
  permissions: EffectiveEntry[];
}

function MemberCapabilities({ orgId, membershipId }: {
  orgId: string;
  membershipId: string;
}) {
  const { t } = useLang();
  const caps = useApi<Capabilities>(`/memberships/${membershipId}/capabilities`);
  const catalog = useApi<Skill[]>(`/orgs/${orgId}/skills`);
  const eff = useApi<EffectivePermissions>(`/memberships/${membershipId}/effective-permissions`);
  const mutation = useMutation();
  const [skillId, setSkillId] = useState('');
  const [level, setLevel] = useState('');
  const [credName, setCredName] = useState('');
  const [credExpiry, setCredExpiry] = useState('');
  const [skillDelete, setSkillDelete] = useState<MemberSkill | null>(null);
  const [credDelete, setCredDelete] = useState<MemberCredential | null>(null);

  const held = new Set((caps.data?.skills ?? []).map((s) => s.skillId));
  const available = (catalog.data ?? []).filter((s) => !held.has(s.skillId));

  // Server-attributed permissions, grouped by domain prefix like the Roles
  // permission editor. Authoritative — never derived client-side.
  const effectiveGroups = (() => {
    const groups = new Map<string, EffectiveEntry[]>();
    for (const e of eff.data?.permissions ?? []) {
      const domain = e.permission.includes('.') ? e.permission.slice(0, e.permission.indexOf('.')) : 'other';
      if (!groups.has(domain)) groups.set(domain, []);
      groups.get(domain)!.push(e);
    }
    return [...groups.entries()].sort(([a], [b]) => a.localeCompare(b));
  })();

  const expiryTone = (e: string) =>
    e === 'expired' ? 'err' as const : e === 'expiring' ? 'warn' as const : e === 'valid' ? 'ok' as const : 'mute' as const;
  const expiryLabel = (e: string) =>
    e === 'expired' ? t.expiryExpired : e === 'expiring' ? t.expiryExpiring : e === 'valid' ? t.expiryValid : t.expiryNone;

  function grant(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy || !skillId) return;
    const id = skillId;
    const lv = level.trim() || null;
    void mutation.run(
      () =>
        api(`/memberships/${membershipId}/skills`, {
          method: 'POST',
          body: JSON.stringify({ skillId: id, level: lv }),
        }).then(() => {
          setSkillId('');
          setLevel('');
        }),
      () => {
        caps.refresh();
        catalog.refresh();
      },
    );
  }

  function addCredential(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy || !credName.trim()) return;
    const nm = credName.trim();
    const ex = credExpiry || null;
    void mutation.run(
      () =>
        api(`/memberships/${membershipId}/credentials`, {
          method: 'POST',
          body: JSON.stringify({ name: nm, expiresAt: ex }),
        }).then(() => {
          setCredName('');
          setCredExpiry('');
        }),
      caps.refresh,
    );
  }

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      {caps.loading && !caps.data ? (
        <Skeleton lines={2} />
      ) : caps.error && !caps.data ? (
        <ErrorBox error={caps.error} onRetry={caps.refresh} />
      ) : (
        <>
          <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.skills}</p>
          {(caps.data?.skills.length ?? 0) === 0 ? (
            <p className="mb-2 text-xs st-mute">{t.empty}</p>
          ) : (
            <ul className="mb-2 flex flex-col gap-1">
              {(caps.data?.skills ?? []).map((s) => (
                <li key={s.skillId} className="flex items-center justify-between gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <span className="min-w-0 break-words font-medium" title={s.level ? `${s.skillName} · ${s.level}` : s.skillName}>
                    {s.skillName}{s.level ? <span className="st-faint"> · {s.level}</span> : null}
                  </span>
                  <button
                    type="button"
                    disabled={mutation.busy}
                    onClick={() => setSkillDelete(s)}
                    aria-label={`${t.delete}: ${s.skillName}`}
                    title={`${t.delete}: ${s.skillName}`}
                    className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-1.5 text-xs st-faint hover:text-[var(--err)]"
                  >
                    <span aria-hidden>×</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          <form onSubmit={grant} className="mb-3 grid gap-1.5 sm:grid-cols-[1fr_140px_auto]">
            <Select value={skillId} onChange={(e) => setSkillId(e.target.value)} aria-label={t.skills}>
              <option value="">—</option>
              {available.map((s) => (
                <option key={s.skillId} value={s.skillId}>{s.name}</option>
              ))}
            </Select>
            {catalog.data && available.length === 0 ? (
              <p className="mt-1 text-xs st-faint sm:col-span-3">{t.noAvailableSkills}</p>
            ) : null}
            <TextInput value={level} onChange={(e) => setLevel(e.target.value)} maxLength={50} aria-label={t.skillLevel} placeholder={t.skillLevel} />
            <Button type="submit" disabled={mutation.busy || !skillId}>{t.grantSkill}</Button>
          </form>

          <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.credentials}</p>
          {(caps.data?.credentials.length ?? 0) === 0 ? (
            <p className="mb-2 text-xs st-mute">{t.empty}</p>
          ) : (
            <ul className="mb-2 flex flex-col gap-1">
              {(caps.data?.credentials ?? []).map((c) => (
                <li key={c.credentialId} className="flex items-center justify-between gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <span className="min-w-0 break-words font-medium" title={c.name}>
                    {c.name}{c.expiresAt ? <span className="st-faint"> · <span dir="ltr" className="tnum">{c.expiresAt}</span></span> : null}
                  </span>
                  <span className="flex items-center gap-1.5">
                    <Pill tone={expiryTone(c.expiry)}>{expiryLabel(c.expiry)}</Pill>
                    <button
                      type="button"
                      disabled={mutation.busy}
                      onClick={() => setCredDelete(c)}
                      aria-label={`${t.delete}: ${c.name}`}
                      className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center px-1.5 text-xs st-faint hover:text-[var(--err)]"
                    >
                      <span aria-hidden>×</span>
                    </button>
                  </span>
                </li>
              ))}
            </ul>
          )}
          <form onSubmit={addCredential} className="grid gap-1.5 sm:grid-cols-[1fr_150px_auto]">
            <TextInput value={credName} onChange={(e) => setCredName(e.target.value)} maxLength={200} aria-label={t.credentialName} placeholder={t.credentialName} />
            <DateInput  dir="ltr" value={credExpiry} onChange={(e) => setCredExpiry(e.target.value)} aria-label={t.expiresAt} className="tnum" />
            <Button type="submit" disabled={mutation.busy || !credName.trim()}>{t.addCredential}</Button>
          </form>
          {skillDelete ? (
            <ConfirmDialog
              title={t.delete}
              body={<span>{skillDelete.skillName}</span>}
              confirmLabel={t.delete}
              cancelLabel={t.cancel}
              busy={mutation.busy}
              onConfirm={() =>
                void mutation.run(
                  () => api(`/memberships/${membershipId}/skills/${skillDelete.skillId}`, { method: 'DELETE' }),
                  caps.refresh,
                ).then((ok) => {
                  if (ok) setSkillDelete(null);
                })
              }
              onCancel={() => setSkillDelete(null)}
            />
          ) : null}
          {credDelete ? (
            <ConfirmDialog
              title={t.delete}
              body={<span>{credDelete.name}</span>}
              confirmLabel={t.delete}
              cancelLabel={t.cancel}
              busy={mutation.busy}
              onConfirm={() =>
                void mutation.run(
                  () => api(`/credentials/${credDelete.credentialId}`, { method: 'DELETE' }),
                  caps.refresh,
                ).then((ok) => {
                  if (ok) setCredDelete(null);
                })
              }
              onCancel={() => setCredDelete(null)}
            />
          ) : null}

          <p className="mb-1.5 mt-3 text-[0.8125rem] font-semibold">{t.effectivePermissions}</p>
          {eff.loading && !eff.data ? (
            <Skeleton lines={2} />
          ) : eff.error && !eff.data ? (
            <ErrorBox error={eff.error} onRetry={eff.refresh} />
          ) : !eff.data || eff.data.permissions.length === 0 ? (
            <p className="text-xs st-faint">{t.noPermissions}</p>
          ) : (
            <div className="flex flex-col gap-1.5">
              {eff.data.isOwner ? (
                <p>
                  <Pill tone="craft">{t.ownerGrant}</Pill>
                </p>
              ) : null}
              {effectiveGroups.map(([domain, entries]) => (
                <div key={domain}>
                  <p className="tnum mb-0.5 text-xs font-bold uppercase st-faint">{domain} · {entries.length}</p>
                  <ul className="flex flex-col gap-1">
                    {entries.map((e) => (
                      <li key={e.permission} className="rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs st-mute">
                        <div className="flex flex-wrap items-center gap-x-1.5 gap-y-1">
                          <span className="tnum break-all font-semibold st-mute">{e.permission}</span>
                          {e.viaOwner ? <Pill tone="craft">{t.ownerGrant}</Pill> : null}
                        </div>
                        {e.grantedBy.length > 0 ? (
                          <p className="mt-0.5 break-words text-[0.6875rem] st-faint">
                            {t.grantedBy}: {e.grantedBy.map((g) => g.roleName).join(', ')}
                          </p>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                </div>
              ))}
            </div>
          )}
        </>
      )}
    </div>
  );
}

function InviteForm({
  email,
  setEmail,
  invite,
  busy,
  t,
  sent,
  clinics,
  inviteClinic,
  setInviteClinic,
  roles,
  inviteRoleIds,
  setInviteRoleIds,
}: {
  email: string;
  setEmail: (value: string) => void;
  invite: (event: FormEvent) => void;
  busy: boolean;
  t: { inviteEmail: string; sendInvite: string; portalClinic: string; noPortalClinic: string; portalInviteHint: string; inviteSent: string; errValidation: string; roles: string };
  sent: boolean;
  clinics: { clinicId: string; name: string }[];
  inviteClinic: string;
  setInviteClinic: (value: string) => void;
  roles: RoleRef[];
  inviteRoleIds: string[];
  setInviteRoleIds: (value: string[]) => void;
}) {
  const [touched, setTouched] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const validEmail = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(email.trim());
  const rolesValid = Boolean(inviteClinic) || inviteRoleIds.length > 0;
  // Inline validation replaces the browser bubble (which would be unlocalized);
  // the success state clears it, and typing a new address restarts the check.
  const showError = !sent && (touched || submitted) && !validEmail;
  const showRolesError = !sent && submitted && !rolesValid;
  return (
    <form
      onSubmit={(event) => {
        setSubmitted(true);
        if (!validEmail || !rolesValid) {
          event.preventDefault();
          return;
        }
        invite(event);
      }}
      noValidate
      className="flex max-w-lg flex-col gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
    >
      <div className="flex flex-col gap-2 sm:flex-row sm:items-start">
        <div className="min-w-0 flex-1">
          <Field label={t.inviteEmail}>
            <TextInput
              type="email"
              required
              maxLength={254}
              dir="ltr"
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              onBlur={() => setTouched(true)}
              className={showError ? INVALID_INPUT : undefined}
              aria-invalid={showError ? true : undefined}
              aria-describedby={showError ? 'members-invite-hint' : undefined}
            />
          </Field>
          {showError ? (
            <p id="members-invite-hint" role="alert" className="mt-1.5 flex items-center gap-1.5 text-xs st-err">
              <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
              {t.errValidation}
            </p>
          ) : null}
        </div>
        <Button type="submit" disabled={busy || !email.trim() || !validEmail || !rolesValid}>
          {t.sendInvite}
        </Button>
      </div>
      {sent ? (
        <p role="status" className="flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--ok)] bg-[var(--ok-soft)] px-2.5 py-1.5 text-xs st-ok">
          <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
          {t.inviteSent}
        </p>
      ) : null}
      <Field label={t.portalClinic}>
        <Select value={inviteClinic} onChange={(e) => setInviteClinic(e.target.value)} aria-label={t.portalClinic}>
          <option value="">{t.noPortalClinic}</option>
          {clinics.map((c) => (
            <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
          ))}
        </Select>
      </Field>
      {inviteClinic ? <p className="text-xs leading-6 st-mute">{t.portalInviteHint}</p> : (
        <div className="flex flex-col gap-1.5">
          <p className="text-xs font-semibold st-mute">{t.roles}</p>
          <div className="grid gap-1.5 sm:grid-cols-2">
            {roles.map((role) => {
              const checked = inviteRoleIds.includes(role.roleId);
              return (
                <label
                  key={role.roleId}
                  className="flex min-h-[44px] w-full cursor-pointer items-center gap-2.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors has-[:checked]:border-[var(--accent)] has-[:checked]:bg-[var(--accent-soft)]"
                >
                  <input
                    type="checkbox"
                    className="h-[18px] w-[18px] shrink-0 accent-[var(--accent)]"
                    checked={checked}
                    onChange={() => setInviteRoleIds(checked
                      ? inviteRoleIds.filter((id) => id !== role.roleId)
                      : [...inviteRoleIds, role.roleId])}
                  />
                  <span className="min-w-0 break-words font-medium">{role.name}</span>
                </label>
              );
            })}
          </div>
          {showRolesError ? (
            <p role="alert" className="mt-1 text-xs st-err">{t.errValidation}</p>
          ) : null}
        </div>
      )}
    </form>
  );
}
