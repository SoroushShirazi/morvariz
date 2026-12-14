# Administrator Guide (Release Candidate `bacb410`)

Scope: implemented functionality only. Screenshots: capture from the provisioned pilot host before distribution (none included — no host exists yet).

1. First login: open the app → Register → confirm via email link → Login. You land org-less: create your organization (legal name, time zone) or accept an invitation (`/invitations/accept` with the token from your invite email).
2. Organization setup: Org → Members shows your owner membership. Invite with email + roles; clinic users need the matching clinic selected (must match the clinic's dentist roster email) and receive only the Dentist role.
3. Adding users: Members → Invite → role checkboxes (non-owners cannot grant permissions they lack). Track status in Invitations; expired → Revoke + re-invite. Removed members must be re-invited (no undo).
4. Role assignment: Roles list (Administrator/Member/Dentist seeded). Create custom roles with least privilege; permission changes bump sessions (users re-login).
5. Clinic association: Clinics → New (name, contact, consent flag). Add dentists to the roster with their login emails — portal access depends on this match.
6. Configuration: time zone, branches (create/deactivate; deactivation blocked while members are scoped to the branch). No subscription screen exists — commercial terms live in your signed agreement.
7. Access management: suspend/remove members with a reason; role changes take effect on next login. Audit → full history + CSV export for reviews.
