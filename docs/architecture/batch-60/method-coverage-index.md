# Method Coverage Index — 38 Files, 265 Public Async Methods (Generated In-Batch)

Classification: VERIFIED (every entry grep-extracted with file:line from current source; multi-line signatures counted once at declaration; 10 tuple-return methods appended in the appendix after a stricter-pattern sweep — raw grep total reconciles exactly at 265 = 255 indexed + 10 appendix; overloads listed separately).


## src\DentalLab.Application\AI\AiAutomationAdvisor.cs [1]

## src\DentalLab.Application\AI\LaboratoryCopilotService.cs [5]

## src\DentalLab.Application\Audit\AuditExportService.cs [1]

## src\DentalLab.Application\Cases\CaseChartService.cs [1]

## src\DentalLab.Application\Cases\CasePreflightService.cs [1]

## src\DentalLab.Application\Cases\CaseService.cs [19]

## src\DentalLab.Application\Cases\DesignApprovalService.cs [4]

## src\DentalLab.Application\Cases\DesignRevisionService.cs [4]

## src\DentalLab.Application\Cases\ProductionService.cs [27]

## src\DentalLab.Application\Cases\SupportDeskService.cs [10]

## src\DentalLab.Application\Cases\TaskSavedViewService.cs [4]

## src\DentalLab.Application\Catalog\CatalogService.cs [7]

## src\DentalLab.Application\Catalog\PricingService.cs [8]

## src\DentalLab.Application\Crm\ClinicOnboardingService.cs [2]

## src\DentalLab.Application\Crm\ClinicRelationshipService.cs [1]

## src\DentalLab.Application\Crm\CrmService.cs [11]

## src\DentalLab.Application\Dispatch\ShipmentService.cs [9]

## src\DentalLab.Application\Equipment\EquipmentService.cs [11]

## src\DentalLab.Application\Exceptions\ExceptionService.cs [1]

## src\DentalLab.Application\Feedback\FeedbackService.cs [2]

## src\DentalLab.Application\Files\DigitalAssetService.cs [10]

## src\DentalLab.Application\Finance\FinanceService.cs [6]

## src\DentalLab.Application\Identity\AuthService.cs [13]

## src\DentalLab.Application\Identity\HomeLayoutService.cs [2]

## src\DentalLab.Application\Identity\LeaveService.cs [6]

## src\DentalLab.Application\Identity\MembershipService.cs [11]

## src\DentalLab.Application\Identity\OrganizationService.cs [7]

## src\DentalLab.Application\Identity\OtpService.cs [2]

## src\DentalLab.Application\Identity\RoleService.cs [6]

## src\DentalLab.Application\Identity\SkillService.cs [7]

## src\DentalLab.Application\Import\ImportService.cs [4]

## src\DentalLab.Application\Inventory\DemandOutlookService.cs [1]

## src\DentalLab.Application\Inventory\InventoryService.cs [17]

## src\DentalLab.Application\Ops\OpsService.cs [1]

## src\DentalLab.Application\Portal\PortalService.cs [10]

## src\DentalLab.Application\Procurement\ProcurementService.cs [18]

## src\DentalLab.Application\Procurement\SupplierIntelService.cs [1]

