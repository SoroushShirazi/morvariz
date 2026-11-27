# Known Limitations (honest, no fix invented)

1. **Full E2E still blocked** (unchanged rationale): foreign `:5173` + shared-DB fixtures.
   Coverage = backend integration (11 new) + mocked interaction layer (4 new).
2. **No cross-bucket search**: bounded composition has no global index; text search lives on
   the existing module pages (workbench links there). A unified search would need a new
   query subsystem — refused as scope creep.
3. **Merged-bucket totals are bounded**: cases-mine and rework-mine merge ≤100/source;
   reviews cap 200. Exact within caps; beyond-cap overflow is not silently dropped — caps are
   documented and far above realistic personal queues (no fake exactness claimed either way:
   the cap is disclosed in `workbench-architecture.md`).
4. **Case numbers resolve lazily**: rows show titles/status; case numbers load on expand via
   the authorized endpoint (no N+1 fan-out on list load). Consistent with Batch68.
5. **No per-technician team breakdown**: would need unbounded roster fan-out; team view shows
   unassigned queues only. No capacity/productivity/SLA metrics exist anywhere — refused.
6. **No mute/snooze, no custom buckets, no saved views**: visibility pref only. No digest,
   no email/SMS (Batch68 scope stands).
7. **Clinic users see an empty workbench**: correct (no staff data leaks), but portal work
   itself is out of scope — clinic users keep using the portal.
8. **Reasons are presentation labels**: `RequiresAction` is proven per bucket (startable state
   + endpoint), never a new domain state; terminal work is excluded, not labeled done.
9. **Four-hour budget is effort, not wall-clock**; only completed verification reported.
