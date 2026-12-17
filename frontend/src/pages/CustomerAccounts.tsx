// Phase 36: customer account lifecycle workspace over the authoritative Clinic
// master. Cases, production, quality, shipment and finance are never edited here.

import { useEffect, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { Building2, CalendarDays, ChevronRight, ShieldCheck, UserRound } from 'lucide-react';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDate, formatDateTime } from '../i18n/format';
import { useDisplayPrefs } from '../theme/display';
import {
  Empty, ErrorBox, Field, FwdArrow, Page, Pager, Pill, Section, Select, Skeleton,
  TextInput, useMutation,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import {
  Breadcrumb, BreadcrumbItem, BreadcrumbLink, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator,
} from '@/components/ui/breadcrumb';
import { useApi } from '../components/useApi';
import { Avatar, avatarInitials } from '../components/ui/avatar';

interface AccountRow {
  accountId: string; clinicId: string; clinicName: string; clinicIsActive: boolean;
  accountType: string; customerCode?: string | null; status: string;
  verificationState: string; ownerMembershipId?: string | null; updatedAtUtc: string;
}
interface AccountEvent {
  eventId: string; eventType: string; fromValue?: string | null; toValue?: string | null;
  note?: string | null; actorMembershipId: string; createdAtUtc: string;
}
interface DuplicateAccount {
  accountId: string; clinicId: string; clinicName: string; reasons: string;
}
interface AccountDetail extends AccountRow {
  activatedAtUtc?: string | null; createdAtUtc: string;
  duplicates: DuplicateAccount[]; history: AccountEvent[];
}
interface MemberRow { membershipId: string; userName: string; status: string }

// Shared table chrome: `.table-scroll` supplies the sticky header surface.
const TH = 'px-3 py-2.5 text-start text-[0.6875rem] font-bold';
const TD = 'px-3 py-2.5 align-middle';
const ROW = 'border-b border-[var(--border)] transition-colors last:border-0 hover:bg-[var(--surface-tint)]';
const PANEL = 'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3';
const INVALID_INPUT = 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!';

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'mute' {
  if (status === 'Active') return 'ok';
  if (status === 'Restricted' || status === 'Closed') return 'err';
  if (status === 'Onboarding' || status === 'PendingVerification') return 'warn';
  return 'mute';
}

function statusLabel(t: ReturnType<typeof useLang>['t'], status: string): string {
  if (status === 'Onboarding') return t.cust_statusOnboarding;
  if (status === 'PendingVerification') return t.cust_statusPendingVerification;
  if (status === 'Active') return t.cust_statusActive;
  if (status === 'Restricted') return t.cust_statusRestricted;
  if (status === 'Dormant') return t.cust_statusDormant;
  if (status === 'Closed') return t.cust_statusClosed;
  return status;
}

function typeLabel(t: ReturnType<typeof useLang>['t'], type: string): string {
  if (type === 'ClinicGroup') return t.cust_typeClinicGroup;
  return t.cust_typeClinic;
}

function verificationLabel(t: ReturnType<typeof useLang>['t'], state: string): string {
  return state === 'Verified' ? t.cust_verificationVerified : t.cust_verificationUnverified;
}

function eventLabel(t: ReturnType<typeof useLang>['t'], eventType: string): string {
  const key = `cust_evt${eventType}`;
  return (t as unknown as Record<string, string>)[key] ?? t.cust_evtOther;
}

function historyValueLabel(
  t: ReturnType<typeof useLang>['t'],
  eventType: string,
  value: string | null | undefined,
  memberName: (id?: string | null) => string | undefined,
): string {
  if (!value) return '—';
  if (eventType === 'StatusChanged') return statusLabel(t, value);
  if (eventType === 'VerificationChanged') return verificationLabel(t, value);
  if (eventType === 'TypeChanged') return typeLabel(t, value);
  if (eventType === 'OwnerChanged') return memberName(value) ?? t.cust_ownerUnresolved;
  return value;
}

function duplicateReasons(t: ReturnType<typeof useLang>['t'], reasons: string): string {
  return reasons.split(',').map((reason) => {
    if (reason === 'customer-code') return t.cust_reasonCode;
    if (reason === 'name') return t.cust_reasonName;
    if (reason === 'email') return t.cust_reasonEmail;
    if (reason === 'phone') return t.cust_reasonPhone;
    return reason;
  }).join(' · ');
}

function Metric({ icon: Icon, value, label }: { icon: typeof UserRound; value: ReactNode; label: string }) {
  return (
    <div className="flex min-h-[44px] min-w-[7.5rem] items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
      <Icon aria-hidden className="h-4 w-4 shrink-0 text-[var(--accent-ink)] dark:text-[var(--accent)]" />
      <span className="flex min-w-0 flex-col leading-tight">
        <span className="truncate text-sm font-bold">{value}</span>
        <span className="truncate text-[0.6875rem] st-faint">{label}</span>
      </span>
    </div>
  );
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0 bg-[var(--surface)] p-3">
      <dt className="eyebrow">{label}</dt>
      <dd className="mt-0.5 text-sm font-medium">{children}</dd>
    </div>
  );
}

