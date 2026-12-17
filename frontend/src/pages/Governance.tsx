// Roles: list with permissions, create, rename, delete, set permissions.
// Branches: list, create, deactivate. Invitations: pending list, revoke, accept.
// Audit: scoped reads with action filter + pagination.

import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload } from '../api/client';
import { csvCell } from '../utils/csv';
import { useLang, tx } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import type { Dict } from '../i18n/strings';
import { useAuth } from '../auth/session';
import { formatDateTime } from '../i18n/format';
import { useDisplayPrefs } from '../theme/display';
import { permissionLabel } from '../lib/permissionLabels';
import { Button, ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton, TextInput, Timeline, useMutation } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button as UiButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { EmailDeliveryNotice, useDeliveryCapabilities } from '../delivery/capabilities';

// Sticky sheet chrome shared by the governance tables; the header stays legible
// (and blurred) while the body scrolls underneath.
const TH = 'bg-[color-mix(in_srgb,var(--surface-tint)_84%,transparent)]! px-3 py-2.5 font-semibold backdrop-blur-md';
const TD = 'px-3 py-2.5';
const INVALID_INPUT = 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!';

/** Permission scopes are server identifiers, not display text. The shared
 * catalog (`lib/permissionLabels`) supplies the localized human label; the raw
 * scope always stays visible beside it so an admin can cite the exact grant in
 * a ticket or an audit note. Scopes without a label are never hidden: they stay
 * as the honest technical string and carry a visible unlabeled marker. */
function permissionText(t: Dict, scope: string): string | null {
  const label = permissionLabel(t, scope);
  if (label === null) return null;
  const trimmed = label.trim();
  return trimmed === '' || trimmed === scope ? null : trimmed;
}

/** Visible marker for a scope the dictionary cannot name. The raw scope is
 * always rendered next to it, so the grant stays citable. */
function UnlabeledBadge() {
  const { t } = useLang();
  return (
    <span
      className="inline-flex shrink-0 items-center gap-1 rounded-[var(--r-pill)] border border-[var(--warn)] bg-[var(--warn-soft)] px-1.5 py-0.5 text-[0.6rem] font-semibold leading-none text-[var(--warn)]"
      data-permission-unlabeled={true}
    >
      <span aria-hidden className="inline-block h-1 w-1 rounded-full bg-current" />
      {t.perm_unlabeled}
    </span>
  );
}

/** Dense inline run: localized label first, verbatim scope as a muted mono hint.
 * Unlabeled scopes keep the scope as primary text plus the marker. */
function ScopeName({ scope }: { scope: string }) {
  const { t } = useLang();
  const label = permissionText(t, scope);
  if (label === null) {
    return (
      <span className="inline-flex min-w-0 flex-wrap items-baseline gap-x-1.5 gap-y-1">
        <code dir="ltr" className="break-all font-mono text-[0.7rem]">{scope}</code>
        <UnlabeledBadge />
      </span>
    );
  }
  return (
    <span className="inline-flex min-w-0 flex-wrap items-baseline gap-x-1.5 gap-y-0.5">
      <span>{label}</span>
      <code dir="ltr" className="break-all font-mono text-[0.62rem] st-faint">{scope}</code>
    </span>
  );
}

/** Inline scope run (comma/·-separated) for dense lists. */
function ScopeList({ scopes, separator }: { scopes: string[]; separator: string }) {
  if (scopes.length === 0) return <>—</>;
  return (
    <>
      {scopes.map((scope, index) => (
        <span key={scope}>
          {index > 0 ? <span aria-hidden>{separator}</span> : null}
          <ScopeName scope={scope} />
        </span>
      ))}
    </>
  );
}

interface Role {
  roleId: string;
  name: string;
  permissions: string[];
  memberCount: number;
}

/** Seeded roles are not renameable or removable: the server recreates and
 * references them by name (portal ceiling, notification backfills). The role
 * payload carries no immutable key, so the guard matches the known names. */
const SYSTEM_ROLE_NAMES = new Set(['Administrator', 'Member', 'Dentist']);

function isSystemRole(role: Role): boolean {
  return SYSTEM_ROLE_NAMES.has(role.name);
}

/** Select-all control for one permission domain. React cannot set the
 * indeterminate *property* through JSX, so sync it through a ref. */
function DomainToggle({
  checked, indeterminate, label, onChange,
}: {
  checked: boolean;
  indeterminate: boolean;
  label: string;
  onChange: () => void;
}) {
  const ref = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (ref.current) ref.current.indeterminate = indeterminate;
  }, [indeterminate]);
  return (
    <input
      ref={ref}
      type="checkbox"
      className="h-4 w-4 shrink-0 accent-[var(--accent)]"
      checked={checked}
      onChange={onChange}
      aria-label={label}
    />
  );
}

