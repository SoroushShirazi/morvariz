// Module 03: staff prescription template directory + shade lookup manager.

import { useMemo, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import {
  Archive, ChevronLeft, ChevronRight, Copy, Plus, RefreshCw, Search, Settings2, SlidersHorizontal, X,
} from 'lucide-react';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { strings } from '../i18n/strings';
import { formatDateTime } from '../i18n/format';
import {
  Button, Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Select, Skeleton, TextArea, TextInput,
} from '../components/ui';
import { useApi } from '../components/useApi';
import {
  newPrescriptionSchema,
  PRESCRIPTION_LANGUAGES,
  type PrescriptionLookupCatalog,
  type PrescriptionLookupOptionView,
  type PrescriptionTemplateDetails,
  type PrescriptionTemplatePage,
  type PrescriptionTemplateSummary,
} from '../components/prescriptions/model';

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'mute' {
  if (status === 'Published') return 'ok';
  if (status === 'Draft') return 'warn';
  if (status === 'Archived') return 'mute';
  return 'mute';
}

function statusLabel(t: Record<string, string>, status: string): string {
  if (status === 'Draft') return t.rxStatusDraft;
  if (status === 'Published') return t.rxStatusPublished;
  if (status === 'Archived') return t.rxStatusArchived;
  return status;
}

function languageName(code: string): string {
  switch (code) {
    case 'fa': return 'فارسی';
    case 'ar': return 'العربية';
    case 'de': return 'Deutsch';
    case 'ru': return 'Русский';
    default: return 'English';
  }
}

function LookupOptionRow({
  orgId,
  option,
  systems,
  onSaved,
}: {
  orgId: string;
  option: PrescriptionLookupOptionView;
  systems: PrescriptionLookupOptionView[];
  onSaved: () => void;
}) {
  const { t, lang } = useLang();
  const [editing, setEditing] = useState(false);
  const [name, setName] = useState(option.name);
  const [sortOrder, setSortOrder] = useState(String(option.sortOrder));
  const [isActive, setIsActive] = useState(option.isActive);
  const [parentCode, setParentCode] = useState(option.parentCode ?? '');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function save() {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/prescriptions/lookups/options/${option.optionId}`, {
        method: 'PUT',
        body: JSON.stringify({
          kind: option.kind,
          code: option.code,
          name: name.trim(),
          parentCode: option.kind === 'ShadeValue' ? parentCode || null : null,
          sortOrder: Number(sortOrder) || 0,
          isActive,
        }),
      });
      setEditing(false);
      onSaved();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function toggleActive() {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/prescriptions/lookups/options/${option.optionId}`, {
        method: 'PUT',
        body: JSON.stringify({
          kind: option.kind,
          code: option.code,
          name: option.name,
          parentCode: option.parentCode ?? null,
          sortOrder: option.sortOrder,
          isActive: !option.isActive,
        }),
      });
      onSaved();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  if (!editing) {
    return (
      <li className="flex min-w-0 flex-wrap items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-1.5">
            <Pill tone={option.kind === 'ShadeSystem' ? 'info' : 'mute'}>
              {option.kind === 'ShadeSystem' ? t.rxLookupKindSystem : t.rxLookupKindValue}
            </Pill>
            <span className="break-all font-semibold">{option.name}</span>
            <code className="break-all text-[0.6875rem] st-mute" dir="ltr">{option.code}</code>
            {!option.isActive ? <Pill tone="warn">{t.rxLookupActive} — {t.rxNo}</Pill> : null}
          </div>
          <p className="mt-0.5 text-[0.6875rem] st-faint">
            {option.parentCode ? `${t.rxLookupParent}: ${option.parentCode} · ` : ''}
            {t.rxLookupSort}: {option.sortOrder}
          </p>
        </div>
        <SecondaryButton type="button" disabled={busy} onClick={() => setEditing(true)} className="!min-h-[44px] px-2.5 text-xs">
          {t.rxInspector}
        </SecondaryButton>
        <SecondaryButton type="button" disabled={busy} onClick={() => void toggleActive()} className="!min-h-[44px] px-2.5 text-xs">
          {option.isActive ? t.rxNo : t.rxYes}
        </SecondaryButton>
        {error ? <div className="w-full"><ErrorBox error={error} /></div> : null}
      </li>
    );
  }

  return (
    <li className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--surface-tint)] p-3 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <Pill tone={option.kind === 'ShadeSystem' ? 'info' : 'mute'}>
          {option.kind === 'ShadeSystem' ? t.rxLookupKindSystem : t.rxLookupKindValue}
        </Pill>
        <code className="text-xs st-mute" dir="ltr">{option.code}</code>
      </div>
      <div className="grid gap-2 sm:grid-cols-2">
        <label className="flex flex-col gap-1 text-xs font-semibold">
          {t.rxLookupNamePh}
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={120} />
        </label>
        <label className="flex flex-col gap-1 text-xs font-semibold">
          {t.rxLookupSort}
          <TextInput type="number" dir="ltr" value={sortOrder} onChange={(e) => setSortOrder(e.target.value)} />
        </label>
        {option.kind === 'ShadeValue' ? (
          <label className="flex flex-col gap-1 text-xs font-semibold sm:col-span-2">
            {t.rxLookupParent}
            <Select value={parentCode} onChange={(e) => setParentCode(e.target.value)}>
              <option value="">{t.rxLookupParentPlaceholder}</option>
              {systems.map((sys) => (
                <option key={sys.optionId} value={sys.code}>{sys.name} ({sys.code})</option>
              ))}
            </Select>
          </label>
        ) : null}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-2 text-xs font-semibold">
          <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
          {t.rxLookupActive}
        </label>
        <div className="flex flex-wrap gap-2">
          <SecondaryButton type="button" onClick={() => { setEditing(false); setError(null); }}>{t.rxCancel}</SecondaryButton>
          <Button type="button" disabled={busy || !name.trim()} onClick={() => void save()}>{busy ? t.rxSaving : t.rxSave}</Button>
        </div>
      </div>
      {error ? <ErrorBox error={error} /> : null}
      <span className="sr-only">{lang}</span>
    </li>
  );
}

