# Morvariz — Instagram Brand & Composition System

This is a **marketing** system. It does not change the application UI. Every product screenshot remains the real running app; the frame, type, and copy are editorial.

**Source of truth for product design:** `.stitch/DESIGN.md` and `frontend/src/index.css`.  
**Executable composition:** `artifacts/instagram/scripts/compose.cjs` (HTML/CSS rendered at exact sizes by Playwright).  
**Generated HTML:** `artifacts/instagram/scripts/generated/` (for review and reuse).

---

## 1. Palette

### Brand / editorial (primary for Instagram)

| Token | Value | Use |
|---|---|---|
| Midnight | `#081226` | Brand posts, story stage |
| Midnight 2 | `#0d2140` | Secondary dark field |
| Deep teal | `#0d4e51` | Quality / trust posts |
| Teal | `#007477` | Eyebrows, links, small accents |
| Cyan | `#5eead4` | Material accent, rules, CTA highlights |
| Porcelain | `#f6f8f7` | Light post canvas |
| Paper | `#ffffff` | Screenshot cards |
| Ink | `#0a0a0a` | Headlines on light |
| Body | `#404d4d` | Body copy on light |
| Line | `#e2e9e8` | Hairlines |
| Night body | `#b9c7e2` | Body on midnight |

### Product semantics (only inside screenshots)

`#1d52de` action blue, `#0e7c74` clinical teal, `#177245` pass, `#95570f` warning, `#b03240` error. Do not use these as decorative marketing colors; they belong to the product state.

---

## 2. Typography

| Role | Family | Weight | Notes |
|---|---|---|---|
| English display | Manrope | 800 | Tight tracking, large scale |
| English body | Manrope | 500 | 23–24 px at 1080 width |
| Persian display | Vazirmatn | 700 | Zero letter-spacing, line-height 1.12–1.3 |
| Persian body | Vazirmatn | 400 | 23–24 px at 1080 width |
| Technical codes | Manrope / Cascadia Mono | 500–700 | LTR; use only for real IDs |

Rules:
- Persian and Arabic: **zero letter-spacing**.
- English: display tracking between `-0.05em` and `-0.02em`; body tracking `0`.
- Never use all-caps Persian. Eyebrows in Persian are normal case.
- Do not use a font that is not in the product or this system.

---

## 3. Grid and canvas

- Instagram portrait: **1080 × 1350**.
- Instagram story: **1080 × 1920**.
- Safe margin: **64 px** posts, **72 px** stories.
- Top bar: brand mark + `MORVARIZ`, issue label `CATEGORY / NN`.
- Footer: `MORVARIZ · …` on the left, source/issue on the right (LTR).
- Screenshot cards: white surface, 1 px line, 22 px radius, soft shadow. Do not add a fake browser chrome.
- Brand post hero: full-bleed image, edge to edge, no rounded corners.
- Keep at least 80 px between a headline and the screenshot card.
- Never stretch a screenshot. Use `width:100%; height:auto` or an explicitly documented crop.

---

## 4. Screenshot treatment

**Preserve authenticity:**
- The screenshot is placed as an `<img>`; no element is redrawn.
- Crops are allowed only to focus on a real region; the crop rectangle is recorded in `ASSET-MANIFEST.json`.
- Do not blur, recolor, or “beautify” UI text.
- Do not remove warnings, empty states, or status labels to make the product look better.
- Do not add a fake cursor, fake tooltip, fake chart, or fake metric.

**Framing:**
- Product posts: porcelain canvas, white card, generous negative space.
- Brand posts: midnight canvas, full-bleed landing hero.
- Quality posts: deep teal canvas; the light screenshot becomes the “evidence sheet.”
- Use the product’s own corner marks subtly; do not turn the post into a sci-fi HUD.

---

## 5. Logo and wordmark

- Use the actual PWA icon (`frontend/public/icons/icon-192.png`) as the brand mark.
- Wordmark: `MORVARIZ` in Manrope 800, uppercase, tracking `-0.02em`.
- Minimum mark size: 40 px in a 1080 canvas.
- Do not recolor the mark. Do not place it on a busy area of a screenshot. Do not invent a new logo.

---

## 6. Voice

- Short declarative headlines.
- One idea per post.
- Prefer a concrete noun (“release”, “chart”, “shipment”) over an abstraction (“synergy”, “ecosystem”).
- Admit the limit: “one warning remains”, “demo data”, “history insufficient”.
- No exclamation marks. No “revolutionary.” No “AI magic.” No emoji in the visual; captions may use a small arrow.

---

## 7. Reusable templates (A–F)

### A. Brand campaign

- Canvas: midnight, 1080×1350 or 1080×1920.
- Full-bleed landing hero or 3D stage.
- Eyebrow: `THE OPERATING SYSTEM`.
- Headline: 2 lines, 72–96 px.
- Sub: 1–2 lines, 23 px.
- Footer: `MORVARIZ · DENTAL LAB OPERATING SYSTEM`.
- Example: `posts/post-01-one-record.png`, `stories/story-01-operating-system.png`.

### B. Product feature post

- Canvas: porcelain.
- Top bar + eyebrow `CLINICAL / OPERATIONS / DELIVERY`.
- Headline 64–68 px.
- Sub 23 px, max 2 lines.
- Screenshot card: 952 px wide, height auto, documented crop.
- Meta line with real case/shipment IDs.
- Footer: `MORVARIZ · LIVE PRODUCT CAPTURE`.
- Examples: `posts/post-02-tooth-truth.png`, `post-04-whole-lab.png`, `post-05-until-delivered.png`.

### C. Workflow storytelling

- 3–5 slides or a story sequence.
- Slide 1: the problem in one sentence.
- Slide 2: the live surface that solves it.
- Slide 3: the evidence state (warning, pass, tracking reference).
- Slide 4: the promise, stated honestly.
- Use one screenshot per slide; never repeat the same crop.
- Source material: `report/videos/WF-01/02/03.webm` and the raw captures.

### D. Problem / solution

- Split composition: left/right or top/bottom.
- Problem side: quiet text, no fake “before” UI.
- Solution side: one real screenshot crop.
- Do not invent a competitor screenshot or a “before” interface.
- Example headline: “A case is not a folder of files. It is a sequence of decisions.”

### E. Educational carousel

- 6–8 slides, 1080×1350.
- Slide 1: one question.
- Slides 2–6: one concept per slide, with a small real crop or diagram.
- Slide 7: “What this does not do” — a trust slide.
- Slide 8: CTA.
- Keep diagrams schematic and clearly labeled; never present a diagram as a live screenshot.

### F. Product announcement

- Only for features that are **A** status.
- Headline: the user outcome, not the internal module name.
- Include one real screenshot and one limitation line.
- Date and version are allowed; invented availability is not.
- Do not announce F17 (Studio) or F18 until the crash is fixed.

---

## 8. Reuse

1. Add a config entry to `compose.cjs` with `type`, `theme`, `headline`, `sub`, `image`, `source`, `crop`.
2. Run `node artifacts/instagram/scripts/compose.cjs`.
3. Review the generated HTML in `scripts/generated/`.
4. Check the PNG at 1080×1350 or 1080×1920.
5. Add the asset to `ASSET-MANIFEST.json` by running `node artifacts/instagram/scripts/manifest.cjs`.
6. Human approval before publishing.

Do not edit a generated PNG by hand. Change the HTML/config and re-render so the source remains traceable.
