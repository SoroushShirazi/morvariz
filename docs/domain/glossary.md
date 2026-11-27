# Domain Glossary — Morvariz

**Authority:** this file is the single source of truth for *term definitions*.
Ownership of data lives in `bounded-contexts.md`; lifecycles in `state-machines.md`;
rules in `invariants.md`. If another doc disagrees with a definition here, **this file wins**
until an ADR changes it.

Legend: **[C]** = CONFIRMED (Master Prompt or owner-approved) · **[P]** = PROPOSAL (needs M02/M04 lock)
· **[S]** = NEEDS-SPECIALIST (dental/financial/legal expert must validate before build).

## A. Platform, tenancy, identity

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Platform | پلتفرم | The SaaS operator plane above tenants: plans, operator users, cross-tenant health. Never sees case clinical content by default [C]. | Platform Administration |
| Organization (Tenant) | سازمان / تنانت | Top isolation boundary: one lab business (optionally multi-branch). All business data is scoped to exactly one tenant [C]. | Tenant & Organization |
| Branch | شعبه | Operating site inside an organization with own settings, calendar, capacity. Data still tenant-scoped; branch is a sub-scope, not an isolation boundary [C]. | Tenant & Organization |
| Department / Work Center | دپارتمان / مرکز کاری | Production unit (e.g., ceramics, CAD, zirconia) with skills, capacity, queue [C]. | Workflow & Production |
| User | کاربر | A human or service identity. Global account, no tenant data on it [C]. | Identity & Access |
| Membership | عضویت | User × Organization link carrying roles, status, branch/department scope. Permissions NEVER come from User alone [C]. | Identity & Access |
| Role | نقش | Named bundle of permissions, scoped to an organization [C]. | Identity & Access |
| Permission | مجوز | Atomic grant string, e.g. `cases.approve` (catalog authority: `roles-and-permissions.md`) [C]. | Identity & Access |
| Invitation | دعوت | Time-boxed, single-use join offer for an organization; revocation ends it [P]. | Identity & Access |

## B. Commercial: clinic, case, order, catalog

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Clinic | کلینیک | Customer organization placing orders; owns dentists, contracts, price preferences [C]. | CRM & Clinics |
| Dentist | دندان‌پزشک | Ordering clinician inside a clinic; portal visibility limited to own clinic's permitted data [C]. | CRM & Clinics |
| Customer Account | حساب مشتری | Commercial account of a clinic: balance, credit terms, currency [C]. | Finance Operations (balance) / CRM (profile) |
| Patient Reference | ارجاع بیمار | Opaque, non-identifying case label (e.g., initials + code). NEVER a national ID, full name, or medical record in v1 [P]. Real-patient data is out of scope for tests and seeds [C]. | Case Intake & Orders |
| Case | کیس / پرونده کاری | Technical/work file: revisions, teeth, files, workflow instance, QC. Has its own lifecycle, separate from Order [C]. | Case Intake & Orders |
| Case Revision | ریویژن کیس | Immutable snapshot of case technical content after a controlled change. History is append-only [C]. | Case Intake & Orders |
| Order | سفارش | Accepted commercial request: one or more Order Lines with price/spec snapshots [C]. | Case Intake & Orders |
| Order Line | قلم سفارش | Product/service × quantity × price snapshot × spec snapshot × tooth selection snapshot [C]. | Case Intake & Orders |
| Tooth Selection | انتخاب دندان | Structured FDI-based selection (teeth, region, bridge links) captured per line and snapshotted [C]. | Case Intake & Orders |
| Product / Prosthesis Type | نوع پروتز | Catalog item, e.g., zirconia crown, PFM bridge, full denture, implant abutment, Essix retainer [C; list extensible, **S** for clinical taxonomy]. | Catalog & Pricing |
| Service | خدمت | Non-prosthesis catalog item, e.g., shade taking, rush fee, design-only [C]. | Catalog & Pricing |
| Price List | تعرفه | Versioned, effective-dated prices per product/service; clinic-specific overrides; historical snapshots immutable [C]. | Catalog & Pricing |
| Quote | پیش‌فاکتور | Priced proposal, expirable, convertible to order; not a receivable [C]. | Finance Operations |

