// Shared identity avatar: Radix Avatar primitives + initials fallback + tone.
//
// One component replaces the four local Avatar/MemberAvatar copies (Queue,
// Desk, ClinicDetail, CustomerAccounts). Decorative by contract (aria-hidden):
// every call-site renders the name as adjacent text, so the bubble itself
// never carries the accessible name. No motion, logical-property-free centring
// (grid place-items), initials derived grapheme-safely for Latin/Persian/Arabic.

import { useState } from 'react';
import { Avatar as AvatarPrimitive } from 'radix-ui';
import { User } from 'lucide-react';
import { prefsUserSuffix, usePrefsUser } from '../../theme/prefs';

export type AvatarSize = 'sm' | 'md' | 'lg';
export type AvatarShape = 'circle' | 'rounded';
/** Status tones for roster surfaces; user accent choices for the Account page. */
export type AvatarTone =
  | 'auto'
  | 'accent'
  | 'teal'
  | 'violet'
  | 'ok'
  | 'warn'
  | 'info'
  | 'mute'
  | 'craft';

/** Deterministic initials (first + last word), grapheme-safe for Latin,
 * Persian and Arabic names because it walks code points, not UTF-16 units. */
export function avatarInitials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '';
  const first = Array.from(parts[0])[0] ?? '';
  const last = parts.length > 1 ? Array.from(parts[parts.length - 1])[0] ?? '' : '';
  return `${first}${last}`.toLocaleUpperCase();
}

/** Deterministic tone bucket (hash mod N) — the Queue assignee palette. */
function autoTone(seed: string): Exclude<AvatarTone, 'auto' | 'teal' | 'violet'> {
  const palette = ['accent', 'ok', 'warn', 'info', 'craft'] as const;
  let hash = 0;
  for (const ch of seed) hash = (hash * 31 + (ch.codePointAt(0) ?? 0)) % 997;
  return palette[hash % palette.length] as Exclude<AvatarTone, 'auto' | 'teal' | 'violet'>;
}

function toneClass(tone: Exclude<AvatarTone, 'auto'>): string {
  switch (tone) {
    case 'ok':
      return 'bg-[var(--ok-soft)] text-[var(--ok)]';
    case 'warn':
      return 'bg-[var(--warn-soft)] text-[var(--warn)]';
    case 'info':
      return 'bg-[var(--info-soft)] text-[var(--info)]';
    case 'mute':
      return 'bg-[var(--bg)] text-[var(--ink-2)]';
    case 'teal':
      // Clinical-teal identity: token-only tint, readable in both themes.
      return 'bg-[color-mix(in_srgb,var(--accent-2)_14%,var(--surface))] text-[var(--accent-2)]';
    case 'violet':
      // Phase-63 violet accent pair (same hexes as the accent switch).
      return 'bg-[color-mix(in_srgb,#5a3ec9_14%,var(--surface))] text-[#4a32a8] dark:bg-[color-mix(in_srgb,#a78bfa_20%,var(--surface))] dark:text-[#e2d9fd]';
    case 'craft':
      return 'bg-[var(--craft-soft)] text-[var(--craft)]';
    case 'accent':
    default:
      return 'bg-[var(--accent-soft)] text-[var(--accent-ink)]';
  }
}

const SIZE_CLASS: Record<AvatarSize, string> = {
  sm: 'h-6 w-6 text-[0.625rem]',
  md: 'h-9 w-9 text-xs',
  lg: 'h-12 w-12 text-lg',
};

const ICON_CLASS: Record<AvatarSize, string> = {
  sm: 'size-3',
  md: 'size-4',
  lg: 'size-5',
};

