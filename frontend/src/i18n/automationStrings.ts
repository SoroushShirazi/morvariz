// Phase 28 automation copy. Kept type-enforced across all four locales.

export const autoStrings = {

  fa: {

    autoTitle: 'اتوماسیون‌ها', automations: 'اتوماسیون‌ها', autoEyebrow: 'ساخت اتوماسیون', autoBuilder: 'سازندهٔ اتوماسیون',

    autoHint: 'فرایندهای اداری تکرارشونده را با تریگرها، شرایط و اقدامات مجاز طراحی، شبیه‌سازی، تأیید و پایش کنید.',

    autoReadOnly: 'اجرا فقط پس از تأیید و انتشار نسخهٔ معتبر انجام می‌شود.',

    autoProviderNone: 'پیش‌نویس‌های اتوماسیون با قالب قطعی و کاتالوگ واقعی ساخته می‌شوند؛ برای ساخت پیش‌نویس هیچ مدل زبانی فراخوانی نمی‌شود.',

    autoCreateBlank: 'ساخت از بوم خالی', autoBlankHint: 'یک تریگر، اقدام و پایان اضافه کنید.',

    autoName: 'نام اتوماسیون', autoDesc: 'توضیح', autoCategory: 'دسته', autoTrigger: 'تریگر',

    autoCreate: 'ساخت پیش‌نویس', autoUntitled: 'اتوماسیون بدون نام',

    autoAiTitle: 'پیش‌نویس با توضیح', autoAiHint: 'توضیح خود را بنویسید؛ فقط قابلیت‌های ثبت‌شده پیشنهاد می‌شوند.',

    autoPrompt: 'چه کاری باید خودکار شود؟', autoPromptPh: 'مثلاً وقتی پرونده جدید ثبت شد به مسئول تولید اطلاع بده',

    autoDeterministic: 'قالب قطعی؛ بدون مدل مولد و بدون انتشار خودکار.',

    autoAiApproveNote: 'پیشنهادها فقط پیش‌نویس‌اند؛ انتشار و فعال‌سازی به تأیید جداگانهٔ اتوماسیون نیاز دارد و پیشنهادهای ساخته‌شده با هوش مصنوعی به تأیید اضافی هوش مصنوعی نیاز دارند.',

    autoGenerateNoPerm: 'برای تولید پیش‌نویس به automation.manage نیاز داری.',

    autoGenerate: 'تولید پیش‌نویس', autoGenerating: 'در حال ساخت…',

    autoList: 'فهرست اتوماسیون‌ها', autoEmpty: 'هنوز اتوماسیونی ساخته نشده است.',

    autoListHint: 'روی هر کارت بزن تا بوم، تنظیمات و اجراهایش باز شود؛ نشان وضعیت فعال‌سازی است.',

    autoTemplates: 'شروع از قالب', autoTemplateHint: 'قالب فقط پیش‌نویس می‌سازد؛ انتشار و فعال‌سازی همچنان نیازمند بازبینی است.',
  autoTplCaseCreatedNotifyName: 'اعلان پروندهٔ جدید',

  autoTplCaseCreatedNotifyDescription: 'وقتی پرونده‌ای ساخته می‌شود، به ثبت‌کنندهٔ آن اطلاع بده تا پیگیری فوراً شروع شود.',

  autoTplCaseCreatedNotifyNote: 'فقط اطلاع‌رسانی. پرونده را نمی‌پذیرد، زمان‌بندی نمی‌کند یا تغییر نمی‌دهد.',

  autoTplCaseCreatedNotifyCategory: 'مدیریت پرونده‌ها',

  autoTplCaseAcceptedTaskName: 'پیگیری پروندهٔ پذیرفته‌شده',

  autoTplCaseAcceptedTaskDescription: 'وقتی پرونده‌ای پذیرفته می‌شود، یک کار پیگیری تولید برای آن بساز.',

  autoTplCaseAcceptedTaskNote: 'فقط کار می‌سازد. هرگز وضعیت تولید را تغییر نمی‌دهد یا کار را تأیید نمی‌کند.',

  autoTplCaseAcceptedTaskCategory: 'تولید',

  autoTplNcrReviewNotifyName: 'یادآور بازبینی کیفیت',

  autoTplNcrReviewNotifyDescription: 'وقتی عدم‌انطباقی ساخته می‌شود، به مسئول کیفیت برای بازبینی اطلاع بده.',

  autoTplNcrReviewNotifyNote: 'فقط اطلاع‌رسانی. هرگز عدم‌انطباق را نمی‌بندد یا توقف را آزاد نمی‌کند.',

  autoTplNcrReviewNotifyCategory: 'پشتیبانی کیفیت',

  autoTplDailyReminderName: 'یادآور بازبینی روزانه',

  autoTplDailyReminderDescription: 'هر روز ساعت ۰۹:۰۰ UTC به مالک اتوماسیون برای بازبینی کارهای باز اطلاع بده.',

  autoTplDailyReminderNote: 'فقط یادآور. زمان‌بندی را تنها پس از تأیید منطقهٔ زمانی سازمان تغییر بده.',

  autoTplDailyReminderCategory: 'اعلان‌ها',

    autoUseTemplate: 'ساخت پیش‌نویس از قالب', autoCreating: 'در حال ساخت…', autoNoTemplates: 'قالبی موجود نیست.',

    autoBpView: 'نقشه', autoBpViewLabel: 'نمای ویرایشگر', autoBpKind: 'نوع', autoBpEngine: 'موتور',

    autoBpRuleBased: 'قانون‌محور؛ بدون هوش مصنوعی مولد', autoBpGenerative: 'هوش مصنوعی مولد', autoBpStatus: 'وضعیت',

    autoBpCanvasLabel: 'نقشه گراف اتوماسیون', autoBpStepsLabel: 'مراحل گراف',

    autoBpEmpty: 'گرافی برای نمایش نیست', autoBpEmptyHint: 'از یک قالب زیر شروع کنید یا در بوم گره بسازید.',

    autoBpTemplates: 'قالب‌های کاتالوگ', autoBpTemplatesHint: 'همان قالب‌هایی که سرور می‌شناسد؛ «استفاده» آن را در پیش‌نویس فعلی بار می‌کند.',

    autoCancelRun: 'لغو اجرا', autoCancelling: 'در حال لغو…',

    autoBack: 'بازگشت به فهرست', autoSave: 'ذخیرهٔ پیش‌نویس', autoSaved: 'ذخیره‌شده', autoUnsaved: 'تغییرات ذخیره‌نشده',

    autoValidate: 'اعتبارسنجی', autoValid: 'گراف معتبر است', autoInvalid: 'گراف معتبر نیست',

    autoSimulate: 'شبیه‌سازی', autoSimulation: 'نتیجهٔ شبیه‌سازی', autoNoSideEffects: 'بدون اثر واقعی',

    autoNodeLibrary: 'کتابخانهٔ گره‌ها', autoNodeHint: 'گره را بکشید تا جابه‌جا شود؛ اتصال را از پایین بوم اضافه کنید.',
  autoCanvasTouch: 'برای جابه‌جایی بوم بکشید؛ با دو انگشت بزرگنمایی کنید. برای جابه‌جایی گره، خود گره را بکشید.',  autoZoomIn: 'بزرگ‌نمایی',  autoZoomOut: 'کوچک‌نمایی',  autoFit: 'جا دادن در صفحه',  autoMore: 'اقدام‌های بیشتر',

    autoTriggerNode: 'تریگر', autoActionNode: 'اقدام', autoConditionNode: 'شرط', autoEndNode: 'پایان',

    autoDeleteNode: 'حذف گره', autoCanvas: 'بوم گراف', autoConfig: 'تنظیمات گره',

    autoConfigHint: 'فیلدها مربوط به گرهٔ انتخاب‌شده روی بوم هستند؛ هر تغییر، پیش‌نویس را به‌روزنشده می‌کند.',

    autoSelectNode: 'یک گره را انتخاب کنید.', autoField: 'فیلد', autoOperator: 'عملگر', autoValue: 'مقدار',

    autoTime: 'ساعت اجرا (HH:mm)', autoTimezone: 'منطقهٔ زمانی (IANA)', autoWeekday: 'روز هفته',

    autoAction: 'اقدام', autoRecipient: 'گیرنده', autoEventType: 'نوع رویداد', autoNotifCategory: 'دستهٔ اعلان',

    autoCaseId: 'شناسهٔ پرونده', autoTaskTitle: 'عنوان کار', autoNotes: 'یادداشت', autoPriority: 'اولویت', autoAssignee: 'مسئول',

    autoFrom: 'از', autoTo: 'به', autoLabel: 'برچسب اتصال', autoAddEdge: 'افزودن اتصال',

    autoDiagnostics: 'اعتبارسنجی و شبیه‌سازی', autoDiagnosticsHint: 'اعتبارسنجی و شبیه‌سازی را با یک رویداد آزمایشی اجرا کن.', autoEventAction: 'رویداد آزمایشی', autoResourceId: 'شناسهٔ منبع',

    autoRisk: 'ریسک', autoPermissions: 'دسترسی‌ها', autoApprovalRequired: 'نیازمند تأیید', autoApprovalNotRequired: 'بدون تأیید اجباری',

    autoSubmit: 'ارسال برای بازبینی', autoApprove: 'تأیید', autoReject: 'رد', autoPublish: 'انتشار',

    autoEnable: 'فعال‌سازی', autoPause: 'توقف', autoResume: 'ادامه', autoDisable: 'غیرفعال', autoRetire: 'بازنشسته‌کردن',

    autoExecute: 'اجرای دستی', autoExecutions: 'اجراها', autoExecutionHint: 'فقط اجراهای همین سازمان.',

    autoNoExecutions: 'اجرایی ثبت نشده است.', autoExecutionDetail: 'جزئیات اجرا', autoNodeRuns: 'اجرای گره‌ها',

    autoVersion: 'نسخه', autoVersions: 'نسخه‌ها', autoVersionsHint: 'نسخه منتشرشده ثابت است؛ ویرایش بعدی پیش‌نویس تازه می‌سازد و یادداشت بازبینی می‌خواهد.', autoPublishedPinned: 'نسخهٔ منتشرشده ثابت است؛ تغییر بعدی پیش‌نویس جدید می‌سازد.',

    autoReviewNote: 'یادداشت بازبینی', autoChangeNote: 'خلاصهٔ تغییر',

    autoTrig_manual_start: 'شروع دستی', autoTrig_case_created: 'ایجاد پرونده', autoTrig_case_accepted: 'پذیرش پرونده',

    autoTrig_quality_ncr_created: 'ایجاد عدم‌انطباق', autoTrig_document_uploaded: 'بارگذاری سند',

    autoTrig_schedule_daily: 'زمان‌بندی روزانه', autoTrig_schedule_weekly: 'زمان‌بندی هفتگی',

    autoAct_notification_send: 'ارسال اعلان درون‌برنامه', autoAct_task_create: 'ایجاد کار تولید',

    autoStPublished: 'منتشرشده', autoStEnabled: 'فعال', autoStDisabled: 'غیرفعال', autoStPaused: 'متوقف',

    autoStInReview: 'در بازبینی', autoStRunning: 'در حال اجرا', autoStSucceeded: 'موفق', autoStPending: 'در انتظار',

    autoSaveFirst: 'برای اعتبارسنجی همین گراف، ابتدا تغییرات را ذخیره کنید.',

    autoStale: 'آخرین به‌روزرسانی ناموفق بود؛ داده‌های این صفحه ممکن است قدیمی باشند.',

    autoSideEffects: 'با اثر واقعی', autoPublishConfirm: 'انتشار، اتوماسیونِ فعال را غیرفعال می‌کند و یک مرحلهٔ فعال‌سازی جدا می‌خواهد.',

    autoDeleteEdge: 'حذف اتصال',

    autoIssueTriggerUnknown: 'تریگر انتخاب‌شده ثبت نشده است؛ یک تریگر معتبر انتخاب کنید.',

    autoIssueGraphEmpty: 'یک تریگر و حداقل یک اقدام به گراف اضافه کنید.',

    autoIssueGraphLimit: 'تعداد گره‌ها یا اتصال‌ها از سقف مجاز بیشتر است.',

    autoIssueNodeIdentity: 'هر گره باید شناسهٔ یکتا داشته باشد.',

    autoIssueNodeType: 'نوع این گره پشتیبانی نمی‌شود.',

    autoIssueActionUnknown: 'اقدام انتخاب‌شده ثبت نشده است.',

    autoIssueActionInput: 'این اقدام به مقدار «{0}» نیاز دارد و اکنون خالی است.',

    autoIssueFieldValue: 'مقدار لازم برای این اقدام خالی است.',

    autoIssueNotificationEvent: 'نوع رویداد اعلان پشتیبانی نمی‌شود.',

    autoIssueNotificationCategory: 'دستهٔ اعلان پشتیبانی نمی‌شود.',

    autoIssueConditionField: 'فیلد دادهٔ شرط پشتیبانی نمی‌شود.',

    autoIssueConditionOperator: 'عملگر شرط پشتیبانی نمی‌شود.',

    autoIssueTriggerMismatch: 'گرهٔ تریگر باید با تریگر همین نسخه یکی باشد.',

    autoIssueTriggerCount: 'دقیقاً یک گرهٔ تریگر لازم است.',

    autoIssueActionMissing: 'حداقل یک اقدام لازم است.',

    autoIssueEndMissing: 'یک گرهٔ پایان به گراف اضافه کنید.',

    autoIssueEdgeMissing: 'یک اتصال به گرهٔ ناموجود اشاره می‌کند.',

    autoIssueEdgeSelf: 'یک گره نمی‌تواند به خودش وصل شود.',

    autoIssueConditionBranches: 'هر شرط به یک اتصال درست و یک اتصال نادرست نیاز دارد.',

    autoIssueDeadEnd: 'این گره اتصال خروجی ندارد.',

    autoIssueUnreachable: 'این گره از تریگر قابل دسترسی نیست.',

    autoIssueCycle: 'گراف اتوماسیون نمی‌تواند حلقه داشته باشد.',

    autoIssueSelfTrigger: 'این اقدام رویداد شروع‌کنندهٔ خودش را می‌نویسد و حلقه می‌سازد.',

    autoIssueScheduleTime: 'برای زمان‌بندی، ساعت اجرا لازم است.',

    autoIssueScheduleTimezone: 'برای زمان‌بندی، منطقهٔ زمانی لازم است.',

    autoIssueGeneric: 'این بخش از گراف معتبر نیست؛ تنظیمات گره را بررسی کنید.',

  },

  en: {

    autoTitle: 'Automations', automations: 'Automations', autoEyebrow: 'Automation builder', autoBuilder: 'Automation builder',

    autoHint: 'Design, simulate, approve and monitor repetitive administrative processes with typed triggers, conditions and allowlisted actions.',

    autoReadOnly: 'Execution only starts from an approved published version.',

    autoProviderNone: 'Automation drafts are built with deterministic templates over the real catalog; no language model is called to generate them.',

    autoCreateBlank: 'Create from blank', autoBlankHint: 'Add a trigger, an action and an end node.',

    autoName: 'Automation name', autoDesc: 'Description', autoCategory: 'Category', autoTrigger: 'Trigger',

    autoCreate: 'Create draft', autoUntitled: 'Untitled automation',

    autoAiTitle: 'Draft from a description', autoAiHint: 'Describe the process; only registered capabilities are proposed.',

    autoPrompt: 'What should be automated?', autoPromptPh: 'e.g. When a new case is created, notify the production lead',

    autoDeterministic: 'Deterministic templates; no generative model and no automatic publication.',

    autoAiApproveNote: 'Proposals are drafts only; publishing and activation need a separate automation approval, and AI-originated proposals need an additional AI approval.',

    autoGenerateNoPerm: 'Generating a draft requires automation.manage.',

    autoGenerate: 'Generate draft', autoGenerating: 'Generating…',

    autoList: 'Automations', autoEmpty: 'No automation has been created yet.',

    autoListHint: 'Click any card to open its canvas, settings, and runs; the pill shows activation.',

    autoTemplates: 'Start from a template', autoTemplateHint: 'A template only creates a draft; publication and activation still require review.',
  autoTplCaseCreatedNotifyName: 'Notify on new case',

  autoTplCaseCreatedNotifyDescription: 'When a case is created, notify the person who registered it so follow-up starts immediately.',

  autoTplCaseCreatedNotifyNote: 'Notification only. It does not accept, schedule or modify the case.',

  autoTplCaseCreatedNotifyCategory: 'Case administration',

  autoTplCaseAcceptedTaskName: 'Follow up an accepted case',

  autoTplCaseAcceptedTaskDescription: 'When a case is accepted, create a production follow-up task for the case.',

  autoTplCaseAcceptedTaskNote: 'Creates a task only. It never changes production status or approves work.',

  autoTplCaseAcceptedTaskCategory: 'Production',

  autoTplNcrReviewNotifyName: 'Quality review reminder',

  autoTplNcrReviewNotifyDescription: 'When a nonconformance is created, notify the quality owner to review it.',

  autoTplNcrReviewNotifyNote: 'Notification only. It never closes an NCR or releases a hold.',

  autoTplNcrReviewNotifyCategory: 'Quality support',

  autoTplDailyReminderName: 'Daily review reminder',

  autoTplDailyReminderDescription: 'Every day at 09:00 UTC, notify the automation owner to review open work.',

  autoTplDailyReminderNote: 'Reminder only. Change the schedule only after confirming the organization timezone.',

  autoTplDailyReminderCategory: 'Notifications',

    autoUseTemplate: 'Use template', autoCreating: 'Creating…', autoNoTemplates: 'No template is available.',

    autoBpView: 'Blueprint', autoBpViewLabel: 'Editor view', autoBpKind: 'Kind', autoBpEngine: 'Engine',

    autoBpRuleBased: 'Rule-based; no generative AI', autoBpGenerative: 'Generative AI', autoBpStatus: 'Status',

    autoBpCanvasLabel: 'Automation graph blueprint', autoBpStepsLabel: 'Graph steps',

    autoBpEmpty: 'No graph to show', autoBpEmptyHint: 'Start from a template below, or build nodes in the canvas.',

    autoBpTemplates: 'Catalog templates', autoBpTemplatesHint: 'The same templates the server knows; Use loads one into the current draft.',

    autoCancelRun: 'Cancel run', autoCancelling: 'Cancelling…',

    autoBack: 'Back to list', autoSave: 'Save draft', autoSaved: 'Saved', autoUnsaved: 'Unsaved changes',

    autoValidate: 'Validate', autoValid: 'Graph is valid', autoInvalid: 'Graph is invalid',

    autoSimulate: 'Simulate', autoSimulation: 'Simulation result', autoNoSideEffects: 'no real side effects',

    autoNodeLibrary: 'Node library', autoNodeHint: 'Drag a node to move it; add connections below the canvas.',
  autoCanvasTouch: 'Drag the canvas to pan; pinch with two fingers to zoom. Drag a node to move it.',  autoZoomIn: 'Zoom in',  autoZoomOut: 'Zoom out',  autoFit: 'Fit to view',  autoMore: 'More actions',

    autoTriggerNode: 'Trigger', autoActionNode: 'Action', autoConditionNode: 'Condition', autoEndNode: 'End',

    autoDeleteNode: 'Delete node', autoCanvas: 'Graph canvas', autoConfig: 'Node configuration',

    autoConfigHint: 'Fields belong to the selected canvas node; any change marks the draft dirty.',

    autoSelectNode: 'Select a node.', autoField: 'Field', autoOperator: 'Operator', autoValue: 'Value',

    autoTime: 'Run time (HH:mm)', autoTimezone: 'Time zone (IANA)', autoWeekday: 'Weekday',

    autoAction: 'Action', autoRecipient: 'Recipient', autoEventType: 'Event type', autoNotifCategory: 'Notification category',

    autoCaseId: 'Case id', autoTaskTitle: 'Task title', autoNotes: 'Notes', autoPriority: 'Priority', autoAssignee: 'Assignee',

    autoFrom: 'From', autoTo: 'To', autoLabel: 'Connection label', autoAddEdge: 'Add connection',

    autoDiagnostics: 'Validation and simulation', autoDiagnosticsHint: 'Validate and simulate with a sample event.', autoEventAction: 'Test event', autoResourceId: 'Resource id',

    autoRisk: 'Risk', autoPermissions: 'Permissions', autoApprovalRequired: 'Approval required', autoApprovalNotRequired: 'No mandatory approval',

    autoSubmit: 'Submit for review', autoApprove: 'Approve', autoReject: 'Reject', autoPublish: 'Publish',

    autoEnable: 'Enable', autoPause: 'Pause', autoResume: 'Resume', autoDisable: 'Disable', autoRetire: 'Retire',

    autoExecute: 'Run manually', autoExecutions: 'Executions', autoExecutionHint: 'Only executions from this organization.',

    autoNoExecutions: 'No execution has been recorded.', autoExecutionDetail: 'Execution detail', autoNodeRuns: 'Node runs',

    autoVersion: 'Version', autoVersions: 'Versions', autoVersionsHint: 'A published version is immutable; further edits create a new draft and need a review note.', autoPublishedPinned: 'A published version is immutable; further edits create a new draft.',

    autoReviewNote: 'Review note', autoChangeNote: 'Change summary',

    autoTrig_manual_start: 'Manual start', autoTrig_case_created: 'Case created', autoTrig_case_accepted: 'Case accepted',

    autoTrig_quality_ncr_created: 'Nonconformance created', autoTrig_document_uploaded: 'Document uploaded',

    autoTrig_schedule_daily: 'Daily schedule', autoTrig_schedule_weekly: 'Weekly schedule',

    autoAct_notification_send: 'Send in-app notification', autoAct_task_create: 'Create production task',

    autoStPublished: 'Published', autoStEnabled: 'Enabled', autoStDisabled: 'Disabled', autoStPaused: 'Paused',

    autoStInReview: 'InReview', autoStRunning: 'Running', autoStSucceeded: 'Succeeded', autoStPending: 'Pending',

    autoSaveFirst: 'Save your changes first — validation runs on the saved draft.',

    autoStale: 'The last refresh failed. This view may be out of date.',

    autoSideEffects: 'with real side effects', autoPublishConfirm: 'Publishing deactivates a live automation and needs a separate enable step.',

    autoDeleteEdge: 'Remove connection',

    autoIssueTriggerUnknown: 'The selected trigger is not registered; choose a valid trigger.',

    autoIssueGraphEmpty: 'Add a trigger and at least one action to the graph.',

    autoIssueGraphLimit: 'The graph exceeds the allowed number of nodes or connections.',

    autoIssueNodeIdentity: 'Every node needs a unique id.',

    autoIssueNodeType: 'This node type is not supported.',

    autoIssueActionUnknown: 'The selected action is not registered.',

    autoIssueActionInput: 'This action requires a value for “{0}”, and it is currently empty.',

    autoIssueFieldValue: 'A required value for this action is empty.',

    autoIssueNotificationEvent: 'The notification event type is not supported.',

    autoIssueNotificationCategory: 'The notification category is not supported.',

    autoIssueConditionField: 'The condition data field is not supported.',

    autoIssueConditionOperator: 'The condition operator is not supported.',

    autoIssueTriggerMismatch: 'The trigger node must match this version’s trigger.',

    autoIssueTriggerCount: 'Exactly one trigger node is required.',

    autoIssueActionMissing: 'At least one action is required.',

    autoIssueEndMissing: 'Add an end node to the graph.',

    autoIssueEdgeMissing: 'A connection references a node that does not exist.',

    autoIssueEdgeSelf: 'A node cannot connect to itself.',

    autoIssueConditionBranches: 'Each condition needs one true and one false connection.',

    autoIssueDeadEnd: 'This node has no outgoing connection.',

    autoIssueUnreachable: 'This node is unreachable from the trigger.',

    autoIssueCycle: 'An automation graph cannot contain cycles.',

    autoIssueSelfTrigger: 'This action writes the event that starts it, which would loop.',

    autoIssueScheduleTime: 'A schedule time is required.',

    autoIssueScheduleTimezone: 'A schedule time zone is required.',

    autoIssueGeneric: 'This part of the graph is not valid; check the node settings.',

  },

  ar: {

    autoTitle: 'الأتمتة', automations: 'الأتمتة', autoEyebrow: 'منشئ الأتمتة', autoBuilder: 'منشئ الأتمتة',

    autoHint: 'صمم وحاكِ ووافق وراقب العمليات الإدارية المتكررة باستخدام محفزات وشروط وإجراءات مصرح بها.',

    autoReadOnly: 'لا يبدأ التنفيذ إلا من نسخة معتمدة ومنشورة.',

    autoProviderNone: 'تُبنى مسودات الأتمتة بقوالب حتمية على الكتالوج الفعلي؛ ولا يُستدعى أي نموذج لغوي لتوليدها.',

    autoCreateBlank: 'إنشاء من لوحة فارغة', autoBlankHint: 'أضف محفزًا وإجراءً وعقدة نهاية.',

    autoName: 'اسم الأتمتة', autoDesc: 'الوصف', autoCategory: 'الفئة', autoTrigger: 'المحفز',

    autoCreate: 'إنشاء مسودة', autoUntitled: 'أتمتة بدون اسم',

    autoAiTitle: 'مسودة من وصف', autoAiHint: 'صف العملية؛ لا تُقترح إلا القدرات المسجلة.',

    autoPrompt: 'ما الذي يجب أتمتته؟', autoPromptPh: 'مثال: عند إنشاء حالة جديدة أبلغ مسؤول الإنتاج',

    autoDeterministic: 'قوالب حتمية؛ لا نموذج توليدي ولا نشر تلقائي.',

    autoAiApproveNote: 'الاقتراحات مسودات فقط؛ يتطلب النشر والتفعيل موافقة منفصلة للأتمتة، والاقتراحات الناتجة عن الذكاء الاصطناعي تتطلب موافقة إضافية للذكاء الاصطناعي.',

    autoGenerateNoPerm: 'يتطلب إنشاء مسودة automation.manage.',

    autoGenerate: 'توليد مسودة', autoGenerating: 'جارٍ التوليد…',

    autoList: 'الأتمتات', autoEmpty: 'لم تُنشأ أي أتمتة بعد.',

    autoListHint: 'اضغط أي بطاقة لفتح اللوحة والإعدادات والتشغيلات؛ الشارة توضح التفعيل.',

    autoTemplates: 'البدء من قالب', autoTemplateHint: 'القالب ينشئ مسودة فقط؛ النشر والتفعيل ما زالا يتطلبان مراجعة.',
  autoTplCaseCreatedNotifyName: 'تنبيه عند حالة جديدة',

  autoTplCaseCreatedNotifyDescription: 'عند إنشاء حالة، أبلغ من سجّلها ليبدأ المتابعة فوراً.',

  autoTplCaseCreatedNotifyNote: 'إشعار فقط. لا يقبل الحالة ولا يجدولها ولا يعدّلها.',

  autoTplCaseCreatedNotifyCategory: 'إدارة الحالات',

  autoTplCaseAcceptedTaskName: 'متابعة حالة مقبولة',

  autoTplCaseAcceptedTaskDescription: 'عند قبول حالة، أنشئ مهمة متابعة إنتاج لها.',

  autoTplCaseAcceptedTaskNote: 'ينشئ مهمة فقط. لا يغيّر حالة الإنتاج ولا يعتمد العمل أبداً.',

  autoTplCaseAcceptedTaskCategory: 'الإنتاج',

  autoTplNcrReviewNotifyName: 'تذكير مراجعة الجودة',

  autoTplNcrReviewNotifyDescription: 'عند إنشاء عدم مطابقة، أبلغ مسؤول الجودة لمراجعته.',

  autoTplNcrReviewNotifyNote: 'إشعار فقط. لا يغلق عدم المطابقة ولا يرفع الحظر أبداً.',

  autoTplNcrReviewNotifyCategory: 'دعم الجودة',

  autoTplDailyReminderName: 'تذكير المراجعة اليومية',

  autoTplDailyReminderDescription: 'كل يوم الساعة 09:00 UTC، أبلغ مالك الأتمتة بمراجعة العمل المفتوح.',

  autoTplDailyReminderNote: 'تذكير فقط. غيّر الجدولة فقط بعد تأكيد المنطقة الزمنية للمؤسسة.',

  autoTplDailyReminderCategory: 'الإشعارات',

    autoUseTemplate: 'استخدام القالب', autoCreating: 'جارٍ الإنشاء…', autoNoTemplates: 'لا يوجد قالب متاح.',

    autoBpView: 'مخطط', autoBpViewLabel: 'طريقة العرض', autoBpKind: 'النوع', autoBpEngine: 'المحرّك',

    autoBpRuleBased: 'قائم على القواعد؛ بلا ذكاء اصطناعي توليدي', autoBpGenerative: 'ذكاء اصطناعي توليدي', autoBpStatus: 'الحالة',

    autoBpCanvasLabel: 'مخطط الرسم البياني للأتمتة', autoBpStepsLabel: 'خطوات الرسم البياني',

    autoBpEmpty: 'لا يوجد رسم بياني لعرضه', autoBpEmptyHint: 'ابدأ من قالب أدناه أو أنشئ العقد في لوحة الرسم.',

    autoBpTemplates: 'قوالب الكتالوج', autoBpTemplatesHint: 'نفس القوالب التي يعرفها الخادم؛ «استخدام» يحمّل القالب في المسودة الحالية.',

    autoCancelRun: 'إلغاء التنفيذ', autoCancelling: 'جارٍ الإلغاء…',

    autoBack: 'العودة إلى القائمة', autoSave: 'حفظ المسودة', autoSaved: 'محفوظة', autoUnsaved: 'تغييرات غير محفوظة',

    autoValidate: 'تحقق', autoValid: 'الرسم صالح', autoInvalid: 'الرسم غير صالح',

    autoSimulate: 'محاكاة', autoSimulation: 'نتيجة المحاكاة', autoNoSideEffects: 'دون آثار حقيقية',

    autoNodeLibrary: 'مكتبة العقد', autoNodeHint: 'اسحب العقدة لتحريكها؛ أضف الاتصالات أسفل اللوحة.',
  autoCanvasTouch: 'اسحب اللوحة للتحريك، واقرص بإصبعين للتكبير. اسحب العقدة لتحريكها.',  autoZoomIn: 'تكبير',  autoZoomOut: 'تصغير',  autoFit: 'ملاءمة العرض',  autoMore: 'إجراءات أخرى',

    autoTriggerNode: 'محفز', autoActionNode: 'إجراء', autoConditionNode: 'شرط', autoEndNode: 'نهاية',

    autoDeleteNode: 'حذف العقدة', autoCanvas: 'لوحة الرسم', autoConfig: 'إعدادات العقدة',

    autoConfigHint: 'الحقول للعقدة المحددة على اللوحة؛ أي تغيير يجعل المسودة معدّلة.',

    autoSelectNode: 'اختر عقدة.', autoField: 'الحقل', autoOperator: 'المعامل', autoValue: 'القيمة',

    autoTime: 'وقت التنفيذ (HH:mm)', autoTimezone: 'المنطقة الزمنية (IANA)', autoWeekday: 'يوم الأسبوع',

    autoAction: 'الإجراء', autoRecipient: 'المستلم', autoEventType: 'نوع الحدث', autoNotifCategory: 'فئة الإشعار',

    autoCaseId: 'معرف الحالة', autoTaskTitle: 'عنوان المهمة', autoNotes: 'ملاحظات', autoPriority: 'الأولوية', autoAssignee: 'المسؤول',

    autoFrom: 'من', autoTo: 'إلى', autoLabel: 'وسم الاتصال', autoAddEdge: 'إضافة اتصال',

    autoDiagnostics: 'التحقق والمحاكاة', autoDiagnosticsHint: 'تحقق وحاكِ بحدث تجريبي.', autoEventAction: 'حدث تجريبي', autoResourceId: 'معرف المورد',

    autoRisk: 'المخاطر', autoPermissions: 'الأذونات', autoApprovalRequired: 'يتطلب موافقة', autoApprovalNotRequired: 'لا موافقة إلزامية',

    autoSubmit: 'إرسال للمراجعة', autoApprove: 'موافقة', autoReject: 'رفض', autoPublish: 'نشر',

    autoEnable: 'تفعيل', autoPause: 'إيقاف مؤقت', autoResume: 'استئناف', autoDisable: 'تعطيل', autoRetire: 'إخراج من الخدمة',

    autoExecute: 'تنفيذ يدوي', autoExecutions: 'التنفيذات', autoExecutionHint: 'تنفيذات هذه المؤسسة فقط.',

    autoNoExecutions: 'لا يوجد تنفيذ مسجل.', autoExecutionDetail: 'تفاصيل التنفيذ', autoNodeRuns: 'تشغيل العقد',

    autoVersion: 'الإصدار', autoVersions: 'الإصدارات', autoVersionsHint: 'النسخة المنشورة ثابتة؛ التعديل التالي ينشئ مسودة جديدة ويحتاج ملاحظة مراجعة.', autoPublishedPinned: 'الإصدار المنشور ثابت؛ أي تعديل ينشئ مسودة جديدة.',

    autoReviewNote: 'ملاحظة المراجعة', autoChangeNote: 'ملخص التغيير',

    autoTrig_manual_start: 'بدء يدوي', autoTrig_case_created: 'إنشاء حالة', autoTrig_case_accepted: 'قبول حالة',

    autoTrig_quality_ncr_created: 'إنشاء عدم مطابقة', autoTrig_document_uploaded: 'رفع مستند',

    autoTrig_schedule_daily: 'جدولة يومية', autoTrig_schedule_weekly: 'جدولة أسبوعية',

    autoAct_notification_send: 'إرسال إشعار داخل التطبيق', autoAct_task_create: 'إنشاء مهمة إنتاج',

    autoStPublished: 'منشور', autoStEnabled: 'مفعّل', autoStDisabled: 'معطّل', autoStPaused: 'موقوف',

    autoStInReview: 'قيد المراجعة', autoStRunning: 'قيد التنفيذ', autoStSucceeded: 'ناجح', autoStPending: 'قيد الانتظار',

    autoSaveFirst: 'احفظ التغييرات أولًا؛ فالتحقق يجري على المسودة المحفوظة.',

    autoStale: 'فشل آخر تحديث. قد تكون هذه البيانات قديمة.',

    autoSideEffects: 'مع آثار فعلية', autoPublishConfirm: 'النشر يعطّل الأتمتة المفعّلة ويحتاج خطوة تفعيل منفصلة.',

    autoDeleteEdge: 'حذف الاتصال',

    autoIssueTriggerUnknown: 'المحفز المحدد غير مسجل؛ اختر محفزًا صالحًا.',

    autoIssueGraphEmpty: 'أضف محفزًا وإجراءً واحدًا على الأقل إلى الرسم.',

    autoIssueGraphLimit: 'يتجاوز الرسم الحد المسموح من العقد أو الاتصالات.',

    autoIssueNodeIdentity: 'كل عقدة تحتاج معرفًا فريدًا.',

    autoIssueNodeType: 'نوع هذه العقدة غير مدعوم.',

    autoIssueActionUnknown: 'الإجراء المحدد غير مسجل.',

    autoIssueActionInput: 'يتطلب هذا الإجراء قيمة لـ «{0}» وهي فارغة الآن.',

    autoIssueFieldValue: 'هناك قيمة مطلوبة لهذا الإجراء فارغة.',

    autoIssueNotificationEvent: 'نوع حدث الإشعار غير مدعوم.',

    autoIssueNotificationCategory: 'فئة الإشعار غير مدعومة.',

    autoIssueConditionField: 'حقل بيانات الشرط غير مدعوم.',

    autoIssueConditionOperator: 'معامل الشرط غير مدعوم.',

    autoIssueTriggerMismatch: 'يجب أن تطابق عقدة المحفز محفز هذا الإصدار.',

    autoIssueTriggerCount: 'مطلوب محفز واحد بالضبط.',

    autoIssueActionMissing: 'مطلوب إجراء واحد على الأقل.',

    autoIssueEndMissing: 'أضف عقدة نهاية إلى الرسم.',

    autoIssueEdgeMissing: 'يشير اتصال إلى عقدة غير موجودة.',

    autoIssueEdgeSelf: 'لا يمكن لعقدة أن تتصل بنفسها.',

    autoIssueConditionBranches: 'يحتاج كل شرط إلى اتصال صحيح واتصال غير صحيح.',

    autoIssueDeadEnd: 'لا يوجد اتصال صادر من هذه العقدة.',

    autoIssueUnreachable: 'لا يمكن الوصول إلى هذه العقدة من المحفز.',

    autoIssueCycle: 'لا يمكن أن يحتوي رسم الأتمتة على حلقات.',

    autoIssueSelfTrigger: 'يكتب هذا الإجراء الحدث الذي يبدأه، ما ينشئ حلقة.',

    autoIssueScheduleTime: 'وقت التنفيذ مطلوب للجدولة.',

    autoIssueScheduleTimezone: 'المنطقة الزمنية مطلوبة للجدولة.',

    autoIssueGeneric: 'هذا الجزء من الرسم غير صالح؛ راجع إعدادات العقدة.',

  },

  de: {

    autoTitle: 'Automatisierungen', automations: 'Automatisierungen', autoEyebrow: 'Automations-Builder', autoBuilder: 'Automations-Builder',

    autoHint: 'Wiederkehrende Verwaltungsprozesse mit typisierten Auslösern, Bedingungen und freigegebenen Aktionen entwerfen, simulieren, genehmigen und überwachen.',

    autoReadOnly: 'Die Ausführung startet nur aus einer genehmigten veröffentlichten Version.',

    autoProviderNone: 'Automatisierungsentwürfe entstehen aus deterministischen Vorlagen über den echten Katalog; zur Erzeugung wird kein Sprachmodell aufgerufen.',

    autoCreateBlank: 'Leer erstellen', autoBlankHint: 'Auslöser, Aktion und Endknoten hinzufügen.',

    autoName: 'Name', autoDesc: 'Beschreibung', autoCategory: 'Kategorie', autoTrigger: 'Auslöser',

    autoCreate: 'Entwurf erstellen', autoUntitled: 'Unbenannte Automatisierung',

    autoAiTitle: 'Entwurf aus Beschreibung', autoAiHint: 'Beschreiben Sie den Prozess; nur registrierte Fähigkeiten werden vorgeschlagen.',

    autoPrompt: 'Was soll automatisiert werden?', autoPromptPh: 'z. B. Bei neuem Fall die Produktionsleitung benachrichtigen',

    autoDeterministic: 'Deterministische Vorlagen; kein generatives Modell und keine automatische Veröffentlichung.',

    autoAiApproveNote: 'Vorschläge sind nur Entwürfe; Veröffentlichung und Aktivierung erfordern eine separate Automatisierungsfreigabe, KI-erstellte Vorschläge zusätzlich eine KI-Freigabe.',

    autoGenerateNoPerm: 'Zum Erstellen eines Entwurfs ist automation.manage erforderlich.',

    autoGenerate: 'Entwurf erzeugen', autoGenerating: 'Wird erzeugt…',

    autoList: 'Automatisierungen', autoEmpty: 'Noch keine Automatisierung erstellt.',

    autoListHint: 'Karte anklicken öffnet Canvas, Einstellungen und Läufe; die Statusmarkierung zeigt die Aktivierung.',

    autoTemplates: 'Mit Vorlage starten', autoTemplateHint: 'Eine Vorlage erzeugt nur einen Entwurf; Veröffentlichung und Aktivierung erfordern weiterhin eine Prüfung.',
  autoTplCaseCreatedNotifyName: 'Benachrichtigung bei neuem Fall',

  autoTplCaseCreatedNotifyDescription: 'Wenn ein Fall erstellt wird, benachrichtige die eintragende Person, damit die Nachverfolgung sofort beginnt.',

  autoTplCaseCreatedNotifyNote: 'Nur Benachrichtigung. Der Fall wird nicht angenommen, geplant oder geändert.',

  autoTplCaseCreatedNotifyCategory: 'Fallverwaltung',

  autoTplCaseAcceptedTaskName: 'Angenommenen Fall nachverfolgen',

  autoTplCaseAcceptedTaskDescription: 'Wenn ein Fall angenommen wird, erstelle eine Produktions-Nachverfolgungsaufgabe für den Fall.',

  autoTplCaseAcceptedTaskNote: 'Erstellt nur eine Aufgabe. Ändert nie den Produktionsstatus und genehmigt keine Arbeit.',

  autoTplCaseAcceptedTaskCategory: 'Produktion',

  autoTplNcrReviewNotifyName: 'Qualitätsprüfungs-Erinnerung',

  autoTplNcrReviewNotifyDescription: 'Wenn eine Nichtkonformität erstellt wird, benachrichtige die Qualitätsverantwortlichen zur Prüfung.',

  autoTplNcrReviewNotifyNote: 'Nur Benachrichtigung. Schließt nie eine NCR und hebt nie eine Sperre auf.',

  autoTplNcrReviewNotifyCategory: 'Qualitätsunterstützung',

  autoTplDailyReminderName: 'Tägliche Prüfungserinnerung',

  autoTplDailyReminderDescription: 'Jeden Tag um 09:00 UTC den Automatisierungsverantwortlichen an offene Arbeit erinnern.',

  autoTplDailyReminderNote: 'Nur Erinnerung. Zeitplan erst nach Bestätigung der Organisationszeitzone ändern.',

  autoTplDailyReminderCategory: 'Benachrichtigungen',

    autoUseTemplate: 'Vorlage verwenden', autoCreating: 'Wird erstellt…', autoNoTemplates: 'Keine Vorlage verfügbar.',

    autoBpView: 'Blueprint', autoBpViewLabel: 'Editoransicht', autoBpKind: 'Art', autoBpEngine: 'Engine',

    autoBpRuleBased: 'Regelbasiert; keine generative KI', autoBpGenerative: 'Generative KI', autoBpStatus: 'Status',

    autoBpCanvasLabel: 'Blueprint des Automatisierungsdiagramms', autoBpStepsLabel: 'Diagrammschritte',

    autoBpEmpty: 'Kein Diagramm vorhanden', autoBpEmptyHint: 'Beginnen Sie mit einer Vorlage unten oder erstellen Sie Knoten auf der Arbeitsfläche.',

    autoBpTemplates: 'Katalogvorlagen', autoBpTemplatesHint: 'Dieselben Vorlagen, die der Server kennt; „Verwenden“ lädt eine in den aktuellen Entwurf.',

    autoCancelRun: 'Ausführung abbrechen', autoCancelling: 'Wird abgebrochen…',

    autoBack: 'Zurück zur Liste', autoSave: 'Entwurf speichern', autoSaved: 'Gespeichert', autoUnsaved: 'Ungespeicherte Änderungen',

    autoValidate: 'Validieren', autoValid: 'Graph ist gültig', autoInvalid: 'Graph ist ungültig',

    autoSimulate: 'Simulieren', autoSimulation: 'Simulationsergebnis', autoNoSideEffects: 'ohne echte Auswirkungen',

    autoNodeLibrary: 'Knotenbibliothek', autoNodeHint: 'Knoten zum Verschieben ziehen; Verbindungen unter der Leinwand hinzufügen.',
  autoCanvasTouch: 'Leinwand ziehen zum Verschieben, mit zwei Fingern zoomen. Knoten ziehen zum Verschieben.',  autoZoomIn: 'Vergrößern',  autoZoomOut: 'Verkleinern',  autoFit: 'Einpassen',  autoMore: 'Weitere Aktionen',

    autoTriggerNode: 'Auslöser', autoActionNode: 'Aktion', autoConditionNode: 'Bedingung', autoEndNode: 'Ende',

    autoDeleteNode: 'Knoten löschen', autoCanvas: 'Graph-Leinwand', autoConfig: 'Knotenkonfiguration',

    autoConfigHint: 'Felder gehören zum gewählten Canvas-Knoten; jede Änderung markiert den Entwurf als geändert.',

    autoSelectNode: 'Knoten auswählen.', autoField: 'Feld', autoOperator: 'Operator', autoValue: 'Wert',

    autoTime: 'Startzeit (HH:mm)', autoTimezone: 'Zeitzone (IANA)', autoWeekday: 'Wochentag',

    autoAction: 'Aktion', autoRecipient: 'Empfänger', autoEventType: 'Ereignistyp', autoNotifCategory: 'Benachrichtigungskategorie',

    autoCaseId: 'Fall-ID', autoTaskTitle: 'Aufgabentitel', autoNotes: 'Notizen', autoPriority: 'Priorität', autoAssignee: 'Verantwortlich',

    autoFrom: 'Von', autoTo: 'Nach', autoLabel: 'Verbindungslabel', autoAddEdge: 'Verbindung hinzufügen',

    autoDiagnostics: 'Validierung und Simulation', autoDiagnosticsHint: 'Mit einem Testereignis validieren und simulieren.', autoEventAction: 'Testereignis', autoResourceId: 'Ressourcen-ID',

    autoRisk: 'Risiko', autoPermissions: 'Berechtigungen', autoApprovalRequired: 'Genehmigung erforderlich', autoApprovalNotRequired: 'Keine Pflichtgenehmigung',

    autoSubmit: 'Zur Prüfung senden', autoApprove: 'Genehmigen', autoReject: 'Ablehnen', autoPublish: 'Veröffentlichen',

    autoEnable: 'Aktivieren', autoPause: 'Pausieren', autoResume: 'Fortsetzen', autoDisable: 'Deaktivieren', autoRetire: 'Außer Betrieb nehmen',

    autoExecute: 'Manuell ausführen', autoExecutions: 'Ausführungen', autoExecutionHint: 'Nur Ausführungen dieser Organisation.',

    autoNoExecutions: 'Keine Ausführung erfasst.', autoExecutionDetail: 'Ausführungsdetails', autoNodeRuns: 'Knotenläufe',

    autoVersion: 'Version', autoVersions: 'Versionen', autoVersionsHint: 'Veröffentlichte Versionen sind unveränderlich; weitere Änderungen erzeugen einen Entwurf und erfordern eine Prüfnotiz.', autoPublishedPinned: 'Eine veröffentlichte Version ist unveränderlich; weitere Änderungen erzeugen einen neuen Entwurf.',

    autoReviewNote: 'Prüfnotiz', autoChangeNote: 'Änderungszusammenfassung',

    autoTrig_manual_start: 'Manueller Start', autoTrig_case_created: 'Fall erstellt', autoTrig_case_accepted: 'Fall angenommen',

    autoTrig_quality_ncr_created: 'Nichtkonformität erstellt', autoTrig_document_uploaded: 'Dokument hochgeladen',

    autoTrig_schedule_daily: 'Täglicher Zeitplan', autoTrig_schedule_weekly: 'Wöchentlicher Zeitplan',

    autoAct_notification_send: 'In-App-Benachrichtigung senden', autoAct_task_create: 'Produktionsaufgabe erstellen',

    autoStPublished: 'Veröffentlicht', autoStEnabled: 'Aktiviert', autoStDisabled: 'Deaktiviert', autoStPaused: 'Pausiert',

    autoStInReview: 'In Prüfung', autoStRunning: 'Läuft', autoStSucceeded: 'Erfolgreich', autoStPending: 'Ausstehend',

    autoSaveFirst: 'Speichere zuerst — die Prüfung läuft gegen den gespeicherten Entwurf.',

    autoStale: 'Die letzte Aktualisierung ist fehlgeschlagen. Diese Ansicht kann veraltet sein.',

    autoSideEffects: 'mit echten Auswirkungen', autoPublishConfirm: 'Veröffentlichen deaktiviert eine laufende Automatisierung und erfordert ein separates Aktivieren.',

    autoDeleteEdge: 'Verbindung entfernen',

    autoIssueTriggerUnknown: 'Der gewählte Auslöser ist nicht registriert; wählen Sie einen gültigen Auslöser.',

    autoIssueGraphEmpty: 'Fügen Sie einen Auslöser und mindestens eine Aktion zum Diagramm hinzu.',

    autoIssueGraphLimit: 'Das Diagramm überschreitet die erlaubte Anzahl an Knoten oder Verbindungen.',

    autoIssueNodeIdentity: 'Jeder Knoten braucht eine eindeutige ID.',

    autoIssueNodeType: 'Dieser Knotentyp wird nicht unterstützt.',

    autoIssueActionUnknown: 'Die gewählte Aktion ist nicht registriert.',

    autoIssueActionInput: 'Diese Aktion benötigt einen Wert für „{0}“, der derzeit leer ist.',

    autoIssueFieldValue: 'Ein erforderlicher Wert für diese Aktion ist leer.',

    autoIssueNotificationEvent: 'Der Benachrichtigungs-Ereignistyp wird nicht unterstützt.',

    autoIssueNotificationCategory: 'Die Benachrichtigungskategorie wird nicht unterstützt.',

    autoIssueConditionField: 'Das Datenfeld der Bedingung wird nicht unterstützt.',

    autoIssueConditionOperator: 'Der Bedingungsoperator wird nicht unterstützt.',

    autoIssueTriggerMismatch: 'Der Auslöserknoten muss zum Auslöser dieser Version passen.',

    autoIssueTriggerCount: 'Genau ein Auslöserknoten ist erforderlich.',

    autoIssueActionMissing: 'Mindestens eine Aktion ist erforderlich.',

    autoIssueEndMissing: 'Fügen Sie einen Endknoten zum Diagramm hinzu.',

    autoIssueEdgeMissing: 'Eine Verbindung verweist auf einen nicht vorhandenen Knoten.',

    autoIssueEdgeSelf: 'Ein Knoten kann nicht mit sich selbst verbunden werden.',

    autoIssueConditionBranches: 'Jede Bedingung braucht eine Wahr- und eine Falsch-Verbindung.',

    autoIssueDeadEnd: 'Dieser Knoten hat keine ausgehende Verbindung.',

    autoIssueUnreachable: 'Dieser Knoten ist vom Auslöser aus nicht erreichbar.',

    autoIssueCycle: 'Ein Automatisierungsdiagramm darf keine Zyklen enthalten.',

    autoIssueSelfTrigger: 'Diese Aktion schreibt das Ereignis, das sie startet, und würde eine Schleife bilden.',

    autoIssueScheduleTime: 'Für den Zeitplan ist eine Uhrzeit erforderlich.',

    autoIssueScheduleTimezone: 'Für den Zeitplan ist eine Zeitzone erforderlich.',

    autoIssueGeneric: 'Dieser Teil des Diagramms ist ungültig; prüfen Sie die Knoteneinstellungen.',

  },

  ru: {

    autoTitle: 'Автоматизации',

    automations: 'Автоматизации',

    autoEyebrow: 'Конструктор автоматизации',

    autoBuilder: 'Конструктор автоматизации',

    autoHint: 'Проектируйте, моделируйте, утверждайте и отслеживайте повторяющиеся административные процессы с помощью типизированных триггеров, условий и разрешенных действий.',

    autoReadOnly: 'Выполнение начинается только с утвержденной опубликованной версии.',

    autoProviderNone: 'Черновики автоматизации создаются с использованием детерминированных шаблонов на основе реального каталога; для их генерации не вызывается никакая языковая модель.',

    autoCreateBlank: 'Создать с нуля',

    autoBlankHint: 'Добавьте триггер, действие и конечный узел.',

    autoName: 'Имя автоматизации',

    autoDesc: 'Описание',

    autoCategory: 'Категория',

    autoTrigger: 'Триггер',

    autoCreate: 'Создать черновик',

    autoUntitled: 'Автоматизация без названия',

    autoAiTitle: 'Черновик из описания',

    autoAiHint: 'Опишите процесс; предлагаются только зарегистрированные возможности.',

    autoPrompt: 'Что следует автоматизировать?',

    autoPromptPh: 'например При создании нового дела уведомить руководителя производства',

    autoDeterministic: 'Детерминированные шаблоны; нет генеративной модели и автоматической публикации.',

    autoAiApproveNote: 'Предложения представляют собой только черновики; публикация и активация требуют отдельного одобрения автоматизации, а предложения, созданные с помощью ИИ, требуют дополнительного одобрения ИИ.',

    autoGenerateNoPerm: 'Для создания черновика требуется automation.manage.',

    autoGenerate: 'Создать черновик',

    autoGenerating: 'Генерация…',

    autoList: 'Автоматизации',

    autoEmpty: 'Автоматизации еще не создано.',

    autoListHint: 'Щелкните любую карточку, чтобы открыть ее холст, настройки и запуски; метка показывает активацию.',

    autoTemplates: 'Начните с шаблона',

    autoTemplateHint: 'Шаблон создает только черновик; публикация и активация все еще требуют проверки.',

    autoTplCaseCreatedNotifyName: 'Уведомить о новом деле',

    autoTplCaseCreatedNotifyDescription: 'При создании дела уведомите зарегистрировавшего его сотрудника, чтобы сразу началась дальнейшая работа.',

    autoTplCaseCreatedNotifyNote: 'Только уведомление. Оно не принимает, не планирует и не изменяет дело.',

    autoTplCaseCreatedNotifyCategory: 'Ведение дел',

    autoTplCaseAcceptedTaskName: 'Продолжить работу по принятому делу',

    autoTplCaseAcceptedTaskDescription: 'При принятии дела создайте производственную задачу для дальнейшей работы по нему.',

    autoTplCaseAcceptedTaskNote: 'Создает только задачу. Она никогда не меняет статус производства и не утверждает работы.',

    autoTplCaseAcceptedTaskCategory: 'Производство',

    autoTplNcrReviewNotifyName: 'Напоминание о проверке качества',

    autoTplNcrReviewNotifyDescription: 'При возникновении несоответствия уведомите ответственного за качество о необходимости его рассмотрения.',

    autoTplNcrReviewNotifyNote: 'Только уведомление. Оно никогда не закрывает NCR и не снимает удержание.',

    autoTplNcrReviewNotifyCategory: 'Поддержка качества',

    autoTplDailyReminderName: 'Напоминание о ежедневном обзоре',

    autoTplDailyReminderDescription: 'Каждый день в 09:00 UTC уведомляйте владельца автоматизации о необходимости проверки открытых работ.',

    autoTplDailyReminderNote: 'Только напоминание. Меняйте расписание только после подтверждения часового пояса организации.',

    autoTplDailyReminderCategory: 'Уведомления',

    autoUseTemplate: 'Использовать шаблон',

    autoCreating: 'Создание…',

    autoNoTemplates: 'Шаблон недоступен.',

    autoBpView: 'Схема',

    autoBpViewLabel: 'Вид редактора',

    autoBpKind: 'Тип',

    autoBpEngine: 'Движок',

    autoBpRuleBased: 'Основанный на правилах; нет генеративного ИИ',

    autoBpGenerative: 'Генеративный ИИ',

    autoBpStatus: 'Статус',

    autoBpCanvasLabel: 'Схема графа автоматизации',

    autoBpStepsLabel: 'Шаги графа',

    autoBpEmpty: 'Нет графика для показа',

    autoBpEmptyHint: 'Начните с шаблона ниже или создайте узлы на холсте.',

    autoBpTemplates: 'Шаблоны каталога',

    autoBpTemplatesHint: 'Те же шаблоны, которые знает сервер; «Использовать» загружает выбранный шаблон в текущий черновик.',

    autoCancelRun: 'Отменить запуск',

    autoCancelling: 'Отмена…',

    autoBack: 'Вернуться к списку',

    autoSave: 'Сохранить черновик',

    autoSaved: 'Сохранено',

    autoUnsaved: 'Несохраненные изменения',

    autoValidate: 'Проверить',

    autoValid: 'График действителен',

    autoInvalid: 'График недействителен',

    autoSimulate: 'Смоделировать',

    autoSimulation: 'Результат моделирования',

    autoNoSideEffects: 'никаких реальных побочных эффектов',

    autoNodeLibrary: 'Библиотека узлов',

    autoNodeHint: 'Перетащите узел, чтобы переместить его; добавьте соединения под холстом.',

    autoCanvasTouch: 'Перетащите холст для панорамирования; ущипните двумя пальцами, чтобы увеличить масштаб. Перетащите узел, чтобы переместить его.',

    autoZoomIn: 'Увеличить масштаб',

    autoZoomOut: 'Уменьшить масштаб',

    autoFit: 'Вписать в экран',

    autoMore: 'Дополнительные действия',

    autoTriggerNode: 'Триггер',

    autoActionNode: 'Действие',

    autoConditionNode: 'Условие',

    autoEndNode: 'Конец',

    autoDeleteNode: 'Удалить узел',

    autoCanvas: 'Холст графика',

    autoConfig: 'Конфигурация узла',

    autoConfigHint: 'Поля относятся к выбранному узлу холста; любое изменение помечает черновик как несохраненный.',

    autoSelectNode: 'Выберите узел.',

    autoField: 'Поле',

    autoOperator: 'Оператор',

    autoValue: 'Значение',

    autoTime: 'Время запуска (ЧЧ:мм)',

    autoTimezone: 'Часовой пояс (IANA)',

    autoWeekday: 'День недели',

    autoAction: 'Действие',

    autoRecipient: 'Получатель',

    autoEventType: 'Тип события',

    autoNotifCategory: 'Категория уведомления',

    autoCaseId: 'Идентификатор дела',

    autoTaskTitle: 'Название задачи',

    autoNotes: 'Примечания',

    autoPriority: 'Приоритет',

    autoAssignee: 'Исполнитель',

    autoFrom: 'С',

    autoTo: 'По',

    autoLabel: 'Метка подключения',

    autoAddEdge: 'Добавить соединение',

    autoDiagnostics: 'Проверка и моделирование',

    autoDiagnosticsHint: 'Проверьте и смоделируйте пример события.',

    autoEventAction: 'Тестовое событие',

    autoResourceId: 'Идентификатор ресурса',

    autoRisk: 'Риск',

    autoPermissions: 'Разрешения',

    autoApprovalRequired: 'Требуется одобрение',

    autoApprovalNotRequired: 'Нет обязательного одобрения',

    autoSubmit: 'Отправить на рассмотрение',

    autoApprove: 'Утвердить',

    autoReject: 'Отклонить',

    autoPublish: 'Опубликовать',

    autoEnable: 'Включить',

    autoPause: 'Приостановить',

    autoResume: 'Возобновить',

    autoDisable: 'Отключить',

    autoRetire: 'Вывести из эксплуатации',

    autoExecute: 'Запустить вручную',

    autoExecutions: 'Выполнения',

    autoExecutionHint: 'Только выполнения этой организации.',

    autoNoExecutions: 'Выполнений пока не зафиксировано.',

    autoExecutionDetail: 'Детали выполнения',

    autoNodeRuns: 'Запуски узлов',

    autoVersion: 'Версия',

    autoVersions: 'Версии',

    autoVersionsHint: 'Опубликованная версия является неизменяемой; дальнейшие изменения создают новый черновик и требуют примечания к проверке.',

    autoPublishedPinned: 'Опубликованная версия является неизменяемой; дальнейшие изменения создают новый черновик.',

    autoReviewNote: 'Примечание к обзору',

    autoChangeNote: 'Сводка изменений',

    autoTrig_manual_start: 'Ручной запуск',

    autoTrig_case_created: 'Дело создано',

    autoTrig_case_accepted: 'Дело принято',

    autoTrig_quality_ncr_created: 'Несоответствие создано',

    autoTrig_document_uploaded: 'Документ загружен',

    autoTrig_schedule_daily: 'Ежедневное расписание',

    autoTrig_schedule_weekly: 'Еженедельное расписание',

    autoAct_notification_send: 'Отправить уведомление в приложении',

    autoAct_task_create: 'Создать производственную задачу',

    autoStPublished: 'Опубликовано',

    autoStEnabled: 'Включено',

    autoStDisabled: 'Отключено',

    autoStPaused: 'Приостановлено',

    autoStInReview: 'На рассмотрении',

    autoStRunning: 'Выполняется',

    autoStSucceeded: 'Удалось',

    autoStPending: 'В ожидании',

    autoSaveFirst: 'Сначала сохраните изменения — проверка выполняется на сохраненном черновике.',

    autoStale: 'Последнее обновление не удалось. Возможно, это представление устарело.',

    autoSideEffects: 'с реальными побочными эффектами',

    autoPublishConfirm: 'Публикация отключает активную автоматизацию и требует отдельного шага включения.',

    autoDeleteEdge: 'Удалить соединение',

    autoIssueTriggerUnknown: 'Выбранный триггер не зарегистрирован; выберите действительный триггер.',

    autoIssueGraphEmpty: 'Добавьте на график триггер и хотя бы одно действие.',

    autoIssueGraphLimit: 'В графе превышено допустимое количество узлов или соединений.',

    autoIssueNodeIdentity: 'Каждому узлу нужен уникальный идентификатор.',

    autoIssueNodeType: 'Этот тип узла не поддерживается.',

    autoIssueActionUnknown: 'Выбранное действие не зарегистрировано.',

    autoIssueActionInput: 'Для этого действия требуется значение «{0}», и в настоящее время оно пусто.',

    autoIssueFieldValue: 'Обязательное значение для этого действия пусто.',

    autoIssueNotificationEvent: 'Тип события уведомления не поддерживается.',

    autoIssueNotificationCategory: 'Категория уведомлений не поддерживается.',

    autoIssueConditionField: 'Поле данных условия не поддерживается.',

    autoIssueConditionOperator: 'Оператор условия не поддерживается.',

    autoIssueTriggerMismatch: 'Узел-триггер должен соответствовать триггеру этой версии.',

    autoIssueTriggerCount: 'Требуется ровно один узел-триггер.',

    autoIssueActionMissing: 'Требуется хотя бы одно действие.',

    autoIssueEndMissing: 'Добавьте конечный узел на график.',

    autoIssueEdgeMissing: 'Соединение ссылается на несуществующий узел.',

    autoIssueEdgeSelf: 'Узел не может соединиться сам с собой.',

    autoIssueConditionBranches: 'Для каждого условия нужны две связи: истинная и ложная.',

    autoIssueDeadEnd: 'Этот узел не имеет исходящего соединения.',

    autoIssueUnreachable: 'Этот узел недоступен для триггера.',

    autoIssueCycle: 'Граф автоматизации не может содержать циклы.',

    autoIssueSelfTrigger: 'Это действие создает событие, которое его запускает, что приведет к циклу.',

    autoIssueScheduleTime: 'Необходимо указать время расписания.',

    autoIssueScheduleTimezone: 'Укажите часовой пояс расписания.',

    autoIssueGeneric: 'Эта часть графика недействительна; проверьте настройки узла.',

  },

} as const;

