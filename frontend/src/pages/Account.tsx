// Account: who I am in this organization plus self-service password change.
// POST /auth/change-password is authenticated-only (no permission needed) and
// does not revoke the current session, so a success simply confirms in place.
// Validation mirrors the server (min 10, must differ, confirmation matches).

import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import { Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, SegmentedControl, Select, Skeleton, StatusText, TextInput, useMutation } from '../components/ui';
import { Avatar, AVATAR_PREFS_DEFAULT, avatarToneForChoice, readAvatarPrefs, writeAvatarPrefs } from '../components/ui/avatar';
import type { AvatarPrefs, AvatarShapeChoice, AvatarToneChoice } from '../components/ui/avatar';
import { useApi } from '../components/useApi';
import { LANDING_OPTIONS, readFavorites, readLanding, removeFavorite, type FavoriteRecord } from '../components/navMeta';
import { usePrefsUser, writePref } from '../theme/prefs';
import { IdentityCenterPanels } from './IdentityCenter';

interface Member {
  membershipId: string;
  userName: string;
  email: string;
  status: string;
  roles: string[];
}

export function AccountPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const navigate = useNavigate();
  const { memberships, logout } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  const roster = useApi<Member[]>(`/orgs/${orgId}/members`);
  const mutation = useMutation();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');
  const [done, setDone] = useState(false);

  const myRow = roster.data?.find((m) => m.membershipId === me?.membershipId) ?? null;

  // MP02 landing preference: offer only destinations the membership can
  // actually use. Same rule as the shell: owner bypass, users.read-gated
  // members link, 403 scope-denial hides admin-only entries but never locks out.
  const effPerms = useApi<{ isOwner: boolean; permissions: { permission: string }[] }>(
    me ? `/memberships/${me.membershipId}/effective-permissions` : null,
  );
  const scopeDenied = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const hasPerm = (perm: string) => {
    if (effPerms.data) return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
    if (scopeDenied) return perm !== 'users.read';
    return true;
  };
  const [landing, setLanding] = useState<string>(() => readLanding() ?? '');
  const syncLanding = () => setLanding(readLanding() ?? '');
  usePrefsUser(syncLanding);
  useEffect(() => {
    syncLanding();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [me?.membershipId]);

  // Avatar taste: device-local, account-scoped (same store family as the
  // landing pref). The member home endpoint carries shortcutIds only, so the
  // photo/tone/shape choice persists here — display state, never identity.
  const [avatar, setAvatar] = useState<AvatarPrefs>(() => readAvatarPrefs());
  const syncAvatar = () => setAvatar(readAvatarPrefs());
  usePrefsUser(syncAvatar);
  useEffect(() => {
    syncAvatar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [me?.membershipId]);
  function saveAvatar(next: AvatarPrefs) {
    setAvatar(next);
    writeAvatarPrefs(next);
  }
  const landingOptions = LANDING_OPTIONS.filter((o) => !o.need || hasPerm(o.need));

  async function change(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy) return;
    setDone(false);
    await mutation.run(async () => {
      if (next !== confirm) throw new Error(t.passwordMismatch);
      await api('/auth/change-password', {
        method: 'POST',
        body: JSON.stringify({ currentPassword: current, newPassword: next }),
      });
      setCurrent('');
      setNext('');
      setConfirm('');
      setDone(true);
    });
  }

  // MP02 favorite records: user-saved shortcuts, org-scoped, type-gated by
  // effective permissions (a revoked module hides its favorites instead of
  // leaking stale labels). Opening always goes through the real page.
  // Re-read every render (tiny sync parse); the tick below re-renders after removal.
  const [, setFavTick] = useState(0);
  const favTypePerm: Record<FavoriteRecord['type'], string> = { case: 'cases.read', clinic: 'crm.read' };
  const favTypeTo: Record<FavoriteRecord['type'], (id: string) => string> = {
    case: (id) => `/org/${orgId}/cases/${id}`,
    clinic: (id) => `/org/${orgId}/clinics/${id}`,
  };
  const favs = readFavorites(orgId ?? '').filter((f) => hasPerm(favTypePerm[f.type]));

  return (
    <Page title={t.account} eyebrow={t.navGroupGovernance}>
      <div className="flex flex-col gap-4">
        <Section title={t.account} hint={t.organization}>
          {roster.loading ? (
            <Skeleton lines={1} />
          ) : roster.error ? (
            <ErrorBox error={roster.error} onRetry={roster.refresh} />
          ) : !myRow ? (
            <Empty>{t.account}</Empty>
          ) : (
            <div className="flex flex-wrap items-center gap-3">
              <Avatar
                name={myRow.userName}
                src={avatar.photo || undefined}
                tone={avatarToneForChoice(avatar.tone)}
                shape={avatar.shape}
                size="lg"
              />
              <div className="min-w-0 flex-1">
                <p className="truncate font-display text-lg font-bold tracking-tight">{myRow.userName}</p>
                <p className="tnum truncate text-xs st-mute" dir="ltr">{myRow.email}</p>
                <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
                  <Pill tone={myRow.status === 'Active' ? 'ok' : 'warn'}>
                    <StatusText code={myRow.status} />
                  </Pill>
                  {myRow.roles.map((r) => (
                    <Pill key={r} tone="craft">{r}</Pill>
                  ))}
                </div>
              </div>
            </div>
          )}
        </Section>

        <Section title={t.customizeView}>
          <div className="flex max-w-xl flex-col gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <div className="flex items-center gap-3">
              <Avatar
                name={myRow?.userName}
                src={avatar.photo || undefined}
                tone={avatarToneForChoice(avatar.tone)}
                shape={avatar.shape}
                size="lg"
              />
              <div className="min-w-0">
                <p className="eyebrow">{t.preview}</p>
                <p className="truncate text-sm font-semibold">{myRow?.userName ?? '—'}</p>
              </div>
            </div>
            <Field label={t.accent}>
              <SegmentedControl<AvatarToneChoice>
                label={t.accent}
                value={avatar.tone}
                onChange={(tone) => saveAvatar({ ...avatar, tone })}
                options={[
                  { value: 'blue', label: t.accentBlue },
                  { value: 'teal', label: t.accentTeal },
                  { value: 'violet', label: t.accentViolet },
                ]}
              />
            </Field>
            <Field label={t.appearance}>
              <SegmentedControl<AvatarShapeChoice>
                label={t.appearance}
                value={avatar.shape}
                onChange={(shape) => saveAvatar({ ...avatar, shape })}
                options={[
                  { value: 'rounded', label: t.densityStandard },
                  { value: 'circle', label: t.circleTool },
                ]}
              />
            </Field>
            <Field label={t.fTypeImage}>
              <TextInput
                type="url"
                inputMode="url"
                dir="ltr"
                value={avatar.photo}
                onChange={(e) => saveAvatar({ ...avatar, photo: e.target.value })}
                maxLength={500}
                autoComplete="off"
                className="tnum"
              />
            </Field>
            <div>
              <SecondaryButton onClick={() => saveAvatar({ ...AVATAR_PREFS_DEFAULT })}>
                {t.reset}
              </SecondaryButton>
            </div>
          </div>
        </Section>

        <Section title={t.navLanding} hint={t.navLandingHint}>
          <div className="max-w-xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <Field label={t.navLanding}>
              <Select
                value={landing}
                onChange={(e) => {
                  const next = e.target.value;
                  setLanding(next);
                  try {
                    writePref('navLanding', next);
                  } catch {
                    /* private mode: preference simply does not persist */
                  }
                }}
                aria-label={t.navLanding}
              >
                <option value="">{t.navLandingDefault}</option>
                {landingOptions.map((o) => (
                  <option key={o.key} value={o.key}>
                    {(t as Record<string, string>)[o.key] ?? o.key}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
        </Section>

        <Section title={t.organization} hint={t.organizationHint}>
          <ul className="grid gap-2 sm:grid-cols-2">
            {memberships.map((m) => {
              const activeOrg = m.orgId === orgId;
              return (
                <li
                  key={m.orgId}
                  className={`relative flex min-h-[44px] flex-wrap items-center gap-2 overflow-hidden rounded-[var(--r-md)] border p-3 ps-3.5 text-sm ${
                    activeOrg ? 'border-[var(--border-strong)] bg-[var(--surface-tint)]' : 'border-[var(--border)] bg-[var(--surface)]'
                  }`}
                >
                  {activeOrg ? <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--ok)]" /> : null}
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-semibold">{m.orgName || '—'}</span>
                    <span className="block truncate text-xs st-mute">{m.roles.join(', ') || '—'}</span>
                  </span>
                  {activeOrg ? (
                    <Pill tone="ok"><StatusText code="Active" /></Pill>
                  ) : (
                    // Switching signs the current session out — caution tone, not accent.
                    <button
                      type="button"
                      onClick={() => {
                        void logout().finally(() => navigate('/login', { replace: true }));
                      }}
                      className="inline-flex min-h-[36px] items-center rounded-[var(--r-sm)] border px-2.5 text-xs font-semibold transition-colors hover:bg-[var(--warn-soft)]"
                      style={{ borderColor: 'var(--warn)', color: 'var(--warn)' }}
                    >
                      {t.switchOrg}
                    </button>
                  )}
                </li>
              );
            })}
          </ul>
        </Section>

        <Section title={t.favoriteRecords} hint={t.favoriteRecordsHint}>
          {favs.length === 0 ? (
            <Empty>{t.noFavoriteRecords}</Empty>
          ) : (
            <ul className="grid gap-2 sm:grid-cols-2">
              {favs.map((f) => (
                <li
                  key={`${f.type}:${f.id}`}
                  className="flex min-h-[44px] flex-wrap items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]"
                >
                  <Link to={favTypeTo[f.type](f.id)} className="min-w-0 flex-1 truncate font-medium underline-offset-4 hover:underline">
                    <span className="tnum">{f.title}</span>
                  </Link>
                  <Pill tone="mute">{f.type === 'case' ? t.cases : t.clinics}</Pill>
                  <button
                    type="button"
                    onClick={() => {
                      if (!orgId) return;
                      removeFavorite(orgId, f.type, f.id);
                      setFavTick((n) => n + 1);
                    }}
                    aria-label={`${t.removeFavorite}: ${f.title}`}
                    className="inline-flex min-h-[32px] items-center rounded-[var(--r-sm)] px-2 text-[11px] font-semibold st-mute transition-colors hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
                  >
                    {t.removeFavorite}
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.changePassword} hint={t.passwordHint}>
          <div className="max-w-lg">
            {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
            {done && !mutation.error ? (
              <p role="status" className="mb-2 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">
                {t.passwordChanged}
              </p>
            ) : null}
            <form onSubmit={change} className="flex flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <Field label={t.currentPassword}>
                <TextInput
                  type="password"
                  value={current}
                  onChange={(e) => setCurrent(e.target.value)}
                  autoComplete="current-password"
                  required
                />
              </Field>
              <div className="grid gap-2.5 sm:grid-cols-2">
                <Field label={t.newPassword}>
                  <TextInput
                    type="password"
                    value={next}
                    onChange={(e) => setNext(e.target.value)}
                    autoComplete="new-password"
                    required
                  />
                </Field>
                <Field label={t.confirmPassword}>
                  <TextInput
                    type="password"
                    value={confirm}
                    onChange={(e) => setConfirm(e.target.value)}
                    autoComplete="new-password"
                    required
                  />
                </Field>
              </div>
              {next && confirm && next !== confirm ? (
                <p role="alert" className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 py-1.5 text-xs">{t.passwordMismatch}</p>
              ) : null}
              <div className="border-t border-[var(--border)] pt-2.5">
                <Button
                  type="submit"
                  disabled={mutation.busy || !current || next.length < 10 || next !== confirm}
                >
                  {t.changePassword}
                </Button>
              </div>
            </form>
          </div>
        </Section>

        <IdentityCenterPanels />
      </div>
    </Page>
  );
}
