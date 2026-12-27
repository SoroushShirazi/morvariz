# Review 019 — Agent 04: Product Accuracy Audit

**Episode:** CASE ROOM 019 — «کلید کار دست کیست؟» (`cr-019-access`)
**Draft:** `tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json`
**Source data:** `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (id `2026-12-30-case-room-019-access`, lines 1005+)
**Assets checked visually:** slides 01 and 08 (both carry the on-image footer «دادهٔ نمایشی · سناریوی ساختگی»).
**Verdict:** Mostly accurate on role separation, portal ceiling, and release gating. One material overstatement in the caption (implies "default open" when roles are unclear; the product is default-deny), and one imprecise product label on slides 4 and 8 («مجوز کیفیت») that should name the actual quality permissions.

**Accuracy score: 7 / 10** (9 / 10 after the three required fixes below).

---

## 1. Code evidence verified

| Claim area | Evidence | Result |
|---|---|---|
| Permission strings are a closed catalog; unknown strings rejected | `src/DentalLab.Application/Identity/PermissionCatalog.cs:9-76,78`; `src/DentalLab.Application/Identity/RoleService.cs:40-42` (create) and `61-63` (set permissions) return `Validation("Unknown permissions: …")` | **Confirmed** |
| Role edits require `roles.manage`; non-owners cannot grant permissions they do not hold | `RoleService.cs:34,56,65-69`; `MembershipService.cs:92-94` | **Confirmed** |
| Pricing, finance and quality release are separate permission families with separate server checks | `PermissionCatalog.cs:14` (`pricing.read/manage/approve`), `25,31` (`quality.read/inspect/override/release`), `43-44` (`finance.read/quote/invoice.issue/payment.record/payment.allocate/credit.issue/refund/export`); `PricingService.cs:29,60,81,110,187`; `CommercialService.cs:297,324,349,920`; `FinanceService.cs:52,241,319,452,489`; `QualityReleaseService.cs:459,469,530,616`; endpoints `CrmEndpoints.cs:112-354`, `QualityEndpoints.cs:468-526` | **Confirmed** — no shared gate between these families |
| Release decision actually requires *quality* permission — and which one | Request release: `quality.inspect` (`QualityReleaseService.cs:466-469`; `QualityEndpoints.cs:493-504`). Approve/Reject/ Restrict release: `quality.override` (`QualityReleaseService.cs:526-530,613-616`; `QualityEndpoints.cs:507-526`). Readiness/list: `quality.read` (`QualityReleaseService.cs:456-459,653-656`). Requester cannot decide own release unless Owner (`QualityReleaseService.cs:539-542`). `quality.release` itself gates **quality-plan** conditional acceptance and hold release, not the case release endpoint (`AdvancedQualityEndpoints.cs:337,453`; `QualityPlanInspectionService.cs:767`; `QualityPlanHoldService.cs:176`) | **Confirmed, but copy is imprecise** — see F2 |
| Physical dispatch requires an approved quality release plus its own `shipping.dispatch` permission | `Dispatch/ShipmentService.cs:45,57-64,294`; `PermissionCatalog.cs:45` | **Confirmed** (not claimed in copy; supports "release ≠ dispatch") |
| Clinic portal capped to portal permissions | `PermissionCatalog.cs:80-92` (`PortalCeiling`: only the 10 `portal.*` capabilities); enforced on invite / role assignment `MembershipService.cs:97-127,716-726` and on portal team role edits `MembershipService.cs:549-552`; enforced when editing a role held by a clinic-scoped membership `RoleService.cs:83-90`; ownership transfer to a clinic-scoped member refused `OrganizationService.cs:174-178` | **Confirmed** |
| Clinic portal scoped to own clinic, re-checked per request | `MembershipScopeMiddleware.cs:75-83` re-reads `IDentistPortalScopeStore` every request; services force `clinicId = ctx.PortalClinicId` and 404 on cross-clinic cases, e.g. `Portal/PortalService.cs:78-79,411-412`, `Portal/PortalCollaborationService.cs:41`, `Cases/CaseWorkspaceService.cs:121-124`, `Files/DigitalAssetService.cs:121,338,351`; staff-only services explicitly reject `PortalClinicId.HasValue` (e.g. `Costing/CostFinalizationService.cs:53,211`) | **Confirmed** |
| Seeded staff roles are only `Administrator` and `Member`; there is no seeded Reception / Technician / Manager role | `OrganizationService.cs:23-42,50-63,90-96`. `Administrator` = users/roles/org/catalog/pricing.read+manage/crm/knowledge/integrations/saas/reports/retention — **no** `cases.*`, `quality.*`, `finance.*`, `shipping.*`, `assets.*`. `Member` = `users.read`, `notifications.read` only. Owner bypasses all checks (`MembershipContext.Has` → `IsOwner || Permissions.Contains`, `PermissionCatalog.cs:149`) | **Confirmed — critical context for F1/F5** |
| Shared-login scenario is technically plausible | Nothing restricts concurrent sessions on one login (`AuthService.cs` issues tokens; only role edits bump `TokenVersion`, `RoleService.cs:93-101`); credentials can be shared. **But** a default `Administrator` reception account cannot open design files, record release, or touch finance; the storyline requires the shared login to be the Owner account or a custom broad role (or grants `cases.read`/`assets.read`/`quality.inspect`/`quality.override`/`pricing.read`/`finance.*`) | **Plausible only with a broadly-permissioned account — caption must say so** |
| No implied live tracking, monitoring, or automation | No copy claims real-time location, automatic session revocation, or alerts. 09:10–09:30 timestamps are a fictional same-morning narrative inside a labelled demo case; product timeline/audit records are stored events, not live tracking | **No overstatement found** |
| Demo/fictional disclaimer | Draft `texts.fa.text` has «این پرونده نمایشی است و داده‌هایش ساختگی‌اند.»; every `notesFa` says «دادهٔ نمایشی و ساختگی»; `disclaimers` object present for fa/en/ar/de; on-image footer «دادهٔ نمایشی · سناریوی ساختگی» verified on slides 01 and 08; slide 3 subtitle «گزارش نمایشی — بدون داده واقعی». en/ar/de captions all carry an explicit fictional-case sentence | **Present and honest** (only `fa` is targeted on Instagram; other locales are unused in this draft) |

### Role/permission quick matrix (as coded)

| Actor | Portal? | `pricing.read` | `pricing.manage` | `finance.*` | quality release actions | Source |
|---|---|---|---|---|---|---|
| Owner | Staff (no clinic scope) | via `IsOwner` bypass | bypass | bypass | bypass | `PermissionCatalog.cs:149` |
| Administrator (seeded staff) | Staff | yes | yes | no | no (`quality.*` absent) | `OrganizationService.cs:23-40,42` |
| Member (seeded staff) | Staff | no | no | no | no | `OrganizationService.cs:42` |
| Custom staff role (e.g. Reception/Manager/Technician) | Staff | only if granted | only if granted | only if granted | request = `quality.inspect`, decide = `quality.override` | `RoleService.cs:40-63,65-69` |
| Clinic portal user (6 presets) | Yes, own clinic only | no | no | no | no | `PermissionCatalog.cs:87-92`; `PortalRolePresets.cs:27-64` |

---

## 2. Findings

### F1 — REQUIRED (High): Caption implies "default open when roles are unclear"; product is default-deny and account-bound
**Where:** `texts.fa.text` paragraph 2 (also `case-room-data.cjs` `caption.fa`), and the same paragraph in en/ar/de.
**Current fa:** «مشکل فقط یک رمز مشترک نبود. وقتی نقش‌ها روشن نباشند، دیدن لیست قیمت، ثبت ترخیص و تغییر عددهای مالی برای هر کسی که با آن حساب وارد شود باز است…»
**Why it's wrong:** Nothing becomes open because roles are "unclear." Every action is gated server-side by an explicit permission (`ctx.Has(...)` / `perm:…`); unknown permission strings are rejected; the seeded `Administrator` role has **no** `quality.*` or `finance.*` permissions, and `Member` has none of these. What is actually true — and is the real risk — is that **every permission granted to the shared account travels with its password** to whoever signs in with it. Also fix slide 8's "reception recorded a release" implication by framing permissions as attached to the account (the account must have been Owner or a custom broad role; see F5).

**Exact replacement — `texts.fa.text` (and `caption.fa` in data.cjs), paragraph 2:**
> مشکل فقط یک رمز مشترک نبود. هر دسترسی که به آن حساب داده شده باشد — از دیدن لیست قیمت تا ثبت درخواست یا تأیید ترخیص و ویرایش اطلاعات مالی — برای هر کسی که با همان حساب وارد شود هم باز است. بعد هم تیم باید دنبال این بگردد که تغییر از کجا آمده.

**Exact replacement — `texts.en.text`, paragraph 2:**
> Shared logins do more than blur names. Every permission attached to that account — from viewing price lists to requesting or approving a quality release or editing finance fields — is inherited by anyone who signs in with it. When something looks wrong later, the team has to reconstruct who changed what.

**Exact replacement — `texts.ar.text`, paragraph 2:**
> المشكلة لا تتوقف عند كلمة مرور مشتركة. كل صلاحية ممنوحة لذلك الحساب — من عرض قوائم الأسعار إلى طلب الإفراج عن العمل أو اعتماده أو تعديل الحقول المالية — تصبح متاحة لكل من يدخل به. وعند البحث عن سبب الخطأ يضطر الفريق إلى إعادة تركيب ما حدث.

**Exact replacement — `texts.de.text`, paragraph 2:**
> Gemeinsame Zugänge verwischen mehr als nur Namen. Jede Berechtigung, die an diesem Konto hängt — vom Einblick in Preislisten über das Beantragen oder Freigeben einer Qualitätsfreigabe bis zum Ändern von Finanzfeldern — gilt für alle, die sich mit diesem Konto anmelden. Bei einer Rückfrage muss das Team erst rekonstruieren, wer was geändert hat.

*(Paragraphs 1, 3, disclaimer and CTA stay unchanged. No image regeneration needed for F1.)*

---

### F2 — REQUIRED (Medium-High): «مجوز کیفیت» is imprecise; name the actual permissions for release
**Where:** Slide 08 row 3 (`data.morvariz.rows[2].text`) and image `9516c83911ac-cr-019-access-08.jpg`; altText-08; slide 04 compare row `ثبت ترخیص` (`data.compare.rows[2].b`) and image `ebdfc72daef2-cr-019-access-04.jpg`; altText-04.
**Why:** The main release endpoints are **not** gated by `quality.release`; requesting a release requires `quality.inspect`, and approving/rejecting/restricting requires `quality.override` (decider must differ from requester unless Owner). `quality.read` does not allow any write; `quality.release` covers quality-plan conditional acceptance and hold release only. "مجوز کیفیت" could be read as `quality.read` or `quality.release`, both of which would be denied on the release decision.

**Exact replacement — `morvariz.rows[2].text` (slide 8, tag `ترخیص` stays):**
> درخواست ترخیص با مجوز کیفیت (quality.inspect) و تأیید آن با مجوز جداگانهٔ quality.override ثبت می‌شود

**Exact replacement — `compare.rows[2].b` (slide 4, label `ثبت ترخیص`):**
> فقط با مجوز کیفیت: درخواست quality.inspect، تأیید quality.override

**Exact replacement — draft `assets[7].altText` (slide 08):**
> اسلاید «در Morvariz»: مدیر برای تکنسین جدید نقش می‌سازد، تکنسین با حساب خودش وارد می‌شود، درخواست ترخیص با مجوز quality.inspect و تأیید آن با مجوز جداگانهٔ quality.override ثبت می‌شود و حساب پرتال به بخش‌های داخلی لابراتوار دسترسی ندارد.

**Exact replacement — draft `assets[3].altText` (slide 04):**
> مقایسهٔ «حساب مشترک» با «نقش و دسترسی»: ورود با رمز همکار، دیدن قیمت برای همه و ثبت ترخیص با هر حساب باز، در برابر حساب شخصی، نقش‌های مجاز، مجوز کیفیت برای درخواست و تأیید ترخیص و محدود شدن پرتال کلینیک به امکانات پرتال.

**Note:** Slide 04 and 08 images must be regenerated from the updated `case-room-data.cjs` strings; altTexts above must be updated in the same pass so they describe the new image text. The caption sentence «ترخیص و تصمیم‌های مالی مجوز جدا دارند» is already accurate and needs no change.

---

### F3 — REQUIRED (Medium): Slide 08 "فقط دیدن پرونده و بخش تولید" names a section, not real permissions; role-creation actor needs `roles.manage`
**Where:** `morvariz.rows[0].text` (slide 08), altText-08; and related row 1 wording in slide 8 image.
**Why:** There is no "production read" permission; viewing a case is `cases.read`, production actions are `production.assign` / `production.export` (`PermissionCatalog.cs:19`). Creating a role requires `roles.manage` (`RoleService.cs:34`); only Owner and the seeded `Administrator` hold it — there is no built-in "Lab Manager" or "Reception" role (`OrganizationService.cs:50-63`). «مدیر» is acceptable colloquially, but the row should not invent a product permission/section that doesn't exist.

**Exact replacement — `morvariz.rows[0].text` (slide 8):**
> برای تکنسین جدید نقش ساخت: دیدن پرونده (cases.read) و کارهای تولید (production.assign)

**Exact replacement — draft `assets[7].altText` (slide 08, combined with F2):**
> اسلاید «در Morvariz»: مدیر برای تکنسین جدید نقش می‌سازد (فقط دیدن پرونده و کارهای تولید)، تکنسین با حساب خودش وارد می‌شود، درخواست ترخیص با مجوز quality.inspect و تأیید آن با مجوز جداگانهٔ quality.override ثبت می‌شود و حساب پرتال به بخش‌های داخلی لابراتوار دسترسی ندارد.

*(If the F2 and F3 altText edits are both applied, use this single combined string as the final `assets[7].altText`.)*

---

### F4 — RECOMMENDED (Low): "هر کار با نام صاحبش ثبت می‌شود" is slightly stronger than the data model
**Where:** Slide 08 footer (`morvariz.footer`), closing/footer imagery; not in altTexts. Also the closing quote is fine.
**Why:** Release requests/decisions and audit rows store `RequestedByMembershipId` / `DecidedByMembershipId` / `MembershipId` and `ActorMembershipId` (`QualityReleaseService.cs:494,560,576,589`), i.e. a membership identity, not necessarily a display name. With personal accounts this is the person; the guarantee is "tied to the account holder," not "legal name printed."
**Optional replacement — `morvariz.footer`:**
> هر تصمیم به حساب شخصی ثبت‌کننده‌اش گره می‌خورد، نه به رمزی که دست‌به‌دست می‌چرخد.

---

### F5 — NOTE (no copy change required after F1): Scenario plausibility
- Technically feasible: multiple sessions on one login are not blocked; nothing prevents credential sharing.
- With **seeded** roles, a reception account holding `Administrator` can see/edit pricing (`pricing.read`/`pricing.manage`) but **cannot** open design files (`cases.*`, `assets.*` absent), record a release (`quality.*` absent), or edit finance (`finance.*` absent). `Member` can do almost nothing.
- Therefore the fictional incident is only realistic if the shared reception login is the **Owner's login** (bypasses all checks, `PermissionCatalog.cs:149`) or a **custom role** granted `cases.read` + `assets.read`/`design.read` + `quality.inspect`/`quality.override` + `pricing.read` + `finance.*`. That is a common real-world failure (owner/front-desk account sharing) and is plausible for a demo case — but it must be presented as "permissions granted to that account", not "roles unclear = open". The F1 caption rewrite does this. Optionally add one clause to `scene.lead` / slide 2 if the image is ever regenerated:
  > …رمز حساب پذیرش را گرفت (حسابی با دسترسی گستردهٔ مدیر)…
  This is **optional**; no image regeneration is required for correctness once F1 is applied.

---

### F6 — OPTIONAL enrichment: "own clinic" is missing from the copy though true in code
Slides 7/8 say clinic accounts only get "portal features"; code additionally restricts them to **their own clinic** (`ctx.PortalClinicId`, cross-clinic 404s, per-request re-check). If slide 7 (`rule.points[3].text`) is ever regenerated, a more complete line would be:
> کاربر کلینیک فقط امکانات پرتال را برای کلینیک خودش ببیند، نه بخش‌های داخلی لابراتوار را.

No change required for accuracy — the current statement is not false.

---

### F7 — Not overstated / nothing missing
- No claim of live tracking, GPS, real-time surveillance, auto-logout, automatic permission revocation, or AI monitoring. The timeline 09:10–09:30 is narrative inside a clearly labelled demo.
- "Shared account blurs accountability" is supported: decisions/audit record the membership, which under a shared login identifies the account, not the human (`QualityReleaseService.cs:494,560,576,589`; `CaseEvent.ActorMembershipId`).
- "Release and finance decisions have separate permissions" is fully supported (see matrix and evidence).
- "Clinic account stays in portal, not internal lab sections" is fully supported (PortalCeiling + invite/role-edit enforcement + portal-scope middleware + cross-clinic checks).
- Demo disclaimer present in caption, per-slide notes, image footers (verified on slides 01 and 08), and data-level `disclaimers` for all four locales; wording («نمایشی/ساختگی», "fictional", «افتراضية», "frei erfunden") is honest and does not disclaim less than it should.

---

## 3. Required fixes checklist

| # | Priority | File / field | Change |
|---|---|---|---|
| 1 | **Required** | draft `texts.fa.text` para 2 + `case-room-data.cjs` `caption.fa` para 2; same for `en`, `ar`, `de` | Replace default-open framing with account-bound permission inheritance (strings in F1) |
| 2 | **Required** | `case-room-data.cjs` `morvariz.rows[2].text` + `compare.rows[2].b`; regenerate slides 04 and 08; update draft `assets[7].altText` and `assets[3].altText` | Replace «مجوز کیفیت» with exact `quality.inspect` (request) / `quality.override` (approve) split (strings in F2) |
| 3 | **Required** | `case-room-data.cjs` `morvariz.rows[0].text`; included in regenerated slide 08; draft `assets[7].altText` | Replace «فقط دیدن پرونده و بخش تولید» with `cases.read` + `production.assign` (strings in F3 + combined altText) |
| 4 | Recommended | `morvariz.footer` (slide 08 footer, only if regenerating) | "recorded under account holder" instead of "name" (F4) |
| 5 | Optional | `rule.points[3].text` (slide 07, only if regenerating) | Add «برای کلینیک خودش» (F6) |
| 6 | No change | Caption disclaimer, notesFa, `disclaimers.*`, slides 01/02/03/05/06/09/10 text | Honest and accurate; keep as is |

**Post-fix expected accuracy:** 9 / 10 (remaining gap is only the intentionally simplified narrative that the shared reception login was broadly permissioned; acceptable for a labelled fictional case).
