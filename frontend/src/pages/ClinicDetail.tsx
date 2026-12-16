// Clinic detail: edit, deactivate/reactivate (reason required), dentist roster + add,
// clinic price overrides + effective-price basis. One workspace, all real API calls.

import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { Check, FolderKanban, Mail, MapPin, Minus, Phone, Star, Users, Wallet } from 'lucide-react';
import { ApiError, api } from '../api/client';
import { tmLabel, useLang } from '../i18n/lang';
import { formatCount, formatDate, formatDateOnly, formatDateTime, formatMoney } from '../i18n/format';
import type { Dict } from '../i18n/strings';
import { useDisplayPrefs } from '../theme/display';
import { ConfirmDialog, Dialog, Empty, ErrorBox, Field, FwdArrow, Page, Pill, ReasonDialog, Section, Select, Skeleton, StatusText, SecondaryButton, TextInput, useMutation } from '../components/ui';
import { Button } from '@/components/ui/button';
import {
  Breadcrumb, BreadcrumbItem, BreadcrumbLink, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator,
} from '@/components/ui/breadcrumb';
import { useApi } from '../components/useApi';
import { Avatar, avatarInitials } from '../components/ui/avatar';
import { FavoriteButton } from '../components/FavoriteButton';
import { isFavorite, toggleFavorite } from '../components/navMeta';
import { downloadCsvFile } from '../utils/csv';

interface ClinicDetail {
  clinicId: string;
  name: string;
  contactName?: string | null;
  email?: string | null;
  phone?: string | null;
  address?: string | null;
  preferences?: string | null;
  contactConsent: boolean;
  preferredChannel?: string | null;
  isActive: boolean;
  dentistCount: number;
  /* Base64 concurrency token read back on every load; echoed as
     expectedRowVersion so a stale editor is rejected instead of overwriting. */
  rowVersion?: string | null;
}

interface Dentist {
  dentistId: string;
  fullName: string;
  email?: string | null;
  specialty?: string | null;
  isActive: boolean;
}

interface Override {
  clinicId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  unitPrice: number;
  note?: string | null;
}

interface CatalogItem {
  itemId: string;
  code: string;
  name: string;
  isActive: boolean;
}

// Shared table chrome for roster/statement surfaces: one quiet rhythm, one
// sticky header behaviour (`.table-scroll` owns the sticky background).
const TH = 'px-3 py-2.5 text-start text-[0.6875rem] font-bold';
const TD = 'px-3 py-2.5 align-middle';
const ROW = 'border-b border-[var(--border)] transition-colors last:border-0 hover:bg-[var(--surface-tint)]';
// Inline validation chrome shared by the edit forms: the field keeps its
// native constraint bubble and gains a visible error ring when the value is
// present but out of range.
const INVALID_INPUT = 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!';

/** Base64 RowVersion the record read carried, or null when the server did not
 * expose one (the save then keeps last-write-wins; never an invented value). */
function rowToken(record: { rowVersion?: string | null } | null | undefined): string | null {
  return typeof record?.rowVersion === 'string' && record.rowVersion.length > 0
    ? record.rowVersion
    : null;
}

function isConflictError(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 409;
}

/** Calm 409 resolution: reload the clinic record (the open editor keeps every
 * entry) or dismiss and keep editing. No automatic retry. */
function ConflictDialog({
  busy,
  onReload,
  onStay,
}: {
  busy: boolean;
  onReload: () => void;
  onStay: () => void;
}) {
  const { t } = useLang();
  const bodyId = useId();
  return (
    <Dialog title={t.rvNewerVersion} onClose={onStay} describedBy={bodyId}>
      <p id={bodyId} className="text-sm st-mute">{t.errConflict}</p>
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton type="button" onClick={onStay} disabled={busy}>
          {t.dismiss}
        </SecondaryButton>
        <Button type="button" onClick={onReload} disabled={busy}>
          {t.refresh}
        </Button>
      </div>
    </Dialog>
  );
}

/** Compact CRM metric chip used in the record header. Value first, quiet
 * caption underneath so the eye scans the number before the label. */
function Metric({
  icon: Icon,
  value,
  label,
}: {
  icon: typeof Users;
  value: string | number;
  label: string;
}) {
  return (
    <div className="flex min-h-[44px] min-w-[7.5rem] items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
      <Icon aria-hidden className="h-4 w-4 shrink-0 text-[var(--accent-ink)] dark:text-[var(--accent)]" />
      <span className="flex min-w-0 flex-col leading-tight">
        <span className="tnum truncate text-sm font-bold">{value}</span>
        <span className="truncate text-[0.6875rem] st-faint">{label}</span>
      </span>
    </div>
  );
}

