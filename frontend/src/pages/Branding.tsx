// Feature 40: organization branding management (staff, branding.read/manage).
// Draft editing, validation, atomic publication, logo workflow, custom
// domains, email preview and publication history. Every mutation goes
// through the authorized API with the current draft version; 403/409 are
// surfaced honestly and nothing claims success before the server confirms.

import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router';
import { api, apiDownload, apiUpload, ApiError } from '../api/client';
import { LANGS, LANG_NAMES, useLang, type Lang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import { Button, ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton, TextInput } from '../components/ui';
import { useApi } from '../components/useApi';

interface LogoRef {
  assetId: string;
  fileName: string;
  contentType: string;
}

interface DraftView {
  orgId: string;
  displayName: string;
  shortName?: string | null;
  welcomeText?: string | null;
  primaryLogo?: LogoRef | null;
  darkLogo?: LogoRef | null;
  compactLogo?: LogoRef | null;
  favicon?: LogoRef | null;
  primaryColor?: string | null;
  secondaryColor?: string | null;
  accentColor?: string | null;
  themeMode: string;
  emailDisplayName?: string | null;
  emailFooterText?: string | null;
  emailUseBrandAccent: boolean;
  draftVersion: number;
  publishedVersion: number;
  updatedAtUtc: string;
}

interface Issue {
  field: string;
  severity: string;
  code: string;
  message: string;
  suggestion?: string | null;
}

interface DomainView {
  domainId: string;
  host: string;
  status: string;
  challengeName?: string | null;
  challengeValue?: string | null;
  challengeExpiresAtUtc?: string | null;
  attemptCount: number;
  lastAttemptAtUtc?: string | null;
  lastAttemptResult?: string | null;
  verifiedAtUtc?: string | null;
  canActivate: boolean;
  createdAtUtc: string;
}

const VARIANTS = ['primary', 'dark', 'compact', 'favicon'] as const;

export function BrandingPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const navigate = useNavigate();
  const draft = useApi<DraftView>(orgId ? `/orgs/${orgId}/branding` : null);
  const domains = useApi<DomainView[]>(orgId ? `/orgs/${orgId}/branding/domains` : null);
  const history = useApi<{ version: number; publishedAtUtc: string }[]>(
    orgId ? `/orgs/${orgId}/branding/publications` : null,
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [notice, setNotice] = useState<string | null>(null);
  // Unsaved branding edits used to vanish on any sidebar click. Identity and
  // colour sections report dirtiness here; leaving is confirmed first and a
  // reload/close gets the native beforeunload guard.
  const [dirtyParts, setDirtyParts] = useState({ identity: false, colors: false });
  const [pendingTo, setPendingTo] = useState<string | null>(null);
  const [freshDraft, setFreshDraft] = useState<DraftView | null>(null);
  const dirty = dirtyParts.identity || dirtyParts.colors;
  const markDirty = useCallback(
    (part: 'identity' | 'colors', value: boolean) =>
      setDirtyParts((p) => (p[part] === value ? p : { ...p, [part]: value })),
    [],
  );
  const markIdentityDirty = useCallback((value: boolean) => markDirty('identity', value), [markDirty]);
  const markColorsDirty = useCallback((value: boolean) => markDirty('colors', value), [markDirty]);

  useEffect(() => {
    if (!dirty) return;
    const onBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    const onClick = (event: MouseEvent) => {
      if (
        event.defaultPrevented || event.button !== 0 ||
        event.metaKey || event.ctrlKey || event.shiftKey || event.altKey
      ) return;
      const anchor = event.target instanceof Element ? event.target.closest('a[href]') : null;
      if (!(anchor instanceof HTMLAnchorElement)) return;
      if (anchor.target && anchor.target !== '_self') return;
      if (anchor.hasAttribute('download')) return;
      const url = new URL(anchor.href, window.location.href);
      if (url.origin !== window.location.origin) return;
      const samePage = url.pathname === window.location.pathname && url.search === window.location.search;
      if (samePage) return;
      event.preventDefault();
      event.stopPropagation();
      setPendingTo(`${url.pathname}${url.search}${url.hash}`);
    };
    window.addEventListener('beforeunload', onBeforeUnload);
    // Capture phase: stop React Router's click handler before it navigates.
    document.addEventListener('click', onClick, true);
    return () => {
      window.removeEventListener('beforeunload', onBeforeUnload);
      document.removeEventListener('click', onClick, true);
    };
  }, [dirty]);

  const forbidden = draft.error instanceof ApiError && draft.error.problem.status === 403;

  if (draft.loading && !draft.data) return <Page title={t.brTitle}><Skeleton lines={5} /></Page>;
  if (draft.error && !draft.data) {
    return (
      <Page title={t.brTitle}>
        <ErrorBox error={draft.error} onRetry={draft.refresh} />
        {forbidden ? <p className="mt-2 text-sm st-mute">{t.brForbidden}</p> : null}
      </Page>
    );
  }
  if (!draft.data) return null;
  // A mutation response carries the new draftVersion immediately; use it until
  // the background refresh lands so a quick follow-up action never races the
  // optimistic-version check with a stale version.
  const draftData = freshDraft && freshDraft.draftVersion >= draft.data.draftVersion
    ? freshDraft
    : draft.data;

  async function mutate<T>(fn: () => Promise<T>): Promise<T | null> {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const out = await fn();
      if (out && typeof out === 'object' && 'draftVersion' in (out as object)) {
        setFreshDraft(out as unknown as DraftView);
      }
      draft.refresh();
      domains.refresh();
      history.refresh();
      return out;
    } catch (err) {
      setError(err);
      // A failed mutation can still change server state (e.g. a failed
      // verification records the attempt), so always re-read.
      draft.refresh();
      domains.refresh();
      history.refresh();
      return null;
    } finally {
      setBusy(false);
    }
  }

  return (
    <Page
      title={t.brTitle}
      eyebrow={t.brEyebrow}
      description={t.brHint}
      actions={<SecondaryButton type="button" onClick={() => { draft.refresh(); domains.refresh(); history.refresh(); }}>{t.collabRefresh}</SecondaryButton>}
    >
      <div className="flex flex-col gap-4">
        {notice ? <p role="status" className="text-sm st-ok">{notice}</p> : null}
        {error ? <ErrorBox error={error} /> : null}
        <BrandingStatusCard draft={draftData} />
        <IdentitySection draft={draftData} orgId={orgId!} mutate={mutate} busy={busy} onSaved={setNotice} onDirtyChange={markIdentityDirty} />
        <LogoSection draft={draftData} orgId={orgId!} mutate={mutate} busy={busy} />
        <ColorSection draft={draftData} orgId={orgId!} mutate={mutate} busy={busy} onDirtyChange={markColorsDirty} />
        <PortalPreview draft={draftData} />
        <EmailSection draft={draftData} orgId={orgId!} />
        <DomainSection domains={domains.data ?? []} loading={domains.loading} orgId={orgId!} mutate={mutate} busy={busy} />
        <Section title={t.brSectionHistory} hint={t.brHistoryHint}>
          {history.loading && !history.data ? (
            <Skeleton lines={2} />
          ) : !history.data || history.data.length === 0 ? (
            <Empty>{t.brHistoryEmpty}</Empty>
          ) : (
            <ol className="relative ms-1 flex flex-col gap-2.5 border-s border-[var(--border)] ps-4">
              {history.data.map((h) => (
                <li key={h.version} className="tnum relative flex flex-wrap items-center justify-between gap-2 text-xs">
                  <span aria-hidden className="absolute start-[-1.32rem] top-1 h-2 w-2 rounded-full bg-[var(--ok)] ring-2 ring-[var(--surface)]" />
                  <span className="font-semibold">{t.brVersion.replace('{v}', String(h.version))}</span>
                  <span className="st-faint">{formatDateTime(h.publishedAtUtc, lang)}</span>
                </li>
              ))}
            </ol>
          )}
        </Section>
      </div>
      {pendingTo ? (
        <ConfirmDialog
          title={t.unsavedChangesTitle}
          body={<p>{t.unsavedBrandingBody}</p>}
          confirmLabel={t.discard}
          cancelLabel={t.cancel}
          onConfirm={() => {
            const to = pendingTo;
            setPendingTo(null);
            setDirtyParts({ identity: false, colors: false });
            navigate(to);
          }}
          onCancel={() => setPendingTo(null)}
        />
      ) : null}
    </Page>
  );
}

