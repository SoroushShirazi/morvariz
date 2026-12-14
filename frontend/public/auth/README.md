# Auth hero assets

Original, in-repository vector art for the Morvariz sign-in stage:

- `stage-art.svg` — the cinematic ribbon field, light pools, orbit marks and dust.
- `tooth-molar.svg` — the stylized glossy molar (crown, three roots, enamel
  shading, contact shadow).
- `tooth-ribbon.svg` — the thin ribbon that crosses the cervical line.

They are self-contained SVG files loaded as `<img>` by `AuthFrame`; no runtime
filters, WebGL, external fonts or third-party assets are involved. Edit these
files directly — they are the source of truth. The specimen is a stylized
illustration, not a clinical model.

The stage is decorative (`aria-hidden`); the form column owns the only `h1`
and every action. Keep the illustration caption in `authSpecimenNote` in all
four locales.
