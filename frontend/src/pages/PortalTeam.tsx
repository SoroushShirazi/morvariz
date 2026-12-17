// Feature 01 — Clinic Portal team management: clinic-scoped members, portal
// role presets and pending invitations. All authorization is enforced by the
// server; this screen hides controls the caller cannot use.

import { useState, type FormEvent } from 'react';
import { Link } from 'react-router';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { usePermissions } from '../auth/usePermissions';
import { useLang } from '../i18n/lang';
import { formatDate, formatDateTime } from '../i18n/format';
import { Empty, ErrorBox, Field, Page, Pill, Section, Skeleton, TextInput, type PillTone } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface PortalRole {
  roleId: string;
  name: string;
  presetKey?: string | null;
  permissions: string[];
}

interface PortalMember {
  membershipId: string;
  userName: string;
  email: string;
  status: string;
  isSelf: boolean;
  joinedAtUtc: string;
  roles: PortalRole[];
}

interface PortalInvitation {
  invitationId: string;
  email: string;
  expiresAtUtc: string;
  createdAtUtc: string;
  isExpired: boolean;
  roles: PortalRole[];
}

interface PortalTeamOverview {
  members: PortalMember[];
  invitations: PortalInvitation[];
  roles: PortalRole[];
}

interface PortalHistoryEntry {
  id: string;
  action: string;
  target: string;
  actor: string;
  outcome: string;
  reason?: string | null;
  occurredAtUtc: string;
}

function historyActionLabel(action: string, t: ReturnType<typeof useLang>['t']): string {
  switch (action) {
    case 'invitation.created': return t.pHistInviteCreated;
    case 'invitation.accepted': return t.pHistInviteAccepted;
    case 'invitation.revoked':
    case 'portal.invitation.revoked': return t.pHistInviteRevoked;
    case 'portal-scope.created': return t.pHistScopeCreated;
    case 'portal.member.roles-changed':
    case 'role.changed': return t.pHistRolesChanged;
    case 'portal.member.suspended':
    case 'membership.suspended': return t.pHistSuspended;
    case 'portal.member.removed':
    case 'membership.removed': return t.pHistRemoved;
    case 'portal.member.reactivated':
    case 'membership.reactivated': return t.pHistReactivated;
    default: return t.pHistOther;
  }
}

function historyActorLabel(actor: string, t: ReturnType<typeof useLang>['t']): string {
  if (actor === 'you') return t.pTeamActorYou;
  if (actor === 'clinic') return t.pTeamActorClinic;
  if (actor === 'system') return t.pTeamActorSystem;
  return t.pTeamActorLaboratory;
}

function roleLabel(role: PortalRole, t: ReturnType<typeof useLang>['t']): string {
  switch (role.presetKey) {
    case 'clinic-owner': return t.pRoleClinicOwner;
    case 'clinic-admin': return t.pRoleClinicAdmin;
    case 'dentist': return t.pRoleDentist;
    case 'clinic-coordinator': return t.pRoleClinicCoordinator;
    case 'clinic-billing': return t.pRoleClinicBilling;
    case 'clinic-read-only': return t.pRoleClinicReadOnly;
    default: return role.name || t.pRoleCustom;
  }
}

function memberStatusLabel(status: string, t: ReturnType<typeof useLang>['t']): { label: string; tone: PillTone } {
  if (status === 'Active') return { label: t.pTeamStatusActive, tone: 'ok' };
  if (status === 'Suspended') return { label: t.pTeamStatusSuspended, tone: 'warn' };
  return { label: t.pTeamStatusRemoved, tone: 'mute' };
}

