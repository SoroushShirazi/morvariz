# Permission Visibility Rules (MP02)

Unchanged principle (server authoritative), extended to new surfaces:
- Landing options: filtered by effective permissions with the layout's 403-fallback (owner bypass; denied → admin entries hidden, never a lockout). Invalid/stale stored key → workspace home (Gate fallback).
- Recents: recorded only for currently permitted dests; re-filtered at render; labels-only (no record data), so a revoked permission degrades to the target page's honest restricted state.
- Switch organization: lists only the user's own memberships; switching re-authenticates (no privilege carried across).
- No new permission strings invented; `need` flags in `LANDING_OPTIONS` mirror the layout switch (comment-linked).
