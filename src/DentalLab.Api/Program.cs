// M03 foundation + M04 identity host: config validation (fail-fast, no secrets in messages),
// structured logging, tracing/metrics, JWT auth + membership scope + permission policies,
// versioned API surface (/api/v1), health gates, problem+json errors.

using System.Text;
using DentalLab.Api.Authorization;
using DentalLab.Api.Cases;
using DentalLab.Api.Configuration;
using DentalLab.Api.Crm;
using DentalLab.Api.Dispatch;
using DentalLab.Api.Equipment;
using DentalLab.Api.Enterprise;
using DentalLab.Api.Integration;
using DentalLab.Api.Knowledge;
using DentalLab.Api.KnowledgeAssistant;
using DentalLab.Api.Quality;
using DentalLab.Api.Feedback;
using DentalLab.Api.Finance;
using DentalLab.Api.Procurement;
using DentalLab.Api.Inventory;
using DentalLab.Api.Endpoints;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Licensing;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Persistence;
using DentalLab.Infrastructure;
using DentalLab.Infrastructure.Audit;
using DentalLab.Infrastructure.Files;
using DentalLab.Infrastructure.Health;
using DentalLab.Infrastructure.Identity;
using DentalLab.Infrastructure.Identity.Senders;
using DentalLab.Infrastructure.Processing;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Track D (single-lab Windows service): strictly opt-in via Hosting:WindowsService.
// Default (dev, tests, hosted) is untouched — console lifetime, current content root.
if (builder.Configuration.GetValue("Hosting:WindowsService", false))
{
    builder.Services.AddWindowsService(o => o.ServiceName = "DentalLabOs");
}

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger();
builder.Host.UseSerilog();

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation().AddSource("DentalLab");
        if (builder.Environment.IsDevelopment()) tracing.AddConsoleExporter();
    })
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation().AddMeter("DentalLab");
        if (builder.Environment.IsDevelopment()) metrics.AddConsoleExporter();
    });