function BrandingStatusCard({ draft }: { draft: DraftView }) {
  const { t, lang } = useLang();
  const brandHex = draft.primaryColor && /^#[0-9a-fA-F]{6}$/.test(draft.primaryColor) ? draft.primaryColor : 'var(--accent)';
  const initials = (draft.shortName ?? draft.displayName ?? '—').slice(0, 2);
  return (
    <Section title={draft.displayName} hint={t.brPortalUses}>
      <div className="flex flex-wrap items-center gap-3">
        <span
          aria-hidden
          className="flex h-14 w-14 shrink-0 items-center justify-center rounded-[var(--r-md)] font-display text-lg font-bold text-white shadow-[var(--shadow-1)]"
          style={{ background: brandHex }}
        >
          {initials}
        </span>
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-1.5">
            <Pill tone={draft.publishedVersion > 0 ? 'ok' : 'mute'}>
              {draft.publishedVersion > 0 ? `${t.brPublished} ${t.brVersion.replace('{v}', String(draft.publishedVersion))}` : t.brNoPublication}
            </Pill>
            <Pill tone="info">{t.brDraft} v{draft.draftVersion}</Pill>
          </div>
          <p className="tnum mt-1.5 text-xs st-faint">{formatDateTime(draft.updatedAtUtc, lang)}</p>
        </div>
      </div>
    </Section>
  );
}

