# Role and Permission Matrix (`RolesPage`)

1. **Permission coverage view**: every catalog permission mapped to its granting roles;
   ungranted permissions listed explicitly with an `Unassigned` marker (the gap is the
   finding — e.g. `finance.read` on fresh orgs). `X / Y granted` hint. Read-only.
2. **Side-by-side role comparison**: two role pickers → only-in-A / only-in-B / shared
   permission lists. Read-only; no assignment through the comparison (mutations stay in
   the per-role editor with its existing guards).
3. **Member counts per role**: surfaced from the server-computed `RoleDetails.MemberCount`
   (already in the contract; now visible next to each role).
4. **Domain-grouped editor preserved**: existing create/rename/delete/set-permissions flow
   untouched (verified intact, incl. non-owner grant limits and clinic ceiling).

No custom-role engine (domain has fixed roles + assignments — a builder UI would be fake).
No per-permission prose explanations beyond domain grouping (no invented semantics);
the matrix itself is the explanation of who can do what.