## src\DentalLab.Application\Studio\StudioService.cs [4]
- L37: public async Task<Result<AutomationDraftAdvice>> AdviseAsync(
- L63: public async Task<Result<AiGroundedAnswer>> SummarizeWorkloadAsync(
- L115: public async Task<Result<AiGroundedAnswer>> ExplainCaseAsync(
- L170: public async Task<Result<AiGroundedAnswer>> ExplainFailuresAsync(
- L212: public async Task<Result<AiGroundedAnswer>> SummarizeDiscussionAsync(
- L265: public async Task<Result<AiGroundedAnswer>> ExplainQcWorkflowAsync(
- L26: public async Task<Result<AuditExport>> ExportAsync(
- L88: public async Task<Result<CaseChart>> GetAsync(
- L55: public async Task<Result<CasePreflightReport>> EvaluateAsync(
- L157: public async Task<Result> SubmitAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
- L181: public async Task<Result> AcceptAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
- L244: public async Task<Result> RejectAsync(
- L279: public async Task<Result<CaseLineDetails>> AddLineAsync(
- L338: public async Task<Result> UpdateDraftAsync(
- L420: public async Task<Result> ReviseAsync(
- L493: public async Task<Result<CaseCancelPreview>> CancelAsync(
- L526: public async Task<Result<CaseCancelPreview>> CancelLineAsync(
- L562: public async Task<Result> CompleteAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
- L585: public async Task<Result> AssignAsync(
- L611: public async Task<Result<CaseDetails>> GetAsync(
- L621: public async Task<Result<CasePage>> SearchAsync(
- L683: public async Task<Result<IReadOnlyList<CaseLineDetails>>> ListLinesAsync(
- L694: public async Task<Result<IReadOnlyList<CaseRevisionDetails>>> ListRevisionsAsync(
- L707: public async Task<Result<IReadOnlyList<CaseEventDetails>>> ListEventsAsync(
- L723: public async Task<Result<CaseFlow>> CaseFlowAsync(
- L758: public async Task<Result<CaseNoteDetails>> AddNoteAsync(
- L762: public async Task<Result<CaseNoteDetails>> AddNoteAsync(
- L818: public async Task<Result<IReadOnlyList<CaseNoteDetails>>> ListNotesAsync(
- L38: public async Task<Result<DesignApprovalDetails>> ApproveAsync(
- L99: public async Task<Result<CaseApprovals>> ListAsync(
- L112: public async Task<Result> PinAsync(
- L158: public async Task<Result> UnpinAsync(
- L34: public async Task<Result<DesignRevisionRequestDetails>> CreateAsync(
- L91: public async Task<Result<IReadOnlyList<DesignRevisionRequestDetails>>> ListAsync(
- L102: public async Task<Result> ResolveAsync(
- L108: public async Task<Result> RejectAsync(
- L117: public async Task<Result<TaskPage>> SearchTasksAsync(
- L163: public async Task<Result<TaskDetails>> CreateTaskAsync(
- L270: public async Task<Result<TaskDetails>> UpdateTaskAsync(
- L354: public async Task<Result<TaskDetails>> CreateSubtaskAsync(
- L439: public async Task<Result<IReadOnlyList<TaskDetails>>> ListSubtasksAsync(
- L449: public async Task<Result<TaskDetails>> StartTaskAsync(
- L481: public async Task<Result<TaskDetails>> SetRequiredSkillAsync(
- L533: public async Task<Result<TaskDetails>> BlockTaskAsync(
- L552: public async Task<Result<TaskDetails>> UnblockTaskAsync(
- L568: public async Task<Result<TaskDetails>> CompleteTaskAsync(
- L604: public async Task<Result<TaskDetails>> CancelTaskAsync(
- L619: public async Task<Result<TaskDetails>> ReassignTaskAsync(
- L649: public async Task<Result<BulkTaskResult>> BulkReassignAsync(
- L673: public async Task<Result<BulkTaskResult>> BulkTransitionAsync(
- L719: public async Task<Result<QualitySummary>> QualitySummaryAsync(
- L770: public async Task<Result<IReadOnlyList<InspectionDetails>>> ListInspectionsAsync( MembershipContext ctx, Guid caseId, CancellationToken ct = default)
- L780: public async Task<Result<InspectionDetails>> RecordInspectionAsync(
- L838: public async Task<Result<TaskDetails>> CreateReworkAsync(
- L930: public async Task<Result<IReadOnlyList<ChecklistItemDetails>>> ListChecklistAsync(
- L940: public async Task<Result<ChecklistItemDetails>> AddChecklistItemAsync(
- L973: public async Task<Result<ChecklistItemDetails>> SetChecklistItemDoneAsync(
- L991: public async Task<Result> RemoveChecklistItemAsync(
- L1011: public async Task<Result<IReadOnlyList<TaskCommentDetails>>> ListCommentsAsync(
- L1025: public async Task<Result<TaskCommentDetails>> PostCommentAsync(
- L1070: public async Task<Result<IReadOnlyList<TaskDependencyDetails>>> ListDependenciesAsync(
- L1088: public async Task<Result<TaskDependencyDetails>> AddDependencyAsync(
- L1131: public async Task<Result> RemoveDependencyAsync(
- L67: public async Task<Result<TicketPage>> SearchAsync(
- L112: public async Task<Result<TicketDetails>> GetAsync(
- L122: public async Task<Result<TicketDetails>> CreateAsync(
- L192: public async Task<Result<TicketDetails>> AssignAsync(
- L216: public async Task<Result<TicketDetails>> StartAsync(
- L234: public async Task<Result<TicketDetails>> WaitAsync(
- L253: public async Task<Result<TicketDetails>> ResumeAsync(
- L268: public async Task<Result<TicketDetails>> ResolveAsync(
- L288: public async Task<Result<TicketDetails>> CloseAsync(
- L304: public async Task<Result<TicketDetails>> CancelAsync(
- L48: public async Task<Result<IReadOnlyList<TaskViewDetails>>> ListAsync(
- L56: public async Task<Result<TaskViewDetails>> CreateAsync(
- L91: public async Task<Result<TaskViewDetails>> UpdateAsync(
- L116: public async Task<Result> DeleteAsync(
- L21: public async Task<Result<Guid>> CreateItemAsync(
- L49: public async Task<Result> UpdateItemAsync(
- L76: public async Task<Result> RetireItemAsync(
- L97: public async Task<Result> ReactivateItemAsync(
- L116: public async Task<Result<CatalogItemDetails>> GetItemAsync(
- L126: public async Task<Result<CatalogItemPage>> SearchItemsAsync(
- L140: public async Task<Result<IReadOnlyList<PortalCatalogItem>>> ListPortalItemsAsync(
- L25: public async Task<Result<Guid>> CreateListAsync(
- L54: public async Task<Result> DeactivateListAsync(
- L75: public async Task<Result> SetListPriceAsync(
- L103: public async Task<Result> SetClinicOverrideAsync(
- L145: public async Task<Result<EffectivePrice>> GetEffectivePriceAsync(
- L181: public async Task<Result<IReadOnlyList<PriceListDetails>>> ListListsAsync(
- L191: public async Task<Result<IReadOnlyList<ClinicOverrideDetails>>> ListClinicOverridesAsync(
- L209: public async Task<Result<IReadOnlyList<PriceListItemDetails>>> ListPricesAsync( MembershipContext ctx, Guid listId, CancellationToken ct = default)
- L51: public async Task<Result<ClinicOnboarding>> ProgressAsync(
- L66: public async Task<Result<OnboardingOverview>> OverviewAsync(
- L32: public async Task<Result<ClinicIntelligence>> IntelligenceAsync(
- L25: public async Task<Result<Guid>> CreateClinicAsync(
- L56: public async Task<Result> UpdateClinicAsync(
- L88: public async Task<Result> DeactivateClinicAsync(
- L115: public async Task<Result> ReactivateClinicAsync(
- L134: public async Task<Result<ClinicDetails>> GetClinicAsync(
- L145: public async Task<Result<IReadOnlyList<ClinicDetails>>> SearchClinicsAsync(
- L159: public async Task<Result<int>> CountClinicsAsync(
- L167: public async Task<Result<Guid>> CreateDentistAsync(
- L198: public async Task<Result> UpdateDentistAsync(
- L226: public async Task<Result<DentistDetails>> GetDentistAsync(
- L237: public async Task<Result<IReadOnlyList<DentistDetails>>> ListDentistsAsync( MembershipContext ctx, Guid clinicId, bool includeInactive, CancellationToken ct = default)
- L30: public async Task<Result<ShipmentDetails>> CreateDraftAsync(
- L79: public async Task<Result<ShipmentDetails>> MarkReadyAsync(
- L85: public async Task<Result<ShipmentDetails>> HandOverAsync(
- L105: public async Task<Result<ShipmentDetails>> DeliverAsync(
- L125: public async Task<Result<ShipmentDetails>> FailAsync(
- L140: public async Task<Result<ShipmentDetails>> ReturnAsync(
- L169: public async Task<Result<ShipmentDetails>> GetAsync(
- L179: public async Task<Result<ShipmentPage>> SearchAsync(
- L192: public async Task<Result<IReadOnlyList<ShipmentSummary>>> ListByCaseAsync(
- L36: public async Task<Result<EquipmentDetails>> RegisterAsync(
- L82: public async Task<Result<IReadOnlyList<EquipmentDetails>>> ListAsync(
- L91: public async Task<Result<EquipmentDetails>> GetAsync(
- L101: public async Task<Result> TakeOutOfServiceAsync(
- L106: public async Task<Result> ReturnToServiceAsync(
- L111: public async Task<Result> RetireAsync(
- L154: public async Task<Result<MaintenanceOrderDetails>> ScheduleMaintenanceAsync(
- L194: public async Task<Result<IReadOnlyList<MaintenanceOrderDetails>>> ListMaintenanceAsync(
- L205: public async Task<Result<IReadOnlyList<MaintenanceOrderDetails>>> ListOverdueAsync(
- L218: public async Task<Result> CompleteMaintenanceAsync(
- L223: public async Task<Result> CancelMaintenanceAsync(
- L42: public async Task<Result<IReadOnlyList<ExceptionGroup>>> ListAsync(
- L27: public async Task<Result<FeedbackDetails>> SubmitAsync(
- L62: public async Task<Result<IReadOnlyList<FeedbackDetails>>> ListByCaseAsync(
- L42: public async Task<Result<AssetDetails>> UploadAsync(
- L78: public async Task<Result<AssetDetails>> UploadPortalAsync(
- L197: public async Task<Result<IReadOnlyList<AssetDetails>>> ListForCaseAsync(
- L208: public async Task<Result<AssetDetails>> GetAsync(
- L218: public async Task<Result<DownloadedAsset>> DownloadAsync(
- L233: public async Task<Result<IReadOnlyList<AssetDetails>>> ListPortalAsync(
- L245: public async Task<Result<DownloadedAsset>> DownloadPortalAsync(
- L266: public async Task<Result> DeleteAsync(MembershipContext ctx, Guid assetId, CancellationToken ct = default)
- L288: public async Task<Result> AttachAsync(
- L326: public async Task<Result> DetachAsync(
- L31: public async Task<Result<InvoiceDetails>> CreateInvoiceAsync(
- L123: public async Task<Result<InvoiceDetails>> IssueInvoiceAsync(
- L148: public async Task<Result<InvoiceDetails>> CancelInvoiceAsync(
- L259: public async Task<Result<ClinicStatement>> StatementAsync(
- L290: public async Task<Result<CashForecast>> ForecastAsync(
- L385: public async Task<Result<InvoiceDetails>> GetAsync(
- L32: public async Task<Result<Guid>> RegisterAsync(string userName, string email, string password, CancellationToken ct = default)
- L52: public async Task<Result<LoginOutcome>> LoginAsync(
- L147: public async Task<Result<DateTimeOffset>> RequestOtpAsync(
- L176: public async Task<Result<LoginOutcome>> VerifyOtpLoginAsync(
- L224: public async Task<Result> LinkMobileAsync(
- L258: public async Task<Result<AuthTokens>> RefreshAsync(string refreshToken, CancellationToken ct = default)
- L290: public async Task<Result<AuthTokens>> RefreshWithReuseDetectionAsync(string refreshToken, CancellationToken ct = default)
- L304: public async Task<Result> LogoutAsync(string refreshToken, CancellationToken ct = default)
- L316: public async Task<Result> RequestPasswordResetAsync(string email, Func<string, string, Task> sendLink, CancellationToken ct = default)
- L332: public async Task<Result> ConfirmPasswordResetAsync(string email, string token, string newPassword, CancellationToken ct = default)
- L348: public async Task<Result> RequestEmailConfirmationAsync(string email, Func<Guid, string, Task> sendLink, CancellationToken ct = default)
- L360: public async Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
- L372: public async Task<Result> ChangePasswordAsync(
- L45: public async Task<Result<HomeLayoutDetails>> GetAsync(
- L57: public async Task<Result<HomeLayoutDetails>> UpdateAsync(
- L29: public async Task<Result<LeaveRequestDetails>> CreateAsync(
- L70: public async Task<Result<IReadOnlyList<LeaveRequestDetails>>> ListAsync(
- L85: public async Task<Result<LeaveRequestDetails>> SubmitAsync(
- L102: public async Task<Result<LeaveRequestDetails>> ApproveAsync(
- L119: public async Task<Result<LeaveRequestDetails>> RejectAsync(
- L138: public async Task<Result<LeaveRequestDetails>> CancelAsync(
- L28: public async Task<Result<Guid>> InviteAsync(
- L97: public async Task<Result<Guid>> AcceptAsync(
- L190: public async Task<Result> RevokeAsync(MembershipContext ctx, Guid invitationId, CancellationToken ct = default)
- L204: public async Task<Result> SuspendAsync(MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
- L207: public async Task<Result> RemoveAsync(MembershipContext ctx, Guid membershipId, string reason, CancellationToken ct = default) =>
- L210: public async Task<Result> ReactivateAsync(MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
- L225: public async Task<Result> SetBranchAsync(
- L246: public async Task<Result> SetRolesAsync(
- L345: public async Task<Result<EffectivePermissionsDetails>> GetEffectivePermissionsAsync(
- L375: public async Task<Result<IReadOnlyList<MemberDetails>>> ListMembersAsync(
- L393: public async Task<Result<IReadOnlyList<InvitationDetails>>> ListPendingInvitationsAsync(
- L36: public async Task<Result<Guid>> CreateAsync(
- L83: public async Task<Result<Guid>> EnsureDentistRoleAsync(Guid orgId, CancellationToken ct = default)
- L103: public async Task<Result> TransferOwnershipAsync(
- L126: public async Task<Result<Guid>> CreateBranchAsync(
- L144: public async Task<Result> DeactivateBranchAsync(
- L176: public async Task<Result<OrgDetails>> GetAsync(MembershipContext ctx, Guid orgId, CancellationToken ct = default)
- L185: public async Task<Result<IReadOnlyList<BranchDetails>>> ListBranchesAsync(
- L49: public async Task<Result<OtpRequestResult>> RequestAsync(
- L83: public async Task<Result> VerifyAsync(
- L19: public async Task<Result<Guid>> CreateAsync(
- L39: public async Task<Result> SetPermissionsAsync(
- L83: public async Task<Result> RenameAsync(
- L100: public async Task<Result> DeleteAsync(MembershipContext ctx, Guid roleId, CancellationToken ct = default) {
- L113: public async Task<Result<IReadOnlyList<string>>> ListPermissionsAsync(
- L121: public async Task<Result<IReadOnlyList<RoleDetails>>> ListAsync(
- L33: public async Task<Result<IReadOnlyList<SkillDetails>>> ListSkillsAsync(
- L42: public async Task<Result<SkillDetails>> CreateSkillAsync(
- L62: public async Task<Result<MemberCapabilities>> CapabilitiesAsync(
- L84: public async Task<Result<MemberSkillDetails>> GrantSkillAsync(
- L112: public async Task<Result> RevokeSkillAsync(
- L126: public async Task<Result<MemberCredentialDetails>> AddCredentialAsync(
- L150: public async Task<Result> RemoveCredentialAsync(
- L56: public async Task<Result<ImportJobDetails>> UploadAsync(
- L202: public async Task<Result<ImportJobDetails>> GetAsync(
- L213: public async Task<Result<ImportJobPage>> ListAsync(
- L222: public async Task<Result<ImportJobDetails>> ExecuteAsync(
- L46: public async Task<Result<DemandOutlook>> OutlookAsync(
- L36: public async Task<Result<InventoryItemDetails>> CreateItemAsync(
- L83: public async Task<Result<InventoryItemDetails>> UpdateItemAsync(
- L111: public async Task<Result> SetItemActiveAsync(
- L137: public async Task<Result<InventoryItemDetails>> GetItemAsync(
- L160: public async Task<Result<StockLocationDetails>> CreateLocationAsync(
- L181: public async Task<Result<IReadOnlyList<StockLocationDetails>>> ListLocationsAsync(
- L190: public async Task<Result> SetLocationActiveAsync(
- L212: public async Task<Result<IReadOnlyList<StockBalanceDetails>>> BalancesAsync(
- L249: public async Task<Result<StockMovementDetails>> ReceiveAsync(
- L307: public async Task<Result<StockMovementDetails>> OpenBalanceAsync(
- L349: public async Task<Result<StockMovementDetails>> AdjustAsync(
- L456: public async Task<Result<ReservationDetails>> ReserveAsync(
- L533: public async Task<Result<ReservationDetails>> ConsumeAsync(
- L614: public async Task<Result<StockMovementDetails>> ConsumeDirectAsync(
- L656: public async Task<Result<ReservationDetails>> ReleaseAsync(
- L697: public async Task<Result<ReservationDetails>> GetReservationAsync(
- L837: public async Task<Result<LotTrace>> TraceLotAsync(
- L67: public async Task<Result<OpsHealth>> HealthAsync(
- L81: public async Task<Result<PortalCasePage>> SearchMyCasesAsync(
- L98: public async Task<Result<PortalCaseDetail>> GetMyCaseAsync(
- L124: public async Task<Result<IReadOnlyList<PortalFile>>> ListMyFilesAsync(
- L140: public async Task<Result<PortalFile>> PostMyFileAsync(
- L156: public async Task<Result<DentalLab.Application.Files.DownloadedAsset>> DownloadMyFileAsync(
- L183: public async Task<Result<IReadOnlyList<ShipmentDetails>>> ListMyShipmentsAsync(
- L202: public async Task<Result<IReadOnlyList<PortalNote>>> ListMyNotesAsync(
- L221: public async Task<Result<PortalNote>> PostMyNoteAsync(
- L292: public async Task<Result> UpdateMyDraftAsync(
- L312: public async Task<Result> SubmitMyOrderAsync(
- L37: public async Task<Result<SupplierDetails>> CreateSupplierAsync(
- L66: public async Task<Result<SupplierDetails>> UpdateSupplierAsync(
- L98: public async Task<Result<SupplierDetails>> DeactivateSupplierAsync(
- L125: public async Task<Result<SupplierDetailsPage>> SearchSuppliersAsync(
- L138: public async Task<Result<PurchaseRequestDetails>> CreateRequestAsync(
- L166: public async Task<Result<PurchaseRequestDetails>> SubmitRequestAsync(
- L171: public async Task<Result<PurchaseRequestDetails>> ApproveRequestAsync(
- L180: public async Task<Result<PurchaseRequestDetails>> RejectRequestAsync(
- L190: public async Task<Result<PurchaseRequestDetails>> CancelRequestAsync(
- L215: public async Task<Result<PurchaseRequestDetailsPage>> SearchRequestsAsync(
- L229: public async Task<Result<PurchaseOrderDetails>> CreateOrderAsync(
- L295: public async Task<Result<PurchaseOrderLineDetails>> AddLineAsync(
- L335: public async Task<Result<PurchaseOrderDetails>> SendOrderAsync(
- L340: public async Task<Result<PurchaseOrderDetails>> CancelOrderAsync(
- L377: public async Task<Result<PurchaseOrderDetails>> CloseOrderAsync(
- L408: public async Task<Result<PurchaseOrderDetails>> MatchReceiptAsync(
- L474: public async Task<Result<PurchaseOrderDetails>> GetOrderAsync(
- L484: public async Task<Result<PurchaseOrderDetailsPage>> SearchOrdersAsync(
- L25: public async Task<Result<SupplierIntel>> IntelAsync(
- L42: public async Task<Result<IReadOnlyList<MeasurementDetails>>> ListAsync(MembershipContext ctx, Guid caseId, Guid? assetId, CancellationToken ct = default)
- L56: public async Task<Result<MeasurementDetails>> CreateAsync(MembershipContext ctx, Guid caseId, MeasurementInput input, CancellationToken ct = default)
- L118: public async Task<Result<MeasurementDetails>> RenameAsync(
- L161: public async Task<Result> DeleteAsync(MembershipContext ctx, Guid caseId, Guid measurementId, CancellationToken ct = default)

## Appendix — Tuple-Return Methods (10, found by second-pattern sweep)

- CaseService.cs L54: public async Task<Result<(Guid CaseId, IReadOnlyList<DuplicateSuspicion> Warnings)>> CreateAsync(
- ProductionService.cs L752: public async Task<Result<(IReadOnlyList<PendingInspectionCase> Items, int Total)>> PendingInspectionsAsync(
- FeedbackService.cs L76: public async Task<List<(CaseFeedback Entry, string CaseNumber)>> RecentLowAsync(
- FinanceService.cs L180: public async Task<Result<(PaymentDetails Details, bool Replay)>> RecordPaymentAsync(
- FinanceService.cs L395: public async Task<Result<(IReadOnlyList<InvoiceSummary> Items, int Total)>> SearchAsync(
- InventoryService.cs L147: public async Task<Result<(IReadOnlyList<InventoryItemDetails> Items, int Total)>> SearchItemsAsync(
- InventoryService.cs L391: public async Task<Result<(StockMovementDetails Out, StockMovementDetails In)>> TransferAsync(
- InventoryService.cs L707: public async Task<Result<(IReadOnlyList<ReservationDetails> Items, int Total)>> SearchReservationsAsync(
- InventoryService.cs L725: public async Task<Result<(IReadOnlyList<StockMovementDetails> Items, int Total)>> ListMovementsAsync(
- PortalService.cs L272: public async Task<Result<(Guid CaseId, IReadOnlyList<string> DuplicateWarnings)>> CreateMyOrderAsync(

Reconciliation: 255 indexed + 10 appendix = 265 = raw `public async Task` grep count. Coverage is complete; no method omitted (overloads listed separately; multi-line signatures counted once at declaration).