function IdentitySection({ draft, orgId, mutate, busy, onSaved, onDirtyChange }: {
  draft: DraftView; orgId: string; mutate: <T>(fn: () => Promise<T>) => Promise<T | null>;
  busy: boolean; onSaved: (m: string) => void; onDirtyChange: (dirty: boolean) => void;
}) {
  const { t } = useLang();
  const [displayName, setDisplayName] = useState(draft.displayName);
  const [shortName, setShortName] = useState(draft.shortName ?? '');
  const [welcomeText, setWelcomeText] = useState(draft.welcomeText ?? '');
  const [themeMode, setThemeMode] = useState(draft.themeMode);
  const [emailDisplay, setEmailDisplay] = useState(draft.emailDisplayName ?? '');
  const [emailFooter, setEmailFooter] = useState(draft.emailFooterText ?? '');

  useEffect(() => {
    onDirtyChange(
      displayName !== draft.displayName ||
      shortName !== (draft.shortName ?? '') ||
      welcomeText !== (draft.welcomeText ?? '') ||
      themeMode !== draft.themeMode ||
      emailDisplay !== (draft.emailDisplayName ?? '') ||
      emailFooter !== (draft.emailFooterText ?? ''),
    );
  }, [displayName, shortName, welcomeText, themeMode, emailDisplay, emailFooter, draft, onDirtyChange]);

  async function save(e: FormEvent) {
    e.preventDefault();
    const updated = await mutate(() => api<DraftView>(`/orgs/${orgId}/branding/draft`, {
      method: 'PUT',
      body: JSON.stringify({
        // Empty means "clear": the server maps "" to null and null to "no
        // change", so sending "" is the only way to remove a draft value.
        // Display name is required (1-120), so it stays null when blank.
        displayName: displayName.trim() || null, shortName: shortName.trim(),
        welcomeText: welcomeText.trim(), primaryLogoAssetId: null, darkLogoAssetId: null,
        compactLogoAssetId: null, faviconAssetId: null, primaryColor: null, secondaryColor: null,
        accentColor: null, themeMode, emailDisplayName: emailDisplay.trim(),
        emailFooterText: emailFooter.trim(), emailUseBrandAccent: null,
        expectedDraftVersion: draft.draftVersion,
      }),
    }));
    if (updated) {
      // Adopt the server-normalized values so trimming whitespace does not
      // leave a phantom "unsaved" state after a successful save.
      setDisplayName(updated.displayName);
      setShortName(updated.shortName ?? '');
      setWelcomeText(updated.welcomeText ?? '');
      setThemeMode(updated.themeMode);
      setEmailDisplay(updated.emailDisplayName ?? '');
      setEmailFooter(updated.emailFooterText ?? '');
      onSaved(t.brDraftSaved);
    }
  }

  async function publish() {
    const updated = await mutate(() => api(`/orgs/${orgId}/branding/publish`, {
      method: 'POST',
      body: JSON.stringify({ expectedDraftVersion: draft.draftVersion }),
    }));
    if (updated) onSaved(t.brPublishedOk.replace('{v}', String(draft.publishedVersion + 1)));
  }

  async function validate() {
    const result = await mutate(() => api<{ canPublish: boolean }>(`/orgs/${orgId}/branding/validate`, { method: 'POST' }));
    return result;
  }

  return (
    <Section title={t.brSectionIdentity} hint={t.brIdentityHint}>
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <form onSubmit={save} className="flex flex-col gap-2.5">
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={t.brDisplayName}>
              <TextInput value={displayName} onChange={(e) => setDisplayName(e.target.value)} maxLength={120} aria-label={t.brDisplayName} />
            </Field>
            <Field label={t.brShortName}>
              <TextInput value={shortName} onChange={(e) => setShortName(e.target.value)} maxLength={24} placeholder={t.brShortNamePh} aria-label={t.brShortName} />
            </Field>
          </div>
          <Field label={t.brWelcomeText}>
            <TextInput value={welcomeText} onChange={(e) => setWelcomeText(e.target.value)} maxLength={500} placeholder={t.brWelcomeTextPh} aria-label={t.brWelcomeText} />
          </Field>
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={t.brThemeMode}>
              <Select value={themeMode} onChange={(e) => setThemeMode(e.target.value)} aria-label={t.brThemeMode}>
                <option value="Light">{t.brThemeLight}</option>
                <option value="System">{t.brThemeSystem}</option>
              </Select>
            </Field>
            <Field label={t.brEmailDisplay}>
              <TextInput value={emailDisplay} onChange={(e) => setEmailDisplay(e.target.value)} maxLength={120} aria-label={t.brEmailDisplay} />
            </Field>
          </div>
          <Field label={t.brEmailFooter}>
            <TextInput value={emailFooter} onChange={(e) => setEmailFooter(e.target.value)} maxLength={500} placeholder={t.brEmailFooterPh} aria-label={t.brEmailFooter} />
          </Field>
          <div className="flex flex-wrap gap-2 border-t border-[var(--border)] pt-3">
            <Button type="submit" disabled={busy}>{t.brSaveDraft}</Button>
            <SecondaryButton type="button" disabled={busy} onClick={() => void (async () => { const r = await validate(); if (r) onSaved(t.brCanPublish); })()}>{t.brValidate}</SecondaryButton>
            <SecondaryButton type="button" disabled={busy} onClick={() => void publish()}>{t.brPublish}</SecondaryButton>
          </div>
        </form>
        <aside className="flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 lg:sticky lg:top-20 lg:self-start">
          <p className="text-xs font-semibold st-faint">{t.brSectionPortal}</p>
          <div className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
            <div className="flex items-center gap-2 border-b border-[var(--border)] px-3 py-2">
              <span aria-hidden className="flex h-7 w-7 shrink-0 items-center justify-center rounded-[var(--r-sm)] font-display text-[11px] font-bold text-white" style={{ background: 'var(--accent)' }}>
                {(shortName || displayName || '—').slice(0, 1)}
              </span>
              <span className="truncate text-sm font-bold" dir="auto">{displayName.trim() || draft.displayName}</span>
            </div>
            <div className="p-3">
              <p className="text-xs st-mute" dir="auto">{welcomeText.trim() || t.brWelcomeText}</p>
              <span className="mt-2 inline-flex min-h-[32px] items-center rounded-[var(--r-sm)] bg-[var(--accent)] px-2.5 text-[11px] font-bold text-[var(--on-accent)]">
                {t.brSaveDraft}
              </span>
            </div>
          </div>
          <p className="text-[11px] st-faint">{t.brDraft}</p>
        </aside>
      </div>
    </Section>
  );
}

