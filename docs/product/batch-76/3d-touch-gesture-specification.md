# Batch76 — 3D Touch Gesture Specification (B2)

Contract (implemented in `ModelViewport.tsx`, canvas scope only):

| Gesture | Context | Result |
|---|---|---|
| One finger drag | viewport | Orbit (ROTATE, explicit mapping) |
| Two finger pinch/spread | viewport | Zoom (dolly) |
| Two finger drag | viewport | Pan (DOLLY_PAN) |
| Tap (≤4px move, pointerup) | viewport | Select model / place measure point (measure mode, overlay model only) |
| Double-tap | viewport | Fit workspace (skipped while measuring) |
| Tap annotation/pin | marker | Select (marker hit = model hit via same raycast) |
| Drag transform handle | gizmo active | Transform (controls disabled during drag) |
| Interrupted touch (`pointercancel`) | viewport | Anchor reset; no stuck drag, no phantom tap |
| Keyboard Enter/Space (focused canvas) | viewport | Center raycast (measure/select parity) |

Rules:
- `touch-action: none` applies ONLY to the WebGL canvas element. Page scroll,
  pinch-zoom of the document, and assistive gestures are untouched.
- No single gesture performs different actions by hidden mode, except tap =
  measure-point in measure mode vs select otherwise (mode is an explicit,
  labeled toolbar state with its own cursor + banner).
- Cancelled gestures never commit partial state (anchor reset; controls are
  OrbitControls-internal and already cancellation-safe).
- Reduced motion: no damping inertia, no continuous RAF; gestures still work.