export function PortalTeamPage() {
  const { t, lang } = useLang();
  const { activeOrgId } = useAuth();
  const perms = usePermissions(activeOrgId ?? undefined);
  const allowed = perms.ready && perms.can('portal.users.manage');
  const team = useApi<PortalTeamOverview>(allowed ? '/portal/team' : null);
  const history = useApi<PortalHistoryEntry[]>(allowed ? '/portal/team/history' : null);

  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteRoleIds, setInviteRoleIds] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [notice, setNotice] = useState('');
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editRoleIds, setEditRoleIds] = useState<string[]>([]);
  const [pendingAction, setPendingAction] = useState<{ membershipId: string; kind: 'suspend' | 'remove' } | null>(null);
  const [reason, setReason] = useState('');

  function toggle(list: string[], id: string): string[] {
    return list.includes(id) ? list.filter((x) => x !== id) : [...list, id];
  }

  async function runAction(action: () => Promise<unknown>, successMessage: string) {
    if (busy) return;
    setBusy(true);
    setError(null);
    setNotice('');
    try {
      await action();
      setNotice(successMessage);
      team.refresh();
      history.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function submitInvite(event: FormEvent) {
    event.preventDefault();
    if (!inviteEmail.trim() || inviteRoleIds.length === 0) return;
    await runAction(async () => {
      await api('/portal/team/invitations', {
        method: 'POST',
        body: JSON.stringify({ email: inviteEmail.trim(), roleIds: inviteRoleIds }),
      });
      setInviteEmail('');
      setInviteRoleIds([]);
    }, t.pTeamInviteSent);
  }

  async function saveRoles(membershipId: string) {
    if (editRoleIds.length === 0) return;
    await runAction(async () => {
      await api(`/portal/team/members/${membershipId}/roles`, {
        method: 'PUT',
        body: JSON.stringify({ roleIds: editRoleIds }),
      });
      setEditingId(null);
    }, t.pTeamRolesSaved);
  }

  async function confirmStatus() {
    if (!pendingAction || !reason.trim()) return;
    const action = pendingAction;
    await runAction(async () => {
      await api(`/portal/team/members/${action.membershipId}/${action.kind}`, {
        method: 'POST',
        body: JSON.stringify({ reason: reason.trim() }),
      });
      setPendingAction(null);
      setReason('');
    }, t.pTeamActionDone);
  }

  async function reactivate(membershipId: string) {
    await runAction(
      () => api(`/portal/team/members/${membershipId}/reactivate`, { method: 'POST' }),
      t.pTeamActionDone,
    );
  }

  const pageActions = (
    <PrimaryButton asChild variant="secondary">
      <Link to="/portal">{t.portalBack}</Link>
    </PrimaryButton>
  );

  if (!perms.ready) {
    return <Page title={t.pTeamTitle} eyebrow={t.portal} description={t.pTeamHint} actions={pageActions}><Skeleton lines={4} /></Page>;
  }
  if (!allowed) {
    return (
      <Page title={t.pTeamTitle} eyebrow={t.portal} description={t.pTeamHint} actions={pageActions}>
        <Empty>{t.pTeamNoAccess}</Empty>
      </Page>
    );
  }

  const roles = team.data?.roles ?? [];
  const members = team.data?.members ?? [];
  const invitations = team.data?.invitations ?? [];

  return (
    <Page title={t.pTeamTitle} eyebrow={t.portal} description={t.pTeamHint} actions={pageActions}>
      {notice ? (
        <p role="status" className="mb-3 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">
          {notice}
        </p>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      {team.loading && !team.data ? (
        <Skeleton lines={5} />
      ) : team.error && !team.data ? (
        <ErrorBox error={team.error} onRetry={team.refresh} />
      ) : (
        <div className="flex flex-col gap-4">
          <Section title={t.pTeamMembers} hint={t.pTeamHint}>
            <ul className="flex flex-col gap-3">
              {members.map((m) => {
                const status = memberStatusLabel(m.status, t);
                const editing = editingId === m.membershipId;
                return (
                  <li key={m.membershipId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="flex flex-wrap items-center gap-2 text-sm font-semibold">
                          <span className="break-words">{m.userName}</span>
                          {m.isSelf ? <Pill tone="info">{t.pTeamYou}</Pill> : null}
                          <Pill tone={status.tone}>{status.label}</Pill>
                        </p>
                        <p className="mt-0.5 break-all text-xs st-mute" dir="ltr">{m.email}</p>
                        <p className="mt-1 flex flex-wrap gap-x-2 gap-y-0.5 text-xs st-faint">
                          <span>{t.pTeamJoined}: {formatDate(m.joinedAtUtc, lang)}</span>
                        </p>
                        <div className="mt-2 flex flex-wrap gap-1.5">
                          {m.roles.map((r) => (
                            <span key={r.roleId} className="rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs">
                              {roleLabel(r, t)}
                            </span>
                          ))}
                        </div>
                      </div>
                    </div>

                    {!m.isSelf && m.status !== 'Removed' ? (
                      <div className="mt-3 flex flex-wrap gap-2 border-t border-[var(--border)] pt-3">
                        <button
                          type="button"
                          className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold"
                          aria-expanded={editing}
                          onClick={() => {
                            setEditingId(editing ? null : m.membershipId);
                            setEditRoleIds(m.roles.map((r) => r.roleId));
                            setPendingAction(null);
                          }}
                        >
                          {t.pTeamRoleEdit}
                        </button>
                        {m.status === 'Active' ? (
                          <button
                            type="button"
                            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 text-sm font-semibold"
                            onClick={() => { setPendingAction({ membershipId: m.membershipId, kind: 'suspend' }); setReason(''); setEditingId(null); }}
                          >
                            {t.pTeamSuspend}
                          </button>
                        ) : null}
                        {m.status === 'Suspended' ? (
                          <button
                            type="button"
                            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 text-sm font-semibold"
                            disabled={busy}
                            onClick={() => void reactivate(m.membershipId)}
                          >
                            {t.pTeamReactivate}
                          </button>
                        ) : null}
                        <button
                          type="button"
                          className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-3 text-sm font-semibold"
                          onClick={() => { setPendingAction({ membershipId: m.membershipId, kind: 'remove' }); setReason(''); setEditingId(null); }}
                        >
                          {t.pTeamRemove}
                        </button>
                      </div>
                    ) : null}

                    {editing && !m.isSelf ? (
                      <div className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                        <p className="text-xs font-semibold st-mute">{t.pTeamRoles}</p>
                        <div className="mt-2 grid gap-1 sm:grid-cols-2">
                          {roles.map((r) => (
                            <label key={r.roleId} className="flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] px-2 text-sm">
                              <input
                                type="checkbox"
                                className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                                checked={editRoleIds.includes(r.roleId)}
                                onChange={() => setEditRoleIds((prev) => toggle(prev, r.roleId))}
                              />
                              <span className="min-w-0 break-words">{roleLabel(r, t)}</span>
                            </label>
                          ))}
                        </div>
                        <div className="mt-2 flex flex-wrap gap-2">
                          <PrimaryButton
                            type="button"
                            disabled={busy || editRoleIds.length === 0}
                            onClick={() => void saveRoles(m.membershipId)}
                          >
                            {t.pTeamSaveRoles}
                          </PrimaryButton>
                          <button type="button" className="min-h-[44px] rounded-[var(--r-sm)] px-3 text-sm font-semibold" onClick={() => setEditingId(null)}>
                            {t.pContactCancel}
                          </button>
                        </div>
                      </div>
                    ) : null}

                    {pendingAction?.membershipId === m.membershipId ? (
                      <div className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                        <Field label={t.pTeamReason}>
                          <TextInput
                            value={reason}
                            onChange={(e) => setReason(e.target.value)}
                            placeholder={t.pTeamReasonPh}
                            maxLength={500}
                            autoFocus
                          />
                        </Field>
                        <div className="mt-2 flex flex-wrap gap-2">
                          <button
                            type="button"
                            disabled={busy || !reason.trim()}
                            className="min-h-[44px] rounded-[var(--r-sm)] bg-[var(--accent)] px-4 text-sm font-semibold text-[var(--on-accent)] disabled:opacity-50"
                            onClick={() => void confirmStatus()}
                          >
                            {pendingAction.kind === 'suspend' ? t.pTeamSuspend : t.pTeamRemove}
                          </button>
                          <button
                            type="button"
                            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] px-4 text-sm font-semibold"
                            onClick={() => setPendingAction(null)}
                          >
                            {t.pContactCancel}
                          </button>
                        </div>
                      </div>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          </Section>

          <Section title={t.pTeamInvitations}>
            {invitations.length === 0 ? (
              <p className="text-sm st-mute">{t.pTeamNoInvites}</p>
            ) : (
              <ul className="flex flex-col gap-2">
                {invitations.map((inv) => (
                  <li key={inv.invitationId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="break-all text-sm font-semibold" dir="ltr">{inv.email}</p>
                        <p className="mt-1 flex flex-wrap items-center gap-2 text-xs st-mute">
                          {inv.isExpired ? <Pill tone="mute">{t.pTeamExpired}</Pill> : null}
                          <span>{t.pTeamExpires}: {formatDateTime(inv.expiresAtUtc, lang)}</span>
                        </p>
                        <div className="mt-2 flex flex-wrap gap-1.5">
                          {inv.roles.map((r) => (
                            <span key={r.roleId} className="rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs">
                              {roleLabel(r, t)}
                            </span>
                          ))}
                        </div>
                      </div>
                      <button
                        type="button"
                        disabled={busy}
                        className="min-h-[44px] shrink-0 rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-3 text-sm font-semibold disabled:opacity-50"
                        onClick={() => void runAction(
                          () => api(`/portal/team/invitations/${inv.invitationId}/revoke`, { method: 'POST' }),
                          t.pTeamActionDone,
                        )}
                      >
                        {t.pTeamRevoke}
                      </button>
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.pTeamInviteTitle} hint={t.pTeamInviteHint}>
            <form className="flex flex-col gap-3" onSubmit={(e) => void submitInvite(e)}>
              <Field label={t.pTeamEmail}>
                <TextInput
                  type="email"
                  value={inviteEmail}
                  onChange={(e) => setInviteEmail(e.target.value)}
                  dir="ltr"
                  autoComplete="off"
                  required
                  placeholder="name@clinic.example"
                />
              </Field>
              <fieldset>
                <legend className="text-xs font-semibold st-mute">{t.pTeamRoles}</legend>
                <div className="mt-2 grid gap-1 sm:grid-cols-2">
                  {roles.map((r) => (
                    <label key={r.roleId} className="flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] px-2 text-sm">
                      <input
                        type="checkbox"
                        className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                        checked={inviteRoleIds.includes(r.roleId)}
                        onChange={() => setInviteRoleIds((prev) => toggle(prev, r.roleId))}
                      />
                      <span className="min-w-0 break-words">{roleLabel(r, t)}</span>
                    </label>
                  ))}
                </div>
              </fieldset>
              <div>
                <PrimaryButton type="submit" disabled={busy || !inviteEmail.trim() || inviteRoleIds.length === 0}>
                  {busy ? t.pTeamInviting : t.pTeamInviteSubmit}
                </PrimaryButton>
              </div>
            </form>
          </Section>

          <Section title={t.pTeamHistoryTitle} hint={t.pTeamHistoryHint}>
            {history.loading && !history.data ? (
              <Skeleton lines={3} />
            ) : history.error && !history.data ? (
              <ErrorBox error={history.error} onRetry={history.refresh} />
            ) : (history.data ?? []).length === 0 ? (
              <p className="text-sm st-mute">{t.pTeamHistoryEmpty}</p>
            ) : (
              <ul className="flex flex-col gap-2">
                {(history.data ?? []).map((h) => (
                  <li key={h.id} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="font-semibold">{historyActionLabel(h.action, t)}</p>
                        <p className="mt-0.5 break-all text-xs st-mute" dir="ltr">{h.target}</p>
                        {h.reason ? <p className="mt-1 break-words text-xs st-mute">{t.pTeamReason}: {h.reason}</p> : null}
                      </div>
                      <div className="text-end text-xs st-mute">
                        <p>{historyActorLabel(h.actor, t)}</p>
                        <p className="tnum mt-0.5">{formatDateTime(h.occurredAtUtc, lang)}</p>
                      </div>
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </div>
      )}
    </Page>
  );
}
