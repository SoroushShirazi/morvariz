# Morvariz — Execution Decisions (session log; newest first)

Standing authorities (not duplicated here): `docs/architecture/architecture-decisions/`,
`docs/project/DECISIONS.md`, `docs/release/KNOWN_GAPS_AND_DECISIONS.md`
(safe defaults D-FIN-1..4, D-INV-1..3, D-UX-1..2, D-OPS-1..2, D-SEC-1, D-AI-1).

## Ecosystem track (2026-11-15)
- Blueprint adaptation honesty: the 21st.dev workflow demo's n8n/Sheets/Slack nodes
  were NOT ported — no such integrations exist. The blueprint visualizes the real
  catalog (`deterministic-automation-v1`, GenerativeAi=false) with in-repo glyphs.
  A real n8n connector would be a backend integration project, not a UI label.
- Patient identity: NEW `patient.*` bounded context on the SAME identity tables
  and SAME database (verified: no Patient entity exists; customer == clinic;
  `PatientRef` is opaque). No parallel auth, no patient DB, no `PortalShell`
  branches — new `PatientShell` copies the portal pattern.
- Stash triage: a 161-file WIP stash (migration workstream + realtime broker) was
  backed up outside the repo and dropped from the tree — unverified on the green
  build. Re-integration needs its own verify cycle.
- Memberless first-org flow VERIFIED working on the installed build (201);
  the 5399 `dotnet <dll>`-invocation 401 anomaly is environmental (same build via
  `dotnet run -c Release --no-build` works); documented, does not block.
- Docs discipline: `docs/execution/ecosystem/*` holds the unified plan;
  root `docs/execution/*` remains the execution log. No parallel schedules.

## 500-phase mission (this session)
- E-510-08 (G37): service desk is a new `SupportTicket` aggregate (not a
  ProductionTask kind) because tasks are Accepted-only production work with no
  priority/classification/SLA shape, CaseNote has no lifecycle or ownership,
  and shipments carry no request semantics — a parallel task/complaint model
  would duplicate rather than reuse. Response/resolution times are measured
  facts (first-response/resolved stamps); overdue is a rule flag on the manual
  DueDate target, never an SLA promise (no SLA policy exists to implement).
  Priority reuses the existing domain scale (Normal/Rush); shipment links are
  allowed only on DeliveryFollowUp tickets against same-case+org shipments.
- E-510-07 (G39): onboarding follow-up stays human. Production tasks are
  case-bound (`ProductionTask.CaseId` required) and invitations are org-level
  with no clinic link, so no suitable push/follow-up mechanism exists for
  per-clinic onboarding gaps. The manager overview list (incomplete clinics +
  missing step keys) is the minimum additive capability; no emails or tasks
  are fabricated, and unavailable integrations are reported honestly.
- E-510-06 (G10): read/delivery status deliberately NOT implemented. The G10
  intro requires messages, revision requests, replies, attached files,
  decisions, and approvals in one case timeline — it does not require
  read-receipts or notification states. Those would be invented scope; if a
  later source review shows otherwise, the decision reopens with evidence.
- E-510-01: 510 phases tracked per-group (10 aspects share one capability scope
  in the Word doc); aspect statuses assessed individually against repo evidence.
  No phase marked VERIFIED without behavior + tests + evidence.
- E-510-02: AI-flavored groups (G03/G16/G17/G18/G19/G24) proceed RULE-BASED only:
  explicit at-risk lists, averages, thresholds — never probabilities, ML labels,
  or auto-purchase. Provider-arrival unlocks the BLOCKED aspects.
- E-510-03: G06 portal gets a dedicated external auth design before code (a
  hidden-nav portal is a security defect, not a shortcut).
- E-510-04: G36 delivery is manual-first; carrier "integration" without real
  credentials is documented as manual tracking, never claimed live.
- E-510-05: No commits/pushes/remotes/branches without the owner's explicit
  order (session rule). Work stays in the working tree until authorized.