builder.Services.AddOptions<HealthOptions>()
    .Bind(builder.Configuration.GetSection(HealthOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// W1-2 (transport security): HTTPS redirect, HSTS, forwarded-header trust, CORS and
// CSP. The section is validated at startup and read once here so the Kestrel body
// cap, the CSP header and the request timeout can never diverge from the bound
// values (a reload of options alone must not silently change transport limits).
var transportSecurity = TransportSecurityConfiguration.Load(builder.Configuration);
builder.Services.AddTransportSecurity(builder.Configuration, builder.Environment);

// Hosted/installer deployments serve the built SPA shell from this host. Its inline
// scripts (pre-paint theme bootstrap) are hashed once, here, for CSP — no file I/O
// per request. Vite dev serves the shell itself, so this stays empty in dev.
string? frontendRoot = null;
var frontendPath = builder.Configuration.GetValue<string?>("Frontend:Path");
if (!string.IsNullOrWhiteSpace(frontendPath))
{
    var candidate = Path.GetFullPath(frontendPath, AppContext.BaseDirectory);
    if (Directory.Exists(candidate)) frontendRoot = candidate;
}

var inlineScriptHashes = ContentSecurityPolicy.InlineScriptHashes(frontendRoot);
var contentSecurityPolicy = ContentSecurityPolicy.Build(transportSecurity, inlineScriptHashes);
builder.Services.AddSingleton(new SecurityHeadersPolicy(contentSecurityPolicy));

builder.Services.AddDentalLabInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddTransient<AuditLogHandler>();
// Antiforgery for cookie-authenticated mutations (refresh/logout): the token pair
// is minted by GET /auth/csrf and validated per request. No global filter — each
// cookie endpoint opts in explicitly so a missing call is a compile-time omission.
builder.Services.AddAntiforgery();

// JWT bearer: signing key from configuration ONLY (env/user-secrets); ValidateOnStart fails
// fast on missing/short keys. No key is ever baked into code or committed config.
var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)    .AddJwtBearer(jwt =>
    {
        var key = jwtSection.GetValue<string>(nameof(JwtOptions.SigningKey)) ?? string.Empty;
        // Fail closed: JwtOptions validation already rejects short/missing keys at
        // startup, so this branch is unreachable in a correctly started host. A
        // silent all-zero fallback key must never exist (it would validate every
        // token against a publicly known secret), so throw instead of defaulting.
        if (key.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters (set via environment, never committed).");
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection.GetValue<string>(nameof(JwtOptions.Issuer)),
            ValidAudience = jwtSection.GetValue<string>(nameof(JwtOptions.Audience)),
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthResultHandler>();
builder.Services.AddAuthorization();
// Licensing: 5-second effective-mode cache shared by the write guard and the banner.
builder.Services.AddSingleton<LicenseGuard>();
// Delivery capability: one cached answer used by the public capability endpoint.
builder.Services.AddSingleton<DentalLab.Api.Endpoints.DeliveryCapabilityCache>();

// First real FluentValidation use: explicit per-DTO registration (no scanning magic).
builder.Services.AddTransient<IValidator<RegisterRequest>, RegisterRequestValidator>();
builder.Services.AddTransient<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddTransient<IValidator<PasswordResetRequest>, PasswordResetRequestValidator>();
builder.Services.AddTransient<IValidator<PasswordResetConfirm>, PasswordResetConfirmValidator>();
builder.Services.AddTransient<IValidator<EmailConfirmRequest>, EmailConfirmRequestValidator>();
builder.Services.AddTransient<IValidator<EmailConfirm>, EmailConfirmValidator>();
builder.Services.AddTransient<IValidator<OtpRequestRequest>, OtpRequestRequestValidator>();
builder.Services.AddTransient<IValidator<OtpVerifyRequest>, OtpVerifyRequestValidator>();
builder.Services.AddTransient<IValidator<OtpLinkRequest>, OtpLinkRequestValidator>();
builder.Services.AddTransient<IValidator<EmailOtpRequestRequest>, EmailOtpRequestRequestValidator>();
builder.Services.AddTransient<IValidator<EmailOtpVerifyRequest>, EmailOtpVerifyRequestValidator>();
builder.Services.AddTransient<IValidator<EmailChangeRequestRequest>, EmailChangeRequestRequestValidator>();
builder.Services.AddTransient<IValidator<EmailChangeVerifyRequest>, EmailChangeVerifyRequestValidator>();
builder.Services.AddTransient<IValidator<ChangePasswordRequest>, ChangePasswordValidator>();
builder.Services.AddTransient<IValidator<CreateOrganizationRequest>, CreateOrganizationValidator>();
builder.Services.AddTransient<IValidator<CreateBranchRequest>, CreateBranchValidator>();
builder.Services.AddTransient<IValidator<UpdateBranchRequest>, UpdateBranchValidator>();
builder.Services.AddTransient<IValidator<TransferOwnershipRequest>, TransferOwnershipValidator>();
builder.Services.AddTransient<IValidator<InviteRequest>, InviteValidator>();
builder.Services.AddTransient<IValidator<AcceptInviteRequest>, AcceptInviteValidator>();
builder.Services.AddTransient<IValidator<SuspendRequest>, SuspendValidator>();
builder.Services.AddTransient<IValidator<SetRolesRequest>, SetRolesValidator>();
builder.Services.AddTransient<IValidator<RoleUpsertRequest>, RoleUpsertValidator>();
builder.Services.AddTransient<IValidator<SetPermissionsRequest>, SetPermissionsValidator>();
builder.Services.AddTransient<IValidator<AuditQuery>, AuditQueryValidator>();
builder.Services.AddTransient<IValidator<CreateClinicRequest>, CreateClinicValidator>();
builder.Services.AddTransient<IValidator<UpdateClinicRequest>, UpdateClinicValidator>();
builder.Services.AddTransient<IValidator<DeactivateRequest>, ClinicDeactivateValidator>();
builder.Services.AddTransient<IValidator<CreateDentistRequest>, CreateDentistValidator>();
builder.Services.AddTransient<IValidator<UpdateDentistRequest>, UpdateDentistValidator>();
builder.Services.AddTransient<IValidator<ClinicQuery>, ClinicQueryValidator>();
builder.Services.AddTransient<IValidator<CreateCatalogItemRequest>, CreateCatalogItemValidator>();
builder.Services.AddTransient<IValidator<UpdateCatalogItemRequest>, UpdateCatalogItemValidator>();
builder.Services.AddTransient<IValidator<CatalogQuery>, CatalogQueryValidator>();
builder.Services.AddTransient<IValidator<CreatePriceListRequest>, CreatePriceListValidator>();
builder.Services.AddTransient<IValidator<SetListPriceRequest>, SetListPriceValidator>();
builder.Services.AddTransient<IValidator<SetClinicOverrideRequest>, SetClinicOverrideValidator>();
builder.Services.AddTransient<IValidator<CreateCaseRequest>, CreateCaseRequestValidator>();
builder.Services.AddTransient<IValidator<ReviseCaseRequest>, ReviseCaseRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateDraftRequest>, UpdateDraftRequestValidator>();
builder.Services.AddTransient<IValidator<CaseActionRequest>, CaseActionRequestValidator>();
builder.Services.AddTransient<IValidator<CaseNoteRequest>, CaseNoteRequestValidator>();
builder.Services.AddTransient<IValidator<ApproveDesignRequest>, ApproveDesignRequestValidator>();
builder.Services.AddTransient<IValidator<PinDesignRequest>, PinDesignRequestValidator>();
builder.Services.AddTransient<IValidator<CreateRevisionRequest>, CreateRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<ResolveRevisionRequest>, ResolveRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<AssignCaseRequest>, AssignCaseRequestValidator>();
builder.Services.AddTransient<IValidator<CreateTaskRequest>, CreateTaskRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateTaskRequest>, UpdateTaskRequestValidator>();
builder.Services.AddTransient<IValidator<AddTaskDependencyRequest>, AddTaskDependencyRequestValidator>();
builder.Services.AddTransient<IValidator<TaskReasonRequest>, TaskReasonRequestValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Cases.TaskCommentRequest>, DentalLab.Api.Cases.TaskCommentRequestValidator>();
builder.Services.AddTransient<IValidator<CreateTicketRequest>, CreateTicketRequestValidator>();
builder.Services.AddTransient<IValidator<TicketResolutionRequest>, TicketResolutionRequestValidator>();
builder.Services.AddTransient<IValidator<TicketQuery>, TicketQueryValidator>();
builder.Services.AddTransient<IValidator<RecordInspectionRequest>, RecordInspectionRequestValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Cases.CreateOperationRequest>, DentalLab.Api.Cases.CreateOperationRequestValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Cases.OperateRequest>, DentalLab.Api.Cases.OperateRequestValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Cases.CompleteOperationRequest>, DentalLab.Api.Cases.CompleteOperationRequestValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Cases.CreateObservationRequest>, DentalLab.Api.Cases.CreateObservationRequestValidator>();
builder.Services.AddTransient<IValidator<CaseQuery>, CaseQueryValidator>();
builder.Services.AddTransient<IValidator<CreateInvoiceRequest>, CreateInvoiceRequestValidator>();
builder.Services.AddTransient<IValidator<InvoiceCancelRequest>, InvoiceCancelRequestValidator>();
builder.Services.AddTransient<IValidator<RecordPaymentRequest>, RecordPaymentRequestValidator>();
builder.Services.AddTransient<IValidator<InvoiceQuery>, InvoiceQueryValidator>();
builder.Services.AddTransient<IValidator<ForecastQuery>, ForecastQueryValidator>();
builder.Services.AddTransient<IValidator<CreateItemRequest>, CreateItemRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateItemRequest>, UpdateItemRequestValidator>();
builder.Services.AddTransient<IValidator<CreateLocationRequest>, CreateLocationRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateLocationRequest>, UpdateLocationRequestValidator>();
builder.Services.AddTransient<IValidator<ReceiveRequest>, ReceiveRequestValidator>();
builder.Services.AddTransient<IValidator<OpeningRequest>, OpeningRequestValidator>();
builder.Services.AddTransient<IValidator<AdjustRequest>, AdjustRequestValidator>();
builder.Services.AddTransient<IValidator<TransferRequest>, TransferRequestValidator>();
builder.Services.AddTransient<IValidator<ReserveRequest>, ReserveRequestValidator>();
builder.Services.AddTransient<IValidator<ConsumeRequest>, ConsumeRequestValidator>();
builder.Services.AddTransient<IValidator<WasteRequest>, WasteRequestValidator>();
builder.Services.AddTransient<IValidator<DirectConsumeRequest>, DirectConsumeRequestValidator>();
builder.Services.AddTransient<IValidator<ReleaseRequest>, ReleaseRequestValidator>();
builder.Services.AddTransient<IValidator<RegisterEquipmentRequest>, RegisterEquipmentRequestValidator>();
builder.Services.AddTransient<IValidator<EquipmentStatusRequest>, EquipmentStatusRequestValidator>();
builder.Services.AddTransient<IValidator<ScheduleMaintenanceRequest>, ScheduleMaintenanceRequestValidator>();
builder.Services.AddTransient<IValidator<CloseMaintenanceRequest>, CloseMaintenanceRequestValidator>();
builder.Services.AddTransient<IValidator<LinkEquipmentAssetRequest>, LinkEquipmentAssetRequestValidator>();
builder.Services.AddTransient<IValidator<RecordCalibrationRequest>, RecordCalibrationRequestValidator>();
builder.Services.AddTransient<IValidator<CreateManufacturerRequest>, CreateManufacturerRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateManufacturerRequest>, UpdateManufacturerRequestValidator>();
builder.Services.AddTransient<IValidator<CreateKnowledgeProductRequest>, CreateKnowledgeProductRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateKnowledgeProductRequest>, UpdateKnowledgeProductRequestValidator>();
builder.Services.AddTransient<IValidator<KnowledgeQueryRequest>, KnowledgeQueryRequestValidator>();
builder.Services.AddTransient<IValidator<KnowledgeCompareRequestDto>, KnowledgeCompareRequestDtoValidator>();
builder.Services.AddTransient<IValidator<KnowledgeFeedbackRequestDto>, KnowledgeFeedbackRequestDtoValidator>();
builder.Services.AddTransient<IValidator<CreateTechDocRequest>, CreateTechDocRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateTechDocRequest>, UpdateTechDocRequestValidator>();
builder.Services.AddTransient<IValidator<AddTechDocRevisionRequest>, AddTechDocRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<SubmitTechDocRequest>, SubmitTechDocRequestValidator>();
builder.Services.AddTransient<IValidator<VerifyRevisionRequest>, VerifyRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<SupersedeTechDocRequest>, SupersedeTechDocRequestValidator>();
builder.Services.AddTransient<IValidator<SetTechDocStepsRequest>, SetTechDocStepsRequestValidator>();
builder.Services.AddTransient<IValidator<AddTechDocLinkRequest>, AddTechDocLinkRequestValidator>();
builder.Services.AddTransient<IValidator<RegisterConnectorRequest>, RegisterConnectorRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateConnectorRequest>, UpdateConnectorRequestValidator>();
builder.Services.AddTransient<IValidator<SetConnectorStatusRequest>, SetConnectorStatusRequestValidator>();
builder.Services.AddTransient<IValidator<SubmitJobRequest>, SubmitJobRequestValidator>();
builder.Services.AddTransient<IValidator<CreateExportPackageRequest>, CreateExportPackageRequestValidator>();
builder.Services.AddTransient<IValidator<ValidateImportRequest>, ValidateImportRequestValidator>();
builder.Services.AddTransient<IValidator<CreateTemplateRequest>, CreateTemplateRequestValidator>();
builder.Services.AddTransient<IValidator<AddTemplateRevisionRequest>, AddTemplateRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<SupersedeTemplateRequest>, SupersedeTemplateRequestValidator>();
builder.Services.AddTransient<IValidator<CreateNonconformanceRequest>, CreateNonconformanceRequestValidator>();
builder.Services.AddTransient<IValidator<TransitionNonconformanceRequest>, TransitionNonconformanceRequestValidator>();
builder.Services.AddTransient<IValidator<LinkReworkRequest>, LinkReworkRequestValidator>();
builder.Services.AddTransient<IValidator<StartInvestigationRequest>, StartInvestigationRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateInvestigationRequest>, UpdateInvestigationRequestValidator>();
builder.Services.AddTransient<IValidator<CreateCorrectiveActionRequest>, CreateCorrectiveActionRequestValidator>();
builder.Services.AddTransient<IValidator<CompleteActionRequest>, CompleteActionRequestValidator>();
builder.Services.AddTransient<IValidator<VerifyActionRequest>, VerifyActionRequestValidator>();
builder.Services.AddTransient<IValidator<SubmitCapaEffectivenessRequest>, SubmitCapaEffectivenessRequestValidator>();
builder.Services.AddTransient<IValidator<CreateHoldRequest>, CreateHoldRequestValidator>();
builder.Services.AddTransient<IValidator<ReleaseHoldRequest>, ReleaseHoldRequestValidator>();
builder.Services.AddTransient<IValidator<CreateWorkcellRequest>, CreateWorkcellRequestValidator>();
builder.Services.AddTransient<IValidator<SetWorkcellStatusRequest>, SetWorkcellStatusRequestValidator>();
builder.Services.AddTransient<IValidator<LinkWorkcellEquipmentRequest>, LinkWorkcellEquipmentRequestValidator>();
builder.Services.AddTransient<IValidator<AssignCaseBranchRequest>, AssignCaseBranchRequestValidator>();
builder.Services.AddTransient<IValidator<CreateLocationFullRequest>, CreateLocationFullRequestValidator>();
builder.Services.AddTransient<IValidator<SetLocationBranchRequest>, SetLocationBranchRequestValidator>();
builder.Services.AddTransient<IValidator<CreateAgreementRequest>, CreateAgreementRequestValidator>();
builder.Services.AddTransient<IValidator<SetAgreementActiveRequest>, SetAgreementActiveRequestValidator>();
builder.Services.AddTransient<IValidator<CreateContactRequest>, CreateContactRequestValidator>();
builder.Services.AddTransient<IValidator<SetContactActiveRequest>, SetContactActiveRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateCustomerAccountRequest>, UpdateCustomerAccountRequestValidator>();
builder.Services.AddTransient<IValidator<AssignCustomerAccountOwnerRequest>, AssignCustomerAccountOwnerRequestValidator>();
builder.Services.AddTransient<IValidator<SetCustomerAccountVerificationRequest>, SetCustomerAccountVerificationRequestValidator>();
builder.Services.AddTransient<IValidator<TransitionCustomerAccountRequest>, TransitionCustomerAccountRequestValidator>();
builder.Services.AddTransient<IValidator<CreateClinicNoteRequest>, CreateClinicNoteRequestValidator>();
builder.Services.AddTransient<IValidator<SetSupplierIdentityRequest>, SetSupplierIdentityRequestValidator>();
builder.Services.AddTransient<IValidator<DecideSupplierApprovalRequest>, DecideSupplierApprovalRequestValidator>();
builder.Services.AddTransient<IValidator<MapSupplierProductRequest>, MapSupplierProductRequestValidator>();
builder.Services.AddTransient<IValidator<ReceiveAndMatchRequest>, ReceiveAndMatchRequestValidator>();
builder.Services.AddTransient<IValidator<DeclareSkillRequest>, DeclareSkillRequestValidator>();
builder.Services.AddTransient<IValidator<CreateCourseRequest>, CreateCourseRequestValidator>();
builder.Services.AddTransient<IValidator<AddCourseRevisionRequest>, AddCourseRevisionRequestValidator>();
builder.Services.AddTransient<IValidator<SetCourseStatusRequest>, SetCourseStatusRequestValidator>();
builder.Services.AddTransient<IValidator<EnrollRequest>, EnrollRequestValidator>();
builder.Services.AddTransient<IValidator<SetEnrollmentStatusRequest>, SetEnrollmentStatusRequestValidator>();
builder.Services.AddTransient<IValidator<CreateAssessmentRequest>, CreateAssessmentRequestValidator>();
builder.Services.AddTransient<IValidator<DecideAssessmentRequest>, DecideAssessmentRequestValidator>();
builder.Services.AddTransient<IValidator<AuthorizeEquipmentRequest>, AuthorizeEquipmentRequestValidator>();
builder.Services.AddTransient<IValidator<SetAuthorizationStatusRequest>, SetAuthorizationStatusRequestValidator>();
builder.Services.AddTransient<IValidator<AcknowledgeProcedureRequest>, AcknowledgeProcedureRequestValidator>();
builder.Services.AddTransient<IValidator<CreateRequirementRequest>, CreateRequirementRequestValidator>();
builder.Services.AddTransient<IValidator<CreateReportRequest>, CreateReportRequestValidator>();
builder.Services.AddTransient<IValidator<DeclareScopeRequest>, DeclareScopeRequestValidator>();
builder.Services.AddTransient<IValidator<RecordSourceRequest>, RecordSourceRequestValidator>();
builder.Services.AddTransient<IValidator<CreateRiskRequest>, CreateRiskRequestValidator>();
builder.Services.AddTransient<IValidator<SetRiskStatusRequest>, SetRiskStatusRequestValidator>();
builder.Services.AddTransient<IValidator<CreateChangeRequest>, CreateChangeRequestValidator>();
builder.Services.AddTransient<IValidator<TransitionChangeRequest>, TransitionChangeRequestValidator>();
builder.Services.AddTransient<IValidator<RecordControlRequest>, RecordControlRequestValidator>();
builder.Services.AddTransient<IValidator<ReportIncidentRequest>, ReportIncidentRequestValidator>();
builder.Services.AddTransient<IValidator<SetIncidentStatusRequest>, SetIncidentStatusRequestValidator>();
builder.Services.AddTransient<IValidator<RecordPrivacyItemRequest>, RecordPrivacyItemRequestValidator>();
builder.Services.AddTransient<IValidator<SetRetentionPolicyRequest>, SetRetentionPolicyRequestValidator>();
builder.Services.AddTransient<IValidator<IntakeDataRequestRequest>, IntakeDataRequestRequestValidator>();
builder.Services.AddTransient<IValidator<OpenReviewRequest>, OpenReviewRequestValidator>();
builder.Services.AddTransient<IValidator<RegisterPartnerRequest>, RegisterPartnerRequestValidator>();
builder.Services.AddTransient<IValidator<DecidePartnerRequest>, DecidePartnerRequestValidator>();
builder.Services.AddTransient<IValidator<IssueCredentialRequest>, IssueCredentialRequestValidator>();
builder.Services.AddTransient<IValidator<RotateCredentialRequest>, RotateCredentialRequestValidator>();
builder.Services.AddTransient<IValidator<SubscribeRequest>, SubscribeRequestValidator>();
builder.Services.AddTransient<IValidator<SetSubscriptionActiveRequest>, SetSubscriptionActiveRequestValidator>();
builder.Services.AddTransient<IValidator<PartnerCallbackTrackingRequest>, PartnerCallbackTrackingRequestValidator>();
builder.Services.AddTransient<IValidator<ItemQuery>, ItemQueryValidator>();
builder.Services.AddTransient<IValidator<MovementQuery>, MovementQueryValidator>();
builder.Services.AddTransient<IValidator<ReservationQuery>, ReservationQueryValidator>();
builder.Services.AddTransient<IValidator<CreateShipmentRequest>, CreateShipmentRequestValidator>();
builder.Services.AddTransient<IValidator<HandoverRequest>, HandoverRequestValidator>();
builder.Services.AddTransient<IValidator<DeliverRequest>, DeliverRequestValidator>();
builder.Services.AddTransient<IValidator<FailShipmentRequest>, FailShipmentRequestValidator>();
builder.Services.AddTransient<IValidator<ReturnShipmentRequest>, ReturnShipmentRequestValidator>();
builder.Services.AddTransient<IValidator<ShipmentQuery>, ShipmentQueryValidator>();
builder.Services.AddTransient<IValidator<SubmitFeedbackRequest>, SubmitFeedbackRequestValidator>();
builder.Services.AddTransient<IValidator<CreateSupplierRequest>, CreateSupplierRequestValidator>();
builder.Services.AddTransient<IValidator<UpdateSupplierRequest>, UpdateSupplierRequestValidator>();
builder.Services.AddTransient<IValidator<SupplierQuery>, SupplierQueryValidator>();
builder.Services.AddTransient<IValidator<CreatePurchaseRequestRequest>, CreatePurchaseRequestRequestValidator>();
builder.Services.AddTransient<IValidator<UpdatePurchaseRequestRequest>, UpdatePurchaseRequestRequestValidator>();
builder.Services.AddTransient<IValidator<ReviewRequest>, ReviewRequestValidator>();
builder.Services.AddTransient<IValidator<ReviewRejectRequest>, ReviewRejectRequestValidator>();
builder.Services.AddTransient<IValidator<PurchaseRequestQuery>, PurchaseRequestQueryValidator>();
builder.Services.AddTransient<IValidator<CreatePurchaseOrderRequest>, CreatePurchaseOrderRequestValidator>();
builder.Services.AddTransient<IValidator<AddOrderLineRequest>, AddOrderLineRequestValidator>();
builder.Services.AddTransient<IValidator<CancelOrderRequest>, CancelOrderRequestValidator>();
builder.Services.AddTransient<IValidator<MatchReceiptRequest>, MatchReceiptRequestValidator>();
builder.Services.AddTransient<IValidator<PurchaseOrderQuery>, PurchaseOrderQueryValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Application.Automation.AutomationDefinitionInput>, AutomationDefinitionInputValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalNoteRequest>, DentalLab.Api.Endpoints.PortalNoteValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalOrderRequest>, DentalLab.Api.Endpoints.PortalOrderValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabSessionRequest>, DentalLab.Api.Endpoints.PortalCollabSessionValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabItemRequest>, DentalLab.Api.Endpoints.PortalCollabItemValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabCommentRequest>, DentalLab.Api.Endpoints.PortalCollabCommentValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabStatusRequest>, DentalLab.Api.Endpoints.PortalCollabStatusValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabTicketRequest>, DentalLab.Api.Endpoints.PortalCollabTicketValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabTicketRespondRequest>, DentalLab.Api.Endpoints.PortalCollabTicketRespondValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabApprovalRequest>, DentalLab.Api.Endpoints.PortalCollabApprovalValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabAnnotationRequest>, DentalLab.Api.Endpoints.PortalCollabAnnotationValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalCollabAnnotationResolveRequest>, DentalLab.Api.Endpoints.PortalCollabAnnotationResolveValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.PortalRevisionRequest>, DentalLab.Api.Endpoints.PortalRevisionValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.BrandingDraftRequest>, DentalLab.Api.Endpoints.BrandingDraftValidator>();
builder.Services.AddTransient<IValidator<DentalLab.Api.Endpoints.BrandingDomainRequest>, DentalLab.Api.Endpoints.BrandingDomainValidator>();

// Feature 37: in-process realtime broker replaces the noop publisher in the API host.
builder.Services.AddSingleton<DentalLab.Api.Realtime.CaseTrackingBroker>();
builder.Services.AddSingleton<DentalLab.Application.Portal.ICaseTrackingRealtimePublisher>(sp =>
    sp.GetRequiredService<DentalLab.Api.Realtime.CaseTrackingBroker>());

builder.Services.AddDentalLabRateLimiting(builder.Configuration);

// Uploads stream to IFileStore, but Kestrel/default form limits would reject large scans first.
// W1-2: the transport cap is the operator override (validated to be >= FileStorage:MaxBytes)
// or the file cap + multipart headroom — never a hardcoded number that could undercut uploads.
var storageMaxBytes = builder.Configuration.GetValue<long?>("FileStorage:MaxBytes") ?? TransportSecuritySetup.DefaultStorageMaxBytes;
var maxRequestBodyBytes = TransportSecurityLimits.ResolveMaxRequestBodyBytes(transportSecurity, storageMaxBytes);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = maxRequestBodyBytes);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(form =>
{
    form.MultipartBodyLengthLimit = maxRequestBodyBytes;
    form.ValueLengthLimit = 4 * 1024 * 1024;
});

// W1-2: end-to-end request deadline (0 disables it). Bounds runaway requests and
// half-open uploads instead of leaving them unbounded; the tracking SSE stream is a
// hint channel whose clients reconnect on close, so it is safe under this cap.
builder.Services.AddRequestTimeouts(options =>
{
    if (transportSecurity.RequestTimeoutSeconds > 0)
    {
        options.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = TimeSpan.FromSeconds(transportSecurity.RequestTimeoutSeconds),
            TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
        };
    }
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
// Binding failures must reach GlobalExceptionHandler in every environment. The
// default production behavior short-circuits with a bodyless 400 (no code, no
// correlation header), which clients cannot act on.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<SqlHealthCheck>("sql", tags: ["ready"])
    .AddCheck<FileStoreHealthCheck>("filestore", tags: ["ready"])
    .AddCheck<OutboxLagHealthCheck>("outbox-lag", tags: ["ready"]);

builder.Services.AddOpenApi();

var app = builder.Build();

// Discover slice/test handlers in the Api assembly (infrastructure assembly scanned in DI).
app.Services.GetRequiredService<IntegrationEventRegistry>().ScanHandlers(typeof(Program).Assembly);

// Ensure the local file root exists before serving (logs the resolved path, never file bytes).
var fileOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<FileStorageOptions>>().Value;
var fileRoot = Path.GetFullPath(fileOptions.RootPath, AppContext.BaseDirectory);
Directory.CreateDirectory(fileRoot);
app.Logger.LogInformation("File store root: {Root} (max {MaxBytes} bytes).", fileRoot, fileOptions.MaxBytes);

// W1-2 transport order. Forwarded headers MUST precede every consumer of the scheme
// or client IP (HTTPS redirect, HSTS, correlation, rate limit partitions, auth):
// behind a TLS-terminating proxy the request only looks like HTTPS after this.
app.UseTransportForwardedHeaders(transportSecurity);
app.UseExceptionHandler();
app.UseTransportHsts(transportSecurity, app.Environment);
app.UseTransportHttpsRedirection(transportSecurity, app.Environment);
app.UseMiddleware<CorrelationIdMiddleware>();
// Track D: serve a prebuilt frontend bundle (installer sets Frontend:Path).
// Terminal only for files that exist; every other request flows through unchanged.
if (frontendRoot is not null)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(frontendRoot),
    });
    app.Logger.LogInformation("Serving frontend bundle from {Root}.", frontendRoot);
}
else if (!string.IsNullOrWhiteSpace(frontendPath))
{
    app.Logger.LogWarning("Frontend:Path is set but missing: {Root}. API-only mode.", frontendPath);
}

// Security headers sit AFTER static files (bundle caching must not inherit
// no-store) but BEFORE routing, the limiter and authentication so 401/403/429
// responses carry the same hardening headers as successful ones.
app.UseMiddleware<SecurityHeadersMiddleware>();
// Explicit routing BEFORE the limiter: endpoint-attached policies need the selected
// endpoint (without this, RequireRateLimiting metadata is invisible and never engages).
app.UseRouting();
// CORS (only when explicit origins exist) must sit between routing and auth so
// preflights short-circuit and credentialed responses carry the exact origin.
app.UseTransportCors(transportSecurity);
// Endpoint metadata is available from here on; keep the deadline ahead of the
// limiter so a hung request cannot occupy a permit forever.
app.UseRequestTimeouts();
app.UseRateLimiter();
app.UseMiddleware<NotFoundProblemMiddleware>();

app.UseAuthentication();
app.UseMiddleware<MembershipScopeMiddleware>();
app.UseAuthorization();
// Licensing: refuse mutations for expired/revoked/tampered/device-mismatched licenses.
// Safe methods, export routes and requests without a resolvable org pass untouched.
app.UseMiddleware<LicenseWriteGuardMiddleware>();

// Transport posture is logged once, explicitly, so an operator can audit the
// effective deployment without reading code. Fail-closed states are warnings.
app.Logger.LogInformation(
    "Transport security: HTTPS redirect={HttpsRedirect}, HSTS={Hsts} (max-age {HstsDays}d, subdomains {Subdomains}), request timeout={Timeout}s, body cap={BodyCap} bytes.",
    transportSecurity.ResolveHttpsRedirection(app.Environment),
    transportSecurity.ResolveHsts(app.Environment),
    transportSecurity.HstsMaxAgeDays,
    transportSecurity.HstsIncludeSubDomains,
    transportSecurity.RequestTimeoutSeconds,
    maxRequestBodyBytes);
if (transportSecurity.ShouldEnableForwardedHeaders)
{
    app.Logger.LogInformation(
        "Forwarded headers: X-Forwarded-For/Proto trusted from {Proxies} proxy address(es), {Networks} network(s), limit {Limit} hop(s).",
        transportSecurity.KnownProxies.Length, transportSecurity.KnownNetworks.Length, transportSecurity.ForwardLimit);
}
else if (transportSecurity.ForwardedHeadersEnabled)
{
    app.Logger.LogWarning(
        "TransportSecurity:ForwardedHeadersEnabled is true but KnownProxies/KnownNetworks is empty: " +
        "X-Forwarded-For/Proto are IGNORED (fail-closed). Add the proxy address(es) that terminate TLS.");
}
if (inlineScriptHashes.Count > 0)
{
    app.Logger.LogInformation(
        "Content-Security-Policy: {Count} inline shell script hash(es) allowed; policy={Policy}",
        inlineScriptHashes.Count, contentSecurityPolicy);
}
else
{
    app.Logger.LogInformation(
        "Content-Security-Policy: no SPA shell hashed (API-only or Vite dev); policy={Policy}",
        contentSecurityPolicy);
}
if (!transportSecurity.ShouldEnableForwardedHeaders
    && (transportSecurity.ResolveHsts(app.Environment) || transportSecurity.ResolveHttpsRedirection(app.Environment)))
{
    app.Logger.LogWarning(
        "HTTPS redirect/HSTS are enabled without a trusted reverse proxy. If TLS terminates upstream, " +
        "configure TransportSecurity:KnownProxies (or KnownNetworks) so the forwarded scheme is honored; " +
        "otherwise requests keep their transport scheme and HSTS is never emitted.");
}

if (app.Environment.IsDevelopment())
{
    // One deterministic inbox per host process: default next to the running binaries,
    // E2E_INBOX_DIR override for isolated/published hosts. Stale token files from a
    // previous run are cleared here so tests never read an old confirmation link.
    var devInbox = DevInboxPaths.EnsureCreated();
    var staleInboxFiles = DevInboxPaths.CleanForRun();
    app.Logger.LogInformation(
        "Dev inbox: {Directory} ({Removed} stale token file(s) cleared).",
        devInbox, staleInboxFiles);

    app.MapOpenApi();

    // Local confirmation helper (dev-inbox has no email provider). Off by default in any
    // other environment: the group is not even mapped, so production 404s instead of leaking.
    if (app.Configuration.GetValue("DevTools:Enabled", true))
    {
        app.MapDevTools();
        app.Logger.LogWarning(
            "Development tools enabled: GET /api/v1/dev/confirmation/{{userId}} exposes local " +
            "confirmation tokens. Development environment only — never map this in production.");
    }
}

app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapInfo();
app.MapAuth();
app.MapDeliveries();
app.MapDeliveryCapabilities();
app.MapIdentityCenter();
app.MapGovernance();
app.MapCrm();
app.MapCases();
app.MapCasePresentation();
app.MapProductionVisualization();
app.MapPortal();
app.MapPortalAccount();
app.MapPortalTracking();
app.MapPortalCollaboration();
app.MapCollaboration();
app.MapPrescriptions();
app.MapCaseWorkspace();
app.MapBranding();
app.MapCustomerSuccess();
app.MapAssets();
app.MapNotifications();
app.MapWorkbench();
app.MapStudio();
app.MapPrecisionMeasurements();
app.MapModelComparison();
app.MapReviews();
app.MapDesign();
app.MapMeshIntelligence();
app.MapFinance();
app.MapCommercial();
app.MapInventory();
app.MapInventoryCenter();
app.MapAdvancedInventory();
app.MapProductionExecution();
app.MapEquipment();
app.MapEquipmentCenter();
app.MapKnowledge();
app.MapKnowledgeAssistant();
app.MapAutomation();
app.MapProductionControl();
app.MapScheduling();
app.MapProductionOptimization();
app.MapIntegration();
app.MapQuality();
app.MapAdvancedQuality();
app.MapAdvancedCapa();
app.MapAdvancedCosting();
app.MapEnterprise();
app.MapCustomer();
app.MapSupply();
app.MapWorkforce();
app.MapWorkforceManagement();
app.MapGovernanceRecords();
app.MapAnalytics();
app.MapPartners();
app.MapPartnerV1();
app.MapSaas();
app.MapLicense();
app.MapShipments();
app.MapExceptions();
app.MapProcurement();
app.MapImports();
app.MapOps();
app.MapAi();
app.MapCopilot();
app.MapIntake();
app.MapWorkflowIntelligence();
app.MapDocumentIntelligence();
app.MapProductionForecasting();
app.MapQualityIntelligence();
app.MapWorkflowEngine();
app.MapOrgStructure();
app.MapGlobalSearch();
app.MapOnboarding();
app.MapRoleContext();

// Track D: explicit database-migration command for the installer
// (`DentalLab.Api --migrate` applies pending migrations, then exits without
// starting the server). Additive only — never drops or reseeds.
if (args.Any(a => string.Equals(a, "--migrate", StringComparison.OrdinalIgnoreCase)))
{
    using var migrateScope = app.Services.CreateScope();
    var migrator = migrateScope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
    await migrator.MigrateAsync();
    app.Logger.LogInformation("Database migrations applied (--migrate).");
    return;
}

// Track D: SPA fallback for the hosted bundle. API/health keep their
// problem+json contract — the shell must never swallow them as HTML/200.
if (frontendRoot is not null)
{
    var shellRoot = frontendRoot;
    app.MapFallback(async (HttpContext ctx) =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api") ||
            ctx.Request.Path.StartsWithSegments("/health"))
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.SendFileAsync(Path.Combine(shellRoot, "index.html"));
    });
}

app.Run();

// For WebApplicationFactory (IntegrationTests).
public partial class Program;
