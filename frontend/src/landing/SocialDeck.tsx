// SocialDeck: footer social row — flat outline icon buttons.
//
// One anchor per platform: a 48px hairline rounded square with a centered
// line glyph. Hover and keyboard focus tint the border and glyph cyan over
// a whisper of cyan wash. No stacked plates, no tilt, no popups. The anchor's
// accessible name is the platform name; hrefs are wired per-item by the owner
// (see the TODO in LandingPage).
//
// Motion is color-only and dies under prefers-reduced-motion.

export type SocialKind = 'instagram' | 'facebook' | 'youtube' | 'telegram' | 'x';

function Glyph({ kind }: { kind: SocialKind }) {
  const stroke = {
    fill: 'none',
    stroke: 'currentColor',
    strokeWidth: 1.8,
    strokeLinecap: 'round',
    strokeLinejoin: 'round',
  } as const;
  switch (kind) {
    case 'instagram':
      return (
        <svg aria-hidden viewBox="0 0 24 24" className="h-[26px] w-[26px]" {...stroke}>
          <rect x="3.5" y="3.5" width="17" height="17" rx="5" />
          <circle cx="12" cy="12" r="3.8" />
          <circle cx="17" cy="7" r="0.6" fill="currentColor" stroke="none" />
        </svg>
      );
    case 'facebook':
      return (
        <svg aria-hidden viewBox="0 0 24 24" className="h-[26px] w-[26px]" fill="currentColor">
          <path d="M14.5 8.5h2.2V4.7h-2.5c-2 0-3.4 1.5-3.4 3.5v2H8.2v3.9h2.6v6.4h3.9v-6.4h2.3l.5-3.9h-2.8V8.4c0-.4.3-.6.8-.6Z" />
        </svg>
      );
    case 'youtube':
      return (
        <svg aria-hidden viewBox="0 0 24 24" className="h-[26px] w-[26px]" {...stroke}>
          <rect x="2.5" y="6" width="19" height="12" rx="3.5" />
          <path d="M10.5 9.8v4.4L14.5 12Z" fill="currentColor" stroke="none" />
        </svg>
      );
    case 'telegram':
      return (
        <svg aria-hidden viewBox="0 0 24 24" className="h-[26px] w-[26px]" {...stroke}>
          <path d="M21 4.5 3.5 11.2l5.6 2 2.1 6.6 4-5 5.8 2.7Z" />
          <path d="M11.1 13.2 21 4.5" />
        </svg>
      );
    case 'x':
      return (
        <svg aria-hidden viewBox="0 0 24 24" className="h-[26px] w-[26px]" {...stroke} strokeWidth={2.1}>
          <path d="M4.5 4.5l15 15M19.5 4.5l-15 15" />
        </svg>
      );
  }
}

export interface SocialItem {
  kind: SocialKind;
  label: string;
  href: string;
}

export function SocialDeck({ title, items }: { title: string; items: SocialItem[] }) {
  return (
    <div className="mt-7 min-w-0">
      <p className="text-[0.78rem] font-bold text-[var(--m-night-ink)]">{title}</p>
      <ul aria-label={title} className="m-soc-row mt-3 flex min-w-0 flex-wrap items-center gap-3">
        {items.map((item) => (
          <li key={item.kind} className="m-soc-item">
            <a
              href={item.href}
              target="_blank"
              rel="noreferrer"
              className="m-soc"
              aria-label={item.label}
            >
              <span aria-hidden className="m-soc-box">
                <Glyph kind={item.kind} />
              </span>
            </a>
          </li>
        ))}
      </ul>
    </div>
  );
}
