# Known Limitations (honest, no fix invented)

1. **Full E2E still blocked** (unchanged rationale): foreign `:5173` + shared-DB fixtures.
   Coverage = backend integration (7 new) + mocked interaction layer (4 new).
2. **Portal/clinic push deferred**: no list-by-clinic membership store; building one plus
   per-field redaction is a separate batch. No clinic notification exists.
3. **Procurement/inventory events deferred**: no recipient relationship in the data; stock
   alerts/deadlines would be invented metrics — refused.
4. **Noisy-but-useless events refused**: task started/blocked/completed, QC pass, case
   status moves, design pin/unpin — no legitimate per-user recipient. Policy list is
   closed until a recipient rule exists.
5. **No mute preferences**: no backend pref store; category/read-state filters instead.
6. **Bell badge is request-scoped fresh, not live**: refreshes on mutation events +
   return-to-app + navigation mount. No polling, no SignalR — and none claimed.
7. **Action links anchor on the case** (existing routes only): tasks/tickets/reviews link to
   their case; there is no single-task endpoint and none was invented for the bell.
8. **Dentist-portal role has no inbox** (portal ceiling enforced); clinic users keep the portal.
9. **Existing orgs need a role grant**: `notifications.read` is seeded only on new orgs'
   Administrator/Member roles; existing orgs grant it via the roles UI (owner bypass covers
   owners regardless).
10. **Notification history is unbounded by retention**: no retention/deletion job exists;
    pagination keeps reads bounded. Retention policy is a future decision, not silent deletion.
11. **Four-hour budget is effort, not a wall-clock meter**; only completed verification reported.
