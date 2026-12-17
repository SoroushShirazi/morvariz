// FavoriteButton: star toggle for record favorites (cases, clinics).
// Controlled by the owner (which reads navMeta), so the star always matches
// persisted state — never an optimistic guess.

export function FavoriteButton({
  active,
  onToggle,
  addLabel,
  removeLabel,
}: {
  active: boolean;
  onToggle: () => void;
  addLabel: string;
  removeLabel: string;
}) {
  return (
    <button
      type="button"
      onClick={onToggle}
      aria-pressed={active}
      aria-label={active ? removeLabel : addLabel}
      title={active ? removeLabel : addLabel}
      className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] transition-colors hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
    >
      <svg aria-hidden viewBox="0 0 20 20" fill={active ? 'currentColor' : 'none'} stroke="currentColor" strokeWidth={1.7} strokeLinejoin="round" className="h-5 w-5">
        <path d="M10 2.8l2.1 4.4 4.8.6-3.5 3.4.9 4.8L10 13.7l-4.3 2.3.9-4.8-3.5-3.4 4.8-.6L10 2.8Z" strokeLinejoin="round" />
      </svg>
    </button>
  );
}