export function CustomerAccountsPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [query, setQuery] = useState('');
  const [appliedQuery, setAppliedQuery] = useState('');
  const [status, setStatus] = useState('');
  const [appliedStatus, setAppliedStatus] = useState('');
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(25);
  const list = useApi<{ items: AccountRow[]; total: number }>(
    `/orgs/${orgId}/customer-accounts?q=${encodeURIComponent(appliedQuery)}`
    + `&status=${encodeURIComponent(appliedStatus)}&page=${page}&pageSize=${size}`,
  );
  // Owner names come from the same member roster the detail page already reads;
  // the id stays available in the cell's title attribute.
  const members = useApi<MemberRow[]>(`/orgs/${orgId}/members?status=Active`);
  const memberName = (id?: string | null) =>
    members.data?.find((m) => m.membershipId === id)?.userName;
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));
  const hasFilter = appliedQuery.trim() !== '' || appliedStatus !== '' || query.trim() !== '' || status !== '';

  function search(event: FormEvent) {
    event.preventDefault();
    setPage(1);
    setAppliedQuery(query.trim());
    setAppliedStatus(status);
  }

  function clearFilters() {
    setQuery('');
    setAppliedQuery('');
    setStatus('');
    setAppliedStatus('');
    setPage(1);
  }

  return (
    <Page title={t.cust_accounts} eyebrow={t.cust_accountsEyebrow}
      description={t.cust_accountsHint}>
      <div className="flex flex-col gap-4">
        <Section title={t.cust_accounts} hint={t.cust_newViaClinics}>
          <form className={`${PANEL} mb-3 grid gap-2.5 sm:grid-cols-[1fr_14rem_auto]`} onSubmit={search}>
            <Field label={t.cust_searchAccounts}>
              <TextInput value={query} onChange={(e) => setQuery(e.target.value)} type="search" maxLength={200} placeholder={t.cust_searchAccounts} />
            </Field>
            <Field label={t.cust_status}>
              <Select value={status} onChange={(e) => setStatus(e.target.value)}>
                <option value="">{t.cust_allStatuses}</option>
                <option value="Onboarding">{t.cust_statusOnboarding}</option>
                <option value="PendingVerification">{t.cust_statusPendingVerification}</option>
                <option value="Active">{t.cust_statusActive}</option>
                <option value="Restricted">{t.cust_statusRestricted}</option>
                <option value="Dormant">{t.cust_statusDormant}</option>
                <option value="Closed">{t.cust_statusClosed}</option>
              </Select>
            </Field>
            <div className="flex items-end gap-2">
              <Button type="submit" disabled={list.loading}>{t.search}</Button>
              {hasFilter ? (
                <Button type="button" variant="ghost" onClick={clearFilters}>{t.clearFilters}</Button>
              ) : null}
            </div>
          </form>
          {list.loading && !list.data ? <Skeleton lines={4} /> : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <Empty>
              {t.cust_noAccounts}
              {hasFilter ? (
                <span className="mt-2 block">
                  <Button type="button" variant="ghost" onClick={clearFilters}>{t.clearFilters}</Button>
                </span>
              ) : null}
            </Empty>
          ) : (
            <>
              {/* Mobile: stacked record rows with the same fields and actions. */}
              <ul className="flex flex-col gap-2 md:hidden">
                {list.data.items.map((a) => (
                  <li key={a.accountId}>
                    <Link
                      to={`/org/${orgId}/customer-accounts/${a.accountId}`}
                      className="block rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 transition-colors hover:border-[var(--accent)]"
                    >
                      <span className="flex items-start justify-between gap-2">
                        <span className="flex min-w-0 items-center gap-2.5">
                          <Avatar name={a.clinicName} size="md" tone={a.clinicIsActive ? 'accent' : 'mute'} />
                          <span className="min-w-0">
                            <span className="block truncate font-semibold">{a.clinicName}</span>
                            <span className="tnum block truncate text-xs st-faint">
                              {a.customerCode ?? '—'} · {typeLabel(t, a.accountType)}
                            </span>
                          </span>
                        </span>
                        <ChevronRight aria-hidden className="mt-1.5 h-4 w-4 shrink-0 st-faint rtl:rotate-180" />
                      </span>
                      <span className="mt-2.5 flex flex-wrap gap-1.5">
                        <Pill tone={statusTone(a.status)}>{statusLabel(t, a.status)}</Pill>
                        <Pill tone={a.verificationState === 'Verified' ? 'ok' : 'mute'}>
                          {verificationLabel(t, a.verificationState)}
                        </Pill>
                        <Pill tone={a.clinicIsActive ? 'ok' : 'mute'}>
                          {a.clinicIsActive ? t.cust_activeClinic : t.cust_inactiveClinic}
                        </Pill>
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
              {/* Desktop: dense table with sticky header. */}
              <div tabIndex={0} className="table-scroll hidden md:block">
                <table className="w-full text-sm">
                  <thead>
                    <tr>
                      <th scope="col" className={TH}>{t.cust_account}</th>
                      <th scope="col" className={`${TH} hidden lg:table-cell`}>{t.cust_owner}</th>
                      <th scope="col" className={TH}>{t.cust_status}</th>
                      <th scope="col" className={`${TH} hidden sm:table-cell`}>{t.cust_verification}</th>
                      <th scope="col" className={`${TH} hidden xl:table-cell`}>{t.cust_clinicStatus}</th>
                      <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.cust_openClinic}</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.data.items.map((a) => (
                      <tr key={a.accountId} className={ROW}>
                        <td className={TD}>
                          <Link
                            to={`/org/${orgId}/customer-accounts/${a.accountId}`}
                            className="group flex min-w-0 items-center gap-2.5"
                          >
                            <Avatar name={a.clinicName} size="md" tone={a.clinicIsActive ? 'accent' : 'mute'} />
                            <span className="min-w-0">
                              <span className="block truncate font-semibold group-hover:underline group-hover:underline-offset-4">{a.clinicName}</span>
                              <span className="tnum block truncate text-xs st-faint">
                                {a.customerCode ?? '—'} · {typeLabel(t, a.accountType)}
                              </span>
                            </span>
                          </Link>
                        </td>
                        <td className={`${TD} hidden lg:table-cell`}>
                          {a.ownerMembershipId ? (
                            <span title={a.ownerMembershipId} className="block max-w-[12rem] truncate st-mute">
                              {memberName(a.ownerMembershipId) ?? t.cust_ownerUnresolved}
                            </span>
                          ) : (
                            <span className="st-faint">{t.cust_unassigned}</span>
                          )}
                        </td>
                        <td className={TD}>
                          <Pill tone={statusTone(a.status)}>{statusLabel(t, a.status)}</Pill>
                        </td>
                        <td className={`${TD} hidden sm:table-cell`}>
                          <Pill tone={a.verificationState === 'Verified' ? 'ok' : 'mute'}>
                            {verificationLabel(t, a.verificationState)}
                          </Pill>
                        </td>
                        <td className={`${TD} hidden xl:table-cell`}>
                          <Pill tone={a.clinicIsActive ? 'ok' : 'mute'}>
                            {a.clinicIsActive ? t.cust_activeClinic : t.cust_inactiveClinic}
                          </Pill>
                        </td>
                        <td className={`${TD} text-end`}>
                          <Link
                            to={`/org/${orgId}/customer-accounts/${a.accountId}`}
                            aria-label={`${t.cust_account}: ${a.clinicName}`}
                            className="inline-flex min-h-[36px] min-w-[36px] items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
                          >
                            <ChevronRight aria-hidden className="h-4 w-4 rtl:rotate-180" />
                          </Link>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager
                page={page}
                pages={pages}
                size={size}
                prevLabel={t.prevPage}
                nextLabel={t.nextPage}
                sizeLabel={t.pageSize}
                onPrev={() => setPage((p) => Math.max(1, p - 1))}
                onNext={() => setPage((p) => p + 1)}
                onSizeChange={(next) => { setSize(next); setPage(1); }}
              />
            </>
          )}
        </Section>
        <p className="text-sm">
          <Link to={`/org/${orgId}/clinics`} className="underline">{t.clinics}</Link>
        </p>
      </div>
    </Page>
  );
}

export function CustomerAccountDetailPage() {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const { orgId, accountId } = useParams();
  const detail = useApi<AccountDetail>(`/customer-accounts/${accountId}`);
  const members = useApi<MemberRow[]>(`/orgs/${orgId}/members?status=Active`);
  const mutation = useMutation();
  const [code, setCode] = useState('');
  const [type, setType] = useState('Clinic');
  const [ownerId, setOwnerId] = useState('');
  const [ownerReason, setOwnerReason] = useState('');
  const [verificationNote, setVerificationNote] = useState('');
  const [reason, setReason] = useState('');
  const [localError, setLocalError] = useState<string | null>(null);

  useEffect(() => {
    if (!detail.data) return;
    setCode(detail.data.customerCode ?? '');
    setType(detail.data.accountType);
    setOwnerId(detail.data.ownerMembershipId ?? '');
  }, [detail.data]);

  async function act(action: () => Promise<unknown>) {
    setLocalError(null);
    await mutation.run(action, detail.refresh);
  }

  function transition(target: string, needsReason: boolean) {
    if (needsReason && reason.trim().length < 3) {
      setLocalError(t.reasonTooShort);
      return;
    }
    void act(() => api(`/customer-accounts/${accountId}/lifecycle`, {
      method: 'POST',
      body: JSON.stringify({ toStatus: target, reason: reason.trim() || null }),
    }));
  }

  if (detail.loading && !detail.data) {
    return <Page title={t.cust_account} eyebrow={t.cust_accountsEyebrow}><Skeleton lines={5} /></Page>;
  }
  if (detail.error || !detail.data) {
    return <Page title={t.cust_account} eyebrow={t.cust_accountsEyebrow}>
      <ErrorBox error={detail.error} onRetry={detail.refresh} />
    </Page>;
  }
  const a = detail.data;
  const ownerName = members.data?.find((m) => m.membershipId === a.ownerMembershipId)?.userName;
  const ownerInvalid = ownerReason.trim().length > 0 && ownerReason.trim().length < 3;
  const verificationInvalid = verificationNote.trim().length > 0 && verificationNote.trim().length < 3;
  const reasonInvalid = reason.trim().length > 0 && reason.trim().length < 3;

  const eventDot = (eventType: string) => {
    const k = eventType.toLowerCase();
    if (k.includes('activat') || k.includes('verif')) return 'bg-[var(--ok)]';
    if (k.includes('clos') || k.includes('restrict')) return 'bg-[var(--err)]';
    if (k.includes('dormant') || k.includes('onboard')) return 'bg-[var(--warn)]';
    return 'bg-[var(--accent)]';
  };

  return (
    <div className="mx-auto w-full max-w-6xl p-4 sm:p-6 lg:p-8">
      <Breadcrumb className="mb-3">
        <BreadcrumbList>
          <BreadcrumbItem>
            <BreadcrumbLink asChild>
              <Link to={`/org/${orgId}/customer-accounts`}>{t.cust_accounts}</Link>
            </BreadcrumbLink>
          </BreadcrumbItem>
          <BreadcrumbSeparator />
          <BreadcrumbItem>
            <BreadcrumbPage>{a.clinicName}</BreadcrumbPage>
          </BreadcrumbItem>
        </BreadcrumbList>
      </Breadcrumb>

      <header className="relative mb-5 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
        <span
          aria-hidden
          className="absolute inset-x-0 top-0 h-1 bg-gradient-to-r from-[var(--accent)] via-[var(--accent-2)] to-transparent"
        />
        <div className="flex flex-col gap-5 p-5 sm:p-6 lg:flex-row lg:items-start lg:justify-between">
          <div className="flex min-w-0 items-start gap-4">
            <span
              aria-hidden
              className="grid h-14 w-14 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--accent-soft)] font-display text-lg font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]"
            >
              {avatarInitials(a.clinicName) || '—'}
            </span>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1.5">
                <h1 className="font-display text-xl font-bold tracking-tight sm:text-2xl">{a.clinicName}</h1>
                <Pill tone={statusTone(a.status)}>{statusLabel(t, a.status)}</Pill>
                <Pill tone={a.verificationState === 'Verified' ? 'ok' : 'mute'}>
                  {verificationLabel(t, a.verificationState)}
                </Pill>
                <Pill tone={a.clinicIsActive ? 'ok' : 'mute'}>
                  {a.clinicIsActive ? t.cust_activeClinic : t.cust_inactiveClinic}
                </Pill>
              </div>
              <p className="tnum mt-1.5 break-all text-xs st-mute" title={a.accountId}>
                <span dir="ltr">{a.customerCode ?? '—'}</span> · {typeLabel(t, a.accountType)}
              </p>
              <div className="mt-3 flex flex-wrap gap-2">
                <Metric
                  icon={UserRound}
                  value={ownerName ?? t.cust_unassigned}
                  label={t.cust_owner}
                />
                <Metric icon={Building2} value={typeLabel(t, a.accountType)} label={t.cust_accountType} />
                <Metric icon={CalendarDays} value={formatDate(a.createdAtUtc, lang)} label={t.cust_createdAt} />
                {a.activatedAtUtc ? (
                  <Metric icon={ShieldCheck} value={formatDate(a.activatedAtUtc, lang)} label={t.cust_activatedAt} />
                ) : null}
              </div>
            </div>
          </div>
          <div className="flex shrink-0 flex-wrap items-center gap-2">
            <Button asChild>
              <Link to={`/org/${orgId}/clinics/${a.clinicId}`}>{t.cust_openClinic}</Link>
            </Button>
          </div>
        </div>
      </header>

      <div className="flex flex-col gap-4">
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        {localError ? (
          <p role="alert" className="form-feedback rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm" data-kind="error">
            {localError}
          </p>
        ) : null}

        <Section title={t.cust_account} hint={t.cust_accountHint}>
          <dl className="grid gap-px overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--border)] sm:grid-cols-2">
            <Fact label={t.cust_owner}>
              {ownerName ? (
                <span className="block truncate" title={a.ownerMembershipId ?? undefined}>{ownerName}</span>
              ) : a.ownerMembershipId ? (
                <span className="block truncate" title={a.ownerMembershipId ?? undefined}>{t.cust_ownerUnresolved}</span>
              ) : (
                <span className="st-faint">{t.cust_unassigned}</span>
              )}
            </Fact>
            <Fact label={t.cust_accountType}>{typeLabel(t, a.accountType)}</Fact>
            <Fact label={t.cust_createdAt}><span className="tnum">{formatDateTime(a.createdAtUtc, lang)}</span></Fact>
            <Fact label={t.cust_updatedAt}><span className="tnum">{formatDateTime(a.updatedAtUtc, lang)}</span></Fact>
            <Fact label={t.cust_activatedAt}>
              <span className="tnum">{a.activatedAtUtc ? formatDateTime(a.activatedAtUtc, lang) : '—'}</span>
            </Fact>
            <Fact label={t.cust_customerCode}>
              <span dir="ltr" className="tnum">{a.customerCode ?? '—'}</span>
            </Fact>
          </dl>
        </Section>

        <Section title={t.cust_editCode} hint={t.cust_editCodeHint}>
          <form className={`${PANEL} grid gap-2.5 sm:grid-cols-2`} onSubmit={(e) => {
            e.preventDefault();
            void act(() => api(`/customer-accounts/${a.accountId}`, {
              method: 'PUT', body: JSON.stringify({ customerCode: code.trim() || null, accountType: type }),
            }));
          }}>
            <Field label={t.cust_customerCode}>
              <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={40} dir="ltr" className="tnum" disabled={mutation.busy} />
            </Field>
            <Field label={t.cust_accountType}>
              <Select value={type} onChange={(e) => setType(e.target.value)} disabled={mutation.busy}>
                <option value="Clinic">{t.cust_typeClinic}</option>
                <option value="ClinicGroup">{t.cust_typeClinicGroup}</option>
              </Select>
            </Field>
            <div className="sm:col-span-2">
              <Button type="submit" disabled={mutation.busy}>{t.cust_save}</Button>
            </div>
          </form>
        </Section>

        <Section title={t.cust_assignOwner} hint={t.cust_assignOwnerHint}>
          <form className={`${PANEL} grid gap-2.5 sm:grid-cols-2`} onSubmit={(e) => {
            e.preventDefault();
            if (!ownerId.trim() || ownerReason.trim().length < 3) {
              setLocalError(t.reasonTooShort);
              return;
            }
            void act(() => api(`/customer-accounts/${a.accountId}/owner`, {
              method: 'POST',
              body: JSON.stringify({ ownerMembershipId: ownerId.trim(), reason: ownerReason.trim() }),
            }));
          }}>
            <Field label={t.cust_ownerMembership}>
              {members.loading && !members.data ? <Skeleton lines={1} /> : members.data ? (
                <Select value={ownerId} onChange={(e) => setOwnerId(e.target.value)} disabled={mutation.busy}>
                  <option value="">{t.cust_unassigned}</option>
                  {members.data.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
                </Select>
              ) : (
                <>
                  <TextInput value={ownerId} onChange={(e) => setOwnerId(e.target.value)} dir="ltr" className="tnum" maxLength={64} disabled={mutation.busy} />
                  <p className="mt-1 text-xs st-mute">{t.cust_memberDirectoryUnavailable}</p>
                  {members.error ? (
                    <Button type="button" variant="link" size="sm" className="mt-1" onClick={() => members.refresh()}>{t.retry}</Button>
                  ) : null}
                </>
              )}
            </Field>
            <Field label={t.cust_ownerReason}>
              <TextInput
                value={ownerReason}
                onChange={(e) => setOwnerReason(e.target.value)}
                maxLength={500}
                required
                minLength={3}
                disabled={mutation.busy}
                aria-invalid={ownerInvalid || undefined}
                aria-describedby="owner-reason-hint"
                className={ownerInvalid ? INVALID_INPUT : undefined}
              />
              <span id="owner-reason-hint" className="form-feedback mt-1 block text-xs" data-kind={ownerInvalid ? 'error' : 'hint'}>
                {t.reasonTooShort}
              </span>
            </Field>
            <div className="sm:col-span-2">
              <Button type="submit" disabled={mutation.busy}>{t.cust_assign}</Button>
            </div>
          </form>
        </Section>

        <Section title={t.cust_verify} hint={t.cust_verifyHint}>
          <form className={`${PANEL} grid gap-2.5 sm:grid-cols-2`} onSubmit={(e) => {
            e.preventDefault();
            if (verificationNote.trim().length < 3) { setLocalError(t.reasonTooShort); return; }
            void act(() => api(`/customer-accounts/${a.accountId}/verification`, {
              method: 'POST', body: JSON.stringify({ state: 'Verified', note: verificationNote.trim() }),
            }));
          }}>
            <Field label={t.cust_verificationNote}>
              <TextInput
                value={verificationNote}
                onChange={(e) => setVerificationNote(e.target.value)}
                maxLength={500}
                required
                minLength={3}
                disabled={mutation.busy}
                aria-invalid={verificationInvalid || undefined}
                aria-describedby="verification-hint"
                className={verificationInvalid ? INVALID_INPUT : undefined}
              />
              <span id="verification-hint" className="form-feedback mt-1 block text-xs" data-kind={verificationInvalid ? 'error' : 'hint'}>
                {t.reasonTooShort}
              </span>
            </Field>
            <div className="flex flex-wrap items-end gap-1.5 sm:col-span-2">
              <Button type="submit" disabled={mutation.busy}>{t.cust_markVerified}</Button>
              <Button type="button" variant="outline" disabled={mutation.busy}
                onClick={() => {
                  if (verificationNote.trim().length < 3) { setLocalError(t.reasonTooShort); return; }
                  void act(() => api(`/customer-accounts/${a.accountId}/verification`, {
                    method: 'POST', body: JSON.stringify({ state: 'Unverified', note: verificationNote.trim() }),
                  }));
                }}>{t.cust_resetVerification}</Button>
            </div>
          </form>
        </Section>

        <Section title={t.cust_lifecycle} hint={t.cust_lifecycleHint}>
          <div className={PANEL}>
            <Field label={t.cust_reason}>
              <TextInput
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                maxLength={1000}
                minLength={3}
                disabled={mutation.busy}
                aria-invalid={reasonInvalid || undefined}
                aria-describedby="lifecycle-reason-hint"
                className={reasonInvalid ? INVALID_INPUT : undefined}
              />
              <span id="lifecycle-reason-hint" className="form-feedback mt-1 block text-xs" data-kind={reasonInvalid ? 'error' : 'hint'}>
                {t.reasonTooShort}
              </span>
            </Field>
            <div className="mt-3 flex flex-wrap gap-1.5">
              {a.status === 'Onboarding' ? (
                <Button type="button" variant="outline" disabled={mutation.busy} onClick={() => transition('PendingVerification', false)}>{t.cust_submitVerification}</Button>
              ) : null}
              {a.status === 'PendingVerification' ? (
                <>
                  <Button type="button" disabled={mutation.busy} onClick={() => transition('Active', false)}>{t.cust_activate}</Button>
                  <Button type="button" variant="outline" disabled={mutation.busy} onClick={() => transition('Onboarding', true)}>{t.cust_statusOnboarding}</Button>
                </>
              ) : null}
              {a.status === 'Active' ? (
                <>
                  <Button type="button" variant="outline" disabled={mutation.busy} onClick={() => transition('Restricted', true)}>{t.cust_restrict}</Button>
                  <Button type="button" variant="outline" disabled={mutation.busy} onClick={() => transition('Dormant', true)}>{t.cust_dormant}</Button>
                </>
              ) : null}
              {a.status === 'Restricted' || a.status === 'Dormant' || a.status === 'Closed' ? (
                <Button type="button" disabled={mutation.busy} onClick={() => transition('Active', true)}>{t.cust_activate}</Button>
              ) : null}
              {a.status !== 'Closed' ? (
                <Button type="button" variant="destructive" disabled={mutation.busy} onClick={() => transition('Closed', true)}>{t.cust_close}</Button>
              ) : null}
              {a.status === 'Closed' ? (
                <Button type="button" variant="outline" disabled={mutation.busy} onClick={() => transition('Active', true)}>{t.cust_reopen}</Button>
              ) : null}
            </div>
          </div>
        </Section>

        <Section title={t.cust_duplicates} hint={a.duplicates.length ? formatCount(a.duplicates.length, lang) : undefined}>
          {a.duplicates.length === 0 ? <p className="text-sm st-mute">{t.cust_noDuplicates}</p> : (
            <ul className="flex flex-col gap-2">
              {a.duplicates.map((d) => (
                <li key={d.accountId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
                  <Link
                    to={`/org/${orgId}/customer-accounts/${d.accountId}`}
                    className="group flex min-w-0 items-center gap-2.5"
                  >
                    <Avatar name={d.clinicName} size="md" />
                    <span className="truncate font-semibold group-hover:underline group-hover:underline-offset-4">{d.clinicName}</span>
                    <ChevronRight aria-hidden className="h-4 w-4 shrink-0 st-faint rtl:rotate-180" />
                  </Link>
                  <span className="text-xs st-faint">{t.cust_duplicateReasons}: {duplicateReasons(t, d.reasons)}</span>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.cust_history} hint={a.history.length ? formatCount(a.history.length, lang) : undefined}>
          {a.history.length === 0 ? <p className="text-sm st-mute">{t.cust_noHistory}</p> : (
            <ol className="relative flex flex-col gap-4 ps-6 before:absolute before:inset-y-2 before:start-[0.4375rem] before:w-px before:bg-[var(--border)]">
              {a.history.map((h) => (
                <li key={h.eventId} className="relative min-w-0">
                  <span
                    aria-hidden
                    className={`absolute -start-6 top-1 h-3.5 w-3.5 rounded-full border-2 border-[var(--surface)] ${eventDot(h.eventType)}`}
                  />
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                    <span className="text-sm font-semibold">{eventLabel(t, h.eventType)}</span>
                    {h.fromValue || h.toValue ? (
                      <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-xs st-mute">
                        <span>{historyValueLabel(t, h.eventType, h.fromValue, (id) => members.data?.find((m) => m.membershipId === id)?.userName)}</span>
                        <FwdArrow />
                        <span>{historyValueLabel(t, h.eventType, h.toValue, (id) => members.data?.find((m) => m.membershipId === id)?.userName)}</span>
                      </span>
                    ) : null}
                  </div>
                  <p className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs st-faint">
                    <span className="tnum">{formatDateTime(h.createdAtUtc, lang)}</span>
                    {h.note ? (
                      <>
                        <span aria-hidden>·</span>
                        <span className="min-w-0">{h.note}</span>
                      </>
                    ) : null}
                  </p>
                </li>
              ))}
            </ol>
          )}
        </Section>
      </div>
    </div>
  );
}