export function Avatar({
  name,
  src,
  tone = 'auto',
  shape = 'circle',
  size = 'md',
  className,
}: {
  /** Display name: initials source. Null/blank renders the person glyph. */
  name?: string | null;
  /** Photo URL. Empty or failed loads fall back to initials (Radix behavior). */
  src?: string | null;
  /** 'auto' hashes the name into the roster palette; fixed values pin a tone. */
  tone?: AvatarTone;
  shape?: AvatarShape;
  size?: AvatarSize;
  className?: string;
}) {
  const label = name?.trim() ?? '';
  const resolved: Exclude<AvatarTone, 'auto'> = tone === 'auto' ? autoTone(label) : tone;
  const photo = src?.trim() ? src.trim() : null;
  return (
    <AvatarPrimitive.Root
      aria-hidden="true"
      className={`grid shrink-0 place-items-center overflow-hidden font-bold ${
        shape === 'rounded' ? 'rounded-[var(--r-md)]' : 'rounded-full'
      } ${SIZE_CLASS[size]} ${
        label
          ? toneClass(resolved)
          : 'border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] text-[var(--ink-3)]'
      }${className ? ` ${className}` : ''}`}
    >
      {photo ? (
        <AvatarPrimitive.Image
          src={photo}
          alt=""
          className="h-full w-full rounded-[inherit] object-cover"
        />
      ) : null}
      <AvatarPrimitive.Fallback className="flex h-full w-full items-center justify-center rounded-[inherit]">
        {label ? avatarInitials(label) : <User aria-hidden className={ICON_CLASS[size]} />}
      </AvatarPrimitive.Fallback>
    </AvatarPrimitive.Root>
  );
}

// ── Per-user avatar preferences (device-local, account-scoped) ───────────────
// The member home endpoint (PUT /memberships/{id}/home) accepts shortcutIds
// only — avatar taste is display-only device state, so it lives beside the
// other Account-page device prefs (navLanding) in user-scoped localStorage:
// `dl.avatar:<sub>` wins, `dl.avatar` is the anonymous fallback. Never personal
// data beyond an optional photo URL the user pastes themselves.

export type AvatarToneChoice = 'blue' | 'teal' | 'violet';
export type AvatarShapeChoice = 'rounded' | 'circle';

export interface AvatarPrefs {
  tone: AvatarToneChoice;
  shape: AvatarShapeChoice;
  photo: string;
}

export const AVATAR_PREFS_DEFAULT: AvatarPrefs = { tone: 'blue', shape: 'rounded', photo: '' };

const AVATAR_KEY = 'dl.avatar';

function avatarKey(): string {
  const sub = prefsUserSuffix();
  return sub ? `${AVATAR_KEY}:${sub}` : AVATAR_KEY;
}

export function readAvatarPrefs(): AvatarPrefs {
  try {
    const raw =
      localStorage.getItem(avatarKey()) ?? localStorage.getItem(AVATAR_KEY);
    if (!raw) return { ...AVATAR_PREFS_DEFAULT };
    const parsed = JSON.parse(raw) as Partial<AvatarPrefs>;
    return {
      tone: parsed.tone === 'teal' || parsed.tone === 'violet' ? parsed.tone : 'blue',
      shape: parsed.shape === 'circle' ? 'circle' : 'rounded',
      photo: typeof parsed.photo === 'string' ? parsed.photo.slice(0, 500) : '',
    };
  } catch {
    return { ...AVATAR_PREFS_DEFAULT };
  }
}

export function writeAvatarPrefs(prefs: AvatarPrefs): void {
  try {
    localStorage.setItem(avatarKey(), JSON.stringify(prefs));
  } catch {
    /* private mode: preference simply does not persist */
  }
}

/** Live prefs value; re-resolves on account switch like the landing pref. */
export function useAvatarPrefs(): AvatarPrefs {
  const [prefs, setPrefs] = useState<AvatarPrefs>(() => readAvatarPrefs());
  usePrefsUser(() => setPrefs(readAvatarPrefs()));
  return prefs;
}

/** Map the Account-page tone choice onto the shared tone scale. */
export function avatarToneForChoice(choice: AvatarToneChoice): AvatarTone {
  return choice === 'teal' ? 'teal' : choice === 'violet' ? 'violet' : 'accent';
}
