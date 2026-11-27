# Feature 46 — UI/UX Implementation

Page: `frontend/src/pages/Partners.tsx` (route `/org/:orgId/partners`).
Real API via `api()` + `useApi`/`useMutation`; design-system primitives
(`Page`, `Section`, `Field`, `TextInput`, `SecondaryButton`,
`ConfirmDialog`, `Empty`, `ErrorBox`, `Skeleton`).

## Five tabs (`role="tablist"`, `aria-selected`)

`partners` (registry + credentials), `deliveries` (subscriptions +
delivery history), `activity` (redacted log search), `developer`
(quickstart + troubleshooting), `contracts` (versioning/scope reference).
Deep-linkable tab state; partner/subscription expanders use `aria-expanded`.

## Credentials: rotate / revoke, one-time reveal, copy

Issue and rotate return the raw `dlp_` key once; `SecretReveal` shows it
with copy-to-clipboard (`Copy` icon, `copiedLabel` feedback, manual-select
fallback) and it is never persisted client-side beyond reveal state. List
rows show only `keyPrefix…`, labels, `lastUsed`/`expires`/`revoked`
timestamps. Rotation is behind `ConfirmDialog` (old key dies immediately).

## Subscriptions: secret once + rotate + enable/disable

Create returns the HMAC `signingSecret` + `secretVersion` exactly once with
the same reveal/copy pattern. Rotate bumps `vN→vN+1` (old secret stops
verifying); enable/disable toggles `IsActive` (disabled subscriptions fail
fast, never dispatch).

## Delivery detail drawer + attempt timeline + replay

Selecting a delivery loads `GET …/deliveries/{id}` (delivery + immutable
attempt timeline: number, outcome, HTTP status, duration ms, failure
category, safe error, timestamps). Replay (`POST …/replay`) resets to
`Pending` with the original `EventId` — no new business event.

## Activity search

Filters: partner, `kind` (e.g. `auth-failure`), `outcome`, date range, cap
(default 100, max 500). Rows show kind chip, method, route template,
status, error category, short correlation id. Redaction is server-side by
construction; UI adds no secret-bearing fields.

## Developer quickstart + troubleshooting

Numbered onboarding, auth/scope snippets, first-request examples,
signature-verification samples (cURL/TS/C#), rotation guidance, and a
troubleshooting list (403 causes, 4xx-terminal vs retryable, backoff
max-8/cap-30m, DeadLetter→replay). Endpoint reference mirrors live routes.

## i18n, RTL/LTR, responsive, a11y

Keys under `pt_*` + `partners*` in `frontend/src/i18n/strings.ts` for fa
(default), en, ar, de. Codes, URLs, secrets, timestamps, and samples carry
`dir="ltr"`; prose follows locale RTL. Layout is fluid with wrapping chips
and timelines; E2E captures desktop EN + FA screenshots. A11y: tablist
semantics, `aria-selected`/`aria-expanded`, labelled icon buttons,
`aria-hidden` decorative icons, focus-visible controls, full keyboard
operability of tabs, dialogs, and drawers.
