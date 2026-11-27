# MP17 — Test Results

Executed against the current worktree (`HEAD 6152196`, branch
`feature/product-suite-mp01-mp17`). Test stack used `DentalLabOs_Test` only. Development data
was not touched.

## Builds

| Command | Result |
|---|---|
| `dotnet build DentalLab.slnx -c Debug --nologo` | succeeded, 0 errors |
| `npm run typecheck` | passed |
| `npm run check:i18n` | 3074 keys × 4 locales, 0 problems |
| `npm run build` | passed; only the pre-existing >500 kB chunk warning |

## Backend unit tests

```powershell
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj -c Debug --nologo --no-build
```

Result: **357 passed, 0 failed**.

## Backend integration tests

```powershell
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -c Debug --nologo --no-build
```

Result: **605 passed, 0 failed** (2 m 40 s). The MP17 review, notification,
tenant-isolation, lifecycle, anchor, presence, evidence, and suspended-organization tests all
passed. The suite includes:

- `CollaborativeReviewTests` (6):
  - exact-version pin, join, real surface anchor, assignment, comments/reply, resolve, close,
    reopen, persisted thread;
  - off-surface anchor rejection and wrong-version anchor conflict;
  - non-participant/removed-member/cross-organization denial;
  - multi-connection presence, leave-one-tab behavior, newer-version detection without
    unpinning;
  - suspended-organization write blocking with session reads preserved;
  - exact-version measurement + comparison evidence accepted, while a measurement from another
    version or an unknown measurement id is rejected.
- `CollaborativeReviewEndpointsTests` (2):
  - two independent authenticated HTTP clients collaborate on the same pinned version;
  - anonymous 401, cross-organization 404, non-participant 404, off-surface 422, unresolved
    close 409.

The integration suite also re-ran all pre-existing MP13/MP14/MP15/MP16 and platform tests. The
MP17 review tests include an assertion that the existing Notification Center received the
`review-session-invited` event for the invited member.

## Real E2E tests

Stack:

- API `http://127.0.0.1:5199` against `DentalLabOs_Test`
- Vite `http://127.0.0.1:5190`
- Playwright `desktop-1280`, Chrome channel

Command:

```powershell
$env:E2E_WEB_URL='http://127.0.0.1:5190'
$env:E2E_API_URL='http://127.0.0.1:5199/api/v1'
npx playwright test e2e/mp17-evidence.spec.ts --project=desktop-1280
```

Result: **2 passed, 0 failed**.

The main test uses **two independent authenticated browser contexts**:

1. owner signs in, opens the Studio entry, creates a pinned session with an invited member;
2. member signs in in a second browser context and opens the same session;
3. owner picks a real surface point on the dental sample and creates an item linked to a real
   MP15 measurement on the same pinned version;
4. the item shows the authoritative measurement evidence card (linked, not copied);
5. member reloads, sees the durable item, opens the thread, and replies;
6. owner reloads and sees the reply;
7. member verifies the real Notification Center invitation and follows its direct review-session
   link;
8. presence polling shows both participants online with one connection each;
9. owner resolves the item, closes the session, uploads a newer version, reloads, and sees the
   newer-version warning while the session remains pinned to v1.

The Persian test creates and opens a session in RTL, captures desktop and 390×844 mobile views.

Combined regression run:

```powershell
npx playwright test e2e/mp17-evidence.spec.ts e2e/mp16-evidence.spec.ts --project=desktop-1280
```

Result: **6 passed, 0 failed**.

A previously executed adjacent Studio/Design run (not rerun in this pass) was **11 passed,
1 failed**; the failure was the pre-existing case-detail “Files” heading ambiguity already
observed in `files.spec.ts`, unrelated to MP17.

## Runtime fixes verified in this pass

- The review viewport now exposes a localized, `aria-live` **Model loaded** status with real
  triangle/vertex counts. It is both a canvas text-alternative and a deterministic evidence
  hook; the presence screenshot no longer captures an empty grid before the mesh paints.
- Notification detail now uses a neutral localized **By** label for review events instead of
  the file-specific “Uploaded by” label.
- Added the suspended-organization write-block/read-preservation integration test.
- Added exact-version evidence integration coverage: measurement and comparison links resolve
  for the pinned version, while a different-version measurement and an unknown measurement id
  are rejected.

## Important truthfulness notes

- The “two clients” E2E is two separate authenticated browser contexts, not two OS processes.
  It proves independent authorization, independent API sessions, durable persistence, and
  presence polling.
- Durable review updates are **not pushed**. The test explicitly reloads/refetches the second
  client to observe the comment. Presence is authenticated polling, not WebSocket.
- The STL fixture is the repository dental sample (`bodyParts3D-teeth.stl`). The newer version is
  a translated copy of the same real mesh, used only to exercise version detection; the review
  session stays pinned to v1.
- A completed review is not design approval or production release.

## Not hidden

No failing MP17 test was suppressed. No mocked collaboration result is presented as real
multi-client behavior.