function LookupManager({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const lookups = useApi<PrescriptionLookupCatalog>(`/orgs/${orgId}/prescriptions/lookups`);
  const [kind, setKind] = useState<'ShadeSystem' | 'ShadeValue'>('ShadeValue');
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [parentCode, setParentCode] = useState('');
  const [sortOrder, setSortOrder] = useState('100');
  const [isActive, setIsActive] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);

  const options = lookups.data?.options ?? [];
  const systems = options.filter((o) => o.kind === 'ShadeSystem');
  const activeSystems = systems.filter((s) => s.isActive);

  async function addOption(e: FormEvent) {
    e.preventDefault();
    if (busy || !code.trim() || !name.trim()) return;
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      await api(`/orgs/${orgId}/prescriptions/lookups/options`, {
        method: 'POST',
        body: JSON.stringify({
          kind,
          code: code.trim(),
          name: name.trim(),
          parentCode: kind === 'ShadeValue' ? parentCode || null : null,
          sortOrder: Number(sortOrder) || 0,
          isActive,
        }),
      });
      setCode('');
      setName('');
      setSortOrder('100');
      setSaved(true);
      lookups.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  function afterSaved() {
    setSaved(true);
    lookups.refresh();
  }

  return (
    <Section
      anchor="rx-lookups"
      title={t.rxLookupTitle}
      hint={t.rxLookupHint}
      action={
        <SecondaryButton type="button" onClick={lookups.refresh} className="text-xs">
          <RefreshCw aria-hidden className="h-3.5 w-3.5" />
          {t.rxRefresh}
        </SecondaryButton>
      }
    >
      <div className="grid min-w-0 gap-4 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)]">
        <form onSubmit={(e) => void addOption(e)} className="flex min-w-0 flex-col gap-2.5 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <h3 className="text-sm font-bold">{t.rxLookupAdd}</h3>
          <div className="grid gap-2 sm:grid-cols-2">
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxLookupKind}
              <Select value={kind} onChange={(e) => setKind(e.target.value as 'ShadeSystem' | 'ShadeValue')}>
                <option value="ShadeValue">{t.rxLookupKindValue}</option>
                <option value="ShadeSystem">{t.rxLookupKindSystem}</option>
              </Select>
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxLookupSort}
              <TextInput type="number" dir="ltr" value={sortOrder} onChange={(e) => setSortOrder(e.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxLookupCodePh}
              <TextInput
                value={code}
                dir="ltr"
                maxLength={64}
                placeholder={t.rxLookupCodePh}
                onChange={(e) => setCode(e.target.value)}
              />
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxLookupNamePh}
              <TextInput value={name} maxLength={120} onChange={(e) => setName(e.target.value)} />
            </label>
            {kind === 'ShadeValue' ? (
              <label className="flex flex-col gap-1 text-xs font-semibold sm:col-span-2">
                {t.rxLookupParent}
                <Select value={parentCode} onChange={(e) => setParentCode(e.target.value)}>
                  <option value="">{t.rxLookupParentPlaceholder}</option>
                  {activeSystems.map((sys) => (
                    <option key={sys.optionId} value={sys.code}>{sys.name} ({sys.code})</option>
                  ))}
                </Select>
              </label>
            ) : null}
          </div>
          <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-2 text-xs font-semibold">
            <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} className="h-4 w-4 accent-[var(--accent)]" />
            {t.rxLookupActive}
          </label>
          {error ? <ErrorBox error={error} /> : null}
          {saved ? <p role="status" className="text-xs font-semibold text-[var(--ok)]">{t.rxLookupSaved}</p> : null}
          <Button
            type="submit"
            disabled={busy || !code.trim() || !name.trim() || (kind === 'ShadeValue' && !parentCode)}
            className="self-start"
          >
            <Plus aria-hidden className="h-4 w-4" />
            {busy ? t.rxSaving : t.rxLookupAdd}
          </Button>
        </form>
        <div className="min-w-0">
          {lookups.loading && !lookups.data ? (
            <Skeleton lines={4} />
          ) : lookups.error && !lookups.data ? (
            <ErrorBox error={lookups.error} onRetry={lookups.refresh} />
          ) : options.length === 0 ? (
            <Empty>{t.rxNoLookupOptions}</Empty>
          ) : (
            <>
              <h3 className="mb-2 text-xs font-bold uppercase tracking-wide st-mute">
                {t.rxLookupOptions} · {options.length}
              </h3>
              <ul className="flex max-h-[460px] min-w-0 flex-col gap-1.5 overflow-y-auto pe-1">
                {options.map((option) => (
                  <LookupOptionRow
                    key={option.optionId}
                    orgId={orgId}
                    option={option}
                    systems={systems}
                    onSaved={afterSaved}
                  />
                ))}
              </ul>
            </>
          )}
        </div>
      </div>
      <span className="sr-only">{lang}</span>
    </Section>
  );
}