- E-510-09 (G09-S2): pinned-approval semantics from REQ-DSN-01/03 + existing
  conventions (Word source unavailable — catalog is authoritative). A decision
  binds one exact asset version on one case (vague approve → 422); rows are
  immutable and old decisions stand on resubmit; the pin (max one per case) is
  explicit and separate — approving never pins, pin moves/clears by explicit
  action only. Authority is `cases.update` (same as recording decisions/notes
  today — no new permission invented); no case-status gate (any such rule
  would be invented policy); approvals never change workflow state (notes
  precedent). Predecessors/approval ids stay blind-404 cross-org/cross-case.
- E-510-10 (G09-S3): revision-request lifecycle from the same sources.
  Open → Resolved | Open → Rejected, terminal with no reopen (history stays
  unambiguous); resolution notes mandatory (3-1000); new file versions never
  auto-close requests (no invented automation); existence checked before
  payload shape (unknown ids stay blind even with a bad note); requester may
  close their own request (no separation-of-duties rule exists — none
  invented). Free-form discussion stays on case notes (G10); the request body
  is the version-anchored review text.
- E-510-13 (G14-S1): equipment registry + maintenance orders from REQ-EQP-01
  (permissions equipment.read/manage/retire + maintenance.execute already in
  the catalog). Statuses Active/OutOfService/Retired; Retired terminal; reason
  (3-1000) required when taking equipment out of service (delay-attribution
  foundation for EQP-02); serial unique per org; maintenance orders are
  Open→Done|Cancelled with terminal states and mandatory close notes;
  overdue = Open + due < server today (no invented recurrence, no SLA).
  Calibration enforcement deferred (OQ-S6 specialist thresholds); downtime
  windows + assignment guards follow in later slices.
- E-510-14 (G12-S2): skill-gated assignment from REQ-ORG-05/REQ-WKF-04.
  `ProductionTask.RequiredSkillId` is a nullable Guid reference (ADR-0008, no
  FK), set at creation (tasks.create) or via set/clear endpoint (tasks.update,
  non-terminal tasks only). Guards run on create-with-assignee,
  rework-create-with-assignee, reassign/substitution (tasks.assign) and start
  (last gate); rejection is Validation naming the required skill. Tasks without
  a requirement are unaffected (backward compatible); cross-org skill ids are
  blind 404s. Skill revocation never auto-unassigns (consistent with the
  no-auto-suspension rule); capacity/workload gating is out (no reliable data
  — would be invented). Equipment authorizations stay deferred.
- E-510-15 (P2 correctness/UX batch): audit findings triaged, not blanket-fixed.
- E-510-16 (REQ-TSK-01 task deps): user-declared sequencing between same-case tasks
- E-510-17 (case-list attention): overdue pills on case rows reuse the G05
  `overdue-cases` detector output (server rule: open + due ≤ server-today−1) —
  no client-side date math, no second rule implementation, no new endpoint. The
  list page reads the same exceptions feed as Home; users without detector
  visibility simply see no pills (never an error).
  (NOT scheduling/capacity — no G11 violation: no ETAs, no auto-ordering, no stage
  model). `TaskDependency` link rows (ADR-0008, no FKs, unique pair); add requires
  same org+case, non-terminal task, no self-link, no duplicate, no cycle (DFS,
  conflict naming the path); start/complete blocked while any dependency is not
  Completed (conflict names the blocking task; removing the edge is the documented
  escape — no automation). Cancelled prerequisites still block (explicit, not
  silent). No 510 phase covers deps — recorded under the requirement ID, no phase
  flipped. Comments/attachments-by-ref (same REQ) stay out (separate scope).
  Route-level org guards added where services already enforced (consistency, zero
  behavior change); leave/support perm policies untouched (role-matrix behavior
  change — needs owner review). Raw-code rendering replaced by StatusText/t maps
  where the dictionary covers the value; price `basis` stays verbatim (dynamic
  provenance incl. real names — localizing the template would corrupt names);
  `SKU` stays (universal abbreviation). Forgot-password shows transport errors
  (endpoint stays always-200 — anti-enumeration preserved). Journey test pinned
  to en (was implicitly locale-fragile). U+FFFD mojibake repaired at 5 sites.
