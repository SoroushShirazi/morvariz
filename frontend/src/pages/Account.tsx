// Account: who I am in this organization plus self-service password change.
// POST /auth/change-password is authenticated-only (no permission needed) and
// does not revoke the current session, so a success simply confirms in place.
// Validation mirrors the server (min 10, must differ, confirmation matches).

import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { LANG_NAMES, useLang } from '../i18n/lang';
import { Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, SegmentedControl, Select, Skeleton, StatusText, TextInput, useMutation } from '../components/ui';
import { Avatar, AVATAR_PREFS_DEFAULT, avatarToneForChoice, readAvatarPrefs, writeAvatarPrefs } from '../components/ui/avatar';
import type { AvatarPrefs, AvatarShapeChoice, AvatarToneChoice } from '../components/ui/avatar';
import { useApi } from '../components/useApi';
import { navLabel } from '../components/layout';
import { LANDING_OPTIONS, readFavorites, readLanding, removeFavorite, type FavoriteRecord } from '../components/navMeta';
import { usePrefsUser, writePref } from '../theme/prefs';
import { TIME_ZONES, TIME_ZONE_LABELS, useDisplayPrefs } from '../theme/display';
import { IdentityCenterPanels } from './IdentityCenter';
import { MobileLinkCard } from './MobileLinkCard';

interface Member {
  membershipId: string;
  userName: string;
  email: string;
  status: string;
  roles: string[];
}

