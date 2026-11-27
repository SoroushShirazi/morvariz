# Organization Settings and Security Visibility

## Settings (only what the backend supports)
- **Org profile card** (overview): legal name, Active/Suspended status, timezone, owner
  (roster-resolved). Read-only display of `OrgDetails` — no invented editable fields.
- **Branches**: existing create/deactivate UI reused (no rename/reactivate exists server-side;
  not invented). **Ownership transfer**: existing owner-only flow reused with its guard.
- No new settings, no legal/tax identity editing, uniqueness rules untouched.

## Security visibility (facts only — no scores, badges, or certifications)
- Suspended/active status shown on the profile card (real `OrgStatus`, not a health claim).
- Pending invitations + submitted leaves = the actionable security queue.
- Roles matrix + coverage gaps = who can do what, and what nobody can do.
- Recent audit = what just happened, with actor resolution.
- Explicitly NOT built: security scores, risk percentages, compliance badges, encryption
  claims, breach detection, real-time monitoring, threat intel, regulatory statements.