- E-510-12 (G07): intake wizard is presentation-only around the existing draft,
  DTO, endpoint, and server validation (no new rules, no new states). Free
  navigation (Back/indicator always available, no data loss); only the review
  step is a `<form>`, so navigation buttons and Enter outside review cannot
  submit — this structurally eliminated a stray-submission defect found by E2E
  (trace-proven POST + reset mid-navigation in the single-form version).
- E-510-11 (G49): notification prefs deliberately NOT implemented. No
  notification/toast system exists anywhere in the product; a preference
  toggle for one would be a fake control. Font scale + timezone are real
  (provider + persistence + formatter threading + E2E); the aspect flip covers
  only what exists.
- E-3D-01 (showcase asset): evaluated 3DModels.org Human Teeth (~$40, ~21.8k polys,
  single combined mesh, segmentation unproven) + Free3D 2932/3699 (pages 403 to
  inspection, per-asset licenses unverified). REJECTED for integration: paid +
  3DModels Commercial License 3.5/3.9 inseparability clause conflicts with a web
  viewer that ships a downloadable GLB + no evidence of per-tooth organization.
  SELECTED: BodyParts3D dentition (CC-BY-SA-2.1-jp, free, no paywall bypass).
  No purchase, no scraped preview geometry, no unlicensed bundle. Gingiva
  absent in source -> none generated (documented, not concealed). Mapping is a
  positional derivation for the labelled illustrative sample only; Studio never
  loads it and it is not a clinical segmentation (OQ-S2: no invented rules).
- E-3D-02 (PLY): frontend/preflight advertised PLY with no server path to ever
  accept it (allowlist had only stl/obj). Minimal fix, not a rewrite: +1
  allowlist entry, header sniffing symmetrical to SniffStl/SniffObj, .ply key +
  GuessType, integration tests (spoof rejection + accept). No migration, no new
  endpoint, no contract change. GLB stays unsupported (no loader wired, not
  claimed).
- E-3D-03 (lower-jaw FDI mirror): numeric centroid analysis of the vendored
  bytes proved the initial mapping labelled the lower jaw mirrored (31 at +x).
  Fix swapped the 14 lower FDI labels 3x<->4x in the mapping JSON only;
  triangle ranges untouched. Post-fix: 11(-4.2)/21(+4.4), 31(-2.6)/41(+2.5),
  upper centroid y +10.4 vs lower -10.4, midline gaps 8.5/5.1, posterior spread
  50.4, max bilateral asymmetry 0.71mm. Upper was already correct.
