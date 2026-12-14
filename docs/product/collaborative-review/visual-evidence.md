# MP17 — Visual Evidence

All images come from the running product with the real Review Room route, the real Test API, and
a real dental mesh fixture. The main two-client flow uses two independent authenticated browser
contexts. No static mockups or fabricated chat data are used.

| # | File | Size | Language | Scenario | What it proves |
|---|---|---|---|---|---|
| 1 | `rv-studio-entry-en.png` | 1280×800 | EN/LTR | Digital Studio entry | Real loaded case asset and “Collaborative review” action for the exact active asset |
| 2 | `rv-create-desktop-en.png` | 1280×800 | EN/LTR | Session setup | Exact pinned asset/version, title/scope, and real invited participant selection |
| 3 | `rv-workspace-desktop-en.png` | 1600×1000 | EN/LTR | Session workspace | Large pinned mesh, localized “Model loaded” triangle/vertex status, session identity, participants, real presence, review navigation |
| 4 | `rv-second-client-desktop-en.png` | 1280×800 | EN/LTR | Second authenticated client | Same pinned session opened independently by the invited member |
| 5 | `rv-spatial-item-desktop-en.png` | 1600×1000 | EN/LTR | Real surface anchor | Yellow selected marker on the actual mesh, anchor coordinates, thread inspector |
| 6 | `rv-thread-second-client-desktop-en.png` | 1280×800 | EN/LTR | Reply from second client | Durable threaded comment authored by the second authenticated membership |
| 7 | `rv-presence-desktop-en.png` | 1600×1000 | EN/LTR | Presence polling | Both participants shown online with authenticated connection counts; polling notice |
| 8 | `rv-closed-desktop-en.png` | 1600×1000 | EN/LTR | Closed session | Closed state, resolved item, preserved comments/anchor, reopen action |
| 9 | `rv-newer-version-desktop-en.png` | 1600×1000 | EN/LTR | Newer version warning | Session remains pinned to v1; v2 shown separately with explicit comparison link |
| 10 | `rv-create-desktop-fa.png` | 1280×800 | FA/RTL | Persian setup | RTL form, localized labels, exact asset context |
| 11 | `rv-workspace-desktop-fa.png` | 1280×800 | FA/RTL | Persian workspace | RTL layout, localized status/category/actions, LTR technical identifiers |
| 12 | `rv-workspace-mobile-fa.png` | 390×844 | FA/RTL | Mobile review | Geometry-first mobile stack: canvas, items, session/participant context; bottom navigation |
| 13 | `rv-notification-invite-en.png` | 1280×800 | EN/LTR | Notification Center invitation | Real in-app notification with a neutral “By” actor label and direct “Review session” link to the pinned session |
| 14 | `rv-evidence-desktop-en.png` | 1600×1000 | EN/LTR | Measurement-linked review item | Real MP15 measurement card (`distance · euclidean-3d · v1 · coordinate units`) attached to the spatial item; source record is linked, not copied |

## Visual defects found and corrected during QA

- The original three-column desktop layout squeezed the canvas at 1280px. The layout is now
  geometry-first: two columns at laptop width with the inspector below, three columns only at
  wide desktop.
- Mobile had an unintended two-column grid caused by an unconditional `col-span-2`; the canvas
  now stacks first, followed by review items and session context.
- The selected review marker was not visibly distinct; it now renders with a yellow selected
  marker while open/resolved markers remain blue/slate.
- Session status labels were raw English values in RTL; they are now localized.
- Backend activity detail text was English and could leak into RTL; the UI now renders localized
  action labels, actor, and time instead of raw detail strings.
- Duplicate presence connections after reload were caused by a new connection id per mount;
  the tab now reuses a sessionStorage connection id.
- The newer-version screenshot initially captured the viewer before the pinned geometry loaded;
  it now waits for the canvas and model state.
- The presence screenshot could still capture an empty grid because the canvas was visible
  before the mesh painted. The viewport now exposes a real “Model loaded · triangles · vertices”
  status, and evidence waits for that status.
- Notification detail showed “Uploaded by” for review invitations; review events now use a
  neutral localized “By” label.

## What these images do not prove

- They do not prove WebSocket or push delivery. Durable changes are API-refreshed; presence is
  authenticated polling.
- They do not prove formal design approval, clinical validity, or production readiness.
- They do not prove region anchors or anchor transfer to newer versions (not implemented).
- They do not prove multi-instance push coordination.
