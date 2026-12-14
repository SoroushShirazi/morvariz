# Three.js Resource Management (Batch106 — re-verified, real canvas)

ModelViewport owns renderer/scene/camera/lights/controls/listeners; unmount cancels rAF, removes 7+ listeners, disposes gizmo/controls/renderer, traverse-disposes overlay groups (caller-owned parsed geometry exempt by documented design); reduced-motion + tab-visibility honored; object URLs revoked. Live proof: headless Chrome renders the 2 MB fixture (evidence screenshot, real triangles — not a blank canvas). No leaks found; no duplicate loops; no new workers.
