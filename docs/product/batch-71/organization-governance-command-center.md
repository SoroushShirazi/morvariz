# Organization Governance Command Center (`/org/:orgId/overview`)

New hub page (route + nav entry first in the Organization group, perm-gated to holders of
users.read/users.invite/roles.manage/audit.read). Each card fetches independently: 403
hides that card (server is the authority); other errors show inline with retry — one
denied surface never blanks the page.

- **Org profile**: legal name, status, timezone, owner (roster-resolved).
- **Pending action**: pending invitations (top 3 + count) and submitted leave requests
  (top 3 + count) with deep links to Invitations / Members; honest empty state.
- **Members**: active/total counts + link (permission-gated section, not duplicated).
- **Roles**: all roles with live member counts (server-computed `MemberCount`, not a second query).
- **Recent activity**: latest 5 audit entries with localized timestamps + total, linking to the Audit page.

No fake scores, badges, or compliance claims. No new tables; no writes (read-only page).
