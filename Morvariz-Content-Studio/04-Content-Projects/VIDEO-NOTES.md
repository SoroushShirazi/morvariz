# Raw Video Recordings — Editing Notes

These are **raw source recordings** of the real Demo app. They are not edited reels, not color-graded, and not approved for publishing.

| Scenario | File | Duration | Resolution | Start | Final state | Status |
|---|---|---|---|---|---|---|
| WF-01 | `report/videos/WF-01.webm` | ~14 s | 1440×1000 | `/org/{org}/cases` | Case C-2026-0004 with the FDI chart visible | Raw, verified file |
| WF-02 | `report/videos/WF-02.webm` | ~12 s | 1440×1000 | `/org/{org}/quality-center` | Quality release 7/8, ReadyWithWarnings | Raw, verified file |
| WF-03 | `report/videos/WF-03.webm` | ~13 s | 1440×1000 | `/org/{org}` | Production control tower | Raw, verified file |

Machine-readable metadata: `report/video-run.json`. SHA-256 and sizes: `report/ASSET-MANIFEST.json`.

## Editing notes for a human editor

### WF-01 — Cases → chart

- Use the scroll from the case table to the case detail as a transition; trim the dead first second.
- The strongest frame is the chart: keep tooth 14 and the arch labels on screen for at least 2 seconds.
- Do not add a fake cursor ripple or a synthetic measurement; the Studio is blocked.
- If adding captions, keep them above the chart, never over the tooth numbers.
- The English “Record inspection” text above the chart is present in the real UI. Either crop above it or leave it and disclose that localization is in progress. Do not paint it out.

### WF-02 — Quality release

- The story is the **7/8**, not the table.
- Cut from the tab click to the ring; hold on the warning chip.
- Add a simple text card: “7/8 — one warning retained” if a vertical edit is needed.
- Do not turn the table into a green “all passed” graphic; that would be a false claim.

### WF-03 — Home → control tower

- Use the home operational cards as the setup, then cut to the control tower.
- The control tower has technical metadata; crop the top or add a caption that the source tags are technical.
- Do not add a fake trend line or a fake volume chart.

## What is missing

- No polished 1080×1920 vertical edit.
- No voiceover, music, or captions.
- No Studio footage (blocked).
- No real customer testimonial (none exists).
- No performance metrics (none measured for this package).

## Approval

All videos are **pending human approval** and **not published**. A human editor must review the crop, the disclosure, and the absence of sensitive data before export.