export function ClinicDetailBody() {
  const { t, lang } = useLang();
  const { orgId, clinicId } = useParams();
  const detail = useApi<ClinicDetail>(`/clinics/${clinicId}`);
  const dentists = useApi<Dentist[]>(`/clinics/${clinicId}/dentists?includeInactive=true`);
  const overrides = useApi<Override[]>(`/clinics/${clinicId}/price-overrides`);
  const items = useApi<{ items: CatalogItem[]; total: number }>(
    `/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`,
  );
  // Hoisted so the record header can surface live case/balance metrics without
  // issuing a second request; the intelligence card renders the same result.
  const intel = useApi<ClinicIntelligence>(`/clinics/${clinicId}/intelligence`);

  // Optimistic concurrency: the token the latest clinic read carried. Every
  // successful read replaces it; a failed read leaves the previous one. The
  // editor reads it at save time through a getter.
  const clinicToken = useRef<string | null>(null);
  useEffect(() => {
    if (detail.data) clinicToken.current = rowToken(detail.data);
  }, [detail.data]);
  const { error, busy, run } = useMutation();
  // MP02 favorite record: controlled star reflecting persisted state.
  const [favActive, setFavActive] = useState(
    () => !!orgId && !!clinicId && isFavorite(orgId, 'clinic', clinicId),
  );
  const [showDeactivate, setShowDeactivate] = useState(false);
  const [deactivateReason, setDeactivateReason] = useState('');
  const [showReactivate, setShowReactivate] = useState(false);
  const [dentistName, setDentistName] = useState('');
  const [dentistEmail, setDentistEmail] = useState('');
  const [overrideItem, setOverrideItem] = useState('');
  const [overridePrice, setOverridePrice] = useState('');
  // Bumped on every mutation so the onboarding checklist (independent fetch)
  // reflects dentist adds, clinic saves, and activation toggles.
  const [onbSignal, setOnbSignal] = useState(0);
  // Header/details Edit asks the onboarding card to open its inline editor
  // while scrolling it into view — one action, no duplicate form state here.
  const [editRequest, setEditRequest] = useState(0);

  function refreshAll() {
    detail.refresh();
    dentists.refresh();
    overrides.refresh();
    intel.refresh();
    setOnbSignal((n) => n + 1);
  }

  /** "Reload latest" after a clinic-save conflict: read the record once so the
   * stored token is current, then refresh the view. The inline editor keeps the
   * user's entries; only the token and displayed values move. Returns false
   * when the read failed (the notice stays open with the old token). */
  async function reloadClinicRecord(): Promise<boolean> {
    try {
      const fresh = await api<ClinicDetail>(`/clinics/${clinicId}`);
      clinicToken.current = rowToken(fresh);
      return true;
    } catch {
      return false;
    } finally {
      refreshAll();
    }
  }

  function refreshDentists() {
    dentists.refresh();
    setOnbSignal((n) => n + 1);
  }

  async function addDentist(event: FormEvent) {
    event.preventDefault();
    const fullName = dentistName.trim();
    const email = dentistEmail.trim();
    if (fullName.length < 2) return;
    if (email !== '' && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) return;
    await run(
      () =>
        api(`/clinics/${clinicId}/dentists`, {
          method: 'POST',
          body: JSON.stringify({ fullName, email: email || null, phone: null, specialty: null }),
        }).then(() => { setDentistName(''); setDentistEmail(''); }),
      refreshDentists,
    );
  }

  async function setOverride(event: FormEvent) {
    event.preventDefault();
    const priceNum = Number(overridePrice);
    if (!overrideItem || overridePrice.trim() === '' || !Number.isFinite(priceNum) || priceNum <= 0) return;
    await run(
      () =>
        api(`/clinics/${clinicId}/price-overrides`, {
          method: 'POST',
          body: JSON.stringify({ itemId: overrideItem, unitPrice: priceNum, note: null }),
        }).then(() => {
          setOverrideItem('');
          setOverridePrice('');
        }),
      overrides.refresh,
    );
  }

  // Keep the record (and any open inline editor with the user's entries)
  // mounted while a refresh is in flight: only the first load shows a
  // skeleton, and only a load without data replaces the page with an error.
  if (detail.loading && !detail.data)
    return (
      <Page title={t.clinic} eyebrow={t.navGroupCases}>
        <Skeleton lines={5} />
      </Page>
    );
  if (!detail.data)
    return (
      <Page title={t.clinic} eyebrow={t.navGroupCases}>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </Page>
    );
  const c = detail.data;
  const financial = intel.data?.financial?.[0];
  const feedbackScore = intel.data?.feedback.averageScore;
  const overrideInvalid = overridePrice.trim() !== '' && !(Number(overridePrice) > 0);

  function openEdit() {
    const reduce = typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    document.getElementById('clinic-onboarding')?.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
    setEditRequest((n) => n + 1);
  }

  return (
    <div className="mx-auto w-full max-w-6xl p-4 sm:p-6 lg:p-8">
      <Breadcrumb className="mb-3">
        <BreadcrumbList>
          <BreadcrumbItem>
            <BreadcrumbLink asChild>
              <Link to={`/org/${orgId}/clinics`}>{t.clinics}</Link>
            </BreadcrumbLink>
          </BreadcrumbItem>
          <BreadcrumbSeparator />
          <BreadcrumbItem>
            <BreadcrumbPage>{c.name}</BreadcrumbPage>
          </BreadcrumbItem>
        </BreadcrumbList>
      </Breadcrumb>

      {detail.error ? (
        <div className="mb-3">
          <ErrorBox error={detail.error} onRetry={detail.refresh} />
        </div>
      ) : null}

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
              {avatarInitials(c.name) || '—'}
            </span>
            <div className="min-w-0">
              <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1.5">
                <h1 className="font-display text-xl font-bold tracking-tight sm:text-2xl">{c.name}</h1>
                <Pill tone={c.isActive ? 'ok' : 'mute'}>{c.isActive ? t.connected : t.retired}</Pill>
              </div>
              <div className="mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-1 text-xs st-mute">
                {c.email ? (
                  <span dir="ltr" className="tnum inline-flex items-center gap-1.5">
                    <Mail aria-hidden className="h-3.5 w-3.5" />{c.email}
                  </span>
                ) : null}
                {c.phone ? (
                  <span dir="ltr" className="tnum inline-flex items-center gap-1.5">
                    <Phone aria-hidden className="h-3.5 w-3.5" />{c.phone}
                  </span>
                ) : null}
                {c.contactName ? <span className="inline-flex items-center gap-1.5">{c.contactName}</span> : null}
                {c.address ? (
                  <span className="inline-flex min-w-0 items-center gap-1.5">
                    <MapPin aria-hidden className="h-3.5 w-3.5 shrink-0" />
                    <span className="truncate">{c.address}</span>
                  </span>
                ) : null}
              </div>
              <div className="mt-3 flex flex-wrap gap-2">
                <Metric icon={Users} value={formatCount(c.dentistCount, lang)} label={t.dentists} />
                {intel.data ? <Metric icon={FolderKanban} value={formatCount(intel.data.cases.open, lang)} label={t.openCases} /> : null}
                {financial ? (
                  <Metric
                    icon={Wallet}
                    value={formatMoney(financial.outstanding, financial.currency, lang)}
                    label={t.outstandingTotal}
                  />
                ) : null}
                {feedbackScore != null ? (
                  <Metric icon={Star} value={feedbackScore.toFixed(1)} label={t.feedback} />
                ) : null}
                {c.preferredChannel ? (
                  <Metric icon={Phone} value={c.preferredChannel} label={t.preferredChannel} />
                ) : null}
              </div>
            </div>
          </div>
          <div className="flex shrink-0 flex-wrap items-center gap-2">
            <FavoriteButton
              active={favActive}
              onToggle={() => {
                if (!orgId || !clinicId) return;
                setFavActive(toggleFavorite(orgId, 'clinic', clinicId, c.name));
              }}
              addLabel={t.addFavorite}
              removeLabel={t.removeFavorite}
            />
            {c.isActive ? (
              <>
                <Button onClick={openEdit}>{t.edit}</Button>
                <Button
                  variant="outline"
                  disabled={busy}
                  onClick={() => {
                    setDeactivateReason('');
                    setShowDeactivate(true);
                  }}
                >
                  {t.deactivate}
                </Button>
              </>
            ) : (
              <>
                <Button variant="secondary" onClick={openEdit}>{t.edit}</Button>
                <Button disabled={busy} onClick={() => setShowReactivate(true)}>{t.reactivate}</Button>
              </>
            )}
          </div>
        </div>
      </header>

      <div className="flex flex-col gap-4">
        {error ? <ErrorBox error={error} /> : null}
        {showDeactivate ? (
          <ReasonDialog
            title={t.deactivate}
            reasonLabel={t.reason}
            tooShortLabel={t.reasonTooShort}
            reason={deactivateReason}
            onReasonChange={setDeactivateReason}
            confirmLabel={t.deactivate}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(
                () => api(`/clinics/${clinicId}/deactivate`, { method: 'PATCH', body: JSON.stringify({ reason: deactivateReason.trim() }) }),
                refreshAll,
              ).then((ok) => {
                if (ok) setShowDeactivate(false);
              })
            }
            onCancel={() => setShowDeactivate(false)}
          />
        ) : null}
        {showReactivate ? (
          <ConfirmDialog
            title={t.reactivate}
            body={<span>{c.name}</span>}
            confirmLabel={t.reactivate}
            cancelLabel={t.cancel}
            danger={false}
            busy={busy}
            onConfirm={() =>
              void run(() => api(`/clinics/${clinicId}/reactivate`, { method: 'PATCH' }), refreshAll).then((ok) => {
                if (ok) setShowReactivate(false);
              })
            }
            onCancel={() => setShowReactivate(false)}
          />
        ) : null}
        <Section title={t.details} hint={t.clinicDetailsHint} anchor="clinic-details" action={
          <SecondaryButton type="button" onClick={openEdit}>{t.edit}</SecondaryButton>
        }>
          <dl className="grid gap-px overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--border)] sm:grid-cols-2">
            <div className="min-w-0 bg-[var(--surface)] p-3">
              <dt className="eyebrow">{t.contactName}</dt>
              <dd className="mt-0.5 truncate text-sm font-medium">{c.contactName ?? '—'}</dd>
            </div>
            <div className="min-w-0 bg-[var(--surface)] p-3">
              <dt className="eyebrow">{t.preferredChannel}</dt>
              <dd className="mt-0.5 truncate text-sm font-medium">{c.preferredChannel ?? '—'}</dd>
            </div>
            <div className="min-w-0 bg-[var(--surface)] p-3 sm:col-span-2">
              <dt className="eyebrow">{t.address}</dt>
              <dd className="mt-0.5 text-sm font-medium">{c.address ?? '—'}</dd>
            </div>
            <div className="min-w-0 bg-[var(--surface)] p-3 sm:col-span-2">
              <dt className="eyebrow">{t.preferences}</dt>
              <dd className="mt-0.5 text-sm font-medium">{c.preferences ?? '—'}</dd>
            </div>
          </dl>
        </Section>

        <Section title={t.dentists} hint={t.newDentist}>
          <form onSubmit={addDentist} className="grid gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
            <div className="min-w-0">
              <Field label={t.fullName}>
                <TextInput value={dentistName} onChange={(e) => setDentistName(e.target.value)} required minLength={2} maxLength={200} disabled={busy || !c.isActive} />
              </Field>
            </div>
            <div className="min-w-0">
              <Field label={t.email}>
                <TextInput type="email" value={dentistEmail} onChange={(e) => setDentistEmail(e.target.value)} maxLength={200} disabled={busy || !c.isActive} />
              </Field>
            </div>
            <Button type="submit" disabled={busy || !c.isActive || dentistName.trim().length < 2}>
              {t.create}
            </Button>
          </form>
          <p className="mt-2 mb-3 text-xs st-faint">{t.portalInviteHint}</p>
          {dentists.loading ? (
            <Skeleton lines={2} />
          ) : dentists.error ? (
            <ErrorBox error={dentists.error} onRetry={dentists.refresh} />
          ) : !dentists.data || dentists.data.length === 0 ? (
            <Empty>{t.noDentists}</Empty>
          ) : (
            <>
            <ul className="flex flex-col gap-2 md:hidden">
              {dentists.data.map((d) => (
                <li key={d.dentistId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                  <p className="flex min-w-0 items-center gap-2.5">
                    <Avatar name={d.fullName} size="md" tone={d.isActive ? 'accent' : 'mute'} />
                    <span className="min-w-0">
                      <span className="block truncate font-semibold">{d.fullName}</span>
                      {d.specialty ? <span className="block truncate text-xs st-faint">{d.specialty}</span> : null}
                    </span>
                    <span className="ms-auto"><Pill tone={d.isActive ? 'ok' : 'mute'}>{d.isActive ? t.connected : t.retired}</Pill></span>
                  </p>
                  {d.email ? <p dir="ltr" className="tnum mt-2 block max-w-full truncate text-xs st-mute">{d.email}</p> : null}
                  {d.email ? (
                    <a
                      href={`mailto:${d.email}`}
                      aria-label={`${t.email}: ${d.fullName}`}
                      title={t.email}
                      className="mt-2 inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
                    >
                      <Mail aria-hidden className="h-4 w-4" />
                    </a>
                  ) : null}
                </li>
              ))}
            </ul>
            <div className="table-scroll hidden md:block" role="region" tabIndex={0} aria-label={t.fullName}>
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={TH}>{t.fullName}</th>
                    <th scope="col" className={`${TH} hidden sm:table-cell`}>{t.email}</th>
                    <th scope="col" className={TH}>{t.status}</th>
                    <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.quickActions}</span></th>
                  </tr>
                </thead>
                <tbody>
                  {dentists.data.map((d) => (
                    <tr key={d.dentistId} className={ROW}>
                      <td className={TD}>
                        <span className="flex min-w-0 items-center gap-2.5">
                          <Avatar name={d.fullName} size="md" tone={d.isActive ? 'accent' : 'mute'} />
                          <span className="min-w-0">
                            <span className="block truncate font-semibold">{d.fullName}</span>
                            {d.specialty ? <span className="block truncate text-xs st-faint">{d.specialty}</span> : null}
                          </span>
                        </span>
                      </td>
                      <td className={`${TD} hidden sm:table-cell`}>
                        {d.email ? (
                          <span dir="ltr" className="tnum block max-w-[16rem] truncate st-mute">{d.email}</span>
                        ) : (
                          <span className="st-faint">—</span>
                        )}
                      </td>
                      <td className={TD}>
                        <Pill tone={d.isActive ? 'ok' : 'mute'}>{d.isActive ? t.connected : t.retired}</Pill>
                      </td>
                      <td className={`${TD} text-end`}>
                        {d.email ? (
                          <a
                            href={`mailto:${d.email}`}
                            aria-label={`${t.email}: ${d.fullName}`}
                            title={t.email}
                            className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
                          >
                            <Mail aria-hidden className="h-4 w-4" />
                          </a>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            </>
          )}
        </Section>

        <Section title={t.overrides} hint={t.basis}>
          <form onSubmit={setOverride} className="mb-3 flex flex-wrap items-end gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <div className="min-w-0 flex-1 sm:max-w-sm">
              <Field label={t.catalogItem}>
                <Select
                  aria-label={t.catalogItem}
                  value={overrideItem}
                  onChange={(e) => setOverrideItem(e.target.value)}
                  required
                  disabled={busy || !c.isActive}
                >
                  <option value="">—</option>
                  {(items.data?.items ?? []).map((i) => (
                    <option key={i.itemId} value={i.itemId}>
                      {i.code} · {i.name}
                    </option>
                  ))}
                </Select>
              </Field>
            </div>
            <div className="w-32">
              <Field label={t.unitPrice}>
                <TextInput
                  value={overridePrice}
                  onChange={(e) => setOverridePrice(e.target.value)}
                  inputMode="decimal"
                  required
                  disabled={busy || !c.isActive}
                  aria-invalid={overrideInvalid || undefined}
                  className={overrideInvalid ? INVALID_INPUT : undefined}
                />
              </Field>
            </div>
            <Button type="submit" disabled={busy || !overrideItem || !c.isActive || overridePrice.trim() === '' || !(Number(overridePrice) > 0)}>
              {t.setOverride}
            </Button>
          </form>
          {items.error ? (
            <div className="mb-2">
              <ErrorBox error={items.error} onRetry={items.refresh} />
            </div>
          ) : null}
          {overrides.loading ? (
            <Skeleton lines={2} />
          ) : overrides.error ? (
            <ErrorBox error={overrides.error} onRetry={overrides.refresh} />
          ) : !overrides.data || overrides.data.length === 0 ? (
            <Empty>{t.noOverrides}</Empty>
          ) : (
            <>
            <ul className="flex flex-col gap-2 md:hidden">
              {overrides.data.map((o) => (
                <li key={o.itemId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                  <p className="flex min-w-0 items-baseline gap-2">
                    <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
                      {o.itemCode}
                    </span>
                    <span className="truncate font-medium">{o.itemName}</span>
                    <span className="tnum ms-auto text-end font-bold">{o.unitPrice}</span>
                  </p>
                  {o.note ? <p className="mt-0.5 truncate text-xs st-faint">{o.note}</p> : null}
                </li>
              ))}
            </ul>
            <div className="table-scroll hidden md:block" role="region" tabIndex={0} aria-label={t.overrides}>
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={TH}>{t.catalogItem}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.unitPrice}</th>
                  </tr>
                </thead>
                <tbody>
                  {overrides.data.map((o) => (
                    <tr key={o.itemId} className={ROW}>
                      <td className={TD}>
                        <span className="flex min-w-0 items-baseline gap-2">
                          <span className="tnum shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
                            {o.itemCode}
                          </span>
                          <span className="truncate font-medium">{o.itemName}</span>
                        </span>
                        {o.note ? <span className="mt-0.5 block truncate text-xs st-faint">{o.note}</span> : null}
                      </td>
                      <td className={`${TD} tnum text-end font-bold`}>{o.unitPrice}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            </>
          )}
        </Section>

        <IntelligenceSection orgId={orgId ?? ''} clinicId={clinicId ?? ''} intel={intel} />

        <ContactsSection clinicId={clinicId ?? ''} canEdit={c.isActive} />

        <NotesSection clinicId={clinicId ?? ''} />

        <TimelineSection clinicId={clinicId ?? ''} />

        <CommercialSection clinicId={clinicId ?? ''} />

        <OnboardingSection orgId={orgId ?? ''} clinicId={clinicId ?? ''} clinic={c} onSaved={refreshAll} signal={onbSignal} editRequest={editRequest} expectedRowVersion={() => clinicToken.current} reloadRecord={reloadClinicRecord} />

        <StatementSection orgId={orgId ?? ''} clinicId={clinicId ?? ''} />
      </div>
    </div>
  );
}

interface ClinicIntelligence {
  clinicId: string;
  clinicName: string;
  asOfUtc: string;
  cases: { total: number; open: number; completed: number; cancelledOrRejected: number; overdueOpen: number };
  deliveries?: { delivered: number; onTime: number; failed: number; returned: number; outForDelivery: number } | null;
  feedback: { count: number; averageScore?: number | null; unhappyCount: number };
  financial?: { currency: string; outstanding: number; overdue: number }[] | null;
  recentCases: { caseId: string; caseNumber: string; status: string; createdAtUtc: string }[];
  recentFeedback: { caseId: string; caseNumber: string; score: number; comment?: string | null; createdAtUtc: string }[];
  warnings: { key: string; count: number }[];
  tickets?: { ticketId: string; title: string; status: string; caseId: string; createdAtUtc: string }[] | null;
  truncated: boolean;
}

// Batch72 T2: unified recent-activity timeline. Merges the three timestamped
// intel sections (recent cases, feedback, open tickets) newest-first, capped
// at 8. Pure presentation over data the page already fetched — no new request.
function RecentActivity({ orgId, intel }: { orgId: string; intel: ClinicIntelligence }) {
  const { t, lang } = useLang();
  // Re-render dates when the display timezone changes (same pattern as Audit).
  useDisplayPrefs();
  const events = [
    ...intel.recentCases.map((c) => ({ at: c.createdAtUtc, caseId: c.caseId, label: c.caseNumber, sub: c.status })),
    ...intel.recentFeedback.map((f) => ({ at: f.createdAtUtc, caseId: f.caseId, label: `★${f.score} ${f.caseNumber}`, sub: f.comment ?? '' })),
    ...(intel.tickets ?? []).map((k) => ({ at: k.createdAtUtc, caseId: k.caseId, label: k.title, sub: k.status })),
  ].sort((a, b) => (a.at < b.at ? 1 : a.at > b.at ? -1 : 0)).slice(0, 8);
  if (events.length === 0) return null;
  return (
    <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] sm:col-span-2 xl:col-span-4">
      <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.recentActivity}</p>
      <ol className="relative flex flex-col gap-2.5 ps-5 before:absolute before:inset-y-2 before:start-[0.3125rem] before:w-px before:bg-[var(--border)]">
        {events.map((e, i) => (
          <li key={`${e.at}-${i}`} className="relative min-w-0">
            <span
              aria-hidden
              className="absolute -start-5 top-2 h-2 w-2 rounded-full bg-[var(--accent)] ring-4 ring-[var(--surface)]"
            />
            <Link
              to={`/org/${orgId}/cases/${e.caseId}`}
              className="block min-h-[40px] rounded-[var(--r-sm)] px-1 py-0.5 transition-colors hover:bg-[var(--surface-tint)]"
            >
              <span className="block truncate text-sm font-medium">{e.label}</span>
              <span className="mt-0.5 flex flex-wrap items-center justify-between gap-2 text-xs st-faint">
                <span className="min-w-0 truncate">{e.sub}</span>
                <span className="tnum shrink-0">{formatDateTime(e.at, lang)}</span>
              </span>
            </Link>
          </li>
        ))}
      </ol>
    </div>
  );
}

function IntelligenceSection({ orgId, clinicId, intel }: {
  orgId: string;
  clinicId: string;
  intel: { data: ClinicIntelligence | null; error: unknown; loading: boolean; refresh: () => void };
}) {
  const { t, lang } = useLang();

  const warningLabel = (key: string) =>
    key === 'overdue-cases' ? t.excOverdueCases
      : key === 'failed-deliveries' ? t.excDeliveryFailed
        : key === 'unhappy-feedback' ? t.unhappyCustomers
          : key === 'overdue-balance' ? t.excUnpaidOverdue : key;

  const warningLink = (key: string) => {
    switch (key) {
      case 'overdue-cases': return `/org/${orgId}/queue?due=overdue`;
      case 'failed-deliveries': return `/org/${orgId}/shipments?status=Failed`;
      case 'unhappy-feedback': return `/org/${orgId}/cases`;
      case 'overdue-balance': return `/org/${orgId}/clinics/${clinicId}`;
      default: return '';
    }
  };

  return (
    <Section title={t.intelligence} hint={t.intelligenceHint}>
      {intel.loading ? (
        <Skeleton lines={3} />
      ) : intel.error ? (
        <ErrorBox error={intel.error} onRetry={intel.refresh} />
      ) : !intel.data ? (
        <Empty />
      ) : (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.cases}</p>
            <p className="font-display tnum text-[1.75rem] font-bold leading-none">{formatCount(intel.data.cases.total, lang)}</p>
            <p className="tnum mt-1.5 text-[0.6875rem] st-faint">
              {t.openCases}: {formatCount(intel.data.cases.open, lang)} · {t.completedCases}: {formatCount(intel.data.cases.completed, lang)}
            </p>
            <Link
              to={`/org/${orgId}/cases`}
              className="mt-2 inline-flex min-h-[44px] items-center text-xs font-bold underline underline-offset-4"
            >
              {t.viewAll} <FwdArrow />
            </Link>
          </div>
          {intel.data.deliveries ? (
            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
              <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.shipments}</p>
              <p className="font-display tnum text-[1.75rem] font-bold leading-none">{formatCount(intel.data.deliveries.delivered, lang)}</p>
              <p className="tnum mt-1.5 text-[0.6875rem] st-faint">
                {t.onTimeCount}: {formatCount(intel.data.deliveries.onTime, lang)} · {t.failedCount}: {formatCount(intel.data.deliveries.failed, lang)} · {t.outForDeliveryCount}: {formatCount(intel.data.deliveries.outForDelivery, lang)}
              </p>
              <Link
                to={`/org/${orgId}/shipments`}
                className="mt-2 inline-flex min-h-[44px] items-center text-xs font-bold underline underline-offset-4"
              >
                {t.viewAll} <FwdArrow />
              </Link>
            </div>
          ) : null}
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.feedback}</p>
            <p className="font-display tnum text-[1.75rem] font-bold leading-none">
              {intel.data.feedback.averageScore == null ? '—' : intel.data.feedback.averageScore.toFixed(1)}
            </p>
            <p className="tnum mt-1.5 text-[0.6875rem] st-faint">
              {t.feedbackCount}: {formatCount(intel.data.feedback.count, lang)} · {t.unhappyCount}: {formatCount(intel.data.feedback.unhappyCount, lang)}
            </p>
          </div>
          {intel.data.financial ? (
            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
              <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.statement}</p>
              {intel.data.financial.length === 0 ? (
                <p className="text-sm st-mute">{t.noInvoices}</p>
              ) : (
                intel.data.financial.map((x) => (
                  <p key={x.currency} className="tnum mt-1 text-[0.6875rem] st-faint">
                    {t.outstandingTotal}: {formatMoney(x.outstanding, x.currency, lang)} · {t.overdue}: {formatMoney(x.overdue, x.currency, lang)}
                  </p>
                ))
              )}
            </div>
          ) : null}
          {intel.data.tickets ? (
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.desk}</p>
            {intel.data.tickets.length === 0 ? (
              <p className="text-sm st-mute">{t.noTickets}</p>
            ) : (
              <ul className="flex flex-col gap-1.5">
                {intel.data.tickets.map((k) => (
                  <li key={k.ticketId}>
                    <Link
                      to={`/org/${orgId}/cases/${k.caseId}`}
                      className="tnum block min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs transition-colors hover:border-[var(--accent)]"
                    >
                      <span className="block truncate font-medium">{k.title}</span>
                      <span className="block truncate st-faint"><StatusText code={k.status} /></span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </div>
        ) : null}
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] sm:col-span-2 xl:col-span-4">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.warningsTitle}</p>
            {intel.data.warnings.length === 0 ? (
              <p className="text-sm st-mute">{t.noWarnings}</p>
            ) : (
              <ul className="flex flex-col gap-1.5">
                {intel.data.warnings.map((w) => {
                  const to = warningLink(w.key);
                  return (
                    <li key={w.key}>
                      {to ? (
                      <Link
                        to={to}
                        className="tnum flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs transition-colors hover:border-[var(--accent)]"
                      >
                        <span className="font-medium">{warningLabel(w.key)}</span>
                        <span className="shrink-0 st-faint">{formatCount(w.count, lang)}</span>
                      </Link>
                      ) : (
                      <span className="tnum flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                        <span className="font-medium">{warningLabel(w.key)}</span>
                        <span className="shrink-0 st-faint">{formatCount(w.count, lang)}</span>
                      </span>
                      )}
                    </li>
                  );
                })}
              </ul>
            )}
          </div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] sm:col-span-2">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.recentCases}</p>
            {intel.data.recentCases.length === 0 ? (
              <p className="text-sm st-mute">{t.empty}</p>
            ) : (
            <ul className="flex flex-col gap-1.5">
              {intel.data.recentCases.map((c) => (
                <li key={c.caseId}>
                  <Link
                    to={`/org/${orgId}/cases/${c.caseId}`}
                    className="tnum block min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs transition-colors hover:border-[var(--accent)]"
                  >
                    <span className="block truncate font-medium">{c.caseNumber} · <StatusText code={c.status} /></span>
                  </Link>
                </li>
              ))}
            </ul>
            )}
          </div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] sm:col-span-2">
            <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.recentFeedback}</p>
            {intel.data.recentFeedback.length === 0 ? (
              <p className="text-sm st-mute">{t.noFeedback}</p>
            ) : (
              <ul className="flex flex-col gap-1.5">
                {intel.data.recentFeedback.map((f, i) => (
                  <li key={`${f.caseId}-${i}`}>
                    <Link
                      to={`/org/${orgId}/cases/${f.caseId}`}
                      className="tnum block min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs transition-colors hover:border-[var(--accent)]"
                    >
                      <span className="block truncate font-medium">★{f.score} {f.caseNumber}</span>
                      {f.comment ? <span className="block truncate st-faint">{f.comment}</span> : null}
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <RecentActivity orgId={orgId ?? ''} intel={intel.data} />
        </div>
      )}
    </Section>
  );
}

interface OnboardingStep {
  key: string;
  complete: boolean;
  gated: boolean;
  missing: string[];
}

interface ClinicOnboarding {
  clinicId: string;
  clinicName: string;
  complete: boolean;
  completedCount: number;
  requiredCount: number;
  steps: OnboardingStep[];
  asOfUtc: string;
}

function OnboardingSection({ orgId, clinicId, clinic, onSaved, signal, editRequest, expectedRowVersion, reloadRecord }: { orgId: string; clinicId: string; clinic: ClinicDetail; onSaved: () => void; signal: number; editRequest: number; expectedRowVersion: () => string | null; reloadRecord: () => Promise<boolean> }) {
  const { t, lang } = useLang();
  const onb = useApi<ClinicOnboarding>(`/clinics/${clinicId}/onboarding`);
  // Clinic saves carry the row token, so the mutation has its own state: a 409
  // must reach the conflict notice, not the generic error slot, and must never
  // close the editor or clear its fields.
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [conflict, setConflict] = useState(false);
  const [reloading, setReloading] = useState(false);
  // Refresh the checklist whenever sibling state changes (dentist added,
  // clinic saved, activation toggled) — the section fetches independently.
  useEffect(() => {
    if (signal > 0) onb.refresh();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [signal]);
  const [editing, setEditing] = useState(false);
  const [form, setForm] = useState({ name: '', contactName: '', email: '', phone: '', address: '', preferredChannel: '', preferences: '', contactConsent: true });

  function startEdit() {
    setForm({
      name: clinic.name ?? '',
      contactName: clinic.contactName ?? '',
      email: clinic.email ?? '',
      phone: clinic.phone ?? '',
      address: clinic.address ?? '',
      preferredChannel: clinic.preferredChannel ?? '',
      preferences: clinic.preferences ?? '',
      contactConsent: clinic.contactConsent,
    });
    setEditing(true);
  }

  // Parent header/Details "Edit" opens this inline editor after scrolling the
  // card into view; the counter only changes on explicit requests.
  useEffect(() => {
    if (editRequest > 0) startEdit();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [editRequest]);

  async function save(event: FormEvent) {
    event.preventDefault();
    const name = form.name.trim();
    if (name.length < 2) return;
    const email = form.email.trim();
    if (email !== '' && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) return;
    const nullIfBlank = (v: string) => (v.trim() === '' ? null : v.trim());
    setBusy(true);
    setError(null);
    try {
      await api(`/clinics/${clinicId}`, {
        method: 'PUT',
        body: JSON.stringify({
          name,
          contactName: nullIfBlank(form.contactName),
          email: nullIfBlank(form.email),
          phone: nullIfBlank(form.phone),
          address: nullIfBlank(form.address),
          preferences: nullIfBlank(form.preferences),
          contactConsent: form.contactConsent,
          preferredChannel: nullIfBlank(form.preferredChannel),
          expectedRowVersion: expectedRowVersion(),
        }),
      });
      setEditing(false);
      onSaved();
    } catch (err) {
      // Conflict: explain and offer reload/stay; the form keeps every entry.
      if (isConflictError(err)) setConflict(true);
      else setError(err);
    } finally {
      setBusy(false);
    }
  }

  /** Read the clinic once so the stored token is current before the next save;
   * the editor and its entries stay mounted. */
  async function reloadLatest() {
    setReloading(true);
    try {
      if (await reloadRecord()) setConflict(false);
    } finally {
      setReloading(false);
    }
  }

  const stepLabel = (key: string) =>
    key === 'info' ? t.stepInfo
      : key === 'users' ? t.stepUsers
        : key === 'order-method' ? t.stepOrderMethod
          : key === 'files' ? t.stepFiles
            : key === 'settings' ? t.stepSettings : key;

  const missingLabel = (code: string) =>
    code === 'contact-name' ? t.missingContactName
      : code === 'contact-reach' ? t.missingContactReach
        : code === 'dentist' ? t.missingDentist
          : code === 'order-method' ? t.missingOrderMethod
            : code === 'case-file' ? t.missingCaseFile
              : code === 'agreed-settings' ? t.missingAgreedSettings
                : code.startsWith('permission:') ? t.missingPermission : code;

  return (
    <Section title={t.onboarding} hint={t.onboardingHint} anchor="clinic-onboarding">
      {onb.loading ? (
        <Skeleton lines={3} />
      ) : onb.error ? (
        <ErrorBox error={onb.error} onRetry={onb.refresh} />
      ) : !onb.data ? (
        <Empty />
      ) : (
        <>
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <Pill tone={onb.data.complete ? 'ok' : 'warn'}>
              <span className="tnum">{onb.data.complete ? t.onboardingComplete : t.onboardingIncomplete}: {formatCount(onb.data.completedCount, lang)}/{formatCount(onb.data.requiredCount, lang)}</span>
            </Pill>
            <Button variant="ghost" size="sm" onClick={startEdit}>{t.edit}</Button>
          </div>
          <ol className="relative flex flex-col gap-3 ps-7 before:absolute before:inset-y-3 before:start-[0.6875rem] before:w-px before:bg-[var(--border)]">
            {onb.data.steps.map((s) => (
              <li key={s.key} className="relative min-w-0">
                <span
                  aria-hidden
                  className={`absolute -start-7 top-0 grid h-5 w-5 place-items-center rounded-full border ${
                    s.complete
                      ? 'border-[var(--ok)] bg-[var(--ok-soft)] text-[var(--ok)]'
                      : 'border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink-3)]'
                  }`}
                >
                  {s.complete ? <Check className="h-3 w-3" /> : <Minus className="h-3 w-3" />}
                </span>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0">
                    <span className="block truncate text-sm font-semibold">{stepLabel(s.key)}</span>
                    {s.missing.length > 0 ? (
                      <span className="mt-0.5 block text-xs st-faint">{s.missing.map(missingLabel).join(' · ')}</span>
                    ) : null}
                  </span>
                  <Pill tone={s.complete ? 'ok' : s.gated ? 'mute' : 'warn'}>{s.complete ? t.onboardingComplete : s.gated ? t.missingPermission : t.onboardingIncomplete}</Pill>
                </div>
              </li>
            ))}
          </ol>
          <p className="mt-2 text-xs st-faint">
            <Link to={`/org/${orgId}/cases`} className="font-semibold underline underline-offset-4">{t.cases}</Link>
            {' · '}{t.dentists}
          </p>
        </>
      )}
      {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
      {editing ? (
        <form onSubmit={save} className="mt-4 grid gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
          <Field label={t.clinic}>
            <TextInput value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} required minLength={2} maxLength={200} disabled={busy} />
          </Field>
          <Field label={t.contactName}>
            <TextInput value={form.contactName} onChange={(e) => setForm((f) => ({ ...f, contactName: e.target.value }))} maxLength={200} disabled={busy} />
          </Field>
          <Field label={t.email}>
            <TextInput value={form.email} onChange={(e) => setForm((f) => ({ ...f, email: e.target.value }))} type="email" inputMode="email" maxLength={200} disabled={busy} />
          </Field>
          <Field label={t.phone}>
            <TextInput value={form.phone} onChange={(e) => setForm((f) => ({ ...f, phone: e.target.value }))} type="tel" inputMode="tel" maxLength={100} disabled={busy} />
          </Field>
          <Field label={t.address}>
            <TextInput value={form.address} onChange={(e) => setForm((f) => ({ ...f, address: e.target.value }))} maxLength={500} disabled={busy} />
          </Field>
          <Field label={t.preferredChannel}>
            <TextInput value={form.preferredChannel} onChange={(e) => setForm((f) => ({ ...f, preferredChannel: e.target.value }))} maxLength={100} disabled={busy} />
          </Field>
          <div className="sm:col-span-2">
            <Field label={t.preferences}>
              <TextInput value={form.preferences} onChange={(e) => setForm((f) => ({ ...f, preferences: e.target.value }))} maxLength={1000} disabled={busy} />
            </Field>
          </div>
          <label className="flex min-h-[44px] items-center gap-2 text-xs st-mute sm:col-span-2">
            <input type="checkbox" checked={form.contactConsent} onChange={(e) => setForm((f) => ({ ...f, contactConsent: e.target.checked }))} disabled={busy} className="h-4 w-4 accent-[var(--accent)]" />
            {t.contactConsent}
          </label>
          <div className="flex gap-2 sm:col-span-2">
            <Button type="submit" disabled={busy || form.name.trim().length < 2}>{t.save}</Button>
            <SecondaryButton type="button" onClick={() => setEditing(false)} disabled={busy}>{t.cancel}</SecondaryButton>
          </div>
        </form>
      ) : null}
      {conflict ? (
        <ConflictDialog
          busy={reloading}
          onReload={() => void reloadLatest()}
          onStay={() => setConflict(false)}
        />
      ) : null}
    </Section>
  );
}

interface StatementLine {  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  status: string;
  currency: string;
  total: number;
  paid: number;
  balance: number;
  dueDate?: string | null;
  issuedAtUtc?: string | null;
  createdAtUtc: string;
}

interface ClinicStatement {
  clinicId: string;
  clinicName: string;
  asOfUtc: string;
  lines: StatementLine[];
  totals: { currency: string; total: number; paid: number; outstanding: number }[];
  truncated: boolean;
}

interface ClinicContact {
  contactId: string;
  fullName: string;
  category: string;
  email?: string | null;
  phone?: string | null;
  isActive: boolean;
}

interface ClinicNote {
  noteId: string;
  category: string;
  body: string;
  createdAtUtc: string;
}

interface TimelineEvent {
  kind: string;
  label: string;
  detail?: string | null;
  at: string;
  source: string;
}

interface Commercial {
  agreements: { agreementId: string; reference: string; validFrom?: string | null; validTo?: string | null; isActive: boolean }[];
  priceLists: { listId: string; name: string; currency: string; isActive: boolean }[];
  overrides: { itemCode: string; itemName: string; unitPrice: number }[];
  note: string;
}

const CONTACT_CATEGORIES = ['Clinical', 'Order', 'Admin', 'Finance', 'Procurement', 'General'];
const NOTE_CATEGORIES = ['General', 'Relationship', 'Commercial', 'Service'];

function ContactsSection({ clinicId, canEdit }: { clinicId: string; canEdit: boolean }) {
  const { t } = useLang();
  const list = useApi<ClinicContact[]>(`/clinics/${clinicId}/contacts?includeInactive=true`);
  const { error, busy, run } = useMutation();
  const [name, setName] = useState('');
  const [category, setCategory] = useState('General');

  async function add(event: FormEvent) {
    event.preventDefault();
    const fullName = name.trim();
    if (fullName.length < 2) return;
    await run(
      () =>
        api(`/clinics/${clinicId}/contacts`, {
          method: 'POST',
          body: JSON.stringify({ fullName, category, email: null, phone: null, notes: null }),
        }).then(() => {
          setName('');
          setCategory('General');
        }),
      list.refresh,
    );
  }

  async function setActive(contactId: string, active: boolean) {
    await run(
      () => api(`/clinics/contacts/${contactId}/status`, { method: 'POST', body: JSON.stringify({ isActive: active }) }),
      list.refresh,
    );
  }

  return (
    <Section title={t.cx_contacts} hint={t.cx_contactsHint}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.cx_noContacts}</Empty> : (
        <>
        <ul className="mb-3 flex flex-col gap-2 md:hidden">
          {list.data.map((c) => (
            <li key={c.contactId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <p className="flex min-w-0 items-center gap-2.5">
                <Avatar name={c.fullName} size="md" tone={c.isActive ? 'accent' : 'mute'} />
                <span className="min-w-0">
                  <span className="block truncate font-semibold">{c.fullName}</span>
                  <span className="block truncate text-xs st-faint">{tmLabel(t, c.category)}</span>
                </span>
                <span className="ms-auto"><Pill tone={c.isActive ? 'ok' : 'mute'}>{c.isActive ? t.connected : t.retired}</Pill></span>
              </p>
              {c.email ? <p dir="ltr" className="tnum mt-2 block max-w-full truncate text-xs st-mute">{c.email}</p> : null}
              {c.phone ? <p dir="ltr" className="tnum block max-w-full truncate text-xs st-faint">{c.phone}</p> : null}
              <Button
                variant="ghost"
                disabled={busy}
                className="mt-2 min-h-[44px]"
                onClick={() => void setActive(c.contactId, !c.isActive)}
              >
                {c.isActive ? t.deactivate : t.reactivate}
              </Button>
            </li>
          ))}
        </ul>
        <div className="table-scroll mb-3 hidden md:block" role="region" tabIndex={0} aria-label={t.cx_contacts}>
          <table className="w-full text-sm">
            <thead>
              <tr>
                <th scope="col" className={TH}>{t.cx_fullName}</th>
                <th scope="col" className={`${TH} hidden sm:table-cell`}>{t.email}</th>
                <th scope="col" className={TH}>{t.status}</th>
                <th scope="col" className={`${TH} text-end`}><span className="sr-only">{t.quickActions}</span></th>
              </tr>
            </thead>
            <tbody>
              {list.data.map((c) => (
                <tr key={c.contactId} className={ROW}>
                  <td className={TD}>
                    <span className="flex min-w-0 items-center gap-2.5">
                      <Avatar name={c.fullName} size="md" tone={c.isActive ? 'accent' : 'mute'} />
                      <span className="min-w-0">
                        <span className="block truncate font-semibold">{c.fullName}</span>
                        <span className="block truncate text-xs st-faint">{tmLabel(t, c.category)}</span>
                      </span>
                    </span>
                  </td>
                  <td className={`${TD} hidden sm:table-cell`}>
                    {c.email ? <span dir="ltr" className="tnum block max-w-[14rem] truncate st-mute">{c.email}</span> : null}
                    {c.phone ? <span dir="ltr" className="tnum block max-w-[14rem] truncate text-xs st-faint">{c.phone}</span> : null}
                    {!c.email && !c.phone ? <span className="st-faint">—</span> : null}
                  </td>
                  <td className={TD}>
                    <Pill tone={c.isActive ? 'ok' : 'mute'}>{c.isActive ? t.connected : t.retired}</Pill>
                  </td>
                  <td className={`${TD} text-end`}>
                    <Button
                      variant="ghost"
                      disabled={busy}
                      className="min-h-[44px]"
                      onClick={() => void setActive(c.contactId, !c.isActive)}
                    >
                      {c.isActive ? t.deactivate : t.reactivate}
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        </>
      )}
      <form onSubmit={add} className="grid gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[1fr_160px_auto] sm:items-end">
        <Field label={t.cx_fullName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required minLength={2} disabled={busy || !canEdit} />
        </Field>
        <Field label={t.cx_category}>
          <Select aria-label={t.cx_category} value={category} onChange={(e) => setCategory(e.target.value)} disabled={busy || !canEdit}>
            {CONTACT_CATEGORIES.map((c) => (<option key={c} value={c}>{tmLabel(t, c)}</option>))}
          </Select>
        </Field>
        <Button type="submit" disabled={busy || !canEdit || name.trim().length < 2}>{t.cx_addContact}</Button>
      </form>
    </Section>
  );
}

function NotesSection({ clinicId }: { clinicId: string }) {
  const { t, lang } = useLang();
  const list = useApi<ClinicNote[]>(`/clinics/${clinicId}/notes`);
  const { error, busy, run } = useMutation();
  const [body, setBody] = useState('');
  const [category, setCategory] = useState('General');

  async function add(event: FormEvent) {
    event.preventDefault();
    const text = body.trim();
    if (text.length < 3) return;
    await run(
      () =>
        api(`/clinics/${clinicId}/notes`, {
          method: 'POST',
          body: JSON.stringify({ caseId: null, category, body: text }),
        }).then(() => {
          setBody('');
          setCategory('General');
        }),
      list.refresh,
    );
  }

  return (
    <Section title={t.cx_notes} hint={t.cx_notesHint}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {list.loading ? <Skeleton lines={2} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty>{t.cx_noNotes}</Empty> : (
        <ol className="relative mb-4 flex flex-col gap-3 ps-5 before:absolute before:inset-y-2 before:start-[0.3125rem] before:w-px before:bg-[var(--border)]">
          {list.data.map((n) => (
            <li key={n.noteId} className="relative min-w-0">
              <span
                aria-hidden
                className="absolute -start-5 top-2 h-2.5 w-2.5 rounded-full bg-[var(--accent)] ring-4 ring-[var(--surface)]"
              />
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Pill tone="info">{tmLabel(t, n.category)}</Pill>
                  <span className="tnum text-xs st-faint">{formatDateTime(n.createdAtUtc, lang)}</span>
                </div>
                <p className="mt-1.5 whitespace-pre-wrap text-sm">{n.body}</p>
              </div>
            </li>
          ))}
        </ol>
      )}
      <form onSubmit={add} className="grid gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[160px_1fr_auto] sm:items-end">
        <Field label={t.cx_category}>
          <Select aria-label={t.cx_category} value={category} onChange={(e) => setCategory(e.target.value)} disabled={busy}>
            {NOTE_CATEGORIES.map((c) => (<option key={c} value={c}>{tmLabel(t, c)}</option>))}
          </Select>
        </Field>
        <Field label={t.cx_notes}>
          <TextInput value={body} onChange={(e) => setBody(e.target.value)} maxLength={2000} required minLength={3} disabled={busy} />
        </Field>
        <Button type="submit" disabled={busy || body.trim().length < 3}>{t.cx_addNote}</Button>
      </form>
    </Section>
  );
}

const TIMELINE_LABEL_KEYS: Record<string, keyof Dict> = {
  'Clinic record': 'cx_evClinicRecord',
  'Contact added': 'cx_evContactAdded',
  'Dentist linked': 'cx_evDentistLinked',
  'Agreement reference': 'cx_evAgreementReference',
  'Prescription submitted': 'cx_evPrescriptionSubmitted',
  'Feedback recorded': 'cx_evFeedbackRecorded',
  'Case delivered': 'cx_evCaseDelivered',
  'Delivery failed': 'cx_evDeliveryFailed',
  'Ticket opened': 'cx_evTicketOpened',
  'Ticket resolved': 'cx_evTicketResolved',
  'Invoice issued': 'cx_evInvoiceIssued',
  'Payment recorded': 'cx_evPaymentRecorded',
  'Internal note': 'cx_evInternalNote',
};

function timelineLabel(t: Dict, label: string): string {
  const key = TIMELINE_LABEL_KEYS[label.trim()];
  return key ? (t[key] as string) : label;
}

function TimelineSection({ clinicId }: { clinicId: string }) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const timeline = useApi<{ events: TimelineEvent[]; truncated: boolean }>(`/clinics/${clinicId}/timeline`);
  // Quiet semantic dot: complaints/tickets warm, feedback craft, contacts teal,
  // everything else accent. Never the only signal — the kind remains in text.
  function dotFor(kind: string) {
    const k = kind.toLowerCase();
    if (k.includes('feedback') || k.includes('review')) return 'bg-[var(--craft)]';
    if (k.includes('ticket') || k.includes('complaint') || k.includes('warn')) return 'bg-[var(--warn)]';
    if (k.includes('contact') || k.includes('account')) return 'bg-[var(--accent-2)]';
    return 'bg-[var(--accent)]';
  }
  return (
    <Section title={t.cx_timeline} hint={t.cx_timelineHint}>
      {timeline.loading ? <Skeleton lines={3} /> : timeline.error ? <ErrorBox error={timeline.error} onRetry={timeline.refresh} /> : !timeline.data || timeline.data.events.length === 0 ? <Empty>{t.cx_noTimeline}</Empty> : (
        <>
          <ol className="relative flex flex-col gap-4 ps-6 before:absolute before:inset-y-2 before:start-[0.4375rem] before:w-px before:bg-[var(--border)]">
            {timeline.data.events.slice(0, 30).map((e, i) => (
              <li key={`${e.at}-${i}`} className="relative min-w-0">
                <span
                  aria-hidden
                  className={`absolute -start-6 top-1 h-3.5 w-3.5 rounded-full border-2 border-[var(--surface)] ${dotFor(e.kind)}`}
                />
                <p className="truncate text-sm font-semibold">{timelineLabel(t, e.label)}</p>
                {e.detail ? (
                  <p className="mt-0.5 text-sm st-mute">
                    {(() => {
                      const score = /^Score (\d+)$/.exec(e.detail);
                      return score
                        ? (t.cx_feedbackScore as string).replace('{score}', formatCount(Number(score[1]), lang))
                        : e.detail;
                    })()}
                  </p>
                ) : null}
                <p className="tnum mt-1 text-xs st-faint">{formatDateTime(e.at, lang)}</p>
              </li>
            ))}
          </ol>
          {timeline.data.truncated ? (
            <p className="mt-2 text-xs st-faint">… ({formatCount(timeline.data.events.length, lang)})</p>
          ) : null}
        </>
      )}
    </Section>
  );
}

function CommercialSection({ clinicId }: { clinicId: string }) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const commercial = useApi<Commercial>(`/clinics/${clinicId}/commercial`);
  return (
    <Section title={t.cx_commercial} hint={t.cx_commercialHint}>
      {commercial.loading ? <Skeleton lines={2} /> : commercial.error ? <ErrorBox error={commercial.error} onRetry={commercial.refresh} /> : !commercial.data ? <Empty /> : (
        <>
          {commercial.data.agreements.length === 0 ? <p className="mb-2 text-sm st-mute">{t.cx_noAgreements}</p> : (
            <ul className="mb-2 flex flex-col gap-1.5">
              {commercial.data.agreements.map((a) => (
                <li key={a.agreementId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                  <span className="min-w-0">
                    <span className="block truncate font-semibold">{a.reference}</span>
                    <span className="block truncate st-faint">
                      {a.validFrom ? formatDateOnly(a.validFrom, lang) : '—'}
                      {' '}<span aria-hidden className="inline-block rtl:rotate-180">→</span>{' '}
                      {a.validTo ? formatDateOnly(a.validTo, lang) : '—'}
                    </span>
                  </span>
                  <Pill tone={a.isActive ? 'ok' : 'mute'}>{a.isActive ? t.connected : t.retired}</Pill>
                </li>
              ))}
            </ul>
          )}
          {commercial.data.priceLists.length === 0 ? (
            <p className="mb-2 text-sm st-mute">{t.noPriceLists}</p>
          ) : (
            <>
              <p className="mb-1.5 text-[0.8125rem] font-semibold">{t.priceLists}</p>
              <ul className="mb-2 flex flex-col gap-1.5">
                {commercial.data.priceLists.map((p) => (
                  <li key={p.listId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                    <span className="min-w-0">
                      <span className="block truncate font-medium">{p.name}</span>
                      <span className="tnum block truncate st-faint">{p.currency}</span>
                    </span>
                    <Pill tone={p.isActive ? 'ok' : 'mute'}>{p.isActive ? t.connected : t.retired}</Pill>
                  </li>
                ))}
              </ul>
            </>
          )}
          <p className="text-xs st-faint">{t.cx_commercialNote}</p>
          <p className="mt-1 text-xs st-faint">{t.cx_reorderHint}</p>
        </>
      )}
    </Section>
  );
}

function StatementSection({ orgId, clinicId }: { orgId: string; clinicId: string }) {
  const { t, lang } = useLang();
  const statement = useApi<ClinicStatement>(`/orgs/${orgId}/clinics/${clinicId}/statement`);

  function downloadCsv() {
    const rows = statement.data;
    if (!rows) return;
    downloadCsvFile(
      `statement-${rows.clinicName.replace(/\s+/g, '-')}.csv`,
      ['invoice', 'status', 'currency', 'total', 'paid', 'balance', 'due', 'issued'],
      [
        ...rows.lines.map((l) => [
          l.invoiceNumber, l.status, l.currency, l.total, l.paid, l.balance, l.dueDate ?? '', l.issuedAtUtc ?? '',
        ]),
        [],
        ['currency', 'total', 'paid', 'outstanding'],
        ...rows.totals.map((x) => [x.currency, x.total, x.paid, x.outstanding]),
      ],
    );
  }

  return (
    <Section title={t.statement} hint={t.statementHint}>
      {statement.loading ? (
        <Skeleton lines={3} />
      ) : statement.error ? (
        <ErrorBox error={statement.error} onRetry={statement.refresh} />
      ) : !statement.data ? (
        <Empty />
      ) : (
        <>
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-1.5">
              {statement.data.totals.map((x) => (
                <Pill key={x.currency} tone={x.outstanding > 0 ? 'warn' : 'ok'}>
                  <span className="tnum" dir="ltr">{t.outstanding}: {formatMoney(x.outstanding, x.currency, lang)}</span>
                </Pill>
              ))}
            </div>
            <Button variant="outline" className="min-h-[44px]" onClick={downloadCsv}>{t.exportCsv}</Button>
          </div>
          {statement.data.lines.length === 0 ? (
            <Empty>{t.noStatementLines}</Empty>
          ) : (
            <>
            <ul className="flex flex-col gap-2 md:hidden">
              {statement.data.lines.map((l) => (
                <li key={l.invoiceId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                  <p className="flex min-w-0 items-center justify-between gap-2">
                    <span className="tnum truncate font-semibold" dir="ltr">{l.invoiceNumber}</span>
                    <StatusText code={l.status} />
                  </p>
                  <dl className="tnum mt-2 grid grid-cols-2 gap-2 text-xs" dir="ltr">
                    <div><dt className="st-faint">{t.invoiceTotal}</dt><dd className="font-semibold">{formatMoney(l.total, l.currency, lang)}</dd></div>
                    <div><dt className="st-faint">{t.balanceDue}</dt><dd className="font-semibold">{formatMoney(l.balance, l.currency, lang)}</dd></div>
                  </dl>
                  <p className="tnum mt-1 text-xs st-mute" dir="ltr">{t.paidAmount}: {formatMoney(l.paid, l.currency, lang)} · {l.dueDate ? formatDate(l.dueDate, lang) : '—'}</p>
                </li>
              ))}
            </ul>
            <div className="table-scroll hidden max-h-[32rem] overflow-y-auto md:block" role="region" tabIndex={0} aria-label={t.statement}>
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th scope="col" className={TH}>{t.invoice}</th>
                    <th scope="col" className={`${TH} hidden md:table-cell`}>{t.dueDate}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.invoiceTotal}</th>
                    <th scope="col" className={`${TH} hidden text-end sm:table-cell`}>{t.paidAmount}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.balanceDue}</th>
                  </tr>
                </thead>
                <tbody>
                  {statement.data.lines.map((l) => (
                    <tr key={l.invoiceId} className={ROW}>
                      <td className={TD}>
                        <span className="tnum block truncate font-semibold">{l.invoiceNumber}</span>
                        <span className="mt-0.5 flex flex-wrap items-center gap-2 text-xs st-faint">
                          <StatusText code={l.status} />
                        </span>
                      </td>
                      <td className={`${TD} tnum hidden st-mute md:table-cell`}>
                        {l.dueDate ? formatDateOnly(l.dueDate, lang) : '—'}
                      </td>
                      <td className={`${TD} tnum text-end`} dir="ltr">
                        {formatMoney(l.total, l.currency, lang)}
                      </td>
                      <td className={`${TD} tnum hidden text-end st-mute sm:table-cell`} dir="ltr">{formatMoney(l.paid, l.currency, lang)}</td>
                      <td className={`${TD} tnum text-end font-semibold`} dir="ltr">
                        <span className={l.balance > 0 && l.status !== 'Draft' && l.status !== 'Cancelled' ? 'st-warn' : undefined}>
                          {formatMoney(l.balance, l.currency, lang)}
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            </>
          )}
          {statement.data.truncated ? (
            <p className="mt-2 text-xs st-faint">… ({statement.data.lines.length})</p>
          ) : null}
        </>
      )}
    </Section>
  );
}
