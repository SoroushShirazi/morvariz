// Feature 01 — Clinic Portal profile, onboarding checklist and authorized
// contacts. Permitted clinic fields are editable only with portal.profile.manage;
// the legal clinic name and activation stay laboratory-controlled.

import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router';
import { Check, Circle } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { usePermissions } from '../auth/usePermissions';
import { useLang } from '../i18n/lang';
import { Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Skeleton, TextInput } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface ClinicProfile {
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
}

interface PortalContact {
  contactId: string;
  fullName: string;
  category: string;
  email?: string | null;
  phone?: string | null;
  notes?: string | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

const CATEGORIES = ['Clinical', 'Order', 'Admin', 'Finance', 'Procurement', 'General'] as const;

const INPUT_CLS =
  'w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm text-[var(--ink)] placeholder:text-[var(--ink-3)] focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)]';

function categoryLabel(category: string, t: ReturnType<typeof useLang>['t']): string {
  switch (category) {
    case 'Clinical': return t.pCatClinical;
    case 'Order': return t.pCatOrder;
    case 'Admin': return t.pCatAdmin;
    case 'Finance': return t.pCatFinance;
    case 'Procurement': return t.pCatProcurement;
    default: return t.pCatGeneral;
  }
}

export function PortalProfilePage() {
  const { t } = useLang();
  const { activeOrgId } = useAuth();
  const perms = usePermissions(activeOrgId ?? undefined);
  const canEdit = perms.ready && perms.can('portal.profile.manage');
  const profile = useApi<ClinicProfile>('/portal/profile');
  const contacts = useApi<{ items: PortalContact[] }>('/portal/contacts');

  const [form, setForm] = useState({
    contactName: '', email: '', phone: '', address: '', preferences: '',
    contactConsent: true, preferredChannel: '',
  });
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [notice, setNotice] = useState('');

  const [editingId, setEditingId] = useState<string | null>(null);
  const [contactForm, setContactForm] = useState({
    fullName: '', category: 'General', email: '', phone: '', notes: '',
  });
  const [contactBusy, setContactBusy] = useState(false);
  const [contactError, setContactError] = useState<unknown>(null);
  const [contactNotice, setContactNotice] = useState('');

  const prefsApi = useApi<{
    caseUpdates: boolean; collaboration: boolean; delivery: boolean; billing: boolean;
  }>('/portal/notification-preferences');
  const [prefForm, setPrefForm] = useState({
    caseUpdates: true, collaboration: true, delivery: true, billing: true,
  });
  const [prefSaving, setPrefSaving] = useState(false);
  const [prefError, setPrefError] = useState<unknown>(null);
  const [prefNotice, setPrefNotice] = useState('');

  useEffect(() => {
    if (prefsApi.data) setPrefForm(prefsApi.data);
  }, [prefsApi.data]);

  async function savePreferences(event: FormEvent) {
    event.preventDefault();
    if (prefSaving) return;
    setPrefSaving(true);
    setPrefError(null);
    setPrefNotice('');
    try {
      await api('/portal/notification-preferences', {
        method: 'PUT',
        body: JSON.stringify(prefForm),
      });
      setPrefNotice(t.pNotifySaved);
      prefsApi.refresh();
    } catch (err) {
      setPrefError(err);
    } finally {
      setPrefSaving(false);
    }
  }

  useEffect(() => {
    const p = profile.data;
    if (!p) return;
    setForm({
      contactName: p.contactName ?? '',
      email: p.email ?? '',
      phone: p.phone ?? '',
      address: p.address ?? '',
      preferences: p.preferences ?? '',
      contactConsent: p.contactConsent,
      preferredChannel: p.preferredChannel ?? '',
    });
  }, [profile.data]);

  async function saveProfile(event: FormEvent) {
    event.preventDefault();
    if (!canEdit || saving) return;
    setSaving(true);
    setError(null);
    setNotice('');
    try {
      await api('/portal/profile', {
        method: 'PUT',
        body: JSON.stringify({
          contactName: form.contactName.trim() || null,
          email: form.email.trim() || null,
          phone: form.phone.trim() || null,
          address: form.address.trim() || null,
          preferences: form.preferences.trim() || null,
          contactConsent: form.contactConsent,
          preferredChannel: form.preferredChannel.trim() || null,
        }),
      });
      setNotice(t.pProfileSaved);
      profile.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  }

  function resetContactForm() {
    setEditingId(null);
    setContactForm({ fullName: '', category: 'General', email: '', phone: '', notes: '' });
  }

  function startEdit(c: PortalContact) {
    setEditingId(c.contactId);
    setContactForm({
      fullName: c.fullName, category: c.category, email: c.email ?? '',
      phone: c.phone ?? '', notes: c.notes ?? '',
    });
    setContactError(null);
    setContactNotice('');
  }

  async function saveContact(event: FormEvent) {
    event.preventDefault();
    if (!canEdit || contactBusy || contactForm.fullName.trim().length < 2) return;
    setContactBusy(true);
    setContactError(null);
    setContactNotice('');
    const payload = {
      fullName: contactForm.fullName.trim(),
      category: contactForm.category,
      email: contactForm.email.trim() || null,
      phone: contactForm.phone.trim() || null,
      notes: contactForm.notes.trim() || null,
    };
    try {
      await api(editingId ? `/portal/contacts/${editingId}` : '/portal/contacts', {
        method: editingId ? 'PUT' : 'POST',
        body: JSON.stringify(payload),
      });
      setContactNotice(t.pContactSaved);
      resetContactForm();
      contacts.refresh();
    } catch (err) {
      setContactError(err);
    } finally {
      setContactBusy(false);
    }
  }

  async function toggleContact(c: PortalContact) {
    if (!canEdit || contactBusy) return;
    setContactBusy(true);
    setContactError(null);
    setContactNotice('');
    try {
      await api(`/portal/contacts/${c.contactId}/status`, {
        method: 'POST',
        body: JSON.stringify({ active: !c.isActive }),
      });
      contacts.refresh();
    } catch (err) {
      setContactError(err);
    } finally {
      setContactBusy(false);
    }
  }

  const p = profile.data;
  const contactItems = contacts.data?.items ?? [];
  const profileComplete = Boolean(p && p.contactName?.trim() && (p.email?.trim() || p.phone?.trim()));
  const contactsComplete = contactItems.some((c) => c.isActive);
  const prefsComplete = Boolean(p && (p.preferredChannel?.trim() || p.preferences?.trim()));

  const pageActions = (
    <PrimaryButton asChild variant="secondary">
      <Link to="/portal">{t.portalBack}</Link>
    </PrimaryButton>
  );

  return (
    <Page title={t.pProfileTitle} eyebrow={t.portal} description={t.pProfileHint} actions={pageActions}>
      {profile.loading && !p ? (
        <Skeleton lines={5} />
      ) : !p ? (
        <ErrorBox error={profile.error} onRetry={profile.refresh} />
      ) : (
        <div className="flex flex-col gap-4">
          <Section title={t.pSetupTitle} hint={t.pSetupHint}>
            <ul className="flex flex-col gap-1.5">
              {[
                { done: profileComplete, doneText: t.pSetupProfileDone, todoText: t.pSetupProfileTodo },
                { done: contactsComplete, doneText: t.pSetupContactsDone, todoText: t.pSetupContactsTodo },
                { done: prefsComplete, doneText: t.pSetupPrefsDone, todoText: t.pSetupPrefsTodo },
              ].map((item, i) => (
                <li key={i} className="flex items-start gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
                  <span
                    aria-hidden
                    className={`mt-0.5 grid h-5 w-5 shrink-0 place-items-center rounded-full ${
                      item.done ? 'bg-[var(--ok-soft)] text-[var(--ok)]' : 'bg-[var(--surface-tint)] st-faint'
                    }`}
                  >
                    {item.done ? <Check className="h-3.5 w-3.5" /> : <Circle className="h-3.5 w-3.5" />}
                  </span>
                  <span className={item.done ? '' : 'st-mute'}>{item.done ? item.doneText : item.todoText}</span>
                </li>
              ))}
            </ul>
          </Section>

          {!canEdit && perms.ready ? (
            <p role="status" className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">
              {t.pProfileReadOnlyNote}
            </p>
          ) : null}

          <Section title={t.pProfileSectionTitle}>
            {notice ? (
              <p role="status" className="mb-3 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">{notice}</p>
            ) : null}
            {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
            <form className="flex flex-col gap-3" onSubmit={(e) => void saveProfile(e)}>
              <div>
                <p className="text-xs font-semibold st-mute">{t.pProfileName}</p>
                <p className="mt-1 break-words text-sm font-semibold">{p.name}</p>
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label={t.pProfileContactName}>
                  <TextInput value={form.contactName} disabled={!canEdit} maxLength={200}
                    onChange={(e) => setForm({ ...form, contactName: e.target.value })} />
                </Field>
                <Field label={t.pProfileEmail}>
                  <TextInput type="email" dir="ltr" value={form.email} disabled={!canEdit} maxLength={320}
                    onChange={(e) => setForm({ ...form, email: e.target.value })} />
                </Field>
                <Field label={t.pProfilePhone}>
                  <TextInput type="tel" dir="ltr" value={form.phone} disabled={!canEdit} maxLength={50}
                    onChange={(e) => setForm({ ...form, phone: e.target.value })} />
                </Field>
                <Field label={t.pProfilePreferredChannel}>
                  <TextInput value={form.preferredChannel} disabled={!canEdit} maxLength={50}
                    onChange={(e) => setForm({ ...form, preferredChannel: e.target.value })} />
                </Field>
              </div>
              <Field label={t.pProfileAddress}>
                <TextInput value={form.address} disabled={!canEdit} maxLength={500}
                  onChange={(e) => setForm({ ...form, address: e.target.value })} />
              </Field>
              <Field label={t.pProfilePreferences}>
                <textarea
                  rows={3}
                  value={form.preferences}
                  disabled={!canEdit}
                  maxLength={2000}
                  className={INPUT_CLS}
                  onChange={(e) => setForm({ ...form, preferences: e.target.value })}
                />
              </Field>
              <label className="flex min-h-[44px] cursor-pointer items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                  checked={form.contactConsent}
                  disabled={!canEdit}
                  onChange={(e) => setForm({ ...form, contactConsent: e.target.checked })}
                />
                <span>{t.pProfileContactConsent}</span>
              </label>
              {canEdit ? (
                <div>
                  <PrimaryButton type="submit" disabled={saving}>
                    {saving ? t.pProfileSaving : t.pProfileSave}
                  </PrimaryButton>
                </div>
              ) : null}
            </form>
          </Section>

          <Section title={t.pContactsTitle} hint={t.pContactsHint}>
            {contactNotice ? (
              <p role="status" className="mb-3 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">{contactNotice}</p>
            ) : null}
            {contactError ? <div className="mb-3"><ErrorBox error={contactError} /></div> : null}
            {contacts.loading && !contacts.data ? (
              <Skeleton lines={3} />
            ) : contacts.error && !contacts.data ? (
              <ErrorBox error={contacts.error} onRetry={contacts.refresh} />
            ) : contactItems.length === 0 ? (
              <Empty>{t.pContactsEmpty}</Empty>
            ) : (
              <ul className="flex flex-col gap-2">
                {contactItems.map((c) => (
                  <li key={c.contactId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="flex flex-wrap items-center gap-2 text-sm font-semibold">
                          <span className="break-words">{c.fullName}</span>
                          <Pill tone={c.isActive ? 'ok' : 'mute'}>{c.isActive ? t.pContactActive : t.pContactInactive}</Pill>
                        </p>
                        <p className="mt-0.5 text-xs st-mute">{categoryLabel(c.category, t)}</p>
                        <p className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs st-mute">
                          {c.email ? <span dir="ltr" className="break-all">{c.email}</span> : null}
                          {c.phone ? <span dir="ltr">{c.phone}</span> : null}
                        </p>
                        {c.notes ? <p className="mt-1 break-words text-xs st-mute">{c.notes}</p> : null}
                      </div>
                      {canEdit ? (
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            disabled={contactBusy}
                            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-50"
                            onClick={() => startEdit(c)}
                          >
                            {t.pContactEdit}
                          </button>
                          <button
                            type="button"
                            disabled={contactBusy}
                            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-50"
                            onClick={() => void toggleContact(c)}
                          >
                            {c.isActive ? t.pContactDeactivate : t.pContactActivate}
                          </button>
                        </div>
                      ) : null}
                    </div>
                  </li>
                ))}
              </ul>
            )}

            {canEdit ? (
              <form className="mt-4 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void saveContact(e)}>
                <p className="text-sm font-semibold">{editingId ? t.pContactEdit : t.pContactAdd}</p>
                <div className="mt-3 grid gap-3 sm:grid-cols-2">
                  <Field label={t.pContactFullName}>
                    <TextInput value={contactForm.fullName} maxLength={200} required
                      onChange={(e) => setContactForm({ ...contactForm, fullName: e.target.value })} />
                  </Field>
                  <Field label={t.pContactCategory}>
                    <select
                      value={contactForm.category}
                      className={`${INPUT_CLS} min-h-[44px]`}
                      onChange={(e) => setContactForm({ ...contactForm, category: e.target.value })}
                    >
                      {CATEGORIES.map((cat) => (
                        <option key={cat} value={cat}>{categoryLabel(cat, t)}</option>
                      ))}
                    </select>
                  </Field>
                  <Field label={t.pContactEmail}>
                    <TextInput type="email" dir="ltr" value={contactForm.email} maxLength={320}
                      onChange={(e) => setContactForm({ ...contactForm, email: e.target.value })} />
                  </Field>
                  <Field label={t.pContactPhone}>
                    <TextInput type="tel" dir="ltr" value={contactForm.phone} maxLength={50}
                      onChange={(e) => setContactForm({ ...contactForm, phone: e.target.value })} />
                  </Field>
                </div>
                <div className="mt-3">
                  <Field label={t.pContactNotes}>
                    <textarea
                      rows={2}
                      value={contactForm.notes}
                      maxLength={1000}
                      className={INPUT_CLS}
                      onChange={(e) => setContactForm({ ...contactForm, notes: e.target.value })}
                    />
                  </Field>
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <PrimaryButton type="submit" disabled={contactBusy || contactForm.fullName.trim().length < 2}>
                    {t.pContactSave}
                  </PrimaryButton>
                  {editingId ? (
                    <SecondaryButton type="button" onClick={resetContactForm}>{t.pContactCancel}</SecondaryButton>
                  ) : null}
                </div>
              </form>
            ) : null}
          </Section>

          <Section title={t.pNotifyTitle} hint={t.pNotifyHint}>
            {prefsApi.loading && !prefsApi.data ? (
              <Skeleton lines={2} />
            ) : prefsApi.error && !prefsApi.data ? (
              <ErrorBox error={prefsApi.error} onRetry={prefsApi.refresh} />
            ) : (
              <form className="flex flex-col gap-2" onSubmit={(e) => void savePreferences(e)}>
                {prefNotice ? (
                  <p role="status" className="rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm">{prefNotice}</p>
                ) : null}
                {prefError ? <ErrorBox error={prefError} /> : null}
                {([
                  ['caseUpdates', t.pNotifyCaseUpdates],
                  ['collaboration', t.pNotifyCollaboration],
                  ['delivery', t.pNotifyDelivery],
                  ['billing', t.pNotifyBilling],
                ] as const).map(([key, label]) => (
                  <label key={key} className="flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm">
                    <input
                      type="checkbox"
                      className="h-5 w-5 shrink-0 accent-[var(--accent)]"
                      checked={prefForm[key]}
                      onChange={(e) => setPrefForm({ ...prefForm, [key]: e.target.checked })}
                    />
                    <span>{label}</span>
                  </label>
                ))}
                <div>
                  <PrimaryButton type="submit" disabled={prefSaving}>
                    {prefSaving ? t.pNotifySaving : t.pNotifySave}
                  </PrimaryButton>
                </div>
              </form>
            )}
          </Section>
        </div>
      )}
    </Page>
  );
}
