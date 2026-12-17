// MP07 shared workspace UI: column manager + quick inspector. Both are
// domain-agnostic: modules supply column defs and inspector content.
import { useEffect, useRef } from 'react';
import { useLang } from '../i18n/lang';
import { FwdArrow, SecondaryButton, Section } from './ui';
import type { WorkspaceColumnDef } from './dataWorkspace';

export function ColumnManager({ columns, visibleIds, onChange, onReset }: {
  columns: WorkspaceColumnDef[];
  visibleIds: string[];
  onChange: (orderedVisible: string[]) => void;
  onReset: () => void;
}) {
  const { t } = useLang();
  const visible = columns.filter((c) => visibleIds.includes(c.id));
  const hidden = columns.filter((c) => !visibleIds.includes(c.id));

  function move(id: string, dir: -1 | 1) {
    const ix = visibleIds.indexOf(id);
    const jx = ix + dir;
    if (ix < 0 || jx < 0 || jx >= visibleIds.length) return;
    const next = [...visibleIds];
    [next[ix], next[jx]] = [next[jx], next[ix]];
    onChange(next);
  }

  function toggle(id: string) {
    const def = columns.find((c) => c.id === id);
    if (!def || def.mandatory) return;
    onChange(visibleIds.includes(id)
      ? visibleIds.filter((x) => x !== id)
      : [...visibleIds, id]);
  }

  return (
    <Section title={t.wsColumns} hint={t.wsColumnsHint}>
      <ul className="flex flex-col gap-1.5" aria-label={t.wsColumns}>
        {visible.map((c, ix) => (
          <li
            key={c.id}
            data-column={c.id}
            className="flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-1.5 text-sm"
          >
            <span className="min-w-0 truncate font-semibold" title={t[c.labelKey as keyof typeof t] as string}>{t[c.labelKey as keyof typeof t] as string}</span>
            <span className="flex shrink-0 items-center gap-1">
              <SecondaryButton
                type="button"
                aria-label={`${t.dashboardMoveUp}: ${t[c.labelKey as keyof typeof t] as string}`}
                title={`${t.dashboardMoveUp}: ${t[c.labelKey as keyof typeof t] as string}`}
                disabled={ix === 0}
                className="!min-h-[44px] !min-w-[44px] !px-2.5 md:!min-h-[36px] max-[1279px]:!min-h-[44px] md:!min-w-0"
                onClick={() => move(c.id, -1)}
              >
                ↑
              </SecondaryButton>
              <SecondaryButton
                type="button"
                aria-label={`${t.dashboardMoveDown}: ${t[c.labelKey as keyof typeof t] as string}`}
                title={`${t.dashboardMoveDown}: ${t[c.labelKey as keyof typeof t] as string}`}
                disabled={ix === visible.length - 1}
                className="!min-h-[44px] !min-w-[44px] !px-2.5 md:!min-h-[36px] max-[1279px]:!min-h-[44px] md:!min-w-0"
                onClick={() => move(c.id, 1)}
              >
                ↓
              </SecondaryButton>
              <SecondaryButton
                type="button"
                aria-label={`${t.remove}: ${t[c.labelKey as keyof typeof t] as string}`}
                disabled={!!c.mandatory}
                title={c.mandatory ? t.wsMandatory : `${t.remove}: ${t[c.labelKey as keyof typeof t] as string}`}
                className="!min-h-[44px] !min-w-[44px] !px-2.5 md:!min-h-[36px] max-[1279px]:!min-h-[44px] md:!min-w-0"
                onClick={() => toggle(c.id)}
              >
                ×
              </SecondaryButton>
            </span>
          </li>
        ))}
      </ul>
      {hidden.length > 0 ? (
        <div className="mt-2">
          <p className="mb-1.5 text-xs font-semibold st-mute">{t.dashboardHidden}</p>
          <ul className="flex flex-wrap gap-1.5">
            {hidden.map((c) => (
              <li key={c.id}>
                <SecondaryButton type="button" className="!min-h-[44px] md:!min-h-[36px] max-[1279px]:!min-h-[44px]" onClick={() => toggle(c.id)}>
                  + {t[c.labelKey as keyof typeof t] as string}
                </SecondaryButton>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      <div className="mt-2">
        <SecondaryButton type="button" className="!min-h-[44px] md:!min-h-[36px] max-[1279px]:!min-h-[44px]" onClick={onReset}>
          {t.dashboardReset}
        </SecondaryButton>
      </div>
    </Section>
  );
}

export function QuickInspector({ title, onClose, children, detailHref }: {
  title: string;
  onClose: () => void;
  children: React.ReactNode;
  detailHref: string;
}) {
  const { t } = useLang();
  const panelRef = useRef<HTMLElement | null>(null);
  const returnFocus = useRef<Element | null>(null);

  useEffect(() => {
    returnFocus.current = document.activeElement;
    panelRef.current?.focus();
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('keydown', onKey);
      (returnFocus.current as HTMLElement | null)?.focus?.();
    };
  }, [onClose]);

  return (
    <aside
      ref={panelRef}
      tabIndex={-1}
      data-inspector
      role="complementary"
      aria-label={title}
      className="fixed inset-y-0 end-0 z-[var(--z-overlay)] flex w-full max-w-md flex-col gap-3 overflow-auto border-s border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-2)]"
    >
      <div className="flex items-center justify-between gap-2">
        <h2 className="truncate text-base font-bold">{title}</h2>
        <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px]" onClick={onClose} aria-label={t.close} title={t.close}>
          ×
        </SecondaryButton>
      </div>
      <div className="flex min-h-0 flex-1 flex-col gap-3">{children}</div>
      <a
        href={detailHref}
        className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)]"
      >
        {t.viewAll} <FwdArrow />
      </a>
    </aside>
  );
}