## C. Dental specifics

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| FDI notation | شماره‌گذاری FDI | Primary tooth-numbering system: permanent 11–18…41–48, deciduous 51–85. Other systems mappable later [C]. | Case Intake & Orders |
| Shade | رنگ | Tooth shade reference (e.g., VITA classical/3D-Master codes). Code + system + method (visual/device) stored; lab does not diagnose [P; code set **S**]. | Catalog & Pricing (options) / Cases (selection) |
| Material | ماده | Consumable/alloy/ceramic used in production; tracked with UoM and lots [C]. | Inventory & Procurement |
| Material Lot | بچ / لات ماده | Traceable batch with expiry where applicable; links defects to lots for analysis [C]. | Inventory & Procurement |
| Impression / Scan | قالب / اسکن | Input geometry: physical impression metadata or intraoral/lab scan files (STL/OBJ/PLY). Files are untrusted bytes [C]. | Digital Assets |
| CAD Design | طراحی CAD | Versioned design file + preview metadata; approval binds to an exact version [C]. | Design Collaboration & Approvals |
| Margin / Fit | تطابق لبه / فیت | QC-measured seating quality attributes; criteria per product type, versioned checklist [P; thresholds **S**]. | Quality & CAPA |

## D. Production

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Workflow Definition | تعریف گردش‌کار | Named process template (stages, transitions, guards, SLA, QC gates) [C]. | Workflow & Production |
| Workflow Version | نسخه گردش‌کار | Immutable published snapshot; instances bind to the version they started with [C]. | Workflow & Production |
| Workflow Instance | نمونه گردش‌کار | Per-case execution pointer moving through stages with entry/exit history [C]. | Workflow & Production |
| Stage | مرحله | Named production step (e.g., Model, Wax-up, Milling, Sintering, Glazing) with entry/exit rules [C]. | Workflow & Production |
| Transition | انتقال | Guarded move between stages; server-side permission + precondition checked [C]. | Workflow & Production |
| Task | وظیفه | Assignable work unit with owner, deadline, checklist, dependencies, related case/equipment/meeting [C]. | Tasks & Meetings |
| Time Entry | ثبت زمان | Actual-time log against task/case for estimation refinement [C]. | Tasks & Meetings |
| Production Batch | بچ تولید | Grouped units processed together (e.g., sintering furnace load); does not merge case identities [C]. | Workflow & Production |
| Meeting / Minutes / Action Item | جلسه / صورت‌جلسه / اقدام | Scheduled coordination with agenda, attendance, decisions; action items are trackable and task-linkable [C]. | Tasks & Meetings |

## E. Quality

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| QC Checklist (versioned) | چک‌لیست کنترل کیفیت | Product-type inspection criteria bound to catalog schema version; fail of a critical criterion blocks transition unless permitted override [C]. | Quality & CAPA |
| Inspection | بازرسی | One execution of a checklist version against a case/unit: criteria results, evidence refs, inspector, timestamp [C]. | Quality & CAPA |
| Nonconformance (NCR) | عدم انطباق | Recorded deviation with severity/category; parent of containment + CAPA [C]. | Quality & CAPA |
| CAPA | اقدام اصلاحی/پیشگیرانه | Corrective + preventive actions with root cause and verification of effectiveness [C]. | Quality & CAPA |
| Rework | اصلاح / دوباره‌کاری | Fix on the same unit, linked to original case/order; history preserved, never overwritten [C]. | Quality & CAPA |
| Remake | ساخت مجدد | New unit to replace a failed one; cost/liability recorded per policy, fault never auto-assigned [C]. | Quality & CAPA |
| Override | مجوز عبور اضطراری | Permitted bypass of a QC block with reason + audit; distinct permission from `quality.inspect` [C]. | Quality & CAPA |

## F. Inventory, equipment, finance, logistics

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Stock Ledger | دفتر موجودی | Append-only inventory transactions; balance is derived, never the source of truth [C]. | Inventory & Procurement |
| Reservation | رزرو | Soft claim of stock for a case/order; consume/release keep consistency [C]. | Inventory & Procurement |
| Purchase Order / Goods Receipt | سفارش خرید / رسید کالا | Procurement docs with approval, partial receipt, discrepancy/return handling [C]. | Inventory & Procurement |
| Equipment / Maintenance Work Order | دستگاه / دستور نگهداری | Registry + scheduled/corrective maintenance with downtime effect on queues [C]. | Equipment & Maintenance |
| Invoice / Credit Note | فاکتور / یادداشت بستانکاری | Issued receivables; issued docs are immutable — corrections via credit note workflow [C]. | Finance Operations |
| Payment / Allocation | پرداخت / تخصیص | Money in; allocation splits it across invoices per policy incl. partial/overpayment [C]. | Finance Operations |
| Shipment / Package / POD | ارسال / بسته / رسید تحویل | Dispatch grouping, carrier tracking, proof of delivery; damage/claim/return path [C]. | Shipping & Delivery |

