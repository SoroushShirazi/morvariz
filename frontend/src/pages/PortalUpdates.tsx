// Feature 37: portal update inbox. Reads the recipient-scoped notification
// rows created by the tracking notifier; a notification is never a permission
// grant because the case link still passes the normal portal authorization.

import { useEffect, useRef, useState } from 'react';
import { Link, useLocation } from 'react-router';
import { Bell, RefreshCw, X } from 'lucide-react';
import { api } from '../api/client';
import { Empty, ErrorBox, Skeleton } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';

interface TrackingUpdate {
  notificationId: string;
  eventType: string;
  caseId?: string | null;
  caseNumber?: string | null;
  createdAtUtc: string;
  readAtUtc?: string | null;
}

export function PortalUpdates() {
  const { t, lang } = useLang();
  const [open, setOpen] = useState(false);
  const updates = useApi<{ items: TrackingUpdate[]; unread: number }>('/portal/updates?take=20');
  const unread = updates.data?.unread ?? 0;
  const rootRef = useRef<HTMLDivElement | null>(null);
  const { pathname } = useLocation();

  // Refetch when the panel opens so a just-created update is always visible.
  useEffect(() => {
    if (open) updates.refresh();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open]);

  // Close-on-navigation: link clicks close explicitly, but back/forward or
  // programmatic navigation would otherwise leave the panel pinned open
  // over the next screen.
  useEffect(() => {
    setOpen(false);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [pathname]);

  // Escape + outside-tap close for this overlay-less dropdown: without it the
  // panel stays pinned open over the next screen after navigation. Escape
  // returns focus to the trigger so keyboard users keep their place.
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setOpen(false);
        // Return focus to the trigger so keyboard users keep their place.
        rootRef.current?.querySelector('button')?.focus();
      }
    };
    const onPointer = (e: PointerEvent) => {
      if (rootRef.current && !rootRef.current.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
    };
  }, [open]);

  async function markRead(id: string) {
    try {
      await api(`/portal/updates/${id}/read`, { method: 'POST' });
      updates.refresh();
    } catch {
      /* a stale read marker must not hide the update list */
    }
  }

  function eventLabel(type: string): string {
    if (type === 'tracking-delay') return t.trkDelayTitle;
    if (type === 'tracking-delay-resolved') return t.trkUpdDelayResolved;
    if (type === 'tracking-reply') return t.trkUpdReply;
    if (type === 'tracking-customer-comment') return t.trkEvtComment;
    if (type === 'collab-message') return t.notifTitleCollabMessage;
    if (type === 'collab-reply') return t.notifTitleCollabReply;
    if (type === 'collab-mention') return t.notifTitleCollabMention;
    if (type === 'prescription-submitted') return t.rxNotifTitleSubmitted;
    if (type === 'prescription-amendment-requested') return t.rxNotifTitleAmendmentRequested;
    if (type === 'prescription-amendment-submitted') return t.rxNotifTitleAmendmentSubmitted;
    return t.trkUpdStatus;
  }

  return (
    <div className="relative" ref={rootRef}>
      <PrimaryButton
        type="button"
        variant="secondary"
        aria-expanded={open}
        aria-haspopup="dialog"
        aria-controls="portal-updates-panel"
        onClick={() => setOpen((v) => !v)}
        className={open ? '!border-[var(--accent)] text-[var(--accent-ink)] dark:text-[var(--accent)]' : undefined}
      >
        <Bell aria-hidden className="h-4 w-4" />
        {t.trkUpdatesTitle}
        {unread > 0 ? (
          <span className="tnum ms-1 rounded-full bg-[var(--accent)] px-1.5 py-0.5 text-[0.625rem] font-bold leading-none text-[var(--on-accent)]">
            {unread}
          </span>
        ) : null}
      </PrimaryButton>
      {open ? (
        <>
          {/* Mobile scrim: tapping it closes the sheet like a native action
              sheet. Hidden on desktop, where the panel is an anchored popover. */}
          <div
            aria-hidden
            onClick={() => setOpen(false)}
            className="fixed inset-0 z-[var(--z-overlay)] bg-black/35 sm:hidden"
          />
          <div
            id="portal-updates-panel"
            role="dialog"
            aria-label={t.trkUpdatesTitle}
            className="fixed inset-x-0 bottom-0 z-[var(--z-popover)] flex max-h-[85dvh] flex-col rounded-t-[var(--r-lg)] border-t border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-2)] sm:absolute sm:inset-x-auto sm:bottom-auto sm:end-0 sm:top-full sm:mt-2 sm:max-h-[min(30rem,70dvh)] sm:w-[24rem] sm:rounded-[var(--r-lg)] sm:border sm:border-[var(--border)]"
          >
            <span aria-hidden className="mx-auto mt-2 h-1 w-10 shrink-0 rounded-full bg-[var(--border-strong)] sm:hidden" />
            <div className="flex shrink-0 items-center justify-between gap-2 px-4 pb-2 pt-2 sm:px-3 sm:pt-3">
              <strong className="text-sm">{t.trkUpdatesTitle}</strong>
              <span className="flex items-center gap-1">
                <PrimaryButton
                  type="button"
                  variant="ghost"
                  size="icon"
                  aria-label={t.trkRefresh}
                  title={t.trkRefresh}
                  onClick={updates.refresh}
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !min-w-[36px] sm:!min-h-[44px] sm:!min-w-[44px]"
                >
                  <RefreshCw aria-hidden className="h-4 w-4" />
                </PrimaryButton>
                <PrimaryButton
                  type="button"
                  variant="ghost"
                  size="icon"
                  aria-label={t.close}
                  title={t.close}
                  onClick={() => setOpen(false)}
                  className="sm:hidden"
                >
                  <X aria-hidden className="h-4 w-4" />
                </PrimaryButton>
              </span>
            </div>
            <div className="min-h-0 flex-1 overflow-y-auto px-4 pb-[max(1rem,env(safe-area-inset-bottom))] sm:px-3 sm:pb-3">
              {updates.loading && !updates.data ? (
                <Skeleton lines={2} />
              ) : !updates.data ? (
                updates.error ? (
                  <ErrorBox error={updates.error} onRetry={updates.refresh} />
                ) : (
                  <Empty>{t.trkUpdatesEmpty}</Empty>
                )
              ) : (
                <>
                  {updates.error ? <div className="mb-2"><ErrorBox error={updates.error} onRetry={updates.refresh} /></div> : null}
                  {updates.data.items.length === 0 ? (
                    <Empty>{t.trkUpdatesEmpty}</Empty>
                  ) : (
                    <ul tabIndex={0} role="region" aria-label={t.trkUpdatesTitle} className="flex flex-col gap-1.5">
                      {updates.data.items.map((item) => {
                        const body = (
                          <>
                            <span className="block text-sm font-semibold leading-snug">{eventLabel(item.eventType)}</span>
                            <span className="mt-0.5 flex flex-wrap items-center gap-x-1.5 gap-y-0.5 text-xs st-faint">
                              <span className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.625rem] font-bold">
                                {item.caseNumber ?? t.trkNotAvailable}
                              </span>
                              <span className="tnum">{formatDateTime(item.createdAtUtc, lang)}</span>
                            </span>
                          </>
                        );
                        return (
                          <li
                            key={item.notificationId}
                            className={`rounded-[var(--r-md)] border px-3 py-2 ${
                              item.readAtUtc
                                ? 'border-[var(--border)] bg-[var(--surface)]'
                                : 'border-[var(--accent)]/45 bg-[var(--accent-soft)]'
                            }`}
                          >
                            <div className="flex items-start justify-between gap-2">
                              {item.caseId ? (
                                <Link
                                  to={`/portal/cases/${item.caseId}`}
                                  onClick={() => { setOpen(false); void markRead(item.notificationId); }}
                                  className="flex min-h-[44px] min-w-0 flex-1 items-start gap-2 rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                                >
                                  <span
                                    aria-hidden
                                    className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${item.readAtUtc ? 'bg-[var(--border-strong)]' : 'bg-[var(--accent)]'}`}
                                  />
                                  <span className="min-w-0">{body}</span>
                                </Link>
                              ) : (
                                <span className="flex min-w-0 flex-1 items-start gap-2 px-0.5">
                                  <span
                                    aria-hidden
                                    className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${item.readAtUtc ? 'bg-[var(--border-strong)]' : 'bg-[var(--accent)]'}`}
                                  />
                                  <span className="min-w-0">{body}</span>
                                </span>
                              )}
                              {!item.readAtUtc ? (
                                <PrimaryButton
                                  type="button"
                                  variant="ghost"
                                  size="sm"
                                  onClick={() => void markRead(item.notificationId)}
                                  className="!min-h-[44px] shrink-0 text-xs st-mute"
                                >
                                  {t.trkUpdatesMarkRead}
                                </PrimaryButton>
                              ) : null}
                            </div>
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </>
              )}
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
}
