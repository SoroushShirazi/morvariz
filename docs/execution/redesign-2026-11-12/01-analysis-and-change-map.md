# تحلیل سامانه موجود و نقشه تغییرات — ۲۰۲۶-۱۱-۱۲

> این سند خروجی مرحله ۱ و ۲ دستور جامع است. پیاده‌سازی مرحله‌به‌مرحله پس از این سند آغاز شده و در
> `IMPLEMENTATION_LOG.md` همین پوشه ثبت می‌شود. هیچ قابلیتی در این سند «تکمیل‌شده» فرض نشده مگر با
> ارجاع به کد و مسیر قابل اجرا.

## ۱. وضعیت فعلی (بر پایه کد، نه مستندات)

| لایه | واقعیت موجود |
| --- | --- |
| Backend | ASP.NET Core (net10)، Clean Architecture، ۴ پروژه `Api/Application/Domain/Infrastructure`، ۶۰+ ماژول Endpoint، ۱۷۹ Migration |
| DB | SQL Server، EF Core، فیلتر سراسری `OrgId == CurrentTenantId` روی ریشه‌های Tenant (INV-001)، Outbox + Audit |
| Auth | ورود با نام کاربری/ایمیل/موبایل، Refresh Token چرخشی، CSRF، OTP پیامکی، بازیابی رمز، تغییر رمز، تأیید ایمیل، ساسپند عضویت، TokenVersion |
| RBAC | `PermissionCatalog` (مجوزهای عملیاتی)، نقش سفارشی، چند نقش، ماتریس مجوز، سقف پورتال، Owner Override |
| CRM | `Clinic`, `Dentist`, `CustomerAccount`, تایم‌لاین، یادداشت، تماس، قرارداد، لیست قیمت اختصاصی |
| سفارش | `Case`, `CaseLine`, `CaseRevision`, `CaseEvent`, پذیرش، snapshot، فایل‌ها، Studio |
| وظایف | `ProductionTask`, checklist، comment، dependency، saved view، Workbench شخصی |
| QC | `QualityInspection`, قالب و نسخه، NC/CAPA، Hold/Release، Quality Center |
| انبار/تجهیزات/مالی/ارسال | ماژول‌های کامل با سرویس و صفحه |
| اعلان | Notification Center واقعی (Inbox + Dedupe + تنظیمات کانال در حد موجود) |
| آموزش | Academy، تور اولین ورود، پیشرفت، چک‌لیست راه‌اندازی Home (۴ آیتم فعلی) |
| UI | React/Vite، RTL فارسی، Vazirmatn، Sidebar/Header، Command Palette، Dark Mode، Design System مشترک |

## ۲. شکاف‌های واقعی (با شاهد)

| # | شکاف | شاهد | اثر |
| --- | --- | --- | --- |
| G-01 | موتور Workflow قابل تنظیم وجود ندارد | `Domain/Workflows` فقط `WorkflowInsightReview` دارد؛ `Automation` گراف مشورتی است و Case را اجرا نمی‌کند | سناریوهای ۴ تا ۹ دستور قابل اجرا نیست |
| G-02 | تفکیک Definition/Version/Instance/Stage/Task/Assignment/History وجود ندارد | جست‌وجوی کد برای `WorkflowDefinition`/`WorkflowInstance` بی‌نتیجه است | نسخه‌بندی و Pin شدن سفارش‌های قدیمی ممکن نیست |
| G-03 | ساختار سازمانی (واحد/دپارتمان/تیم/سمت) وجود ندارد | `Domain/Organization/Organization.cs` فقط Organization/Branch/RefreshToken | تخصیص گروهی و داشبورد واحد ممکن نیست |
| G-04 | Role Context فعال در Header نیست | `layout.tsx` سوییچ نقش ندارد؛ فقط نقش‌ها در Members نمایش داده می‌شوند | کاربر چندنقشی نمی‌تواند زمینه کاری را عوض کند |
| G-05 | جستجوی سراسری سراسر موجودیت‌ها نیست | فقط جستجوی داخلی هر صفحه/Command Palette مسیرها | نیاز بند ۲۲ برآورده نمی‌شود |
| G-06 | چک‌لیست Onboarding فقط ۴ آیتم و بر پایه چند total است | `Home.tsx: renderSetup` | بند ۱۸ (واحد، نقش، فرآیند، اولین سفارش) کامل نیست |
| G-07 | 2FA مبتنی بر TOTP وجود ندارد | فقط OTP پیامکی برای ورود/لینک | باید صادقانه به‌عنوان باقی‌مانده ثبت شود |

## ۳. نقشه تغییرات

### ۳.۱ دیتابیس (Migration جدید، بدون حذف)

**ساختار سازمانی**

