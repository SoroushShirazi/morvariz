// Catalog: searchable work-type list, create, retire/reactivate, detail links.
// Code is immutable after creation (quotes reference it) — edits cover name/specs/pricing.

import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { ChevronRight, Package, PackageSearch } from 'lucide-react';
import { Button as ActionButton } from '@/components/ui/button';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { formatCount, formatMoney } from '../i18n/format';
import { ErrorBox, Field, Page, Pill, SecondaryButton, Section, Skeleton, TextInput } from '../components/ui';
import { useApi } from '../components/useApi';

export interface CatalogItem {
  itemId: string;
  code: string;
  name: string;
  category: string;
  unit: string;
  basePrice: number;
  currency: string;
  isActive: boolean;
}

export function CatalogPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [q, setQ] = useState('');
  const [category, setCategory] = useState('');
  // Debounced search: the list URL drives fetching, so typing without a delay
  // fires a request per keystroke. 300ms trailing debounce keeps results fresh
  // without hammering the API; Enter still refreshes immediately via the form.
  const [debouncedQ, setDebouncedQ] = useState('');
  const [debouncedCategory, setDebouncedCategory] = useState('');
  useEffect(() => {
    const id = setTimeout(() => {
      setDebouncedQ(q);
      setDebouncedCategory(category);
    }, 300);
    return () => clearTimeout(id);
  }, [q, category]);
  const [showInactive, setShowInactive] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [price, setPrice] = useState('');
  const [unit, setUnit] = useState('pc');
  const [itemCurrency, setItemCurrency] = useState('USD');
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  // Client-side guards mirror the Clinics create form: submit stays disabled
  // until every field parses, and submit re-checks so a stale state still
  // surfaces one localized message (existing keys only — no new copy).
  const codeValid = code.trim().length > 0;
  const nameValid = name.trim().length >= 2;
  const priceNum = Number(price.trim());
  const priceValid = price.trim() !== '' && Number.isFinite(priceNum) && priceNum >= 0;
  const currencyValid = itemCurrency.trim() === '' || /^[A-Za-z]{3}$/.test(itemCurrency.trim());
  const formValid = codeValid && nameValid && priceValid && currencyValid;
  // Inline validity: flag only fields the user has started filling, so a fresh
  // form never opens shouting. Reuses the existing errValidation key.
  const showFormHint =
    (code !== '' && !codeValid) ||
    (name !== '' && !nameValid) ||
    (price !== '' && !priceValid) ||
    !currencyValid;
  const fieldInvalid = (invalid: boolean) =>
    invalid ? 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!' : '';
  const clearFilters = () => {
    setQ('');
    setCategory('');
    setShowInactive(false);
  };
  const list = useApi<{ items: CatalogItem[]; total: number }>(
    `/orgs/${orgId}/catalog/items?q=${encodeURIComponent(debouncedQ)}&category=${encodeURIComponent(debouncedCategory)}&includeInactive=${showInactive}&page=1&pageSize=50`,
  );

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!formValid) {
      setError(new Error(t.errValidation));
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/catalog/items`, {
        method: 'POST',
        body: JSON.stringify({
          code: code.trim(), name: name.trim(), category: category.trim() || 'General', unit: unit.trim() || 'pc',
          basePrice: priceNum, currency: itemCurrency.trim().toUpperCase() || 'USD', description: null,
        }),
      });
      setCode('');
      setName('');
      setPrice('');
      list.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Page title={t.catalog} eyebrow={t.navGroupCases} description={<span className="tnum" dir="ltr">{tx(t.totalCount, { count: list.data ? formatCount(list.data.total, lang) : '—' })}</span>}>
      <div className="flex flex-col gap-4">
        <Section title={t.newItem} hint={`${t.code} · ${t.basePrice}`}>
          <form onSubmit={create} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4">
            <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-[8.5rem_minmax(0,1fr)_8rem_6.5rem_5.5rem]">
              <Field label={t.code}>
                <TextInput
                  value={code}
                  onChange={(e) => setCode(e.target.value)}
                  required
                  maxLength={64}
                  placeholder={t.code}
                  dir="ltr"
                  aria-invalid={(code !== '' && !codeValid) || undefined}
                  className={`tnum ${fieldInvalid(code !== '' && !codeValid)}`}
                />
              </Field>
              <Field label={t.catalogItem}>
                <TextInput
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  required
                  minLength={2}
                  maxLength={200}
                  placeholder={t.catalogItem}
                  aria-invalid={(name !== '' && !nameValid) || undefined}
                  className={fieldInvalid(name !== '' && !nameValid)}
                />
              </Field>
              <Field label={t.basePrice}>
                <TextInput
                  value={price}
                  onChange={(e) => setPrice(e.target.value)}
                  required
                  inputMode="decimal"
                  dir="ltr"
                  aria-invalid={(price !== '' && !priceValid) || undefined}
                  className={`tnum ${fieldInvalid(price !== '' && !priceValid)}`}
                />
              </Field>
              <Field label={t.unit}>
                <TextInput value={unit} onChange={(e) => setUnit(e.target.value)} maxLength={32} />
              </Field>
              <Field label={t.currency}>
                <TextInput
                  value={itemCurrency}
                  onChange={(e) => setItemCurrency(e.target.value.toUpperCase())}
                  maxLength={3}
                  dir="ltr"
                  aria-invalid={!currencyValid || undefined}
                  className={`tnum ${fieldInvalid(!currencyValid)}`}
                />
              </Field>
            </div>
            <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] pt-3">
              <p aria-live="polite" className="min-h-[1.2rem] text-xs st-err">{showFormHint ? t.errValidation : ''}</p>
              <ActionButton type="submit" disabled={busy || !formValid}>
                {t.create}
              </ActionButton>
            </div>
          </form>
          {error ? <div className="mt-2"><ErrorBox error={error} /></div> : null}
        </Section>

        <Section
          title={t.catalog}
          hint={t.search}
          action={
            <label className="flex min-h-[44px] items-center gap-2 text-xs st-mute">
              <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
              {t.showInactive}
            </label>
          }
        >
          <form
            className="mb-3 flex flex-wrap items-end gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
            onSubmit={(e) => {
              e.preventDefault();
              list.refresh();
            }}
          >
            <div className="min-w-0 w-full sm:w-auto sm:flex-1">
              <Field label={t.search}>
                <TextInput value={q} onChange={(e) => setQ(e.target.value)} type="search" maxLength={200} placeholder={t.search} />
              </Field>
            </div>
            <div className="flex-1 min-w-[8rem] sm:flex-initial sm:w-36">
              <Field label={t.category}>
                <TextInput value={category} onChange={(e) => setCategory(e.target.value)} maxLength={200} placeholder={t.category} />
              </Field>
            </div>
            <ActionButton type="submit">{t.search}</ActionButton>
            {q.trim() || category.trim() || showInactive ? (
              <SecondaryButton type="button" onClick={clearFilters}>{t.clearFilters}</SecondaryButton>
            ) : null}
          </form>
          {list.loading ? (
            <Skeleton lines={4} />
          ) : list.error ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <div className="flex flex-col items-center gap-3 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-12 text-center">
              <span className="flex h-11 w-11 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)]">
                {debouncedQ.trim() ? <PackageSearch aria-hidden className="h-5 w-5" /> : <Package aria-hidden className="h-5 w-5" />}
              </span>
              <p className="max-w-sm text-sm st-mute">{debouncedQ.trim() ? t.noCatalogMatch : t.noCatalogYet}</p>
              {debouncedQ.trim() || debouncedCategory.trim() || showInactive ? (
                <SecondaryButton type="button" onClick={clearFilters}>{t.clearFilters}</SecondaryButton>
              ) : null}
            </div>
          ) : (
            <ul className="flex flex-col gap-2">
              {list.data.items.map((i) => (
                <li key={i.itemId}>
                  <Link
                    to={`/org/${orgId}/catalog/${i.itemId}`}
                    className="group relative flex flex-wrap items-center gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]"
                  >
                    <span
                      aria-hidden
                      className="absolute inset-y-3 start-0 w-0.5 rounded-full bg-[var(--accent)] opacity-0 transition-opacity duration-[var(--dur-std)] group-hover:opacity-100"
                    />
                    <span
                      className="inline-flex min-h-[1.75rem] shrink-0 items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface-tint)] px-2 text-xs font-bold tracking-wide text-[var(--ink-2)]"
                      dir="ltr"
                    >
                      <span className="tnum">{i.code}</span>
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate font-semibold text-[var(--ink)]">{i.name}</span>
                      <span className="mt-1 flex flex-wrap items-center gap-1.5">
                        <Pill tone="info">{i.category === 'General' ? t.general : i.category}</Pill>
                        <span className="text-xs st-faint" dir="ltr">{i.unit}</span>
                      </span>
                    </span>
                    <span className="ms-auto flex shrink-0 items-center gap-2">
                      <span className="inline-flex items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1 shadow-[var(--shadow-1)]">
                        <span dir="ltr" className="tnum text-sm font-bold">{formatMoney(i.basePrice, i.currency, lang)}</span>
                        <span dir="ltr" className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.65rem] font-bold uppercase tracking-wide text-[var(--accent-ink)]">{i.currency}</span>
                      </span>
                      <Pill tone={i.isActive ? 'ok' : 'mute'}>{i.isActive ? t.connected : t.retired}</Pill>
                      <ChevronRight aria-hidden className="h-4 w-4 shrink-0 text-[var(--ink-3)] transition-colors duration-[var(--dur-std)] group-hover:text-[var(--accent)] rtl:rotate-180" />
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </Page>
  );
}

import { CatalogItemBody } from './CatalogItemDetail';

export function CatalogItemPage() {
  return <CatalogItemBody />;
}
