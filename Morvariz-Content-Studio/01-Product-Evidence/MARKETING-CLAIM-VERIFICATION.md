# Marketing Claim Verification

**Purpose:** prevent the content package from turning a real product into a set of unsupported promises.

**Rule:** a claim may be used only if the evidence column points to a live capture, a real API response, or a repository artifact that specifically supports it.

| Claim | Evidence | Verdict | Allowed wording |
|---|---|---|---|
| “One auditable case record from intake to delivery.” | Case detail, lifecycle strip, history, audit route, quality release, shipment. `raw/desktop-09-case-detail-top.png`, `raw/desktop-11-quality-release.png`, `raw/desktop-16-shipments.png` | **Supported** | “One case record from intake to delivery, with production, quality, files, finance, inventory and clinic collaboration attached to it.” |
| “Production, QC, files, finance, inventory and clinic collaboration are attached to the same case.” | Production/QC/finance/inventory/shipment screens captured; files panel visible on case detail; clinic data present. | **Partially supported** | List only the surfaces actually shown. Do not claim a verified external clinic portal workflow; it was not exercised. |
| “Persian-first, RTL by design.” | Persian UI, RTL layout, logical properties; Persian chart note says the anatomy is fixed and not mirrored. `raw/desktop-10-case-dental-chart.png` | **Supported** | “RTL-first interface with a fixed anatomical chart.” Mention the mobile overflow as a known limitation only if asked. |
| “Four locales: fa, en, ar, de.” | Dictionaries and locale registry exist; Persian and English landing/home captured. `raw/desktop-21-landing-english.png`, `raw/desktop-22-home-english.png` | **Partially supported** | “Four locales in the product; Persian and English were visually verified in this build.” Do not claim a clean four-locale audit while Persian screens leak English. |
| “3D studio / digital studio.” | The route exists, but loading any model crashes. `raw/audit-studio-model-load-failure.png` | **Unsupported / blocked** | Do not claim a working 3D studio. The landing 3D tooth stage is a separate, working visual; it is not the Studio. |
| “Measurements / mesh intelligence / model comparison.” | Routes exist; not exercised; shared 3D viewport blocked. | **Unsupported in this build** | Do not mention in marketing until verified. |
| “AI / Copilot / intelligent automation.” | Deterministic rules exist; the repository states model-backed AI is planned and labeled. No AI feature was verified here. | **Unsupported** | Do not use “AI-powered,” “autonomous,” or “intelligent” as a product claim. If referring to the deterministic preflight, call it “rule-based preflight.” |
| “Full CAD design engine.” | Not implemented; the product describes itself as a review/measurement workspace, not a CAD authoring engine. | **Unsupported** | “Review and measurement workspace,” not “CAD design suite.” |
| “Certified / compliant / HIPAA / ISO.” | No certification artifact exists in the repository. | **Unsupported** | Do not mention certifications or compliance. |
| “Used by N laboratories / N technicians.” | No customer count exists; the Demo org is synthetic. | **Unsupported** | Do not state customer counts or logos. |
| “Reduces turnaround / saves X hours / ROI.” | No measured business outcome; no benchmark. | **Unsupported** | Do not state ROI or time savings. |
| “Real-time operations.” | Control tower reads live source tables on request; the UI says `live-source-tables`, and it is not a streaming dashboard. | **Partially supported** | “Live source counters on request,” not “real-time streaming.” |
| “No demo numbers; everything is read from the real database.” | The landing page makes this claim; the operational demo counts are read from the Demo database. | **Supported in the Demo context** | “The Demo counts come from the Demo database; demo records are synthetic.” Do not imply real customer data. |
| “Quality release is auditable.” | 7/8 readiness, Pass/Warning rows, release history, inspection review. `raw/desktop-11-quality-release.png` | **Supported** | “Release readiness is evaluated from live case, production, inspection, NCR, hold and CAPA facts; warnings remain visible.” |
| “Dispatch is a separate lifecycle.” | Shipment stepper, manual courier, tracking reference. `raw/desktop-16-shipments.png` | **Supported** | “Draft → ready → in transit → delivered, with a courier method and tracking reference on the case.” |
| “Inventory balances are real.” | 20 pc on hand / 0 reserved / 20 available after a real receipt. `raw/desktop-18-inventory-balances.png` | **Supported** | “Balances are computed from recorded receipts and movements in the Demo.” |
| “Invoice/PDF exists.” | `INV-2026-0001` issued; PDF action present. `raw/desktop-13-finance-invoices.png` | **Supported** | “Issued invoice and PDF action in the Demo.” Do not claim payment processing. |
| “Email/SMS notifications.” | Dev file inbox only; no provider. | **Unsupported as a production feature** | Do not claim real delivery. |
| “The landing product gallery shows the software at work.” | The gallery shows an old “DentalLab OS” English screenshot, not the current UI. `raw/mobile-02-landing-studio.png` | **False in current build** | Do not reuse the gallery image. Replace it with current captures before quoting the claim. |

## Claim hygiene rules for captions

1. Use “Demo environment” whenever a count, case number, or status is visible.
2. Do not turn a single demo record into a volume claim.
3. Do not describe a planned capability as “coming soon” unless the roadmap is explicitly approved for publication.
4. Do not use “auditable” as a synonym for “certified.” Auditable means the record has history and evidence; it does not mean regulatory certification.
5. If a screenshot contains a warning, say so. Hiding the warning would turn a trust asset into a false claim.

## Approved one-line product description

> **Morvariz is a dental-laboratory operating system that keeps one auditable case record from intake to delivery, with production, quality, files, finance, inventory, and clinic collaboration attached to it.**

This is supported by the live Demo and should be the default description until the Studio and localization blockers are fixed.