- `OrgUnits` (`OrgUnitId`, `OrgId`, `ParentId?`, `Name`, `Kind` = Unit/Department/Team, `ManagerMembershipId?`, `Description`, `SortOrder`, `IsActive`, timestamps)
- `OrgUnitMembers` (`OrgUnitMemberId`, `OrgId`, `OrgUnitId`, `MembershipId`, `IsLead`, `JoinedAtUtc`)
- `JobPositions` (`JobPositionId`, `OrgId`, `Title`, `Code`, `Description`, `IsActive`)
- `MembershipPositions` (`MembershipPositionId`, `OrgId`, `MembershipId`, `JobPositionId`, `OrgUnitId?`, `IsPrimary`, `EffectiveFromUtc`, `EffectiveToUtc?`)

**موتور Workflow**

- `WorkflowDefinitions` (`WorkflowDefinitionId`, `OrgId`, `Name`, `Description`, `Category`, `PublishedVersionId?`, timestamps)
- `WorkflowVersions` (`WorkflowVersionId`, `OrgId`, `WorkflowDefinitionId`, `VersionNumber`, `Status` = Draft/Published/Archived, `ChangeSummary`, `CreatedByMembershipId`, `CreatedAtUtc`, `PublishedByMembershipId?`, `PublishedAtUtc?`)
- `WorkflowStages` (`WorkflowStageId`, `OrgId`, `WorkflowVersionId`, `StageKey`, `Name`, `Description`, `StageType` = Start/Task/Approval/Condition/Parallel/Notification/Delay/End, `SortOrder`, `PositionX`, `PositionY`, `AssignmentMode` = Manual/Auto/Group, `AssigneeMembershipId?`, `AssigneeRoleId?`, `AssigneeOrgUnitId?`, `DueHours?`, `Priority`, `AllowReturn`, `FormSchemaJson`, `ChecklistJson`, `NotificationJson`)
- `WorkflowTransitions` (`WorkflowTransitionId`, `OrgId`, `WorkflowVersionId`, `FromStageId`, `ToStageId`, `Label`, `Outcome` = Complete/Approve/Reject/Condition, `ConditionJson`, `SortOrder`)
- `WorkflowInstances` (`WorkflowInstanceId`, `OrgId`, `WorkflowDefinitionId`, `WorkflowVersionId`, `CaseId`, `Status` = Running/Paused/Completed/Cancelled, `StartedByMembershipId`, `StartedAtUtc`, `PausedAtUtc?`, `CompletedAtUtc?`, `CancelledAtUtc?`, `CancelReason?`, `RowVersion`)
- `WorkflowStageInstances` (`WorkflowStageInstanceId`, `OrgId`, `WorkflowInstanceId`, `WorkflowStageId`, `Status` = Pending/Active/WaitingApproval/Completed/Rejected/Skipped/Cancelled, `Attempt`, `ForkStageId?`, `ActivatedAtUtc`, `DueAtUtc?`, `CompletedAtUtc?`, `CompletedByMembershipId?`, `Outcome?`, `Notes?`)
- `WorkflowTasks` (`WorkflowTaskId`, `OrgId`, `WorkflowInstanceId`, `WorkflowStageInstanceId`, `CaseId`, `Title`, `Description`, `Status` = New/InProgress/Paused/WaitingApproval/Completed/Rejected/Cancelled, `Priority`, `AssignmentMode`, `AssignedMembershipId?`, `AssignedOrgUnitId?`, `DueAtUtc?`, `StartedAtUtc?`, `CompletedAtUtc?`, `Outcome?`, `BlockReason?`, timestamps, `RowVersion`)
- `WorkflowTaskAssignments` (`WorkflowTaskAssignmentId`, `OrgId`, `WorkflowTaskId`, `MembershipId`, `Kind` = Assignee/Reviewer/Successor, `AssignedByMembershipId`, `AssignedAtUtc`, `UnassignedAtUtc?`, `Reason?`)
- `WorkflowTransitionHistories` (`WorkflowTransitionHistoryId`, `OrgId`, `WorkflowInstanceId`, `FromStageId?`, `ToStageId?`, `Action`, `ActorMembershipId?`, `TaskId?`, `Note?`, `Outcome?`, `CreatedAtUtc`)

**سایر**

- `MemberHomeLayouts.ActiveRoleId?` برای زمینه کاری فعال (فقط نمایش، بدون اثر امنیتی)
- ایندکس‌های Tenant + Case + Status، Tenant + AssignedMembership + Status، Tenant + Definition + Version، Unique (OrgId, VersionId, StageKey)

### ۳.۲ API جدید (`/api/v1`)

