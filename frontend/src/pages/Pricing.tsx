// Price lists: effective-dated lists (single active window enforced server-side),
// per-list item prices, deactivation with reason. Overlap attempts surface as 409s.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { useParams } from 'react-router';
import { CalendarRange as CalendarRangeIcon, ChevronDown, Wallet } from 'lucide-react';
import { Button as ActionButton } from '@/components/ui/button';
import { CalendarRangeSelect } from '@/components/ui/calendar-range-select';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDate } from '../i18n/format';
import { ErrorBox, Field, Page, Pill, ReasonDialog, Section, Skeleton, TextInput, SecondaryButton, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';

interface PriceList {
  listId: string;
  name: string;
  currency: string;
  validFrom: string;
  validTo: string;
  isActive: boolean;
}

interface ListPrice {
  itemId: string;
  itemCode: string;
  itemName: string;
  unitPrice: number;
}

interface CatalogItem {
  itemId: string;
  code: string;
  name: string;
}

// Validity is authored in the same `yyyy-mm-dd` strings the API already
// receives (validFrom/validTo). The calendar works in local Dates, so these
// helpers convert losslessly and never shift the day across time zones.
function toIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function fromIsoDate(value: string): Date | undefined {
  if (!value) return undefined;
  const [y, m, d] = value.split('-').map(Number);
  if (!y || !m || !d) return undefined;
  return new Date(y, m - 1, d);
}

export function PriceListsPage() {
  const { t, lang, locale } = useLang();
  const { orgId } = useParams();
  const lists = useApi<PriceList[]>(`/orgs/${orgId}/price-lists`);
  const items = useApi<{ items: CatalogItem[]; total: number }>(
    `/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`,
  );
  const [name, setName] = useState('');
  const [currency, setCurrency] = useState('USD');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const deactivateMutation = useMutation();
  const [deactivateId, setDeactivateId] = useState<string | null>(null);
  const [deactivateReason, setDeactivateReason] = useState('');
  const [openList, setOpenList] = useState<string | null>(null);
  const [priceItem, setPriceItem] = useState('');
  const [priceValue, setPriceValue] = useState('');
  const prices = useApi<ListPrice[]>(openList ? `/price-lists/${openList}/prices` : null);
  // Guards mirror the Clinics create form: disabled submit + submit re-check
  // with existing keys only (errValidation, invalidDateRange — no new copy).
  const listNameValid = name.trim().length >= 2;
  const listCurrencyValid = currency.trim() === '' || /^[A-Za-z]{3}$/.test(currency.trim());
  const rangeValid = !from || !to || from <= to;
  const listFormValid = listNameValid && listCurrencyValid && from !== '' && to !== '' && rangeValid;
  const priceNum = Number(priceValue.trim());
  const priceValueValid = priceValue.trim() !== '' && Number.isFinite(priceNum) && priceNum >= 0;
  const range = { from: fromIsoDate(from), to: fromIsoDate(to) };
  // Inline validity: one existing-key message per failure, shown only once the
  // user has entered enough for the message to be meaningful.
  const listHint = !rangeValid
    ? t.invalidDateRange
    : (name !== '' && !listNameValid) || (currency !== '' && !listCurrencyValid)
      ? t.errValidation
      : '';
  const priceHint = priceValue !== '' && !priceValueValid ? t.errValidation : '';
  const fieldInvalid = (invalid: boolean) =>
    invalid ? 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!' : '';
  const changeRange = (next: { from?: Date; to?: Date }) => {
    setFrom(next.from ? toIsoDate(next.from) : '');
    setTo(next.to ? toIsoDate(next.to) : '');
  };

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!listNameValid || !listCurrencyValid || !from || !to) {
      setError(new Error(t.errValidation));
      return;
    }
    if (!rangeValid) {
      setError(new Error(t.invalidDateRange));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/price-lists`, {
        method: 'POST',
        body: JSON.stringify({ name: name.trim(), currency: currency.trim().toUpperCase() || 'USD', validFrom: from, validTo: to }),
      });
      setName('');
      setFrom('');
      setTo('');
      lists.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function setPrice(event: FormEvent) {
    event.preventDefault();
    if (!openList) return;
    if (!priceItem || !priceValueValid) {
      setError(new Error(t.errValidation));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api(`/price-lists/${openList}/prices`, {
        method: 'POST',
        body: JSON.stringify({ itemId: priceItem, unitPrice: priceNum }),
      });
      setPriceItem('');
      setPriceValue('');
      prices.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Page title={t.priceLists} eyebrow={t.navGroupCommercial}>
      <div className="flex flex-col gap-4">
        <Section title={t.newPriceList} hint={`${t.validFrom} / ${t.validTo}`}>
          <form onSubmit={create} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4">
            <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_21rem]">
              <div className="grid content-start gap-2.5 sm:grid-cols-2">
                <div className="sm:col-span-2">
                  <Field label={t.priceList}>
                    <TextInput
                      value={name}
                      onChange={(e) => setName(e.target.value)}
                      required
                      minLength={2}
                      maxLength={200}
                      placeholder={t.priceList}
                      aria-invalid={(name !== '' && !listNameValid) || undefined}
                      className={fieldInvalid(name !== '' && !listNameValid)}
                    />
                  </Field>
                </div>
                <Field label={t.currency}>
                  <TextInput
                    value={currency}
                    onChange={(e) => setCurrency(e.target.value.toUpperCase())}
                    maxLength={3}
                    dir="ltr"
                    aria-invalid={(!listCurrencyValid && currency !== '') || undefined}
                    className={`tnum ${fieldInvalid(currency !== '' && !listCurrencyValid)}`}
                  />
                </Field>
              </div>
              <CalendarRangeSelect
                value={range}
                onChange={changeRange}
                label={`${t.validFrom} / ${t.validTo}`}
                clearLabel={t.clearFilters}
              />
            </div>
            <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] pt-3">
              <p aria-live="polite" className="min-h-[1.2rem] text-xs st-err">{listHint}</p>
              <ActionButton type="submit" disabled={busy || !listFormValid}>
                {t.create}
              </ActionButton>
            </div>
          </form>
          {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
          {deactivateMutation.error ? <div className="mt-2"><ErrorBox error={deactivateMutation.error} /></div> : null}
          {deactivateId ? (
            <ReasonDialog
              title={t.deactivate}
              reasonLabel={t.reason}
              tooShortLabel={t.reasonTooShort}
              reason={deactivateReason}
              onReasonChange={setDeactivateReason}
              confirmLabel={t.deactivate}
              cancelLabel={t.cancel}
              busy={deactivateMutation.busy}
              onConfirm={() =>
                void deactivateMutation.run(
                  () => api(`/price-lists/${deactivateId}/deactivate`, {
                    method: 'PATCH',
                    body: JSON.stringify({ reason: deactivateReason.trim() }),
                  }),
                  lists.refresh,
                ).then((ok) => {
                  if (ok) setDeactivateId(null);
                })
              }
              onCancel={() => setDeactivateId(null)}
            />
          ) : null}
        </Section>

        {lists.loading ? (
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <Skeleton lines={3} />
          </div>
        ) : lists.error ? (
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
            <ErrorBox error={lists.error} onRetry={lists.refresh} />
          </div>
        ) : !lists.data || lists.data.length === 0 ? (
          <div className="flex flex-col items-center gap-3 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-12 text-center">
            <span className="flex h-11 w-11 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)]">
              <Wallet aria-hidden className="h-5 w-5" />
            </span>
            <p className="max-w-sm text-sm st-mute">{t.noPriceLists}</p>
          </div>
        ) : (
          <ul className="flex flex-col gap-3">
            {lists.data.map((l) => {
              const open = openList === l.listId;
              return (
                <li
                  key={l.listId}
                  className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]"
                >
                  <div className={`flex flex-wrap items-center gap-2 p-3 sm:p-4 ${open ? 'bg-[var(--surface-tint)]' : ''}`}>
                    <button
                      type="button"
                      onClick={() => setOpenList(open ? null : l.listId)}
                      className="group flex min-h-[44px] min-w-0 flex-1 items-center gap-3 text-start"
                      aria-expanded={open}
                    >
                      <span
                        aria-hidden
                        className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] border transition-colors ${
                          l.isActive
                            ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                            : 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-3)]'
                        }`}
                      >
                        <CalendarRangeIcon className="h-4 w-4" />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="flex flex-wrap items-center gap-2">
                          <span className="truncate font-display text-[0.95rem] font-bold">{l.name}</span>
                          <span dir="ltr" className="tnum rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.65rem] font-bold uppercase tracking-wide text-[var(--ink-2)]">{l.currency}</span>
                        </span>
                        <span className="mt-1 flex flex-wrap items-center gap-1.5 text-xs st-faint">
                          <span dir="ltr" className="tnum">{formatDate(l.validFrom, lang)}</span>
                          <span aria-hidden>→</span>
                          <span dir="ltr" className="tnum">{formatDate(l.validTo, lang)}</span>
                        </span>
                      </span>
                      <ChevronDown
                        aria-hidden
                        className={`h-4 w-4 shrink-0 text-[var(--ink-3)] transition-transform duration-[var(--dur-std)] group-hover:text-[var(--accent)] ${open ? 'rotate-180' : ''}`}
                      />
                    </button>
                    <span className="ms-auto flex shrink-0 flex-wrap items-center gap-2">
                      <Pill tone={l.isActive ? 'ok' : 'mute'}>{l.isActive ? t.connected : t.retired}</Pill>
                      {l.isActive ? (
                        <SecondaryButton
                          disabled={deactivateMutation.busy}
                          onClick={() => {
                            setDeactivateId(l.listId);
                            setDeactivateReason('');
                          }}
                        >
                          {t.deactivate}
                        </SecondaryButton>
                      ) : null}
                    </span>
                  </div>

                  {open ? (
                    <div className="border-t border-[var(--border)] p-3 sm:p-4">
                      <form
                        onSubmit={setPrice}
                        className="mb-3 grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-[minmax(0,1fr)_8rem_auto] sm:items-end"
                      >
                        <Field label={t.catalogItem}>
                          <select
                            aria-label={t.catalogItem}
                            value={priceItem}
                            onChange={(e) => setPriceItem(e.target.value)}
                            className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)]"
                          >
                            <option value="">{t.selectItem}</option>
                            {(items.data?.items ?? []).map((i) => (
                              <option key={i.itemId} value={i.itemId}>
                                {i.code} · {i.name}
                              </option>
                            ))}
                          </select>
                        </Field>
                        <Field label={t.unitPrice}>
                          <TextInput
                            value={priceValue}
                            onChange={(e) => setPriceValue(e.target.value)}
                            required
                            inputMode="decimal"
                            dir="ltr"
                            aria-invalid={(priceValue !== '' && !priceValueValid) || undefined}
                            className={`tnum ${fieldInvalid(priceValue !== '' && !priceValueValid)}`}
                          />
                        </Field>
                        <ActionButton type="submit" disabled={busy || !priceItem || !priceValueValid || !l.isActive}>
                          {t.setPrice}
                        </ActionButton>
                      </form>
                      {items.data && items.data.items.length === 0 ? (
                        <p className="mb-2 text-xs st-faint">{t.noCatalogYet}</p>
                      ) : null}
                      <p aria-live="polite" className="mb-2 min-h-[1.05rem] text-xs st-err">{priceHint}</p>
                      {prices.loading ? (
                        <Skeleton lines={2} />
                      ) : prices.error ? (
                        <ErrorBox error={prices.error} onRetry={prices.refresh} />
                      ) : !prices.data || prices.data.length === 0 ? (
                        <div className="flex items-center gap-2.5 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-3 py-4">
                          <span aria-hidden className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)]">
                            <Wallet className="h-4 w-4" />
                          </span>
                          <p className="text-sm st-mute">{t.noListPrices}</p>
                        </div>
                      ) : (
                        <ul className="flex flex-col gap-1.5">
                          {prices.data.map((p) => (
                            <li key={p.itemId} className="flex flex-wrap items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-sm">
                              <span dir="ltr" className="tnum inline-flex min-h-[1.6rem] shrink-0 items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-1.5 text-[0.7rem] font-bold text-[var(--ink-2)]">
                                {p.itemCode}
                              </span>
                              <span className="min-w-0 flex-1 truncate font-medium">{p.itemName}</span>
                              <span className="ms-auto inline-flex shrink-0 items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5">
                                <span dir="ltr" className="tnum text-sm font-bold">{new Intl.NumberFormat(locale).format(p.unitPrice)}</span>
                                <span dir="ltr" className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.65rem] font-bold uppercase tracking-wide text-[var(--accent-ink)]">{l.currency}</span>
                              </span>
                            </li>
                          ))}
                        </ul>
                      )}
                    </div>
                  ) : null}
                </li>
              );
            })}
          </ul>
        )}
      </div>
    </Page>
  );
}