export function PrescriptionTemplatesPage() {
  const { orgId = '' } = useParams();
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const [status, setStatus] = useState('');
  const [category, setCategory] = useState('');
  const [searchDraft, setSearchDraft] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const [showLookups, setShowLookups] = useState(false);
  const [duplicatingId, setDuplicatingId] = useState<string | null>(null);
  const [archivingId, setArchivingId] = useState<string | null>(null);
  const [mutatingId, setMutatingId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<unknown>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [productCategory, setProductCategory] = useState('Crown');
  const [defaultLanguage, setDefaultLanguage] = useState('fa');
  const [supported, setSupported] = useState<string[]>(['fa', 'en']);
  const [createBusy, setCreateBusy] = useState(false);
  const [createError, setCreateError] = useState<unknown>(null);
  const [dupCode, setDupCode] = useState('');
  const [dupName, setDupName] = useState('');

  const queryString = useMemo(() => {
    const qs = new URLSearchParams();
    if (status) qs.set('status', status);
    if (category) qs.set('category', category);
    if (search) qs.set('search', search);
    qs.set('page', String(page));
    qs.set('pageSize', '20');
    return qs.toString();
  }, [status, category, search, page]);

  const list = useApi<PrescriptionTemplatePage>(orgId ? `/orgs/${orgId}/prescriptions/templates?${queryString}` : null);
  const lookups = useApi<PrescriptionLookupCatalog>(orgId ? `/orgs/${orgId}/prescriptions/lookups` : null);
  const templates = list.data?.items ?? [];
  const total = list.data?.total ?? 0;
  const pageSize = list.data?.pageSize ?? 20;
  const pages = Math.max(1, Math.ceil(total / pageSize));
  const categories = lookups.data?.productCategories ?? [];

  function toggleSupported(langCode: string) {
    setSupported((prev) => {
      if (prev.includes(langCode)) {
        if (prev.length === 1) return prev;
        const next = prev.filter((c) => c !== langCode);
        if (defaultLanguage === langCode) setDefaultLanguage(next[0] ?? 'fa');
        return next;
      }
      return PRESCRIPTION_LANGUAGES.filter((c) => c === langCode || prev.includes(c));
    });
  }

  async function createTemplate(e: FormEvent) {
    e.preventDefault();
    if (createBusy || !code.trim() || !name.trim()) return;
    setCreateBusy(true);
    setCreateError(null);
    const langs = supported.includes(defaultLanguage) ? supported : [defaultLanguage, ...supported];
    const nameTranslations: Record<string, string> = {};
    const descriptionTranslations: Record<string, string> = {};
    const sectionLabels: Record<string, string> = {};
    for (const l of langs) {
      const dict = strings[(PRESCRIPTION_LANGUAGES.includes(l as typeof PRESCRIPTION_LANGUAGES[number]) ? l : 'en') as keyof typeof strings] ?? strings.en;
      nameTranslations[l] = name.trim();
      descriptionTranslations[l] = description.trim();
      sectionLabels[l] = dict.rxOverview;
    }
    const schema = newPrescriptionSchema({
      name: name.trim(),
      description: description.trim(),
      productCategory,
      defaultLanguage,
      supportedLanguages: langs,
      nameTranslations,
      descriptionTranslations,
      sectionLabels,
    });
    try {
      const created = await api<PrescriptionTemplateDetails>(`/orgs/${orgId}/prescriptions/templates`, {
        method: 'POST',
        body: JSON.stringify({ code: code.trim(), schema }),
      });
      setCreating(false);
      navigate(`/org/${orgId}/prescriptions/${created.template.templateId}`);
    } catch (err) {
      setCreateError(err);
    } finally {
      setCreateBusy(false);
    }
  }

  async function archiveTemplate(templateId: string) {
    if (mutatingId) return;
    setMutatingId(templateId);
    setActionError(null);
    try {
      await api(`/orgs/${orgId}/prescriptions/templates/${templateId}/archive`, { method: 'POST' });
      setArchivingId(null);
      list.refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setMutatingId(null);
    }
  }

  async function duplicateTemplate(templateId: string) {
    if (mutatingId || !dupCode.trim()) return;
    setMutatingId(templateId);
    setActionError(null);
    try {
      const created = await api<PrescriptionTemplateDetails>(`/orgs/${orgId}/prescriptions/templates/${templateId}/duplicate`, {
        method: 'POST',
        body: JSON.stringify({ code: dupCode.trim(), name: dupName.trim() || null }),
      });
      setDuplicatingId(null);
      navigate(`/org/${orgId}/prescriptions/${created.template.templateId}`);
    } catch (err) {
      setActionError(err);
    } finally {
      setMutatingId(null);
    }
  }

  function startDuplicate(tpl: PrescriptionTemplateSummary) {
    setDuplicatingId(tpl.templateId);
    setArchivingId(null);
    setDupCode(`${tpl.code}-COPY`.slice(0, 40));
    setDupName(`${tpl.name} — ${t.rxDuplicateTemplate}`.slice(0, 120));
    setActionError(null);
  }

  return (
    <Page
      title={t.rxTemplatesTitle}
      eyebrow={t.rxNavTitle}
      description={t.rxTemplatesHint}
      actions={
        <div className="flex flex-wrap gap-2">
          <SecondaryButton type="button" onClick={() => setShowLookups((v) => !v)}>
            <SlidersHorizontal aria-hidden className="h-4 w-4" />
            {t.rxLookupTitle}
          </SecondaryButton>
          <SecondaryButton type="button" onClick={list.refresh}>
            <RefreshCw aria-hidden className="h-4 w-4" />
            {t.rxRefresh}
          </SecondaryButton>
          <Button type="button" onClick={() => { setCreating((v) => !v); setCreateError(null); }}>
            <Plus aria-hidden className="h-4 w-4" />
            {t.rxNewTemplate}
          </Button>
        </div>
      }
    >
      {showLookups && orgId ? <LookupManager orgId={orgId} /> : null}

      {creating ? (
        <Section
          title={t.rxCreateTemplate}
          action={
            <button
              type="button"
              aria-label={t.rxCancel}
              onClick={() => setCreating(false)}
              className="grid h-11 w-11 place-items-center rounded-full border border-[var(--border)] hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
            >
              <X aria-hidden className="h-4 w-4" />
            </button>
          }
        >
          <form onSubmit={(e) => void createTemplate(e)} className="grid min-w-0 gap-3 md:grid-cols-2">
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxTemplateCode}
              <TextInput
                value={code}
                dir="ltr"
                required
                maxLength={40}
                placeholder="ZIR-CROWN-01"
                onChange={(e) => setCode(e.target.value.toUpperCase())}
              />
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxTemplateName}
              <TextInput value={name} required maxLength={120} onChange={(e) => setName(e.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold md:col-span-2">
              {t.rxTemplateDescription}
              <TextArea value={description} maxLength={500} onChange={(e) => setDescription(e.target.value)} />
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxTemplateCategory}
              <Select value={productCategory} onChange={(e) => setProductCategory(e.target.value)}>
                {(categories.length > 0 ? categories : ['Crown', 'Bridge', 'Veneer', 'Implant', 'Denture', 'Orthodontic', 'Other']).map((cat) => (
                  <option key={cat} value={cat}>{cat}</option>
                ))}
              </Select>
            </label>
            <label className="flex flex-col gap-1 text-xs font-semibold">
              {t.rxDefaultLanguage}
              <Select
                value={defaultLanguage}
                onChange={(e) => {
                  const next = e.target.value;
                  setDefaultLanguage(next);
                  setSupported((prev) => (prev.includes(next) ? prev : [...prev, next]));
                }}
              >
                {PRESCRIPTION_LANGUAGES.map((l) => (
                  <option key={l} value={l}>{languageName(l)} ({l})</option>
                ))}
              </Select>
            </label>
            <fieldset className="min-w-0 md:col-span-2">
              <legend className="mb-1.5 text-xs font-semibold">{t.rxSupportedLanguages}</legend>
              <div className="flex flex-wrap gap-1.5">
                {PRESCRIPTION_LANGUAGES.map((l) => {
                  const checked = supported.includes(l);
                  return (
                    <label
                      key={l}
                      className={`inline-flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-pill)] border px-3.5 text-xs font-semibold ${
                        checked
                          ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                          : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                      }`}
                    >
                      <input type="checkbox" checked={checked} onChange={() => toggleSupported(l)} className="h-4 w-4 accent-[var(--accent)]" />
                      {languageName(l)} ({l})
                    </label>
                  );
                })}
              </div>
            </fieldset>
            {createError ? <div className="md:col-span-2"><ErrorBox error={createError} /></div> : null}
            <div className="flex flex-wrap gap-2 md:col-span-2">
              <Button type="submit" disabled={createBusy || !code.trim() || !name.trim()}>
                {createBusy ? t.rxSaving : t.rxCreateTemplate}
              </Button>
              <SecondaryButton type="button" onClick={() => setCreating(false)}>{t.rxCancel}</SecondaryButton>
            </div>
          </form>
        </Section>
      ) : null}

      <Section
        title={t.rxTemplatesTitle}
        hint={total > 0 ? `${total}` : undefined}
        action={
          <form
            className="flex min-w-0 flex-wrap items-center gap-1.5"
            onSubmit={(e) => { e.preventDefault(); setSearch(searchDraft.trim()); setPage(1); }}
          >
            <div className="relative min-w-[170px] flex-1">
              <Search aria-hidden className="pointer-events-none absolute start-2.5 top-1/2 h-4 w-4 -translate-y-1/2 st-faint" />
              <TextInput
                value={searchDraft}
                onChange={(e) => setSearchDraft(e.target.value)}
                placeholder={t.rxSearchPh}
                aria-label={t.rxSearch}
                className="!ps-9"
              />
            </div>
            <Select
              value={status}
              aria-label={t.rxFilterStatus}
              className="!w-auto min-w-[120px]"
              onChange={(e) => { setStatus(e.target.value); setPage(1); }}
            >
              <option value="">{t.rxAllStatuses}</option>
              <option value="Draft">{t.rxStatusDraft}</option>
              <option value="Published">{t.rxStatusPublished}</option>
              <option value="Archived">{t.rxStatusArchived}</option>
            </Select>
            <Select
              value={category}
              aria-label={t.rxFilterCategory}
              className="!w-auto min-w-[120px]"
              onChange={(e) => { setCategory(e.target.value); setPage(1); }}
            >
              <option value="">{t.rxAllCategories}</option>
              {categories.map((cat) => (
                <option key={cat} value={cat}>{cat}</option>
              ))}
            </Select>
            <SecondaryButton type="submit" className="!min-h-[44px] px-3 text-xs">{t.rxSearch}</SecondaryButton>
          </form>
        }
      >
        {actionError ? <div className="mb-3"><ErrorBox error={actionError} /></div> : null}
        {list.loading && !list.data ? (
          <Skeleton lines={5} />
        ) : list.error && !list.data ? (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        ) : templates.length === 0 ? (
          <Empty
            title={t.rxEmptyTemplates}
            action={<Button type="button" onClick={() => setCreating(true)}><Plus aria-hidden className="h-4 w-4" />{t.rxNewTemplate}</Button>}
          >
            {t.rxEmptyTemplates}
          </Empty>
        ) : (
          <ul className="grid min-w-0 gap-3">
            {templates.map((tpl) => (
              <li
                key={tpl.templateId}
                className="flex min-w-0 flex-col gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)] sm:p-4"
              >
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Pill tone={statusTone(tpl.status)}>{statusLabel(t, tpl.status)}</Pill>
                      <code className="break-all rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]" dir="ltr">{tpl.code}</code>
                      <span className="text-[0.6875rem] st-mute">{tpl.productCategory}</span>
                    </div>
                    <h3 className="mt-1.5 break-words text-base font-bold">{tpl.name}</h3>
                    {tpl.description ? <p className="mt-0.5 break-words text-xs st-mute">{tpl.description}</p> : null}
                    <p className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-1 text-[0.6875rem] st-faint">
                      <span>{t.rxSectionCount.replace('{n}', String(tpl.sectionCount))}</span>
                      <span>{t.rxFieldCount.replace('{n}', String(tpl.fieldCount))}</span>
                      <span>{t.rxDefaultLanguage}: {tpl.defaultLanguage.toUpperCase()}</span>
                      <span>{t.rxSupportedLanguages}: {tpl.supportedLanguages.join(', ')}</span>
                    </p>
                    <p className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[0.6875rem]">
                      <span className={tpl.currentPublishedVersionNumber ? 'font-semibold text-[var(--ok)]' : 'st-faint'}>
                        {tpl.currentPublishedVersionNumber
                          ? `${t.rxCurrentPublished}: ${t.rxVersionN.replace('{n}', String(tpl.currentPublishedVersionNumber))}`
                          : t.rxNoPublishedVersion}
                      </span>
                      <span className={tpl.draftVersionNumber ? 'font-semibold text-[var(--warn)]' : 'st-faint'}>
                        {tpl.draftVersionNumber
                          ? `${t.rxCurrentDraft}: ${t.rxVersionN.replace('{n}', String(tpl.draftVersionNumber))}`
                          : t.rxNoDraftVersion}
                      </span>
                      <span className="tnum st-faint">{formatDateTime(tpl.updatedAtUtc, lang)}</span>
                    </p>
                  </div>
                  <div className="flex w-full flex-wrap gap-1.5 sm:w-auto">
                    <Link
                      to={`/org/${orgId}/prescriptions/${tpl.templateId}`}
                      className="inline-flex min-h-[44px] flex-1 items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-3 text-xs font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] hover:bg-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none"
                    >
                      <Settings2 aria-hidden className="h-3.5 w-3.5" />
                      {t.rxOpenBuilder}
                    </Link>
                    <SecondaryButton type="button" onClick={() => startDuplicate(tpl)} className="!min-h-[44px] px-2.5 text-xs">
                      <Copy aria-hidden className="h-3.5 w-3.5" />
                      {t.rxDuplicateTemplate}
                    </SecondaryButton>
                    {tpl.status !== 'Archived' ? (
                      <SecondaryButton
                        type="button"
                        onClick={() => { setArchivingId(tpl.templateId); setDuplicatingId(null); setActionError(null); }}
                        className="!min-h-[44px] px-2.5 text-xs"
                      >
                        <Archive aria-hidden className="h-3.5 w-3.5" />
                        {t.rxArchiveTemplate}
                      </SecondaryButton>
                    ) : null}
                  </div>
                </div>

                {duplicatingId === tpl.templateId ? (
                  <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--surface-tint)] p-3">
                    <div className="grid gap-2 sm:grid-cols-2">
                      <label className="flex flex-col gap-1 text-xs font-semibold">
                        {t.rxDuplicateCode}
                        <TextInput value={dupCode} dir="ltr" maxLength={40} onChange={(e) => setDupCode(e.target.value.toUpperCase())} />
                      </label>
                      <label className="flex flex-col gap-1 text-xs font-semibold">
                        {t.rxDuplicateName}
                        <TextInput value={dupName} maxLength={120} onChange={(e) => setDupName(e.target.value)} />
                      </label>
                    </div>
                    <div className="flex flex-wrap gap-2">
                      <Button type="button" disabled={mutatingId === tpl.templateId || !dupCode.trim()} onClick={() => void duplicateTemplate(tpl.templateId)}>
                        {mutatingId === tpl.templateId ? t.rxSaving : t.rxDuplicateTemplate}
                      </Button>
                      <SecondaryButton type="button" onClick={() => setDuplicatingId(null)}>{t.rxCancel}</SecondaryButton>
                    </div>
                  </div>
                ) : null}

                {archivingId === tpl.templateId ? (
                  <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3">
                    <p className="text-xs font-semibold">{t.rxArchiveConfirm}</p>
                    <div className="flex flex-wrap gap-2">
                      <Button type="button" disabled={mutatingId === tpl.templateId} onClick={() => void archiveTemplate(tpl.templateId)}>
                        {mutatingId === tpl.templateId ? t.rxSaving : t.rxArchiveTemplate}
                      </Button>
                      <SecondaryButton type="button" onClick={() => setArchivingId(null)}>{t.rxCancel}</SecondaryButton>
                    </div>
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
        )}
        {pages > 1 ? (
          <div className="mt-4 flex items-center justify-center gap-2">
            <SecondaryButton type="button" disabled={page <= 1} onClick={() => setPage((p) => Math.max(1, p - 1))} aria-label={t.rxPrevious}>
              <ChevronLeft aria-hidden className="h-4 w-4 rtl:rotate-180" />
            </SecondaryButton>
            <span className="tnum text-xs st-mute">{page} / {pages}</span>
            <SecondaryButton type="button" disabled={page >= pages} onClick={() => setPage((p) => Math.min(pages, p + 1))} aria-label={t.rxNext}>
              <ChevronRight aria-hidden className="h-4 w-4 rtl:rotate-180" />
            </SecondaryButton>
          </div>
        ) : null}
      </Section>
    </Page>
  );
}