| گروه | مسیرها | مجوز |
| --- | --- | --- |
| Org structure | `GET/POST /orgs/{orgId}/org-units`, `PATCH/DELETE .../{unitId}`, `POST/DELETE .../{unitId}/members`, `GET/POST/PATCH /job-positions`, `POST/DELETE /members/{membershipId}/positions` | `org.structure.read/manage` |
| Workflow definitions | `GET/POST /orgs/{orgId}/workflow-definitions`, `GET/PATCH .../{id}/draft`, `POST .../{id}/validate`, `POST .../{id}/publish`, `GET .../{id}/versions` | `workflow.read/manage/publish` |
| Workflow runtime | `POST /orgs/{orgId}/cases/{caseId}/workflow-instances`, `GET /orgs/{orgId}/workflow-instances`, `GET .../{id}`, `POST .../{id}/pause|resume|cancel`, `POST .../{id}/stages/{stageInstanceId}/task/start|complete|approve|reject|return`, `POST .../{id}/task/assign` | `workflow.read` + `workflow.execute` / assignment |
| My workflow tasks | `GET /workflow-tasks?bucket=my|team|done|overdue|pending-approval` | `tasks.read` |
| Global search | `GET /orgs/{orgId}/search?q=` | ترکیبی؛ هر بخش فقط با مجوز مربوط |
| Role context | `GET /orgs/{orgId}/members/{membershipId}/role-context`, `PUT /memberships/{membershipId}/home/role-context` | self یا `users.manage` |
| Onboarding | `GET /orgs/{orgId}/onboarding-checklist` | `organization.manage` یا Owner |

### ۳.۳ مجوزهای جدید

`org.structure.read`, `org.structure.manage`, `workflow.execute` (به `PermissionCatalog` اضافه می‌شوند؛ نقش‌های موجود خودکار مجوز نمی‌گیرند مگر Owner).

### ۳.۴ UI

- `/org/:orgId/org-structure` — درخت واحد/دپارتمان/تیم، مدیر واحد، اعضا، سمت‌ها (CRUD واقعی)
- `/org/:orgId/workflows` — فهرست تعریف‌ها، ساخت، ویرایش Draft، اعتبارسنجی، انتشار، نسخه‌ها
- `/org/:orgId/workflows/:definitionId` — Workflow Builder: مراحل، اتصال، نوع گره، مسئول، مهلت، چک‌لیست، فرم JSON، شرط انتقال
- `/org/:orgId/workflow-instances/:instanceId` — اجرای زنده: مراحل فعال، اقدام‌ها، تاریخچه
- `/org/:orgId/tasks` — کارهای من/تیم/انجام‌شده/معوق/منتظر تأیید
- Header: انتخاب Role Context + Global Search + Notification (موجود)
- Home: چک‌لیست Onboarding کامل و متصل به داده واقعی
- Case Detail: شروع/مشاهده Workflow برای سفارش

### ۳.۵ قواعد امنیتی و داده‌ای

- هر کوئری/سرویس با `OrgId` فیلتر می‌شود؛ شناسه بیگانه = ۴۰۴ کور.
- نسخه Published تغییر مستقیم نمی‌پذیرد؛ ویرایش = ساخت Draft جدید از نسخه منتشرشده.
- Instance همیشه `WorkflowVersionId` خود را نگه می‌دارد؛ انتشار نسخه جدید روی آن اثر ندارد.
- هر اقدام مرحله: بررسی مجوز + تخصیص + شرایط، سپس تراکنش + تاریخچه + Audit + اعلان در همان واحد کار.
- تخصیص خودکار فقط بین اعضای فعال همان سازمان/نقش/واحد و بر اساس کمترین بار کاری باز.
- QC Reject فقط از طریق Transition از پیش تعریف‌شده به مرحله اصلاح می‌رود.

## ۴. ترتیب اجرا

1. Domain + Migration (ساختار سازمانی، Workflow، ActiveRoleId)
2. سرویس/Store/Endpointهای ساختار سازمانی + تست
3. سرویس/Store/Endpointهای Workflow (Authoring → Publish → Runtime)
4. اتصال اعلان و Audit به رویدادهای Workflow
5. UI ساختار سازمانی، فهرست/سازنده Workflow، اجرای نمونه، کارهای من
6. Role Context + Global Search + Onboarding واقعی
7. تست سناریوهای ۱ تا ۱۲ و مستندسازی نتایج

## ۵. خارج از این مرحله (باقی‌مانده صادقانه)

- 2FA TOTP (زیرساخت OTP پیامکی موجود است؛ TOTP نیاز به تصمیم محصول و تأمین‌کننده دارد)
- Visual drag-and-drop کامل با کتابخانه گراف (نسخه فعلی: ویرایشگر ساختاری با اتصال/ترتیب/مختصات قابل ذخیره)
- ارسال واقعی Email/SMS در Production (Seam موجود؛ Provider تولیدی خارج از scope)
- Backups/Retention عملیاتی (سیاست و ابزار موجود؛ اجرای محیطی نیاز به تأیید مالک زیرساخت)

هر مورد پس از پیاده‌سازی با شواهد تست در `IMPLEMENTATION_LOG.md` به‌روزرسانی می‌شود.