## G. Platform services

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Notification | اعلان | Tenant-aware message via adapter (in-app/email/SMS/push); `sent ≠ delivered` [C]. | Notifications & Communication |
| Automation Rule / Execution | قانون / اجرای اتوماسیون | Trigger/condition/action with versioning, dry-run, history, loop protection, approval gates [C]. | Automation |
| AI Execution / Proposal | اجرای AI / پیشنهاد | Governed assistant run: permission-scoped retrieval, redaction, budget; write-actions are proposals until approved [C]. | AI Assistance |
| Report / KPI | گزارش / شاخص | Permission-aware aggregates from a documented KPI dictionary; exports are async for large data [C]. | Reporting & Analytics |
| Subscription / Entitlement | اشتراک / استحقاق | SaaS plan state machine separate from organization status; server-side quota enforcement [C]. | SaaS Subscriptions |
| API Client / Webhook | کلاینت API / وب‌هوک | Scoped credentials with rotation/revocation; signed, retried, replay-protected deliveries [C]. | Integrations & Developer Platform |
| Audit Event | رویداد ممیزی | Append-only actor/action/resource/outcome record, not editable via normal API [C]. | Audit & Compliance |

## H. Lab-floor operations (added in discovery round 2 — [K] unless marked; validate via OQ-B02/S1–S3 before M05/M08/M12 lock)

| EN term | FA | Definition | Owner context |
|---|---|---|---|
| Die / Working model | دای / مدل کاری | Lab replica of the prepared tooth/arch that the restoration is built on; dies are tracked per case/unit [K]. | Workflow & Production |
| Wax-up / Framework | واکس‌آپ / فریم‌ورک | Pre-ceramic/metal substructure stage; framework try-in precedes finishing [K]. | Workflow & Production |
| Milling / CAM nesting | میلینگ / نستینگ | Subtractive fabrication + arrangement of units in a material blank/puck; batch grouping must preserve case identity [K]. | Workflow & Production |
| Sintering (furnace cycle) | سینترینگ | High-temperature firing (esp. zirconia) in shared furnace loads = Production Batch; cycle parameters per material [K; **S** for parameters]. | Workflow & Production |
| Ceramic layering / Glazing | لایه‌گذاری سرامیک / گلیز | Aesthetic build-up + final glaze firing; shade verification happens here and at try-in [K]. | Workflow & Production |
| Try-in (lab/clinical) | امتحان / ترای‌این | Fit check stage (on model in-lab; in-mouth at clinic) generating approve/adjust decisions, not diagnoses [K]. | Design Collaboration & Approvals |
| Occlusion / Contacts / Margin | اکلوژن / تماس‌ها / لبه | Functional/aesthetic QC attributes with per-type thresholds **[S]**; measured, never eyeballed-only in v1 records. | Quality & CAPA |
| Abutment / Implant analog | اباتمنت / آنالوگ ایمپلنت | Implant prosthetic interfaces; link case to implant system metadata (no clinical planning) [K]. | Case Intake & Orders |
| Shade tab / Stump shade | شید مرجع / رنگ استامپ | Reference shade + underlying tooth color influencing ceramic choice; system+code+method stored [K; code sets **S**]. | Case Intake & Orders |
| Denture base / Denture teeth | بیس / دندان مصنوعی | Removable-prosthesis components with distinct materials/teeth libraries [K]. | Catalog & Pricing |
| Rush / Hold / Blocked (production) | فوری / متوقف / مسدود | Priority flag, intentional pause (reasoned), and guard-imposed stop — three different states, never merged [C]. | Workflow & Production |
| Remake window / Warranty | بازه ضمانت / گارانتی | Lab-defined period + conditions under which remake cost splits apply **[A; needs OQ-B04]**. | Quality & CAPA |

## Examples

- **Success:** intake operator records Case with `Patient Reference = "AH-2417"` and FDI `26–27 bridge`; glossary confirms no diagnosis is implied and no PII stored.
- **Failure:** clinic sends patient national ID as reference → rejected at validation; operator asked for opaque code (privacy rule, INV-010 — see `invariants.md`).
- **Edge:** deciduous tooth `55` on an adult case → accepted structurally (FDI valid) but flagged for review; system makes no clinical judgment.
- **Concurrency:** two price lists with overlapping effective dates for one clinic+product → second activation rejected (unique active window, INV-006).