export function RolesPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<Role[]>(`/orgs/${orgId}/roles`);
  const { error, busy, run } = useMutation();
  const [name, setName] = useState('');
  const [deleteRoleId, setDeleteRoleId] = useState<string | null>(null);
  const [renameTarget, setRenameTarget] = useState<Role | null>(null);
  const [renameName, setRenameName] = useState('');
  const [permsOpen, setPermsOpen] = useState<string | null>(null);
  const [permsChecked, setPermsChecked] = useState<string[]>([]);
  const [permsInitial, setPermsInitial] = useState<string[]>([]);
  const [permFilter, setPermFilter] = useState('');
  const catalog = useApi<string[]>(permsOpen ? `/roles/permissions` : null);

  function deleteTarget() {
    return list.data?.find((r) => r.roleId === deleteRoleId) ?? null;
  }

  // Coverage matrix + read-only comparison use the full catalog eagerly
  // (small static list, one request); the editor keeps its lazy fetch.
  const fullCatalog = useApi<string[]>(`/roles/permissions`);
  const [cmpA, setCmpA] = useState<string>('');
  const [cmpB, setCmpB] = useState<string>('');

  const coverage = (() => {
    const all = fullCatalog.data ?? [];
    const granted = new Map<string, string[]>();
    for (const p of all) granted.set(p, []);
    for (const r of list.data ?? []) {
      for (const p of r.permissions) {
        if (!granted.has(p)) granted.set(p, []);
        granted.get(p)!.push(r.name);
      }
    }
    return [...granted.entries()].sort(([a], [b]) => a.localeCompare(b));
  })();
  const coveredCount = coverage.filter(([, roles]) => roles.length > 0).length;

  function roleById(id: string) {
    return (list.data ?? []).find((r) => r.roleId === id) ?? null;
  }
  const roleA = roleById(cmpA) ?? (list.data ?? [])[0] ?? null;
  const roleB = roleById(cmpB) ?? (list.data ?? [])[1] ?? roleA;
  const setA = new Set(roleA?.permissions ?? []);
  const setB = new Set(roleB?.permissions ?? []);
  const onlyA = (roleA?.permissions ?? []).filter((p) => !setB.has(p));
  const onlyB = (roleB?.permissions ?? []).filter((p) => !setA.has(p));
  const shared = (roleA?.permissions ?? []).filter((p) => setB.has(p));

  async function create(event: FormEvent) {
    event.preventDefault();
    if (await run(
      () =>
        api(`/orgs/${orgId}/roles`, { method: 'POST', body: JSON.stringify({ name }) }),
      list.refresh,
    )) setName('');
  }

  function openRename(role: Role) {
    setRenameTarget(role);
    setRenameName(role.name);
  }

  async function saveRename() {
    if (!renameTarget || !renameName.trim() || busy) return;
    if (await run(
      () => api(`/roles/${renameTarget.roleId}`, { method: 'PUT', body: JSON.stringify({ name: renameName.trim() }) }),
      list.refresh,
    )) setRenameTarget(null);
  }

  function openPerms(role: Role) {
    setPermsOpen(role.roleId);
    setPermsInitial(role.permissions);
    setPermsChecked(role.permissions);
    setPermFilter('');
  }

  function togglePerm(perm: string) {
    setPermsChecked((prev) => (prev.includes(perm) ? prev.filter((p) => p !== perm) : [...prev, perm]));
  }

  function setDomain(perms: string[], select: boolean) {
    setPermsChecked((prev) => {
      const next = new Set(prev);
      for (const perm of perms) {
        if (select) next.add(perm);
        else next.delete(perm);
      }
      return [...next];
    });
  }

  async function savePerms(role: Role) {
    await run(
      () => api(`/roles/${role.roleId}/permissions`, { method: 'PUT', body: JSON.stringify({ permissions: permsChecked }) }),
      list.refresh,
    ).then((ok) => {
      if (ok) setPermsOpen(null);
    });
  }

  // Long permission list grouped by domain prefix (cases.*, inventory.*, …)
  // so admins can scan one capability area at a time. The union includes scopes
  // already held by the role even if the catalog read is behind, so a grant can
  // never become invisible in the editor (and never be dropped on save).
  const permGroups = (() => {
    const all = new Set<string>(catalog.data ?? []);
    for (const perm of permsChecked) all.add(perm);
    const groups = new Map<string, string[]>();
    for (const p of all) {
      const domain = p.includes('.') ? p.slice(0, p.indexOf('.')) : 'other';
      if (!groups.has(domain)) groups.set(domain, []);
      groups.get(domain)!.push(p);
    }
    return [...groups.entries()]
      .map(([domain, perms]) => [domain, perms.sort((a, b) => a.localeCompare(b))] as const)
      .sort(([a], [b]) => a.localeCompare(b));
  })();
  const allPermCount = permGroups.reduce((total, [, perms]) => total + perms.length, 0);

  const permNeedle = permFilter.trim().toLocaleLowerCase();
  const filteredPermGroups = permGroups
    .map(([domain, perms]) => [
      domain,
      perms.filter((perm) => {
        if (permNeedle === '') return true;
        if (perm.toLocaleLowerCase().includes(permNeedle)) return true;
        // Search the human label too: an admin looks for "invoice", not
        // "finance.invoice.issue". Persian/Arabic labels must match natively.
        const label = permissionText(t, perm);
        return label !== null && label.toLocaleLowerCase().includes(permNeedle);
      }),
    ] as const)
    .filter(([, perms]) => perms.length > 0);
  const removedPerms = permsInitial.filter((perm) => !permsChecked.includes(perm));

  return (
    <Page title={t.roles} eyebrow={t.navGroupOrganization}>
      <div className="flex flex-col gap-4">
        <Section title={t.create} hint={t.roles}>
          <form onSubmit={create} className="flex max-w-lg flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:flex-row sm:items-end">
            <div className="min-w-0 flex-1">
              <Field label={t.ix_name}>
                <TextInput value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
              </Field>
            </div>
            <Button type="submit" disabled={busy || !name.trim()}>
              {t.create}
            </Button>
          </form>
        </Section>
        {error ? <ErrorBox error={error} /> : null}
        {deleteTarget() ? (
          <ConfirmDialog
            title={t.remove}
            body={<span className="tnum">{deleteTarget()!.name} · {tx(t.roleMembers, { count: deleteTarget()!.memberCount })}</span>}
            confirmLabel={t.remove}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(() => api(`/roles/${deleteTarget()!.roleId}`, { method: 'DELETE' }), list.refresh).then((ok) => {
                if (ok) setDeleteRoleId(null);
              })
            }
            onCancel={() => setDeleteRoleId(null)}
          />
        ) : null}
        {renameTarget ? (
          <Dialog title={t.rename} onClose={() => setRenameTarget(null)}>
            <form
              onSubmit={(e) => {
                e.preventDefault();
                void saveRename();
              }}
            >
              <Field label={t.ix_name}>
                <TextInput value={renameName} onChange={(e) => setRenameName(e.target.value)} maxLength={100} autoFocus />
              </Field>
              <div className="mt-4 flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
                <UiButton variant="secondary" disabled={busy} onClick={() => setRenameTarget(null)}>
                  {t.cancel}
                </UiButton>
                <UiButton type="submit" disabled={busy || !renameName.trim()}>
                  {t.save}
                </UiButton>
              </div>
            </form>
          </Dialog>
        ) : null}
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : !list.data || list.data.length === 0 ? (
          <Empty>{t.noRoles}</Empty>
        ) : (
          <ul className="grid gap-3 sm:grid-cols-2">
            {list.data.map((r) => (
              <li
                key={r.roleId}
                className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
              >
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0 flex-1">
                    <strong className="block break-words text-sm font-semibold leading-6">{r.name}</strong>
                    <span className="tnum mt-0.5 block text-xs st-faint">{tx(t.roleMembers, { count: r.memberCount })}</span>
                  </div>
                  <span className="tnum shrink-0 rounded-[var(--r-pill)] bg-[var(--bg)] px-2.5 py-1 text-xs font-semibold st-mute">
                    {r.permissions.length}
                  </span>
                </div>
                <p className="tnum mt-2 line-clamp-2 break-words text-xs leading-6 st-mute">
                  <ScopeList scopes={r.permissions} separator=" · " />
                </p>
                <div className="mt-3 grid grid-cols-2 gap-1.5 [&>button]:min-w-0 [&>button]:break-words [&>button:last-child:nth-child(odd)]:col-span-2">
                  {/* Built-in roles are load-bearing by name (portal ceiling,
                      notification backfills): neither rename nor delete. */}
                  {!isSystemRole(r) ? (
                    <UiButton size="sm" variant="ghost" disabled={busy} onClick={() => openRename(r)}>
                      {t.rename}
                    </UiButton>
                  ) : null}
                  <UiButton
                    size="sm"
                    variant={permsOpen === r.roleId ? 'secondary' : 'ghost'}
                    disabled={busy}
                    onClick={() => (permsOpen === r.roleId ? setPermsOpen(null) : openPerms(r))}
                    aria-expanded={permsOpen === r.roleId}
                  >
                    {t.editPermissions}
                  </UiButton>
                  {!isSystemRole(r) ? (
                    <UiButton
                      size="sm"
                      variant="ghost"
                      className="text-[var(--err)] hover:bg-[var(--err-soft)]"
                      disabled={busy}
                      onClick={() => setDeleteRoleId(r.roleId)}
                    >
                      {t.remove}
                    </UiButton>
                  ) : null}
                </div>
                {permsOpen === r.roleId ? (
                  <div className="mt-3 border-t border-[var(--border)] pt-3">
                    {catalog.loading ? (
                      <Skeleton lines={2} />
                    ) : catalog.error ? (
                      <ErrorBox error={catalog.error} onRetry={catalog.refresh} />
                    ) : (
                      <>
                        <div className="mb-2">
                          <Field label={t.search}>
                            <TextInput
                              value={permFilter}
                              onChange={(e) => setPermFilter(e.target.value)}
                              maxLength={100}
                              placeholder={t.search}
                              aria-label={t.search}
                            />
                          </Field>
                        </div>
                        <div className="flex max-h-64 flex-col gap-3 overflow-y-auto overscroll-contain pe-1">
                          {filteredPermGroups.length === 0 ? (
                            <p className="text-xs st-mute">{t.noResults}</p>
                          ) : filteredPermGroups.map(([domain, perms]) => {
                            const selected = perms.filter((perm) => permsChecked.includes(perm)).length;
                            const allSelected = selected === perms.length;
                            return (
                              <fieldset key={domain}>
                                <legend className="mb-1 flex w-full items-center gap-1.5 text-xs font-bold st-faint">
                                  <label className="inline-flex min-h-[44px] min-w-[44px] shrink-0 cursor-pointer items-center ps-2.5 pe-3">
                                    <DomainToggle
                                      checked={allSelected}
                                      indeterminate={selected > 0 && !allSelected}
                                      label={`${t.all} · ${domain}`}
                                      onChange={() => setDomain(perms, !allSelected)}
                                    />
                                  </label>
                                  <code dir="ltr" className="font-mono text-[0.68rem]">{domain}</code>
                                  <span className="tnum ms-auto pe-1 text-[0.65rem] font-semibold">{selected}/{perms.length}</span>
                                </legend>
                                <div className="flex flex-col overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)]">
                                  {perms.map((perm) => {
                                    const label = permissionText(t, perm);
                                    return (
                                      <label
                                        key={perm}
                                        className="flex min-h-[44px] cursor-pointer items-start gap-2.5 border-b border-[var(--border)] px-2.5 py-2 text-xs transition-colors last:border-0 hover:bg-[var(--surface-tint)] has-[:checked]:bg-[var(--accent-soft)]"
                                      >
                                        <input
                                          type="checkbox"
                                          className="mt-1 h-4 w-4 shrink-0 accent-[var(--accent)]"
                                          checked={permsChecked.includes(perm)}
                                          onChange={() => togglePerm(perm)}
                                        />
                                        <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                                          <span className="flex min-w-0 flex-wrap items-center gap-x-1.5 gap-y-1 text-[0.8125rem] font-medium leading-5">
                                            {label === null ? (
                                              <code dir="ltr" className="self-start break-all font-mono text-xs font-normal">{perm}</code>
                                            ) : (
                                              <span className="break-words">{label}</span>
                                            )}
                                            {label === null ? <UnlabeledBadge /> : null}
                                          </span>
                                          {label === null ? null : (
                                            <code dir="ltr" className="self-start break-all font-mono text-[0.65rem] leading-4 st-faint">
                                              {perm}
                                            </code>
                                          )}
                                        </span>
                                      </label>
                                    );
                                  })}
                                </div>
                              </fieldset>
                            );
                          })}
                        </div>
                        <div className="mt-3 flex flex-col gap-2.5 border-t border-[var(--border)] pt-3">
                          <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                            {removedPerms.length > 0 ? (
                              <p className="flex items-center gap-1 text-xs st-err" role="status">
                                <span aria-hidden className="font-bold">−</span>
                                <span className="tnum font-semibold">{removedPerms.length}</span>
                                <span>{t.permissions}</span>
                              </p>
                            ) : null}
                            <span className="tnum text-xs st-faint">{permsChecked.length} / {allPermCount}</span>
                          </div>
                          <div className="grid grid-cols-2 gap-2">
                            <UiButton disabled={busy} onClick={() => savePerms(r)}>{t.save}</UiButton>
                            <UiButton variant="secondary" disabled={busy} onClick={() => setPermsOpen(null)}>
                              {t.cancel}
                            </UiButton>
                          </div>
                        </div>
                      </>
                    )}
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
        )}
        <Section title={t.roleCoverage} hint={`${coveredCount} / ${coverage.length}`}>
          {fullCatalog.loading && !fullCatalog.data ? (
            <Skeleton lines={3} />
          ) : fullCatalog.error || !fullCatalog.data ? (
            // A null error with no data (empty 204-style body) is still a failure:
            // ErrorBox renders the localized unexpected-error copy for it instead of
            // a synthetic client Error whose message would leak English prose into fa.
            <ErrorBox error={fullCatalog.error} onRetry={fullCatalog.refresh} />
          ) : coverage.filter(([, roles]) => roles.length === 0).length === 0 ? (
            <Empty>{t.noUncoveredPermissions}</Empty>
          ) : (
            <ul tabIndex={0} className="flex max-h-72 flex-col gap-1 overflow-y-auto overscroll-contain pe-1">
              {coverage.filter(([, roles]) => roles.length === 0).map(([perm]) => (
                <li key={perm} className="tnum flex items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs transition-colors hover:border-[var(--border-strong)]">
                  <span className="min-w-0 flex-1"><ScopeName scope={perm} /></span>
                  <span className="shrink-0"><Pill tone="warn">{t.unassigned}</Pill></span>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.compareRoles} hint={t.compareRolesHint}>
          <div className="grid max-w-3xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
            <Field label={t.compareFirst}>
              <Select value={roleA?.roleId ?? ''} onChange={(e) => setCmpA(e.target.value)} aria-label={t.compareFirst}>
                {(list.data ?? []).map((r) => (
                  <option key={r.roleId} value={r.roleId}>{r.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.compareSecond}>
              <Select value={roleB?.roleId ?? ''} onChange={(e) => setCmpB(e.target.value)} aria-label={t.compareSecond}>
                {(list.data ?? []).map((r) => (
                  <option key={r.roleId} value={r.roleId}>{r.name}</option>
                ))}
              </Select>
            </Field>
          </div>
          {roleA && roleB ? (
            <dl className="mt-3 grid gap-2 text-sm sm:grid-cols-3">
              <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
                <dt className="tnum mb-1 text-xs font-semibold st-mute">{t.onlyInFirst}: {roleA.name}</dt>
                <dd className="tnum break-all text-xs leading-6"><ScopeList scopes={onlyA} separator=", " /></dd>
              </div>
              <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
                <dt className="tnum mb-1 text-xs font-semibold st-mute">{t.onlyInSecond}: {roleB.name}</dt>
                <dd className="tnum break-all text-xs leading-6"><ScopeList scopes={onlyB} separator=", " /></dd>
              </div>
              <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
                <dt className="tnum mb-1 text-xs font-semibold st-mute">{t.inBoth}</dt>
                <dd className="tnum break-all text-xs leading-6"><ScopeList scopes={shared} separator=", " /></dd>
              </div>
            </dl>
          ) : null}
        </Section>
        <OwnershipSection orgId={orgId ?? ''} roles={list.data ?? []} rolesLoading={list.loading && !list.data} />
      </div>
    </Page>
  );
}

// Ownership transfer: only the current owner may transfer, and only to an
// active member who already holds roles.manage. Ownership itself grants every
// permission, so the confirmation repeats that consequence and requires the
// target's name to be typed before the irreversible POST.
interface OrgInfo {
  orgId: string;
  legalName: string;
  status: string;
  timeZone: string;
  ownerMembershipId: string;
}

interface OrgMember {
  membershipId: string;
  userName: string;
  status: string;
  roles?: string[];
}

function OwnershipWarning() {
  const { t } = useLang();
  return (
    <div
      role="note"
      className="mb-2.5 flex flex-col gap-1 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2.5 text-xs text-[var(--warn)]"
    >
      <p className="font-semibold">{t.ownerGrant}: {t.all} {t.permissions}</p>
      <p>{t.transferOwnershipHint}</p>
      <p>{t.roleCoverage}: <strong>Administrator</strong> · {t.noUncoveredPermissions}</p>
    </div>
  );
}

function OwnershipSection({ orgId, roles, rolesLoading }: { orgId: string; roles: Role[]; rolesLoading: boolean }) {
  const { t } = useLang();
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  const org = useApi<OrgInfo>(`/orgs/${orgId}`);
  const roster = useApi<OrgMember[]>(`/orgs/${orgId}/members`);
  const { error, busy, run } = useMutation();
  const [target, setTarget] = useState('');
  const [confirming, setConfirming] = useState(false);
  const [confirmText, setConfirmText] = useState('');

  const isOwner = !!org.data && !!me && org.data.ownerMembershipId === me.membershipId;
  const ownerName = roster.data?.find((m) => m.membershipId === org.data?.ownerMembershipId)?.userName
    ?? org.data?.ownerMembershipId.slice(0, 8);
  // Ownership is a full staff bypass: the server only accepts an active staff
  // member already holding roles.manage, so the picker only offers those.
  const manageRoleNames = new Set(
    roles.filter((r) => (r.permissions ?? []).includes('roles.manage')).map((r) => r.name),
  );
  const candidates = (roster.data ?? []).filter(
    (m) =>
      m.status === 'Active' &&
      m.membershipId !== org.data?.ownerMembershipId &&
      (m.roles ?? []).some((name) => manageRoleNames.has(name)),
  );
  const targetName = candidates.find((m) => m.membershipId === target)?.userName ?? target.slice(0, 8);

  async function transfer() {
    if (!target || busy || confirmText.trim() !== targetName) return;
    await run(
      () => api(`/orgs/${orgId}/transfer-ownership`, {
        method: 'POST',
        body: JSON.stringify({ targetMembershipId: target }),
      }),
      org.refresh,
    ).then((ok) => {
      if (!ok) return;
      setConfirming(false);
      setConfirmText('');
      setTarget('');
    });
  }

  return (
    <Section title={t.transferOwnership} hint={t.transferOwnershipHint}>
      {error ? <ErrorBox error={error} /> : null}
      {org.loading ? (
        <Skeleton lines={1} />
      ) : org.error ? (
        <ErrorBox error={org.error} onRetry={org.refresh} />
      ) : !org.data ? (
        <Empty>{t.transferOwnership}</Empty>
      ) : (
        <>
          <p className="tnum mb-2.5 text-sm">
            {t.currentOwner}: <strong>{ownerName}</strong>
          </p>
          {isOwner ? <OwnershipWarning /> : null}
          {!isOwner ? (
            <p className="text-xs st-mute">{t.transferOwnershipHint}</p>
          ) : roster.loading ? (
            <Skeleton lines={1} />
          ) : roster.error ? (
            <ErrorBox error={roster.error} onRetry={roster.refresh} />
          ) : rolesLoading ? (
            <Skeleton lines={1} />
          ) : roles.length === 0 ? (
            <Empty>{t.noRoles}</Empty>
          ) : candidates.length === 0 ? (
            <Empty>{t.transferOwnershipHint}</Empty>
          ) : (
            <>
              <div className="flex max-w-lg flex-col gap-2.5 sm:flex-row sm:items-end">
                <div className="min-w-0 flex-1">
                  <Field label={t.members}>
                    <Select
                      value={target}
                      onChange={(e) => {
                        setTarget(e.target.value);
                        setConfirmText('');
                      }}
                      aria-label={t.members}
                    >
                      <option value="" disabled>{t.members}</option>
                      {candidates.map((m) => (
                        <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                      ))}
                    </Select>
                  </Field>
                </div>
                <Button
                  type="button"
                  disabled={busy || !target}
                  onClick={() => {
                    setConfirmText('');
                    setConfirming(true);
                  }}
                >
                  {t.transferOwnership}
                </Button>
              </div>
              <p className="tnum mt-2 text-xs st-faint">
                {t.effectivePermissions}: <ScopeName scope="roles.manage" />
              </p>
            </>
          )}
        </>
      )}
      {confirming ? (
        <Dialog title={t.transferOwnership} onClose={() => setConfirming(false)}>
          <OwnershipWarning />
          <p className="tnum mb-2 text-sm">{t.currentOwner}: <strong>{ownerName}</strong> → <strong>{targetName}</strong></p>
          <Field label={t.confirm}>
            <TextInput
              value={confirmText}
              onChange={(e) => setConfirmText(e.target.value)}
              placeholder={targetName}
              maxLength={100}
              autoFocus
              aria-label={t.confirm}
            />
          </Field>
          <div className="mt-4 flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
            <SecondaryButton onClick={() => setConfirming(false)} disabled={busy}>
              {t.cancel}
            </SecondaryButton>
            <button
              type="button"
              disabled={busy || confirmText.trim() !== targetName}
              onClick={() => void transfer()}
              className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--err)] px-4 py-2 text-sm font-semibold text-[var(--on-err)] shadow-[var(--shadow-1)] transition-colors hover:brightness-110 disabled:opacity-50"
            >
              {t.transferOwnership}
            </button>
          </div>
        </Dialog>
      ) : null}
    </Section>
  );
}

interface Branch {
  branchId: string;
  name: string;
  isActive: boolean;
}

export function BranchesPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<Branch[]>(`/orgs/${orgId}/branches`);
  const { error, busy, run } = useMutation();
  const [name, setName] = useState('');
  const [deactivateBranchId, setDeactivateBranchId] = useState<string | null>(null);

  function deactivateTarget() {
    return list.data?.find((b) => b.branchId === deactivateBranchId) ?? null;
  }

  async function create(event: FormEvent) {
    event.preventDefault();
    if (await run(
      () =>
        api(`/orgs/${orgId}/branches`, { method: 'POST', body: JSON.stringify({ name }) }),
      list.refresh,
    )) setName('');
  }

  return (
    <Page title={t.branches} eyebrow={t.navGroupOrganization}>
      <div className="flex flex-col gap-4">
        <Section title={t.create} hint={t.branches}>
          <form onSubmit={create} className="flex max-w-lg flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:flex-row sm:items-end">
            <div className="min-w-0 flex-1">
              <Field label={t.ex_branchName}>
                <TextInput value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
              </Field>
            </div>
            <Button type="submit" disabled={busy || !name.trim()}>
              {t.create}
            </Button>
          </form>
        </Section>
        {error ? <ErrorBox error={error} /> : null}
        {deactivateTarget() ? (
          <ConfirmDialog
            title={t.deactivate}
            body={<span>{deactivateTarget()!.name}</span>}
            confirmLabel={t.deactivate}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(
                () => api(`/orgs/${orgId}/branches/${deactivateTarget()!.branchId}/deactivate`, { method: 'PATCH' }),
                list.refresh,
              ).then((ok) => {
                if (ok) setDeactivateBranchId(null);
              })
            }
            onCancel={() => setDeactivateBranchId(null)}
          />
        ) : null}
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : !list.data || list.data.length === 0 ? (
          <Empty>{t.noBranches}</Empty>
        ) : (
          <>
            {/* Mobile: stacked branches with the same chrome as the desktop sheet. */}
            <ul className="flex flex-col gap-2.5 md:hidden">
              {list.data.map((b) => (
                <li
                  key={b.branchId}
                  className="flex items-start justify-between gap-2.5 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block break-words font-semibold leading-6">{b.name}</span>
                    <span className="mt-1 inline-flex">
                      <Pill tone={b.isActive ? 'ok' : 'mute'}>{b.isActive ? t.connected : t.inactive}</Pill>
                    </span>
                  </span>
                  {b.isActive ? (
                    <UiButton size="sm" variant="ghost" className="text-[var(--err)] hover:bg-[var(--err-soft)]" disabled={busy} onClick={() => setDeactivateBranchId(b.branchId)}>
                      {t.deactivate}
                    </UiButton>
                  ) : null}
                </li>
              ))}
            </ul>
            {/* Desktop: dense sheet with a sticky, blurred header. */}
            <div tabIndex={0} className="table-scroll hidden md:block">
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={`${TH} text-start`}>{t.branches}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.status}</th>
                    <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.quickActions}</span></th>
                  </tr>
                </thead>
                <tbody>
                  {list.data.map((b) => (
                    <tr key={b.branchId} className="align-middle transition-colors duration-[var(--dur-micro)]">
                      <td className={`${TD} truncate font-medium`}>{b.name}</td>
                      <td className={TD}>
                        <Pill tone={b.isActive ? 'ok' : 'mute'}>{b.isActive ? t.connected : t.inactive}</Pill>
                      </td>
                      <td className={`${TD} text-end`}>
                        {b.isActive ? (
                          <UiButton size="sm" variant="ghost" className="text-[var(--err)] hover:bg-[var(--err-soft)]" disabled={busy} onClick={() => setDeactivateBranchId(b.branchId)}>
                            {t.deactivate}
                          </UiButton>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>
    </Page>
  );
}

interface Invitation {
  invitationId: string;
  email: string;
  state: string;
  expiresAtUtc: string;
  createdAtUtc: string;
  clinicId?: string | null;
}

export function InvitationsPage() {
  const { t, lang } = useLang();
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const delivery = useDeliveryCapabilities();
  const list = useApi<Invitation[]>(`/orgs/${orgId}/invitations?includeAll=true`);
  const { error, busy, run } = useMutation();
  const [revokeId, setRevokeId] = useState<string | null>(null);
  const [q, setQ] = useState(() => params.get('ivq') ?? '');
  const [stateFilter, setStateFilter] = useState(() => params.get('ivstate') ?? '');
  // Back/forward navigation rewrites the URL without touching drafts — mirror
  // it so the inputs always describe the actually applied filter.
  useEffect(() => {
    setQ(params.get('ivq') ?? '');
    setStateFilter(params.get('ivstate') ?? '');
  }, [params]);

  const filtered = (list.data ?? []).filter((inv) => {
    if (stateFilter && inv.state !== stateFilter) return false;
    const needle = q.trim().toLowerCase();
    return needle === '' || inv.email.toLowerCase().includes(needle);
  });

  function commit() {
    const next = new URLSearchParams();
    if (q.trim()) next.set('ivq', q.trim());
    if (stateFilter) next.set('ivstate', stateFilter);
    setParams(next);
  }

  function clearAll() {
    setQ('');
    setStateFilter('');
    setParams(new URLSearchParams());
  }

  function revokeTarget() {
    return list.data?.find((inv) => inv.invitationId === revokeId) ?? null;
  }

  const inviteState = (state: string) =>
    state === 'Pending' ? t.invitePending
      : state === 'Accepted' ? t.inviteAccepted
        : state === 'Revoked' ? t.inviteRevoked : state;

  return (
    <Page title={t.invitations} eyebrow={t.navGroupOrganization}>
      <div className="flex flex-col gap-4">
        {delivery.emailAvailable === false || delivery.failed ? (
          <EmailDeliveryNotice
            loading={delivery.loading}
            failed={delivery.failed}
            reason={delivery.capabilities?.email.reason}
            onRetry={delivery.refresh}
          />
        ) : null}
        <Section title={t.filters} hint={list.data ? <span className="tnum">{filtered.length} / {list.data.length}</span> : undefined}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              commit();
            }}
            className="grid max-w-3xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3"
          >
            <Field label={t.search}>
              <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} placeholder={t.search} aria-label={t.search} />
            </Field>
            <Field label={t.status}>
              <Select value={stateFilter} onChange={(e) => setStateFilter(e.target.value)} aria-label={t.status}>
                <option value="">{t.allStatuses}</option>
                {['Pending', 'Accepted', 'Revoked'].map((s) => (
                  <option key={s} value={s}>{inviteState(s)}</option>
                ))}
              </Select>
            </Field>
            <div className="flex flex-wrap items-stretch gap-2 [&>button]:grow">
              <Button type="submit" disabled={list.loading}>{t.apply}</Button>
              <SecondaryButton type="button" onClick={clearAll}>{t.clearFilters}</SecondaryButton>
            </div>
          </form>
        </Section>
        {error ? <ErrorBox error={error} /> : null}
        {revokeTarget() ? (
          <ConfirmDialog
            title={t.pt_revoke}
            body={<span className="tnum">{revokeTarget()!.email}</span>}
            confirmLabel={t.pt_revoke}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(() => api(`/invitations/${revokeTarget()!.invitationId}/revoke`, { method: 'POST' }), list.refresh).then((ok) => {
                if (ok) setRevokeId(null);
              })
            }
            onCancel={() => setRevokeId(null)}
          />
        ) : null}
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : filtered.length === 0 ? (
          <Empty
            action={
              delivery.emailAvailable === false ? undefined : (
                <Link
                  to={`/org/${orgId}/members`}
                  className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)]"
                >
                  {t.invite}
                </Link>
              )
            }
          >
            {t.noInvitations}
          </Empty>
        ) : (
          <>
            {/* Mobile: stacked invitations with the same chrome as the desktop sheet. */}
            <ul className="flex flex-col gap-2.5 md:hidden">
              {filtered.map((inv) => (
                <li
                  key={inv.invitationId}
                  className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
                >
                  <div className="flex items-start justify-between gap-2.5">
                    <p dir="ltr" className="tnum min-w-0 flex-1 break-all text-start font-semibold leading-6">{inv.email}</p>
                    <span className="shrink-0">
                      <Pill tone={inv.state === 'Pending' ? 'warn' : inv.state === 'Accepted' ? 'ok' : 'mute'}>{inviteState(inv.state)}</Pill>
                    </span>
                  </div>
                  <p className="tnum mt-1.5 text-xs st-faint">
                    {t.inviteExpires}: {formatDateTime(inv.expiresAtUtc, lang)}
                  </p>
                  {inv.clinicId || inv.state === 'Pending' ? (
                    <div className="mt-2 flex flex-wrap items-center gap-2">
                      {inv.clinicId ? <Pill tone="info">{t.portalInvite}</Pill> : null}
                      {inv.state === 'Pending' ? (
                        <UiButton size="sm" variant="ghost" className="ms-auto text-[var(--err)] hover:bg-[var(--err-soft)]" disabled={busy} onClick={() => setRevokeId(inv.invitationId)}>
                          {t.pt_revoke}
                        </UiButton>
                      ) : null}
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
            {/* Desktop: dense sheet with a sticky, blurred header. */}
            <div tabIndex={0} className="table-scroll hidden md:block">
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={`${TH} text-start`}>{t.email}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.inviteExpires}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.status}</th>
                    <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.quickActions}</span></th>
                  </tr>
                </thead>
                <tbody>
                  {filtered.map((inv) => (
                    <tr key={inv.invitationId} className="align-middle transition-colors duration-[var(--dur-micro)]">
                      <td dir="ltr" className={`${TD} tnum max-w-[18rem] truncate text-start font-medium`}>{inv.email}</td>
                      <td className={`${TD} tnum whitespace-nowrap text-xs st-mute`}>{formatDateTime(inv.expiresAtUtc, lang)}</td>
                      <td className={TD}>
                        <span className="flex flex-wrap items-center gap-1">
                          <Pill tone={inv.state === 'Pending' ? 'warn' : inv.state === 'Accepted' ? 'ok' : 'mute'}>{inviteState(inv.state)}</Pill>
                          {inv.clinicId ? <Pill tone="info">{t.portalInvite}</Pill> : null}
                        </span>
                      </td>
                      <td className={`${TD} text-end`}>
                        {inv.state === 'Pending' ? (
                          <UiButton size="sm" variant="ghost" className="text-[var(--err)] hover:bg-[var(--err-soft)]" disabled={busy} onClick={() => setRevokeId(inv.invitationId)}>
                            {t.pt_revoke}
                          </UiButton>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>
    </Page>
  );
}

interface AuditEntry {
  id: string;
  actorKind: string;
  actorId: string;
  action: string;
  resourceKind: string;
  resourceId: string;
  outcome: string;
  occurredAtUtc: string;
  detail: string | null;
  reason: string | null;
  correlationId: string;
}

/** Expandable event detail: the server already returns detail/reason/often
 *  correlationId — previously dropped by the row type. Native <details> keeps
 *  it keyboard-accessible with zero layout shift when closed. */
function EventDetail({ entry }: { entry: AuditEntry }) {
  const { t } = useLang();
  if (!entry.detail && !entry.reason) return null;
  return (
    <details className="tnum mt-1 text-xs st-mute">
      <summary className="inline-flex min-h-[44px] cursor-pointer items-center font-medium underline-offset-4 hover:underline">
        {t.viewDetails}
      </summary>
      <dl className="mt-1 grid gap-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
        {entry.detail ? (
          <div className="min-w-0">
            <dt className="eyebrow">{t.eventDetail}</dt>
            <dd className="break-words" dir="auto">{entry.detail}</dd>
          </div>
        ) : null}
        {entry.reason ? (
          <div className="min-w-0">
            <dt className="eyebrow">{t.eventReason}</dt>
            <dd className="break-words" dir="auto">{entry.reason}</dd>
          </div>
        ) : null}
        <div className="min-w-0">
          <dt className="eyebrow">{t.eventCorrelation}</dt>
          <dd className="break-all" dir="ltr">{entry.correlationId}</dd>
        </div>
      </dl>
    </details>
  );
}

/** Related-record reference: case rows deep-link (server still authorizes the target);
 * every other kind renders as plain text — never a permission grant. */
function ResourceRef({ orgId, kind, id }: { orgId: string; kind: string; id: string }) {
  const short = `${kind}:${id.slice(0, 8)}`;
  if (kind === 'case') {
    return (
      <Link to={`/org/${orgId}/cases/${id}`} className="underline-offset-4 hover:underline" title={`${kind}:${id}`}>
        {short}
      </Link>
    );
  }
  return <span title={`${kind}:${id}`}>{short}</span>;
}

export function AuditPage() {
  const { t, lang, dir } = useLang();
  // G49: re-render formatted dates when the display timezone changes.
  useDisplayPrefs();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const action = params.get('action') ?? '';
  const view = params.get('view') === 'timeline' ? 'timeline' : 'table';
  // Local drafts: typing never fires requests; Apply commits to the URL (UX-07).
  const [draft, setDraft] = useState(action);
  const [fromDraft, setFromDraft] = useState(params.get('from') ?? '');
  const [toDraft, setToDraft] = useState(params.get('to') ?? '');
  const [actorDraft, setActorDraft] = useState(params.get('actor') ?? '');
  const [kindDraft, setKindDraft] = useState(params.get('resourceKind') ?? '');
  const [resourceDraft, setResourceDraft] = useState(params.get('resourceId') ?? '');
  // Back/forward navigation rewrites the URL without touching drafts — mirror
  // it so the inputs always describe the actually applied filter.
  useEffect(() => {
    setDraft(params.get('action') ?? '');
    setFromDraft(params.get('from') ?? '');
    setToDraft(params.get('to') ?? '');
    setActorDraft(params.get('actor') ?? '');
    setKindDraft(params.get('resourceKind') ?? '');
    setResourceDraft(params.get('resourceId') ?? '');
  }, [params]);
  const from = params.get('from') ?? '';
  const to = params.get('to') ?? '';
  const actor = params.get('actor') ?? '';
  const resourceKind = params.get('resourceKind') ?? '';
  const resourceId = params.get('resourceId') ?? '';
  const rangeInvalid = from !== '' && to !== '' && from > to;
  const query = `/orgs/${orgId}/audit?page=${page}&pageSize=50${action ? `&action=${encodeURIComponent(action)}` : ''}${from ? `&from=${encodeURIComponent(from)}T00:00:00Z` : ''}${to ? `&to=${encodeURIComponent(to)}T23:59:59Z` : ''}${actor ? `&actor=${encodeURIComponent(actor)}` : ''}${resourceKind ? `&resourceKind=${encodeURIComponent(resourceKind)}` : ''}${resourceId ? `&resourceId=${encodeURIComponent(resourceId)}` : ''}`;
  const result = useApi<{ items: AuditEntry[]; total: number }>(rangeInvalid ? null : query);

  function gotoPage(next: number) {
    setParams((p) => {
      const keep = Object.fromEntries(p);
      if (next <= 1) delete keep.page;
      else keep.page = String(next);
      return keep;
    });
  }

  function applyFilter(event: FormEvent) {
    event.preventDefault();
    const trimmed = draft.trim();
    // View preference survives filter commits (same persistence rule as paging).
    // Page resets to 1, so the param is dropped instead of leaving ?page=1.
    const next: Record<string, string> = {};
    if (view === 'timeline') next.view = view;
    if (trimmed) next.action = trimmed;
    if (fromDraft) next.from = fromDraft;
    if (toDraft) next.to = toDraft;
    if (actorDraft.trim()) next.actor = actorDraft.trim();
    if (kindDraft.trim()) next.resourceKind = kindDraft.trim();
    if (resourceDraft.trim()) next.resourceId = resourceDraft.trim();
    setParams(next);
  }

  function setView(next: 'table' | 'timeline') {
    setParams((p) => {
      const keep = Object.fromEntries(p);
      if (next === 'table') delete keep.view;
      else keep.view = next;
      return keep;
    });
  }

  const total = result.data?.total ?? 0;
  const totalPages = Math.max(1, Math.ceil(total / 50));
  // QA-06: a deep link (?page=99) must clamp to the last real page, not show an
  // empty trail and "99 / 26". Rewrite the URL once the server total is known.
  const outOfRange = !!result.data && page > totalPages;
  const effectivePage = Math.min(page, totalPages);
  useEffect(() => {
    if (!outOfRange) return;
    setParams((p) => {
      const keep = Object.fromEntries(p);
      if (totalPages <= 1) delete keep.page;
      else keep.page = String(totalPages);
      return keep;
    });
  }, [outOfRange, totalPages, setParams]);
  const atEnd =
    !result.data || result.data.items.length < 50 || effectivePage * 50 >= total;

  // Actors are membership ids server-side: resolve to names where the roster
  // knows them, else degrade to the stable technical label (never blank).
  const roster = useApi<{ membershipId: string; userName: string }[]>(`/orgs/${orgId}/members`);
  // QA-09: never print raw `user:3c54d702`; the technical id stays in the title.
  const actorName = (kind: string, id: string) => {
    if (kind === 'membership') return roster.data?.find((m) => m.membershipId === id)?.userName ?? t.auditActorUnknown;
    if (kind === 'user') return t.auditActorUser;
    if (kind === 'system') return t.auditActorSystem;
    return t.auditActorUnknown;
  };

  // G45: simple audit-history export (current filter page, bounded at 50 rows).
  // Cell quoting/guarding follows the shared CSV convention (utils/csv).
  function downloadCsv() {
    const rows = result.data;
    if (!rows) return;
    const lines = [
      ['time', 'action', 'actor', 'resource', 'outcome'].join(','),
      ...rows.items.map((a) =>
        [a.occurredAtUtc, a.action, `${a.actorKind}:${a.actorId}`, `${a.resourceKind}:${a.resourceId}`, a.outcome]
          .map(csvCell).join(',')),
    ];
    const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `audit-${action || 'all'}-p${page}.csv`;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);
  }

  // G45: server-side full-history export (audit.export; hard-capped at 2000
  // rows with truncation headers). Bearer download via fetch + blob; the
  // server enforces the permission (403 otherwise) — owners hold it, the
  // default admin role does not (grant via Roles when needed).
  const fullExport = useMutation();
  function exportParams(): string {
    const parts: string[] = [];
    if (action) parts.push(`action=${encodeURIComponent(action)}`);
    if (from) parts.push(`from=${encodeURIComponent(from)}T00:00:00Z`);
    if (to) parts.push(`to=${encodeURIComponent(to)}T23:59:59Z`);
    if (actor) parts.push(`actor=${encodeURIComponent(actor)}`);
    if (resourceKind) parts.push(`resourceKind=${encodeURIComponent(resourceKind)}`);
    if (resourceId) parts.push(`resourceId=${encodeURIComponent(resourceId)}`);
    return parts.length > 0 ? `?${parts.join('&')}` : '';
  }
  function downloadFull() {
    void fullExport.run(() =>
      apiDownload(`/orgs/${orgId}/audit/export${exportParams()}`).then(async (blob) => {
        // QA-07: the server export is UTF-8 without a BOM; Excel mojibakes the
        // Persian detail column. Normalize here (keep the bytes if already BOM'd).
        const text = await blob.text();
        const csv = text.startsWith('\uFEFF') ? blob : new Blob(['\uFEFF', text], { type: 'text/csv;charset=utf-8' });
        const url = URL.createObjectURL(csv);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = `audit-${action || 'all'}-full.csv`;
        document.body.appendChild(anchor);
        anchor.click();
        anchor.remove();
        URL.revokeObjectURL(url);
      }),
    );
  }

  return (
    <Page
      title={t.audit}
      eyebrow={t.navGroupGovernance}
      description={<span className="tnum">{tx(t.totalCount, { count: result.data?.total ?? '—' })}</span>}
    >
      <div className="flex flex-col gap-4">
        <Section title={action || t.viewAll} hint={t.audit}>
          {fullExport.error ? <ErrorBox error={fullExport.error} /> : null}
          <form
            className="grid max-w-3xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2 lg:grid-cols-3"
            onSubmit={applyFilter}
          >
            <Field label={t.colAction}>
              <TextInput value={draft} onChange={(e) => setDraft(e.target.value)} />
            </Field>
            <Field label={t.fromDate}>
              <DateInput
                
                value={fromDraft}
                onChange={(e) => setFromDraft(e.target.value)}
                dir="ltr"
                className={`tnum ${rangeInvalid ? INVALID_INPUT : ''}`}
                aria-label={t.fromDate}
                aria-invalid={rangeInvalid ? true : undefined}
              />
            </Field>
            <Field label={t.toDate}>
              <DateInput
                
                value={toDraft}
                onChange={(e) => setToDraft(e.target.value)}
                dir="ltr"
                className={`tnum ${rangeInvalid ? INVALID_INPUT : ''}`}
                aria-label={t.toDate}
                aria-invalid={rangeInvalid ? true : undefined}
              />
            </Field>
            <Field label={t.colActor}>
              <TextInput value={actorDraft} onChange={(e) => setActorDraft(e.target.value)} dir="ltr" className="tnum" aria-label={t.colActor} />
            </Field>
            <Field label={t.colResource}>
              <TextInput value={kindDraft} onChange={(e) => setKindDraft(e.target.value)} dir="ltr" className="tnum" aria-label={t.colResource} />
            </Field>
            <Field label={t.resourceId}>
              <TextInput value={resourceDraft} onChange={(e) => setResourceDraft(e.target.value)} dir="ltr" className="tnum" aria-label={t.resourceId} />
            </Field>
            {rangeInvalid ? (
              <p role="alert" className="flex items-center gap-1.5 text-xs st-err sm:col-span-2 lg:col-span-3">
                <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
                {t.invalidDateRange}
              </p>
            ) : null}
            <div className="flex flex-wrap items-center gap-2 sm:col-span-2 lg:col-span-3">
              <Button type="submit">
                {t.apply}
              </Button>
              <SecondaryButton type="button" onClick={downloadCsv} disabled={rangeInvalid || !result.data || result.data.items.length === 0}>
                {t.exportCsv}
              </SecondaryButton>
              <SecondaryButton type="button" onClick={downloadFull} disabled={rangeInvalid || fullExport.busy || !result.data || result.data.items.length === 0}>
                {t.exportFullHistory}
              </SecondaryButton>
              <div
                role="group"
                aria-label={t.audit}
                className="relative ms-auto inline-flex w-[13rem] shrink-0 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] p-1"
              >
                <span
                  aria-hidden
                  className="pointer-events-none absolute inset-y-1 w-[calc((100%_-_0.5rem)/2)] rounded-[var(--r-pill)] bg-[var(--accent-soft)] transition-[inset-inline-start] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-reduce:transition-none"
                  style={{ insetInlineStart: view === 'table' ? '0.25rem' : 'calc(0.25rem + (100% - 0.5rem) / 2)' }}
                />
                <button
                  type="button"
                  aria-pressed={view === 'table'}
                  onClick={() => setView('table')}
                  title={t.tableView}
                  className={`relative z-[1] inline-flex min-h-[44px] min-w-0 flex-1 items-center justify-center rounded-[var(--r-pill)] px-2 text-xs font-semibold transition-colors ${view === 'table' ? 'text-[var(--accent-ink)]' : 'text-[var(--ink-2)] hover:text-[var(--ink)]'}`}
                >
                  <span className="truncate">{t.tableView}</span>
                </button>
                <button
                  type="button"
                  aria-pressed={view === 'timeline'}
                  onClick={() => setView('timeline')}
                  title={t.timelineView}
                  className={`relative z-[1] inline-flex min-h-[44px] min-w-0 flex-1 items-center justify-center rounded-[var(--r-pill)] px-2 text-xs font-semibold transition-colors ${view === 'timeline' ? 'text-[var(--accent-ink)]' : 'text-[var(--ink-2)] hover:text-[var(--ink)]'}`}
                >
                  <span className="truncate">{t.timelineView}</span>
                </button>
              </div>
            </div>
          </form>
        </Section>
        {rangeInvalid ? (
          <Empty>{t.noAuditMatch}</Empty>
        ) : result.loading || outOfRange ? (
          <Skeleton lines={5} />
        ) : result.error ? (
          <ErrorBox error={result.error} onRetry={result.refresh} />
        ) : (
          <>
            {!result.data || result.data.items.length === 0 ? (
              <Empty>{t.noAuditMatch}</Empty>
            ) : view === 'timeline' ? (
              // G45: unified cross-entity timeline — same page of audit history
              // (every resource kind the trail records) as a scannable timeline.
              <Timeline
                items={result.data.items.map((a) => ({
                  key: a.id,
                  title: auditActionLabel(a.action, lang),
                  meta: `${formatDateTime(a.occurredAtUtc, lang)} · ${actorName(a.actorKind, a.actorId)} · ${a.outcome === 'success' ? t.outcomeSuccess : t.outcomeFailure}`,
                  tone: (a.outcome === 'success' ? 'ok' : 'err') as 'ok' | 'err',
                }))}
              />
            ) : (
              <>
            {/* Mobile: stacked records (same fields, no horizontal overflow). */}
            <ul className="flex flex-col gap-2.5 md:hidden">
              {result.data.items.map((a) => (
                <li
                  key={a.id}
                  className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm shadow-[var(--shadow-1)] transition-colors duration-[var(--dur-micro)] hover:border-[var(--border-strong)]"
                >
                  <div className="flex items-start justify-between gap-2.5">
                    <span className="min-w-0 flex-1">
                      <strong className="tnum block break-words leading-6">{auditActionLabel(a.action, lang)}</strong>
                      <span className="tnum mt-0.5 block break-words text-xs st-faint" title={`${a.resourceKind}:${a.resourceId}`}>
                        <ResourceRef orgId={orgId ?? ''} kind={a.resourceKind} id={a.resourceId} />
                      </span>
                      <EventDetail entry={a} />
                    </span>
                    <span className="shrink-0">
                      <Pill tone={a.outcome === 'success' ? 'ok' : 'err'}>{a.outcome === 'success' ? t.outcomeSuccess : t.outcomeFailure}</Pill>
                    </span>
                  </div>
                  <p className="tnum mt-2 text-xs leading-6 st-mute" title={`${a.actorKind}:${a.actorId}`}>
                    {formatDateTime(a.occurredAtUtc, lang)} · {actorName(a.actorKind, a.actorId)}
                  </p>
                </li>
              ))}
            </ul>
            {/* Desktop: dense sheet with a sticky, blurred header. */}
            <div tabIndex={0} className="table-scroll hidden md:block">
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={`${TH} text-start`}>{t.colTime}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.colAction}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.colResource}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.colActor}</th>
                    <th scope="col" className={`${TH} text-start`}>{t.colOutcome}</th>
                  </tr>
                </thead>
                <tbody>
                  {result.data.items.map((a) => (
                    <tr key={a.id} className="align-middle transition-colors duration-[var(--dur-micro)]">
                      <td className={`${TD} tnum whitespace-nowrap text-xs st-mute`}>{formatDateTime(a.occurredAtUtc, lang)}</td>
                      <td className={`${TD} tnum font-medium`}>
                        {auditActionLabel(a.action, lang)}
                        <EventDetail entry={a} />
                      </td>
                      <td className={`${TD} tnum text-xs st-mute`} title={`${a.resourceKind}:${a.resourceId}`}>
                        <ResourceRef orgId={orgId ?? ''} kind={a.resourceKind} id={a.resourceId} />
                      </td>
                      <td className={`${TD} tnum text-xs st-mute`} title={`${a.actorKind}:${a.actorId}`}>
                        {actorName(a.actorKind, a.actorId)}
                      </td>
                      <td className={TD}>
                        <Pill tone={a.outcome === 'success' ? 'ok' : 'err'}>{a.outcome === 'success' ? t.outcomeSuccess : t.outcomeFailure}</Pill>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
              </>
            )}
            <div className="flex items-center justify-between gap-2">
              <button
                type="button"
                aria-label={t.prevPage}
                title={t.prevPage}
                disabled={page <= 1}
                onClick={() => gotoPage(effectivePage - 1)}
                className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] disabled:opacity-40"
              >
                <span aria-hidden="true">{dir === 'rtl' ? '→' : '←'}</span>
              </button>
              <span className="tnum text-xs st-mute" aria-live="polite">
                {effectivePage} / {totalPages}
              </span>
              <button
                type="button"
                aria-label={t.nextPage}
                title={t.nextPage}
                disabled={atEnd}
                onClick={() => gotoPage(effectivePage + 1)}
                className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] disabled:opacity-40"
              >
                <span aria-hidden="true">{dir === 'rtl' ? '←' : '→'}</span>
              </button>
            </div>
          </>
        )}
      </div>
    </Page>
  );
}