function useLogoBlob(orgId: string, variant: string, assetId?: string | null) {
  const [url, setUrl] = useState<string | null>(null);
  useEffect(() => {
    setUrl(null);
    if (!assetId) return;
    let cancelled = false;
    let objectUrl: string | null = null;
    void apiDownload(`/orgs/${orgId}/branding/logos/${variant}/content`)
      .then((blob) => {
        if (cancelled) return;
        objectUrl = URL.createObjectURL(blob);
        setUrl(objectUrl);
      })
      .catch(() => undefined);
    return () => {
      cancelled = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [orgId, variant, assetId]);
  return url;
}

function LogoSection({ draft, orgId, mutate, busy }: {
  draft: DraftView; orgId: string; mutate: <T>(fn: () => Promise<T>) => Promise<T | null>; busy: boolean;
}) {
  const { t } = useLang();
  const refs: Record<string, LogoRef | null | undefined> = {
    primary: draft.primaryLogo, dark: draft.darkLogo, compact: draft.compactLogo, favicon: draft.favicon,
  };
  const labels: Record<string, string> = {
    primary: t.brLogoPrimary, dark: t.brLogoDark, compact: t.brLogoCompact, favicon: t.brLogoFavicon,
  };

  async function upload(variant: string, file: File | null) {
    if (!file) return;
    await mutate(async () => {
      const form = new FormData();
      form.append('file', file);
      return apiUpload<DraftView>(
        `/orgs/${orgId}/branding/logos?variant=${variant}&expectedDraftVersion=${draft.draftVersion}`, form);
    });
  }

  async function remove(variant: string) {
    await mutate(() => api<DraftView>(
      `/orgs/${orgId}/branding/logos/${variant}?expectedDraftVersion=${draft.draftVersion}`,
      { method: 'DELETE' }));
  }

  return (
    <Section title={t.brSectionLogo} hint={t.brLogoHint}>
      <ul className="grid gap-2 sm:grid-cols-2">
        {VARIANTS.map((v) => (
          <LogoRow
            key={v} variant={v} label={labels[v]} ref_={refs[v] ?? null}
            orgId={orgId} busy={busy} onUpload={upload} onRemove={remove}
          />
        ))}
      </ul>
      {!draft.primaryLogo ? <p className="mt-2 text-xs st-mute">{t.brNoLogo}</p> : null}
    </Section>
  );
}

function LogoRow({ variant, label, ref_, orgId, busy, onUpload, onRemove }: {
  variant: string; label: string; ref_: LogoRef | null; orgId: string; busy: boolean;
  onUpload: (v: string, f: File | null) => Promise<unknown>; onRemove: (v: string) => Promise<unknown>;
}) {
  const { t } = useLang();
  const url = useLogoBlob(orgId, variant, ref_?.assetId);
  return (
    <li className="flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 transition-colors hover:border-[var(--border-strong)]">
      <div className="flex h-20 items-center justify-center rounded-[var(--r-sm)] border border-dashed border-[var(--border)] bg-[var(--bg)] px-2">
        {url ? (
          <img src={url} alt="" aria-hidden className="max-h-16 max-w-full object-contain" />
        ) : (
          <span aria-hidden className="text-xs st-faint">?</span>
        )}
      </div>
      <div className="min-w-0">
        <span className="block truncate text-xs font-semibold">{label}</span>
        <span className="tnum block truncate text-[10px] st-faint">{ref_?.fileName ?? t.brNoLogo}</span>
      </div>
      <div className="mt-auto flex flex-wrap gap-1.5">
        <label className="inline-flex min-h-[36px] shrink-0 cursor-pointer items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 text-xs font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]">
          <input
            type="file" accept="image/png,image/jpeg" className="sr-only" disabled={busy}
            onChange={(e) => { const f = e.target.files?.[0] ?? null; e.target.value = ''; if (f) void onUpload(variant, f); }}
          />
          {t.brUploadLogo}
        </label>
        {ref_ ? (
          <SecondaryButton type="button" disabled={busy} onClick={() => void onRemove(variant)} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2.5 text-xs">
            {t.brRemoveLogo}
          </SecondaryButton>
        ) : null}
      </div>
    </li>
  );
}

function ColorSection({ draft, orgId, mutate, busy, onDirtyChange }: {
  draft: DraftView; orgId: string; mutate: <T>(fn: () => Promise<T>) => Promise<T | null>;
  busy: boolean; onDirtyChange: (dirty: boolean) => void;
}) {
  const { t } = useLang();
  const [colors, setColors] = useState({ primary: draft.primaryColor ?? '', secondary: draft.secondaryColor ?? '', accent: draft.accentColor ?? '' });
  const [issues, setIssues] = useState<Issue[] | null>(null);

  useEffect(() => {
    onDirtyChange(
      colors.primary !== (draft.primaryColor ?? '') ||
      colors.secondary !== (draft.secondaryColor ?? '') ||
      colors.accent !== (draft.accentColor ?? ''),
    );
  }, [colors, draft, onDirtyChange]);

  async function save(e: FormEvent) {
    e.preventDefault();
    const updated = await mutate(() => api<DraftView>(`/orgs/${orgId}/branding/draft`, {
      method: 'PUT',
      body: JSON.stringify({
        displayName: null, shortName: null, welcomeText: null,
        primaryLogoAssetId: null, darkLogoAssetId: null, compactLogoAssetId: null, faviconAssetId: null,
        primaryColor: colors.primary.trim(), secondaryColor: colors.secondary.trim(),
        accentColor: colors.accent.trim(), themeMode: null,
        emailDisplayName: null, emailFooterText: null, emailUseBrandAccent: null,
        expectedDraftVersion: draft.draftVersion,
      }),
    }));
    if (updated) {
      setColors({
        primary: updated.primaryColor ?? '',
        secondary: updated.secondaryColor ?? '',
        accent: updated.accentColor ?? '',
      });
      const result = await api<{ errors: Issue[]; warnings: Issue[] }>(`/orgs/${orgId}/branding/validate`, { method: 'POST' });
      setIssues([...result.errors, ...result.warnings]);
    }
  }

  const fields = [
    { key: 'primary', label: t.brPrimary, value: colors.primary },
    { key: 'secondary', label: t.brSecondary, value: colors.secondary },
    { key: 'accent', label: t.brAccent, value: colors.accent },
  ] as const;
  const validHex = (v: string) => /^#[0-9a-fA-F]{6}$/.test(v);

  return (
    <Section title={t.brSectionColors} hint={t.brColorsHint}>
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <form onSubmit={save} className="flex flex-col gap-2.5">
          <div className="grid gap-2.5 sm:grid-cols-3">
            {fields.map((f) => (
              <Field key={f.key} label={f.label}>
                <span className="flex items-center gap-2">
                  <input
                    type="color" value={validHex(f.value) ? f.value : '#000000'}
                    onChange={(e) => setColors((c) => ({ ...c, [f.key]: e.target.value }))}
                    aria-label={f.label} className="h-11 w-12 shrink-0 cursor-pointer rounded-[var(--r-sm)] border border-[var(--border)] bg-white p-0.5"
                  />
                  <TextInput
                    value={f.value} onChange={(e) => setColors((c) => ({ ...c, [f.key]: e.target.value }))}
                    placeholder="#rrggbb" maxLength={7} aria-label={`${f.label} hex`} className="tnum"
                  />
                </span>
              </Field>
            ))}
          </div>
          <div className="border-t border-[var(--border)] pt-3">
            <Button type="submit" disabled={busy}>{t.brSaveDraft}</Button>
          </div>
        </form>
        <aside className="flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <p className="text-xs font-semibold st-faint">{t.brSectionColors}</p>
          <div className="grid grid-cols-3 gap-1.5">
            {fields.map((f) => (
              <span key={f.key} className="min-w-0">
                <span
                  aria-hidden
                  className="block h-11 rounded-[var(--r-sm)] border border-[var(--border)]"
                  style={{ background: validHex(f.value) ? f.value : 'var(--surface-2)' }}
                />
                <span className="tnum mt-1 block truncate text-[10px] st-faint" dir="ltr">{f.value || '—'}</span>
              </span>
            ))}
          </div>
          <span className="mt-1 flex flex-wrap gap-1.5">
            <span
              className="inline-flex min-h-[32px] items-center rounded-[var(--r-sm)] px-2.5 text-[11px] font-bold text-white shadow-[var(--shadow-1)]"
              style={{ background: validHex(colors.primary) ? colors.primary : 'var(--accent)' }}
            >
              {t.brSaveDraft}
            </span>
            <span className="inline-flex min-h-[32px] items-center rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 text-[11px] font-semibold">
              {t.brPublish}
            </span>
          </span>
        </aside>
      </div>
      {issues && issues.length > 0 ? (
        <ul className="mt-2 flex flex-col gap-1.5" role="status">
          {issues.map((w, i) => (
            <li key={i} className={`rounded-[var(--r-sm)] border px-2.5 py-1.5 text-xs ${w.severity === 'error' ? 'border-[var(--err)] bg-[var(--err-soft)]' : 'border-[var(--warn)] bg-[var(--warn-soft)]'}`}>
              <span className="font-semibold">{w.field}: </span>
              <span dir="auto">{w.message}</span>
              {w.suggestion ? <span className="mt-0.5 block st-mute" dir="auto">{w.suggestion}</span> : null}
            </li>
          ))}
        </ul>
      ) : null}
    </Section>
  );
}

function PortalPreview({ draft }: { draft: DraftView }) {
  const { t } = useLang();
  const hex = (v?: string | null) => (v && /^#[0-9a-fA-F]{6}$/.test(v) ? v.toLowerCase() : undefined);
  const vars: Record<string, string> = {};
  if (hex(draft.primaryColor)) vars['--brand-primary'] = hex(draft.primaryColor)!;
  if (hex(draft.secondaryColor)) vars['--brand-secondary'] = hex(draft.secondaryColor)!;
  if (hex(draft.accentColor)) vars['--brand-accent'] = hex(draft.accentColor)!;
  return (
    <Section title={t.brSectionPortal} hint={t.brDraft}>
      <div data-brand="org" style={vars} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
        <span aria-hidden className="absolute inset-x-0 top-0 h-[3px]" style={{ background: 'var(--brand-primary, var(--accent))' }} />
        <div className="flex items-center gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
          <span aria-hidden className="flex gap-1">
            <span className="h-1.5 w-1.5 rounded-full bg-[var(--border-strong)]" />
            <span className="h-1.5 w-1.5 rounded-full bg-[var(--border-strong)]" />
            <span className="h-1.5 w-1.5 rounded-full bg-[var(--border-strong)]" />
          </span>
          <span className="flex h-7 w-7 items-center justify-center rounded-[var(--r-sm)] text-xs font-bold text-white" style={{ background: 'var(--brand-primary, var(--accent))' }}>
            {(draft.shortName ?? draft.displayName).slice(0, 1)}
          </span>
          <span className="truncate text-sm font-bold">{draft.displayName}</span>
        </div>
        <div className="flex flex-col gap-2.5 p-4">
          <p className="text-xs st-mute" dir="auto">{draft.welcomeText || t.brTitle}</p>
          <span className="flex flex-wrap gap-2">
            <span className="inline-flex min-h-[36px] items-center rounded-[var(--r-md)] px-3 text-xs font-bold text-white shadow-[var(--shadow-1)]" style={{ background: 'var(--brand-primary, var(--accent))' }}>{t.brPublish}</span>
            <span className="inline-flex min-h-[36px] items-center rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-semibold">{t.brSaveDraft}</span>
          </span>
          <a href="#branding-preview" onClick={(e) => e.preventDefault()} className="text-xs font-semibold underline decoration-dotted underline-offset-2" style={{ color: 'var(--brand-primary, var(--accent-ink))' }}>
            {t.portalBack}
          </a>
        </div>
      </div>
    </Section>
  );
}

function EmailSection({ draft, orgId }: { draft: DraftView; orgId: string }) {
  const { t, lang } = useLang();
  const [template, setTemplate] = useState('invite');
  // Preview starts in the active UI language; the selector still lets staff
  // inspect all four outgoing languages without changing the app language.
  const [previewLang, setPreviewLang] = useState<Lang>(lang);
  const [useDraft, setUseDraft] = useState(true);
  const [preview, setPreview] = useState<{ subject: string; body: string; source: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function load() {
    setBusy(true);
    setError(null);
    try {
      const p = await api<{ subject: string; body: string; source: string }>(
        `/orgs/${orgId}/branding/email/preview?template=${template}&lang=${previewLang}&draft=${useDraft}`);
      setPreview(p);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    void load();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [orgId, template, previewLang, useDraft, draft.draftVersion, draft.publishedVersion]);

  // Values are the API's template keys; the labels are localized (ACC-05).
  const templates = [
    { value: 'invite', label: t.brTplInvite },
    { value: 'reset', label: t.brTplReset },
    { value: 'confirm', label: t.brTplConfirm },
  ];

  return (
    <Section title={t.brSectionEmail} hint={t.brEmailHint}>
      <div className="mb-2 grid gap-2 sm:grid-cols-3">
        <Field label={t.brEmailTemplate}>
          <Select value={template} onChange={(e) => setTemplate(e.target.value)} aria-label={t.brEmailTemplate}>
            {templates.map((x) => <option key={x.value} value={x.value}>{x.label}</option>)}
          </Select>
        </Field>
        <Field label={t.brEmailLang}>
          <Select value={previewLang} onChange={(e) => setPreviewLang(e.target.value as Lang)} aria-label={t.brEmailLang}>
            {LANGS.map((code) => <option key={code} value={code}>{LANG_NAMES[code]}</option>)}
          </Select>
        </Field>
        <Field label={t.brEmailPreview}>
          <label className="flex min-h-[44px] cursor-pointer items-center gap-2 text-sm">
            <input type="checkbox" checked={useDraft} onChange={(e) => setUseDraft(e.target.checked)} />
            {t.brEmailDraft}
          </label>
        </Field>
      </div>
      {error ? <ErrorBox error={error} onRetry={() => void load()} /> : null}
      {preview ? (
        <div className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
          <div className="border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
            <p className="truncate text-sm font-bold" dir="auto">{preview.subject}</p>
            <p className="tnum mt-0.5 text-[11px] st-faint">{t.brEmailSource.replace('{source}', preview.source)}</p>
          </div>
          <p className="whitespace-pre-wrap break-words px-3 py-3 text-xs" dir="auto">{preview.body}</p>
        </div>
      ) : busy ? <Skeleton lines={3} /> : null}
    </Section>
  );
}

function CopyChip({ label, value }: { label?: string; value: string }) {
  const { t } = useLang();
  const [done, setDone] = useState(false);
  function copy() {
    const mark = () => {
      setDone(true);
      window.setTimeout(() => setDone(false), 1600);
    };
    try {
      const result = navigator.clipboard?.writeText(value);
      if (result && typeof result.then === 'function') void result.then(mark).catch(() => undefined);
      else mark();
    } catch {
      /* clipboard unavailable: the value stays selectable */
    }
  }
  return (
    <span className="inline-flex min-w-0 max-w-full items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] py-0.5 ps-1.5 pe-0.5 font-mono text-[11px]">
      {label ? (
        <span className="shrink-0 rounded-[3px] bg-[var(--surface-2)] px-1 py-0.5 text-[9px] font-bold uppercase tracking-wide st-faint">{label}</span>
      ) : null}
      <span className="min-w-0 select-all truncate" dir="ltr">{value}</span>
      <button
        type="button"
        onClick={copy}
        className="shrink-0 rounded-[3px] px-1.5 py-0.5 text-[10px] font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent-soft)] dark:text-[var(--accent)]"
      >
        <span aria-live="polite">{done ? t.copiedValue : t.copyValue}</span>
      </button>
    </span>
  );
}

function DomainSection({ domains, loading, orgId, mutate, busy }: {
  domains: DomainView[]; loading: boolean; orgId: string;
  mutate: <T>(fn: () => Promise<T>) => Promise<T | null>; busy: boolean;
}) {
  const { t, lang } = useLang();
  const [host, setHost] = useState('');

  async function add(e: FormEvent) {
    e.preventDefault();
    if (!host.trim()) return;
    await mutate(() => api(`/orgs/${orgId}/branding/domains`, {
      method: 'POST', body: JSON.stringify({ host: host.trim() }),
    }));
    setHost('');
  }

  return (
    <Section title={t.brSectionDomain} hint={t.brDomainHint}>
      <form onSubmit={add} className="mb-3 flex flex-col gap-2 sm:flex-row">
        <TextInput
          value={host} onChange={(e) => setHost(e.target.value)} placeholder={t.brDomainPh}
          maxLength={253} aria-label={t.brDomainAdd} dir="ltr" className="tnum flex-1"
        />
        <Button type="submit" disabled={busy || !host.trim()}>{t.brDomainAdd}</Button>
      </form>
      {loading && domains.length === 0 ? <Skeleton lines={2} /> : null}
      {domains.length === 0 && !loading ? <Empty /> : null}
      <ul className="grid gap-2">
        {domains.map((d) => {
          const tone = d.status === 'Verified' || d.status === 'Active' ? 'var(--ok)'
            : d.status === 'Failed' || d.status === 'Disabled' ? 'var(--err)'
            : 'var(--warn)';
          return (
            <li key={d.domainId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-3.5 text-xs">
              <span aria-hidden className="absolute inset-y-0 start-0 w-[3px]" style={{ background: tone }} />
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="tnum min-w-0 flex-1 break-all font-bold" dir="ltr">{d.host}</span>
                <Pill tone={d.status === 'Verified' || d.status === 'Active' ? 'ok' : d.status === 'Failed' || d.status === 'Disabled' ? 'err' : 'warn'}>
                  {d.status === 'Pending' ? t.brDomainPending : d.status === 'Verified' ? t.brDomainVerified : d.status === 'Failed' ? t.brDomainFailed : d.status === 'Disabled' ? t.brDomainDisabled : d.status === 'Removed' ? t.brDomainRemoved : d.status}
                </Pill>
              </div>
              {d.challengeName && d.challengeValue ? (
                <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
                  <p className="mb-1 text-[10px] font-semibold uppercase tracking-wide st-faint">{t.brDomainRecord}</p>
                  <div className="flex flex-wrap gap-1.5">
                    <CopyChip label="TXT" value={d.challengeName} />
                    <CopyChip value={d.challengeValue} />
                  </div>
                  {d.challengeExpiresAtUtc ? <p className="mt-1.5 st-faint">{t.brDomainExpires}: {formatDateTime(d.challengeExpiresAtUtc, lang)}</p> : null}
                </div>
              ) : null}
              {d.lastAttemptResult ? (
                <p className="tnum mt-2 text-[10px] st-faint">{formatCount(d.attemptCount, lang)} · {d.lastAttemptResult}{d.lastAttemptAtUtc ? ` · ${formatDateTime(d.lastAttemptAtUtc, lang)}` : ''}</p>
              ) : null}
              {d.status === 'Verified' ? <p className="mt-1.5 text-[11px] st-mute">{t.brDomainActivateBlocked}</p> : null}
              <span className="mt-2 flex flex-wrap gap-1.5">
                {(d.status === 'Pending' || d.status === 'Failed') ? (
                  <SecondaryButton type="button" disabled={busy} onClick={() => void mutate(() => api(`/orgs/${orgId}/branding/domains/${d.domainId}/verify`, { method: 'POST' }))} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2.5 text-xs">
                    {t.brDomainVerify}
                  </SecondaryButton>
                ) : null}
                {d.status !== 'Disabled' && d.status !== 'Removed' ? (
                  <SecondaryButton type="button" disabled={busy} onClick={() => void mutate(() => api(`/orgs/${orgId}/branding/domains/${d.domainId}/disable`, { method: 'POST', body: JSON.stringify({ reason: null }) }))} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2.5 text-xs">
                    {t.brDomainDisable}
                  </SecondaryButton>
                ) : null}
                {d.status !== 'Removed' ? (
                  <SecondaryButton type="button" disabled={busy} onClick={() => void mutate(async () => { await api(`/orgs/${orgId}/branding/domains/${d.domainId}`, { method: 'DELETE' }); return true; })} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2.5 text-xs">
                    {t.brDomainRemove}
                  </SecondaryButton>
                ) : null}
              </span>
            </li>
          );
        })}
      </ul>
    </Section>
  );
}
