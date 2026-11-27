// Pending-registration state survives a reload so the success screen is not
// replaced by a blank form (the user would otherwise re-submit and hit the
// duplicate-identity error). Scoped to the tab, cleared on sign-in or restart.

export interface PendingRegistration {
  userId: string;
  email: string;
  confirmationRequired: boolean;
}

const KEY = 'dl.registerPending';

export function readPendingRegistration(): PendingRegistration | null {
  try {
    const raw = sessionStorage.getItem(KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<PendingRegistration> | null;
    if (!parsed || typeof parsed.userId !== 'string' || typeof parsed.email !== 'string') return null;
    return {
      userId: parsed.userId,
      email: parsed.email,
      confirmationRequired: parsed.confirmationRequired !== false,
    };
  } catch {
    return null;
  }
}

export function savePendingRegistration(value: PendingRegistration | null): void {
  try {
    if (value) sessionStorage.setItem(KEY, JSON.stringify(value));
    else sessionStorage.removeItem(KEY);
  } catch {
    // Storage can be unavailable (private mode, quota); in-memory state still works.
  }
}