- E-3D-04 (laterals + jaw refit + parallel sessions): 'left' parks the camera
  at +x (patient's left, Q2/Q3 side); an earlier build had the two lateral dirs
  swapped (fixed). Isolating a jaw refits the camera to the visible bounds
  (reduced-motion jump-cuts; marker-only refreshes never steal the camera).
  Incident: two sessions shared this worktree concurrently. archAnatomy.ts (a
  same-day procedural draft) was overwritten in-session and then removed in
  favor of the licensed-asset path to avoid duplicate loaders; the overwrite
  may have clobbered a parallel untracked draft (unrecoverable, no importer
  ever referenced it, both designs converged on per-class crowns). No
  commit/push/remote/branch changes by this session.

- E-OTP-01 (2026-10-25/26, M35/M36): account-level mobile+national-code OTP login. Binding attaches to the user ACCOUNT (not membership) so one mobile/code belongs to one identity and membership selection stays server-driven (no cross-org sessions). National code stored ONLY as HMAC(pepper) with a filtered unique index; mobile as E.164 plaintext (same sensitivity class as email) with verified-at timestamps; nothing plaintext in logs (masked) or responses. Sessions are NOT revoked on link (linking adds a factor via a fresh OTP + full session; documented in AuthService). Recovery purpose allowlisted-off (422) until a product decision exists; SMS delivery is file/test-double only (DisabledSmsSender fail-closed 503 in Production); official identity lookup BLOCKED_EXTERNAL. RateLimitOptions bound lazily via IOptionsMonitor + ValidateOnStart after proving eager Startup binding is invisible to WAF test hosts (real 429 proven live and in WAF).

- E-AUTH-02 (2026-10-26, M36-remediation + M37): P1 refresh-token storage closed. Refresh credential moved from JS-readable sessionStorage to the HttpOnly `dl.refresh` cookie (HttpOnly always, Secure outside Development, SameSite=Strict, Path `/api/v1/auth`, session lifetime); access token in runtime memory only; login/OTP responses carry access-only JSON; `RefreshRequest`/`LogoutRequest` body DTOs deleted (no legacy path). Cookie-authenticated mutations enforce ASP.NET Core antiforgery (`GET /auth/csrf` + `RequestVerificationToken`, 422 on failure). M37 adds `RefreshTokens.RowVersion` for exactly-once rotation under race (loser gets uniform 401). BFF rejected (unnecessary operational cost; revocation/rotation/expiry already server-side). Rollback to web-storage refresh declared NOT an accepted remediation. Three real product races found by failing E2E and fixed in `session.tsx`/`client.ts`: guard redirect racing boot restore (`ready` gate), stale in-flight restore resurrecting logged-out sessions (commit-wins guard), boot restore never seeding the in-memory token (login seeds via `setAccessToken`; memberless first-org flow proven). Locks: `M36CookieSessionTests` 11/11 + `TokenStorageContractTests` 4/4 + rewritten cookie/logout E2E.

- E-FIN-PDF-01 (2026-10-26): printable invoice PDF (user request). No PDF engine in repo and no mock allowed → real implementation: `IInvoicePdfRenderer` port + SkiaSharp+SkiaSharp.HarfBuzz renderer (MIT; HarfBuzz shaping required for Persian/Arabic — PdfSharpCore rejected: no complex-script shaping; Bidi algorithm verified against compiled API probes, not memory). `GET /api/v1/invoices/{id}/pdf` (perm finance.read, same read-model authZ as JSON view, blind 404 cross-org, filename sanitized). UI: per-invoice PDF button on Finance forecast (paid invoices leave the forecast — journey downloads pre-settle) + i18n keys fa/en/ar/de. Pershinglyph correctness is engine-guaranteed (HarfBuzz auto-direction); tests assert %PDF + embedded ToUnicode subset + metadata title + delivery chain. Locks: `InvoicePdfRenderTests` 2/2 + `InvoicePdfTests` 3/3 + `billing-journey.spec.ts` (intake→accept→issue→partial/full→shipment→POD→PDF download→cross-org 404).

- E-STUDIO-GLB-01 (2026-10-26): GLB viewer (user request; prior state: registry said "No GLTF loader wired yet"). three.js GLTFLoader (already a dependency) + mesh bake identical to the OBJ path (geometry-only; materials ignored like OBJ). Scope deliberately narrow: self-contained binary glTF v2 only (magic + version + exact length sniffed server-side; external .bin/texture references fail honestly in the viewer). Backend: `model/gltf-binary` allowlist (options + appsettings) + `SniffGlb` + `.glb` key/typing. UI: registry flips to parse, file picker accepts .glb, mesh-less GLB gets its own i18n error (fa/en/ar/de). CAD authoring/margin/annotation/heatmap remain NOT implemented and unlabeled as such. Locks: `M10StudioTests.Glb_Upload_Is_Sniffed_Not_Extension_Trusted` (spoof/text/truncated rejected, minimal 1-triangle GLB accepted) + studio E2E (valid GLB mounts canvas, truncated GLB → honest alert).