export function AccountPage() {
  const { t, lang, setLang } = useLang();
  const { timeZone, setTimeZone } = useDisplayPrefs();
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
  // ACC-10: the server answers a wrong current password with a generic 422.
  // Mirror its new-password rules here so that 422 can only mean "current
  // password is wrong", and surface it on the field that has to change.
  const [currentError, setCurrentError] = useState<string | null>(null);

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
    setCurrentError(null);
    await mutation.run(async () => {
      if (next !== confirm) throw new Error(t.passwordMismatch);
      try {
        await api('/auth/change-password', {
          method: 'POST',
          body: JSON.stringify({ currentPassword: current, newPassword: next }),
        });
      } catch (error) {
        // Every new-password rule is validated before submit, so a 422 here is
        // the current password (Identity's password-mismatch error).
        if (error instanceof ApiError && error.problem.status === 422) {
          setCurrentError(t.passwordCurrentWrong);
          return;
        }
        throw error;
      }
      setCurrent('');
      setNext('');
      setConfirm('');
      setDone(true);
    });
  }

  // Server rules (Identity): >= 10 chars with a digit, a lowercase and an
  // uppercase letter, and the new password must differ from the current one.
  const nextPolicyOk =
    next.length >= 10 && /[0-9]/.test(next) && /[a-z]/.test(next) && /[A-Z]/.test(next) && next !== current;
  const canSubmit = !!current && nextPolicyOk && next === confirm && !mutation.busy;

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
                <p className="break-words font-display text-lg font-bold tracking-tight">{myRow.userName}</p>
                <p className="tnum break-all text-start text-xs st-mute" dir="ltr" title={myRow.email}>{myRow.email}</p>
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
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label={t.language}>
                <Select value={lang} onChange={(e) => setLang(e.target.value as typeof lang)} aria-label={t.language}>
                  {(Object.keys(LANG_NAMES) as (keyof typeof LANG_NAMES)[]).map((code) => (
                    <option key={code} value={code}>{LANG_NAMES[code]}</option>
                  ))}
                </Select>
              </Field>
              <Field label={t.timeZone}>
                <Select value={timeZone} onChange={(e) => setTimeZone(e.target.value as typeof timeZone)} aria-label={t.timeZone}>
                  {(TIME_ZONES as readonly string[]).map((z) => (
                    <option key={z} value={z}>{z === 'system' ? t.tzSystem : TIME_ZONE_LABELS[z as keyof typeof TIME_ZONE_LABELS] ?? z}</option>
                  ))}
                </Select>
              </Field>
            </div>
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
              {/* Mobile: equal-width 2-col tabs; the odd third accent spans the row. */}
              <div className="[&>div]:grid [&>div]:grid-cols-2 [&>div]:gap-1.5 [&_button]:min-w-0 [&_button]:justify-center [&_button]:px-2 [&_button]:text-center [&_button:last-child]:col-span-2">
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
              </div>
            </Field>
            <Field label={t.appearance}>
              <div className="[&>div]:grid [&>div]:grid-cols-2 [&>div]:gap-1.5 [&_button]:min-w-0 [&_button]:justify-center [&_button]:px-2 [&_button]:text-center">
                <SegmentedControl<AvatarShapeChoice>
                  label={t.appearance}
                  value={avatar.shape}
                  onChange={(shape) => saveAvatar({ ...avatar, shape })}
                  options={[
                    { value: 'rounded', label: t.densityStandard },
                    { value: 'circle', label: t.circleTool },
                  ]}
                />
              </div>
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
              <SecondaryButton className="w-full sm:w-auto" onClick={() => saveAvatar({ ...AVATAR_PREFS_DEFAULT })}>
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
                    {navLabel(t, o.key)}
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
                  className={`relative flex min-h-[44px] flex-col gap-2 overflow-hidden rounded-[var(--r-md)] border p-3 ps-3.5 text-sm sm:flex-row sm:items-center ${
                    activeOrg ? 'border-[var(--border-strong)] bg-[var(--surface-tint)]' : 'border-[var(--border)] bg-[var(--surface)]'
                  }`}
                >
                  {activeOrg ? <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--ok)]" /> : null}
                  <span className="min-w-0 flex-1">
                    <span className="block break-words font-semibold">{m.orgName || '—'}</span>
                    <span className="block break-words text-xs st-mute">{m.roles.join(', ') || '—'}</span>
                  </span>
                  {activeOrg ? (
                    <span className="self-start sm:self-auto">
                      <Pill tone="ok"><StatusText code="Active" /></Pill>
                    </span>
                  ) : (
                    // Switching signs the current session out — caution tone, not accent.
                    <button
                      type="button"
                      onClick={() => {
                        void logout().finally(() => navigate('/login', { replace: true }));
                      }}
                      className="inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] border px-3 text-xs font-semibold transition-colors hover:bg-[var(--warn-soft)]"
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
                  className="flex min-h-[44px] flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm transition-colors hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)] sm:flex-row sm:items-center sm:gap-2"
                >
                  <Link to={favTypeTo[f.type](f.id)} className="min-w-0 flex-1 break-words font-medium underline-offset-4 hover:underline">
                    <span className="tnum">{f.title}</span>
                  </Link>
                  <div className="flex flex-wrap items-center justify-between gap-2 sm:contents">
                    <Pill tone="mute">{f.type === 'case' ? t.cases : t.clinics}</Pill>
                    <button
                      type="button"
                      onClick={() => {
                        if (!orgId) return;
                        removeFavorite(orgId, f.type, f.id);
                        setFavTick((n) => n + 1);
                      }}
                      aria-label={`${t.removeFavorite}: ${f.title}`}
                      className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute transition-colors hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
                    >
                      {t.removeFavorite}
                    </button>
                  </div>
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
                  onChange={(e) => { setCurrent(e.target.value); setCurrentError(null); }}
                  autoComplete="current-password"
                  required
                  aria-invalid={currentError ? true : undefined}
                  aria-describedby={currentError ? 'account-current-password-error' : undefined}
                />
              </Field>
              {currentError ? (
                <p id="account-current-password-error" role="alert" className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 py-1.5 text-xs">
                  {currentError}
                </p>
              ) : null}
              <div className="grid gap-2.5 sm:grid-cols-2">
                <Field label={t.newPassword}>
                  <TextInput
                    type="password"
                    value={next}
                    onChange={(e) => setNext(e.target.value)}
                    autoComplete="new-password"
                    required
                    aria-describedby="account-new-password-rules"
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
              <p id="account-new-password-rules" className="text-xs st-mute">{t.passwordHint}</p>
              {next && confirm && next !== confirm ? (
                <p role="alert" className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 py-1.5 text-xs">{t.passwordMismatch}</p>
              ) : null}
              <div className="grid border-t border-[var(--border)] pt-2.5 sm:block">
                <Button type="submit" disabled={!canSubmit}>
                  {t.changePassword}
                </Button>
              </div>
            </form>
          </div>
        </Section>

        <MobileLinkCard />
      <IdentityCenterPanels />
      </div>
    </Page>
  );
}
