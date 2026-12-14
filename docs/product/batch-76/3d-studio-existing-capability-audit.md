# Batch76 — 3D Studio Existing-Capability Audit (summary record)

Full audit evidence: subagent report (15–16 §1–7 domains inspected file by line;
see baseline-and-mobile-3d-inventory.md for the condensed classification).

Verdict counts: 18 capabilities examined — 18 real (0 stubs, 0 dead buttons,
2 unwired-but-superseded helpers `setClip`/`setWireframe`, 1 label-overreach
fixed by documentation: annotations toggle affects measurements only).
Formats honest (5 parsed, rest rejected loudly). Units honest
(`unitLabel` + `scaleUnknown`). Transform/measurement locality explicit in UI.
Resource gaps found and fixed this batch: overlay disposal on remove/swap,
unmount Line/Grid/Axes disposal, suspend-on-hidden, DPR staleness.
Remaining known costs documented (3 RAF loops in split compare, no fps data).
