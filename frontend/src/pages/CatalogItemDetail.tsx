// Catalog item detail: name edit, retire/reactivate, effective price with basis
// (override → list → base). Code is immutable — shown, never edited.

import { useState } from 'react';
import { useParams } from 'react-router';
import { Tag } from 'lucide-react';
import { Button as ActionButton } from '@/components/ui/button';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatMoney } from '../i18n/format';
import type { Dict } from '../i18n/strings';
import { ConfirmDialog, ErrorBox, Field, Page, Pill, ReasonDialog, Section, Select, Skeleton, TextInput, SecondaryButton, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';

interface ItemDetail {
  itemId: string;
  code: string;
  name: string;
  category: string;
  unit: string;
  basePrice: number;
  currency: string;
  description?: string | null;
  isActive: boolean;
}

interface EffectivePrice {
  itemId: string;
  unitPrice: number;
  currency: string;
  basis: string;
  listId?: string | null;
  fromOverride: boolean;
}

/** The pricing engine returns a stable basis sentence ("base price",
 *  "list <name>", "override (clinic <name>)"); render it in the active locale. */
function basisLabel(t: Dict, basis: string): string {
  if (basis === 'base price') return t.basePrice;
  const override = /^override \(clinic (.+)\)$/.exec(basis);
  if (override) return (t.basisOverrideClinic as string).replace('{clinic}', override[1]);
  const list = /^list (.+)$/.exec(basis);
  if (list) return (t.basisList as string).replace('{name}', list[1]);
  return basis;
}

interface Clinic {
  clinicId: string;
  name: string;
}

export function CatalogItemBody() {
  const { t, lang } = useLang();
  const { orgId, itemId } = useParams();
  const detail = useApi<ItemDetail>(`/catalog/items/${itemId}`);
  const [clinicId, setClinicId] = useState('');
  const price = useApi<EffectivePrice | null>(
    detail.data ? `/catalog/items/${itemId}/price${clinicId ? `?clinicId=${clinicId}` : ''}` : null,
  );
  const clinics = useApi<{ items: Clinic[]; total: number }>(
    `/orgs/${orgId}/clinics?includeInactive=false&page=1&pageSize=200`,
  );
  const { error, busy, run } = useMutation();
  const [showRetire, setShowRetire] = useState(false);
  const [retireReason, setRetireReason] = useState('');
  const [showReactivate, setShowReactivate] = useState(false);
  const refreshDetail = () => {
    detail.refresh();
    price.refresh();
  };
  const [name, setName] = useState<string | null>(null);

  if (detail.loading)
    return (
      <Page title={t.catalogItem} eyebrow={t.navGroupCases}>
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
          <Skeleton lines={4} />
        </div>
      </Page>
    );
  if (detail.error || !detail.data)
    return (
      <Page title={t.catalogItem} eyebrow={t.navGroupCases}>
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <ErrorBox error={detail.error} onRetry={detail.refresh} />
        </div>
      </Page>
    );
  const item = detail.data;
  const money = (value: number) => formatMoney(value, item.currency, lang);
  const nameValue = name ?? item.name;
  const nameDirty = name !== null && name !== item.name;
  const nameInvalid = nameDirty && nameValue.trim().length < 2;
  const categoryLabel = item.category === 'General' ? t.general : item.category;

  return (
    <Page
      title={item.name}
      eyebrow={<span className="tnum" dir="ltr">{item.code}</span>}
      description={
        <span className="flex flex-wrap items-center gap-2">
          <Pill tone="info">{categoryLabel}</Pill>
          <span className="inline-flex items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5">
            <span dir="ltr" className="tnum text-sm font-bold">{money(item.basePrice)}</span>
            <span dir="ltr" className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.65rem] font-bold uppercase tracking-wide text-[var(--accent-ink)]">{item.currency}</span>
          </span>
        </span>
      }
      actions={
        <>
          <Pill tone={item.isActive ? 'ok' : 'mute'}>{item.isActive ? t.connected : t.retired}</Pill>
          {item.isActive ? (
            <SecondaryButton
              disabled={busy}
              onClick={() => {
                setRetireReason('');
                setShowRetire(true);
              }}
            >
              {t.retire}
            </SecondaryButton>
          ) : (
            <ActionButton disabled={busy} onClick={() => setShowReactivate(true)}>
              {t.reactivate}
            </ActionButton>
          )}
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {error ? <ErrorBox error={error} /> : null}
        {showRetire ? (
          <ReasonDialog
            title={t.retire}
            reasonLabel={t.reason}
            tooShortLabel={t.reasonTooShort}
            reason={retireReason}
            onReasonChange={setRetireReason}
            confirmLabel={t.retire}
            cancelLabel={t.cancel}
            busy={busy}
            onConfirm={() =>
              void run(
                () => api(`/catalog/items/${itemId}/retire`, { method: 'PATCH', body: JSON.stringify({ reason: retireReason.trim() }) }),
                refreshDetail,
              ).then((ok) => {
                if (ok) setShowRetire(false);
              })
            }
            onCancel={() => setShowRetire(false)}
          />
        ) : null}
        {showReactivate ? (
          <ConfirmDialog
            title={t.reactivate}
            body={<span className="tnum">{item.code} · {item.name}</span>}
            confirmLabel={t.reactivate}
            cancelLabel={t.cancel}
            danger={false}
            busy={busy}
            onConfirm={() =>
              void run(() => api(`/catalog/items/${itemId}/reactivate`, { method: 'PATCH' }), refreshDetail).then((ok) => {
                if (ok) setShowReactivate(false);
              })
            }
            onCancel={() => setShowReactivate(false)}
          />
        ) : null}
        <Section title={t.details} hint={t.code}>
          <div className="grid gap-3 lg:grid-cols-[minmax(0,20rem)_minmax(0,1fr)]">
            <form
              className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
              onSubmit={(e) => {
                e.preventDefault();
                if (name === null || nameInvalid) return;
                void run(() =>
                  api(`/catalog/items/${itemId}`, {
                    method: 'PUT',
                    body: JSON.stringify({
                      name, category: item.category, unit: item.unit,
                      basePrice: item.basePrice, currency: item.currency, description: item.description ?? null,
                    }),
                  }).then(() => setName(null)),
                  refreshDetail,
                );
              }}
            >
              <Field label={t.catalogItem}>
                <TextInput
                  value={nameValue}
                  onChange={(e) => setName(e.target.value)}
                  aria-invalid={nameInvalid || undefined}
                  className={nameInvalid ? 'border-[var(--err)]! focus:border-[var(--err)]! focus:ring-[var(--err-soft)]!' : undefined}
                />
              </Field>
              <div className="mt-2 flex min-h-[2.75rem] flex-wrap items-center justify-between gap-2">
                <p aria-live="polite" className="text-xs st-err">{nameInvalid ? t.errValidation : ''}</p>
                {nameDirty ? (
                  <ActionButton type="submit" disabled={busy || nameInvalid}>
                    {t.save}
                  </ActionButton>
                ) : null}
              </div>
            </form>
            <dl className="grid gap-2 sm:grid-cols-2">
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <dt className="text-[0.7rem] font-semibold uppercase tracking-wide st-faint">{t.code}</dt>
                <dd className="mt-1">
                  <span dir="ltr" className="tnum inline-flex min-h-[1.75rem] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2 text-xs font-bold">{item.code}</span>
                </dd>
              </div>
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <dt className="text-[0.7rem] font-semibold uppercase tracking-wide st-faint">{t.category}</dt>
                <dd className="mt-1"><Pill tone="info">{categoryLabel}</Pill></dd>
              </div>
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <dt className="text-[0.7rem] font-semibold uppercase tracking-wide st-faint">{t.unit}</dt>
                <dd className="mt-1 truncate text-sm font-semibold" dir="ltr">{item.unit}</dd>
              </div>
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <dt className="text-[0.7rem] font-semibold uppercase tracking-wide st-faint">{t.basePrice}</dt>
                <dd className="mt-1">
                  <span className="inline-flex items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1">
                    <span dir="ltr" className="tnum text-sm font-bold">{money(item.basePrice)}</span>
                    <span dir="ltr" className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.65rem] font-bold uppercase tracking-wide text-[var(--accent-ink)]">{item.currency}</span>
                  </span>
                </dd>
              </div>
            </dl>
          </div>
          {item.description ? <p className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm st-mute">{item.description}</p> : null}
        </Section>

        <Section title={t.effectivePrice} hint={t.basis}>
          <div className="mb-3 max-w-lg">
            <Field label={t.clinic}>
              <Select
                aria-label={t.clinic}
                value={clinicId}
                onChange={(e) => {
                  setClinicId(e.target.value);
                }}
              >
                <option value="">—</option>
                {(clinics.data?.items ?? []).map((c) => (
                  <option key={c.clinicId} value={c.clinicId}>
                    {c.name}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          {price.loading ? (
            <Skeleton lines={1} />
          ) : price.error ? (
            <ErrorBox error={price.error} onRetry={price.refresh} />
          ) : price.data ? (
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-4">
              <div className="min-w-0">
                <p className="text-[0.7rem] font-semibold uppercase tracking-wide st-faint">{t.unitPrice}</p>
                <p className="mt-1 flex flex-wrap items-baseline gap-2">
                  <span dir="ltr" className="tnum font-display text-3xl font-bold">{formatMoney(price.data.unitPrice, price.data.currency, lang)}</span>
                  <span dir="ltr" className="rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-xs font-bold uppercase tracking-wide text-[var(--accent-ink)]">{price.data.currency}</span>
                </p>
              </div>
              <Pill tone={price.data.fromOverride ? 'warn' : 'info'}>{basisLabel(t, price.data.basis)}</Pill>
            </div>
          ) : (
            <div className="flex items-center gap-3 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-6">
              <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)]">
                <Tag aria-hidden className="h-4 w-4" />
              </span>
              <p className="text-sm st-mute">{clinicId === '' ? t.selectClinic : t.empty}</p>
            </div>
          )}
        </Section>
      </div>
    </Page>
  );
}
