// M03 foundation: composition root for Infrastructure. DbContext uses an explicit
// compatibility level 150 (A1 — SQL Server 2019, never UseAzureSql, never a 2022+ default).

using DentalLab.Application.Outbox;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Application.Files;
using DentalLab.Application.Audit;
using DentalLab.Application.Catalog;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Finance;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Studio;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Audit;
using DentalLab.Infrastructure.Catalog.Stores;
using DentalLab.Infrastructure.Delivery;
using DentalLab.Infrastructure.Cases.Stores;
using DentalLab.Infrastructure.Equipment.Stores;
using DentalLab.Infrastructure.Crm.Stores;
using DentalLab.Infrastructure.Diagnostics;
using DentalLab.Infrastructure.Documents;
using DentalLab.Infrastructure.Forecasting;
using DentalLab.Infrastructure.Files;
using DentalLab.Infrastructure.Finance.Stores;
using DentalLab.Infrastructure.Reviews;
using DentalLab.Infrastructure.Inventory.Stores;
using DentalLab.Infrastructure.Identity;
using DentalLab.Infrastructure.Identity.Senders;
using DentalLab.Infrastructure.Identity.Stores;
using DentalLab.Infrastructure.Procurement.Stores;
using DentalLab.Infrastructure.Integration.Stores;
using DentalLab.Infrastructure.Knowledge.Stores;
using DentalLab.Infrastructure.Enterprise.Stores;
using DentalLab.Infrastructure.Quality.Stores;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Studio;
using DentalLab.Infrastructure.Processing;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Reflection;

namespace DentalLab.Infrastructure;

public static class InfrastructureServices
{
    public static IServiceCollection AddDentalLabInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment? hostingEnvironment = null)
    {
        // Deferred connection-string resolution (options factory runs at first DbContext use,
        // NOT at registration): test hosts and runtime env overrides compose configuration AFTER
        // service registration. Eager reads here caused WAF tests to hit the dev database (M04 evidence).
        services.AddDbContext<OperationsDbContext>((sp, options) =>
        {
            var current = sp.GetRequiredService<IConfiguration>();
            var connectionString = current.GetConnectionString("Default")
                ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
            options.UseSqlServer(connectionString, sql =>
            {
                sql.UseCompatibilityLevel(150);
                // Bounded transient retry (deadlocks/network faults) with EF's
                // per-retry logging. Explicit-transaction paths run once (see the
                // strategy) so a replay can never double-post. The strategy must not
                // resolve services while EF initializes its model (it deadlocked
                // and org/role writes need them. Deadlock 1205 keeps its 409 mapping.
                // Disabled: EF refuses user-initiated transactions under a retrying strategy,
            });
        });

        services.AddSingleton<ITenantScope, AsyncLocalTenantScope>();
        services.AddSingleton<IClock, SystemClock>();

        services.AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection(OutboxOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<JobQueueOptions>()
            .Bind(configuration.GetSection(JobQueueOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<DeliveryThrottleOptions>()
            .Bind(configuration.GetSection(DeliveryThrottleOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<DentalLab.Application.Delivery.DeliveryWebhookOptions>()
            .Bind(configuration.GetSection(DentalLab.Application.Delivery.DeliveryWebhookOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<MembershipOptions>()
            .Bind(configuration.GetSection(MembershipOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IFileStore, LocalFileStore>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<IJobQueue, DbJobQueue>();
        services.AddScoped<IAuditWriter, OutboxAuditWriter>();
        // Delivery broker (email/SMS/in-app): transactional outbox over the
        // existing durable job queue. Queue + dispatcher + log store are
        // scoped (share the ambient DbContext/transaction); the gate is
        // stateless configuration.
        services.AddScoped<DentalLab.Application.Delivery.IDeliveryQueue, Delivery.DbDeliveryQueue>();
        services.AddSingleton<DentalLab.Application.Delivery.IDeliveryGate, Delivery.DeliveryGate>();
        services.AddScoped<DentalLab.Application.Delivery.IDeliveryThrottle, Delivery.DeliveryThrottle>();
        services.AddScoped<DentalLab.Application.Delivery.Ports.IDeliveryLogStore, Delivery.EfDeliveryLogStore>();
        services.AddScoped<DentalLab.Application.Delivery.Ports.IDeliveryMessageStore, Delivery.EfDeliveryMessageStore>();
        services.AddScoped<DentalLab.Application.Delivery.Ports.IDeliveryReceiptStore, Delivery.EfDeliveryReceiptStore>();
        services.AddScoped<DentalLab.Application.Delivery.Ports.IDeliverySuppressionStore, Delivery.EfDeliverySuppressionStore>();
        services.AddScoped<DentalLab.Application.Delivery.Ports.IDeliveryAdminStore, Delivery.EfDeliveryAdminStore>();
        services.AddScoped<DentalLab.Application.Delivery.DeliveryWebhookService>();
        services.AddScoped<DentalLab.Application.Delivery.DeliveryAdminService>();
        services.AddSingleton<DentalLab.Application.Delivery.IDeliveryMetrics, Delivery.DeliveryMetrics>();
        services.AddScoped<DentalLab.Application.Delivery.IDeliveryDispatcher, DentalLab.Application.Delivery.DeliveryDispatcher>();
        services.AddScoped<DentalLab.Application.Delivery.IDeliveryStatusReader, Delivery.DeliveryStatusReader>();
        services.AddTransient<DentalLab.Application.Queue.IJobHandler, Delivery.DeliveryEmailHandler>();
        services.AddTransient<DentalLab.Application.Queue.IJobHandler, Delivery.DeliverySmsHandler>();
        services.AddTransient<DentalLab.Application.Queue.IJobHandler, Delivery.DeliveryInAppHandler>();
        services.AddTransient<AuditLogHandler>();
        services.AddTransient<Application.Events.IIntegrationEventHandler<Application.Audit.AuditRecorded>, AuditLogHandler>();

        // ASP.NET Core Identity: credential storage + lockout + token providers ONLY (ADR-0005).
        // Authorization truth stays in membership/role tables; LabRole rows stay empty by design.
        services.AddIdentityCore<LabUser>(identity =>
            {
                identity.Password.RequiredLength = 10;
                identity.Password.RequireDigit = true;
                identity.Password.RequireLowercase = true;
                identity.Password.RequireUppercase = true;
                identity.Password.RequireNonAlphanumeric = false;
                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                identity.SignIn.RequireConfirmedEmail = true;
                identity.User.RequireUniqueEmail = true;
            })
            .AddRoles<LabRole>()
            .AddEntityFrameworkStores<OperationsDbContext>();

        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IMembershipStore, MembershipStore>();
        services.AddScoped<IHomeLayoutStore, HomeLayoutStore>();
        services.AddScoped<ISkillStore, SkillStore>();
        services.AddScoped<ILeaveRequestStore, LeaveRequestStore>();
        services.AddScoped<IOrganizationStore, OrganizationStore>();
        services.AddScoped<IRoleStore, RoleStore>();
        services.AddScoped<IInvitationStore, InvitationStore>();
        services.AddScoped<IDentistPortalScopeStore, DentistPortalScopeStore>();
    services.AddScoped<DentalLab.Application.Identity.Ports.IPortalNotificationPreferenceStore, PortalNotificationPreferenceStore>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddScoped<IClinicStore, ClinicStore>();
        services.AddScoped<IDentistStore, DentistStore>();
        services.AddScoped<DentalLab.Application.Crm.Ports.ICustomerAccountStore, CustomerAccountStore>();
        services.AddScoped<ICatalogStore, CatalogItemStore>();
        services.AddScoped<IPriceListStore, PriceListStore>();
        services.AddScoped<ICaseStore, CaseStore>();
        services.AddScoped<ISupportTicketStore, SupportTicketStore>();
        services.AddScoped<ICaseLineStore, CaseLineStore>();
        services.AddScoped<ICaseHistoryStore, CaseHistoryStore>();
        services.AddScoped<IDesignApprovalStore, DesignApprovalStore>();
        services.AddScoped<IDesignRevisionRequestStore, DesignRevisionRequestStore>();
        services.AddScoped<IRestorationDesignStore, RestorationDesignStore>();
        services.AddScoped<IEquipmentStore, EquipmentStore>();
        services.AddScoped<IEquipmentCenterStore, EquipmentCenterStore>();
        services.AddScoped<IMaintenanceOrderStore, MaintenanceOrderStore>();
        services.AddScoped<IEquipmentAssetLinkStore, EquipmentAssetLinkStore>();
        services.AddScoped<IProductionTaskStore, ProductionTaskStore>();
        services.AddScoped<IProductionMaterialRequirementStore, ProductionMaterialRequirementStore>();
        services.AddScoped<ITaskChecklistStore, TaskChecklistStore>();
        services.AddScoped<ITaskCommentStore, TaskCommentStore>();
        services.AddScoped<ITaskDependencyStore, TaskDependencyStore>();
        services.AddScoped<ITaskSavedViewStore, TaskSavedViewStore>();
        services.AddScoped<IQualityInspectionStore, QualityInspectionStore>();
        services.AddScoped<IDesignHandoffStore, DesignHandoffStore>();
        services.AddScoped<IProductionOperationStore, ProductionOperationStore>();
        services.AddScoped<IProductionVisualizationStore, ProductionVisualizationStore>();
        services.AddScoped<DentalLab.Application.Workflows.Ports.IWorkflowIntelligenceStore,
            DentalLab.Infrastructure.Workflows.Stores.EfWorkflowIntelligenceStore>();
        services.AddScoped<DentalLab.Application.Workflows.Ports.IWorkflowInsightReviewStore,
            DentalLab.Infrastructure.Workflows.Stores.EfWorkflowInsightReviewStore>();
        services.AddScoped<IInspectionObservationStore, InspectionObservationStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.IManufacturerStore, ManufacturerStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.IKnowledgeProductStore, KnowledgeProductStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.ITechDocStore, TechDocStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.ITechDocRevisionStore, TechDocRevisionStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.ITechDocStepStore, TechDocStepStore>();
        services.AddScoped<DentalLab.Application.Knowledge.Ports.ITechDocLinkStore, TechDocLinkStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IExternalSystemStore, ExternalSystemStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IExchangePackageStore, ExchangePackageStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IIntegrationJobStore, IntegrationJobStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityTemplateStore, QualityTemplateStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityTemplateRevisionStore, QualityTemplateRevisionStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.INonconformanceStore, NonconformanceStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityInvestigationStore, QualityInvestigationStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.ICorrectiveActionStore, CorrectiveActionStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.ICapaEffectivenessReviewStore, CapaEffectivenessReviewStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityHoldStore, QualityHoldStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityReleaseStore, QualityReleaseStore>();
        // Module 07: advanced quality plans.
        services.AddScoped<DentalLab.Application.Quality.Ports.IAdvancedQualityStore,
            DentalLab.Infrastructure.Quality.Stores.EfAdvancedQualityStore>();
        services.AddScoped<DentalLab.Application.Quality.Ports.IQualityInspectorQualificationProvider,
            DentalLab.Infrastructure.Workforce.Stores.WorkforceQualityInspectorQualificationProvider>();
        services.AddScoped<DentalLab.Application.Enterprise.Ports.IWorkcellStore, WorkcellStore>();
        services.AddScoped<DentalLab.Application.Enterprise.Ports.IWorkcellEquipmentLinkStore, WorkcellEquipmentLinkStore>();
        services.AddScoped<DentalLab.Application.Enterprise.Ports.ICaseBranchTransferStore, CaseBranchTransferStore>();
        services.AddScoped<DentalLab.Application.Enterprise.Ports.IClinicAgreementStore, ClinicAgreementStore>();
        services.AddScoped<DentalLab.Application.Crm.Ports.IClinicContactStore, DentalLab.Infrastructure.Crm.Stores.ClinicContactStore>();
        services.AddScoped<DentalLab.Application.Crm.Ports.IClinicNoteStore, DentalLab.Infrastructure.Crm.Stores.ClinicNoteStore>();
        services.AddScoped<IAssetStore, AssetStore>();
        services.AddScoped<ICaseAssetLinkStore, CaseAssetLinkStore>();
        services.AddScoped<DentalLab.Application.Mesh.Ports.IMeshAnalysisStore, MeshAnalysisStore>();
        services.AddScoped<DentalLab.Application.Notifications.Ports.INotificationStore, Notifications.NotificationStore>();
        services.AddScoped<IMeasurementStore, MeasurementStore>();
        services.AddScoped<DentalLab.Application.Comparison.Ports.IModelComparisonStore, ModelComparisonStore>();
        services.AddScoped<DentalLab.Application.Reviews.Ports.IReviewStore, ReviewStore>();
        services.AddScoped<IInvoiceStore, InvoiceStore>();
        services.AddScoped<IInvoiceLineStore, InvoiceLineStore>();
        services.AddScoped<IPaymentStore, PaymentStore>();
        services.AddScoped<IInventoryItemStore, InventoryItemStore>();
        services.AddScoped<IStockLocationStore, StockLocationStore>();
        services.AddScoped<IStockMovementStore, StockMovementStore>();
        services.AddScoped<IInventoryUnitConversionStore, InventoryUnitConversionStore>();
        services.AddScoped<IInventoryLotStore, InventoryLotStore>();
        services.AddScoped<IMaterialIssueStore, MaterialIssueStore>();
        services.AddScoped<IInventoryCountStore, InventoryCountStore>();
        services.AddScoped<IInventoryDisposalStore, InventoryDisposalStore>();
        services.AddScoped<IReservationStore, ReservationStore>();
        services.AddScoped<IAdvancedInventoryStore, EfAdvancedInventoryStore>();
        services.AddScoped<DentalLab.Application.Dispatch.Ports.IShipmentStore, Dispatch.Stores.ShipmentStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.ISupplierStore, Procurement.Stores.SupplierStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.IPurchaseRequestStore, Procurement.Stores.PurchaseRequestStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.IPurchaseOrderStore, Procurement.Stores.PurchaseOrderStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.IPurchaseOrderLineStore, Procurement.Stores.PurchaseOrderLineStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.IPurchaseOrderReceiptStore, Procurement.Stores.PurchaseOrderReceiptStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.ISupplierProductStore, SupplierProductStore>();
        services.AddScoped<DentalLab.Application.Procurement.Ports.IReceivingDiscrepancyStore, ReceivingDiscrepancyStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.ISkillEvidenceStore, DentalLab.Infrastructure.Workforce.Stores.SkillEvidenceStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.ITrainingCourseStore, DentalLab.Infrastructure.Workforce.Stores.TrainingCourseStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.ITrainingCourseRevisionStore, DentalLab.Infrastructure.Workforce.Stores.TrainingCourseRevisionStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.ICourseEnrollmentStore, DentalLab.Infrastructure.Workforce.Stores.CourseEnrollmentStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.IAssessmentStore, DentalLab.Infrastructure.Workforce.Stores.AssessmentStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.IEquipmentAuthorizationStore, DentalLab.Infrastructure.Workforce.Stores.EquipmentAuthorizationStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.IProcedureAcknowledgmentStore, DentalLab.Infrastructure.Workforce.Stores.ProcedureAcknowledgmentStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.ITrainingRequirementStore, DentalLab.Infrastructure.Workforce.Stores.TrainingRequirementStore>();
        // Module 06: workforce & skills management.
        services.AddScoped<DentalLab.Application.Workforce.Ports.IWorkforceManagementStore,
            DentalLab.Infrastructure.Workforce.Stores.EfWorkforceManagementStore>();
        services.AddScoped<DentalLab.Application.Workforce.Ports.IWorkforceSchedulePort,
            DentalLab.Infrastructure.Workforce.Stores.EfWorkforceSchedulePort>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceRosterLoader>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceRevalidationService>();
        services.AddScoped<DentalLab.Application.Workforce.ITechnicianQualificationProvider,
            DentalLab.Application.Workforce.WorkforceQualificationProvider>();
        services.AddScoped<DentalLab.Application.Workforce.ITechnicianAvailabilityProvider,
            DentalLab.Application.Workforce.WorkforceAvailabilityProvider>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceCatalogService>();
        services.AddScoped<DentalLab.Application.Workforce.TechnicianDirectoryService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceCompetencyService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceCertificationService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceAvailabilityService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceCapacityService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceIntelligenceService>();
        services.AddScoped<DentalLab.Application.Workforce.SkillDevelopmentService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceDocumentService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceEligibilityService>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceAssignmentGateService>();
        services.AddScoped<DentalLab.Application.Cases.Ports.IWorkforceAssignmentGate>(sp =>
            sp.GetRequiredService<DentalLab.Application.Workforce.WorkforceAssignmentGateService>());
        services.AddScoped<DentalLab.Application.Cases.Ports.ICaseWorkforceContextProvider,
            DentalLab.Application.Workforce.CaseWorkforceContextProvider>();
        services.AddScoped<DentalLab.Application.Workforce.WorkforceMaintenanceService>();
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Workforce.WorkforceMaintenanceJobHandler>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IGovernanceScopeStore, DentalLab.Infrastructure.Governance.Stores.GovernanceScopeStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IRegulatorySourceStore, DentalLab.Infrastructure.Governance.Stores.RegulatorySourceStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IRiskStore, DentalLab.Infrastructure.Governance.Stores.RiskStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IChangeStore, DentalLab.Infrastructure.Governance.Stores.ChangeStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.ISecurityControlStore, DentalLab.Infrastructure.Governance.Stores.SecurityControlStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.ISecurityIncidentStore, DentalLab.Infrastructure.Governance.Stores.SecurityIncidentStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IPrivacyDataStore, DentalLab.Infrastructure.Governance.Stores.PrivacyDataStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IRetentionPolicyStore, DentalLab.Infrastructure.Governance.Stores.RetentionPolicyStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IDataRequestStore, DentalLab.Infrastructure.Governance.Stores.DataRequestStore>();
        services.AddScoped<DentalLab.Application.Governance.Ports.IInternalReviewStore, DentalLab.Infrastructure.Governance.Stores.InternalReviewStore>();
        services.AddScoped<DentalLab.Application.Governance.ScopeService>();
        services.AddScoped<DentalLab.Application.Governance.RegulatorySourceService>();
        services.AddScoped<DentalLab.Application.Governance.RiskService>();
        services.AddScoped<DentalLab.Application.Governance.ChangeService>();
        services.AddScoped<DentalLab.Application.Governance.SecurityService>();
        services.AddScoped<DentalLab.Application.Governance.PrivacyService>();
        services.AddScoped<DentalLab.Application.Governance.ReviewService>();
        services.AddScoped<DentalLab.Application.Governance.EvidenceService>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IPartnerStore, PartnerStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ITenantRegistryStore, DentalLab.Infrastructure.Saas.Stores.TenantRegistryStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasSubscriptionStore, DentalLab.Infrastructure.Saas.Stores.SaasSubscriptionStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.IEntitlementOverrideStore, DentalLab.Infrastructure.Saas.Stores.EntitlementOverrideStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.IExportManifestStore, DentalLab.Infrastructure.Saas.Stores.ExportManifestStore>();
        // Feature 45: billing/commercial stores.
        services.AddScoped<DentalLab.Application.Saas.Ports.IPlanPriceStore, DentalLab.Infrastructure.Saas.Stores.PlanPriceStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasBillingIntentStore, DentalLab.Infrastructure.Saas.Stores.SaasBillingIntentStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasPaymentStore, DentalLab.Infrastructure.Saas.Stores.SaasPaymentStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasBillingEventStore, DentalLab.Infrastructure.Saas.Stores.SaasBillingEventStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasPlanChangeStore, DentalLab.Infrastructure.Saas.Stores.SaasPlanChangeStore>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasQuotaLockStore, DentalLab.Infrastructure.Saas.Stores.SaasQuotaLockStore>();
        services.AddScoped<DentalLab.Application.Saas.SaasTenantService>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IPartnerCredentialStore, PartnerCredentialStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IWebhookSubscriptionStore, WebhookSubscriptionStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IWebhookDeliveryStore, WebhookDeliveryStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IPartnerCallbackStore, PartnerCallbackStore>();
        // Feature 46: attempt history, redacted activity log, webhook plumbing.
        services.AddScoped<DentalLab.Application.Integration.Ports.IWebhookDeliveryAttemptStore,
            DentalLab.Infrastructure.Integration.Stores.WebhookDeliveryAttemptStore>();
        services.AddScoped<DentalLab.Application.Integration.Ports.IIntegrationActivityStore,
            DentalLab.Infrastructure.Integration.Stores.IntegrationActivityStore>();
        services.AddSingleton<DentalLab.Application.Integration.Ports.IWebhookSigner,
            DentalLab.Application.Integration.WebhookSigner>();
        services.AddSingleton<DentalLab.Application.Integration.Ports.IWebhookDispatcher,
            DentalLab.Infrastructure.Integration.Dispatch.HttpWebhookDispatcher>();
        services.AddScoped<DentalLab.Application.Integration.IntegrationActivityService>();
        // Fresh-scope diagnostics writer (scope creation stays in Infrastructure).
        services.AddScoped<DentalLab.Application.Integration.Ports.IIntegrationActivityLog,
            DentalLab.Infrastructure.Integration.ScopedIntegrationActivityLog>();
        services.AddOptions<DentalLab.Application.Integration.PartnerWebhookOptions>()
            .Bind(configuration.GetSection("PartnerWebhooks"));
        services.AddHostedService<DentalLab.Infrastructure.Integration.Dispatch.WebhookDeliveryWorker>();
        services.AddScoped<DentalLab.Application.Integration.PartnerService>();
        services.AddScoped<DentalLab.Application.Integration.PartnerCredentialService>();
        services.AddScoped<DentalLab.Application.Integration.SubscriptionService>();
        services.AddScoped<DentalLab.Application.Integration.DeliveryService>();
        services.AddScoped<DentalLab.Application.Integration.CallbackService>();
        services.AddScoped<DentalLab.Application.Integration.PartnerApiService>();
        services.AddScoped<DentalLab.Application.Saas.SaasSubscriptionService>();
        // Feature 45: the platform-operator boundary is resolved per request.
        // It was only referenced by SaasSubscriptionService and never registered,
        // which made the whole host fail DI validation at startup.
        services.AddOptions<DentalLab.Application.Saas.SaasPlatformOptions>()
            .Bind(configuration.GetSection("Saas:Platform"));
        services.AddOptions<DentalLab.Application.Saas.SaasBillingOptions>()
            .Bind(configuration.GetSection("Saas:Billing"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DentalLab.Application.Saas.SaasBillingOptions>,
            DentalLab.Application.Saas.SaasBillingOptionsValidator>();
        services.AddScoped<DentalLab.Infrastructure.Saas.Billing.SandboxBillingProvider>();
        services.AddScoped<DentalLab.Application.Saas.Ports.IBillingProvider>(
            sp => sp.GetRequiredService<DentalLab.Infrastructure.Saas.Billing.SandboxBillingProvider>());
        services.AddScoped<DentalLab.Application.Saas.Ports.ISandboxBillingTransport>(
            sp => sp.GetRequiredService<DentalLab.Infrastructure.Saas.Billing.SandboxBillingProvider>());
        services.AddScoped<DentalLab.Application.Saas.SaasPlatformAccess>();
        services.AddScoped<DentalLab.Application.Saas.SaasEntitlementService>();
        services.AddScoped<DentalLab.Application.Saas.SaasExportService>();
        services.AddScoped<DentalLab.Application.Saas.SaasUsageService>();
        services.AddScoped<DentalLab.Application.Saas.IUsageProbe, DentalLab.Infrastructure.Saas.SaasUsageProbe>();
        // Feature 45: billing lifecycle, approvals, platform plane, quotas, revenue.
        services.AddScoped<DentalLab.Application.Saas.SaasQuotaService>();
        services.AddScoped<DentalLab.Application.Saas.SaasCatalogService>();
        services.AddScoped<DentalLab.Application.Saas.SaasBillingService>();
        services.AddScoped<DentalLab.Application.Saas.Ports.ISaasBillingScopeRunner,
            DentalLab.Infrastructure.Saas.SaasBillingScopeRunner>();
        services.AddScoped<DentalLab.Application.Saas.SaasPlanChangeService>();
        services.AddScoped<DentalLab.Application.Saas.SaasRevenueService>();
        services.AddScoped<DentalLab.Application.Saas.SaasPlatformService>();
        services.AddScoped<DentalLab.Application.Analytics.Ports.ISavedReportStore, DentalLab.Infrastructure.Analytics.Stores.SavedReportStore>();
        services.AddScoped<DentalLab.Application.Analytics.Ports.IReportRunStore, DentalLab.Infrastructure.Analytics.Stores.ReportRunStore>();
        services.AddScoped<DentalLab.Application.Analytics.Ports.IReportScheduleStore, DentalLab.Infrastructure.Analytics.Stores.ReportScheduleStore>();
        services.AddScoped<DentalLab.Application.Analytics.ExecutiveService>();
        services.AddScoped<DentalLab.Application.Analytics.ProductionAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.QualityAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.MaterialAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.FinanceAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.ClinicAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.SupplyAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.BranchAnalyticsService>();
        services.AddScoped<DentalLab.Application.Analytics.ReportService>();
        services.AddScoped<DentalLab.Application.Analytics.DataQualityService>();
        // Feature 44: execution engine, run/schedule lifecycle, scheduled worker.
        services.AddScoped<DentalLab.Application.Analytics.ReportExecutionService>();
        services.AddScoped<DentalLab.Application.Analytics.ReportRunService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplierGovernanceService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplierProductService>();
        services.AddScoped<DentalLab.Application.Procurement.ReceivingService>();
        services.AddScoped<DentalLab.Application.Procurement.AvailabilityService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplyRiskService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplyReconciliationService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplierPerformanceService>();
        services.AddScoped<DentalLab.Application.Workforce.SkillEvidenceService>();
        services.AddScoped<DentalLab.Application.Workforce.TrainingCourseService>();
        services.AddScoped<DentalLab.Application.Workforce.EnrollmentService>();
        services.AddScoped<DentalLab.Application.Workforce.AssessmentService>();
        services.AddScoped<DentalLab.Application.Workforce.EquipmentAuthorizationService>();
        services.AddScoped<DentalLab.Application.Workforce.ProcedureAcknowledgmentService>();
        services.AddScoped<DentalLab.Application.Workforce.TrainingRequirementService>();
        services.AddScoped<DentalLab.Application.Workforce.AssignmentEligibilityService>();
        services.AddScoped<DentalLab.Application.Workforce.TeamCapabilityService>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        // Licensing: online rows, offline .lic verification, operator issuance.
        services.AddOptions<DentalLab.Application.Licensing.LicensingOptions>()
            .Bind(configuration.GetSection(DentalLab.Application.Licensing.LicensingOptions.SectionName));
        services.AddScoped<DentalLab.Application.Licensing.Ports.ILicenseStore,
            DentalLab.Infrastructure.Licensing.EfLicenseStore>();
        services.AddSingleton<DentalLab.Application.Licensing.ILicenseFileSource,
            DentalLab.Infrastructure.Licensing.LicenseFileSource>();
        services.AddScoped<DentalLab.Application.Licensing.LicenseService>();
        services.AddHostedService<DentalLab.Infrastructure.Licensing.LicenseFileBootstrap>();
        services.AddScoped<DentalLab.Application.Persistence.IDatabaseMigrator, Persistence.EfDatabaseMigrator>();
        services.AddSingleton<IJwtIssuer, JwtIssuer>();

        services.AddScoped<AuthService>();
        services.AddScoped<MembershipService>();
        services.AddScoped<IdentityCenterService>();
        services.AddScoped<HomeLayoutService>();
        services.AddScoped<SkillService>();
        services.AddScoped<LeaveService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<RoleService>();
        services.AddScoped<CrmService>();
        services.AddScoped<CustomerAccountService>();
        services.AddScoped<ClinicRelationshipService>();
        services.AddScoped<ClinicOnboardingService>();
        services.AddScoped<ClinicContactService>();
        services.AddScoped<ClinicNoteService>();
        services.AddScoped<CustomerTimelineService>();
        services.AddScoped<ClinicCommercialService>();
        services.AddScoped<ReorderService>();
        services.AddScoped<CustomerMetricsService>();
        services.AddScoped<DentalLab.Application.Portal.PortalCommercialService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<CaseService>();
        services.AddScoped<DesignApprovalService>();
        services.AddScoped<DesignRevisionService>();
        services.AddScoped<RestorationDesignService>();
        services.AddScoped<EquipmentService>();
        services.AddScoped<EquipmentCenterService>();
        services.AddScoped<SupportDeskService>();
        services.AddScoped<ProductionService>();
        services.AddScoped<MaterialRequirementService>();
        services.AddScoped<DesignHandoffService>();
        services.AddScoped<ManufacturingService>();
        services.AddScoped<QualityObservationService>();
        services.AddScoped<CaseOperationsService>();
        services.AddScoped<ProductionVisualizationService>();
        services.AddScoped<DentalLab.Application.Workflows.WorkflowIntelligenceService>();
        // 2026-11-12: configurable workflow engine + organizational structure.
        services.AddScoped<DentalLab.Application.Workflows.Engine.Ports.IWorkflowStore,
            DentalLab.Infrastructure.Workflows.WorkflowStore>();
        services.AddScoped<DentalLab.Application.Workflows.Engine.WorkflowEngineService>();
        services.AddScoped<DentalLab.Application.OrgStructure.Ports.IOrgStructureStore,
            DentalLab.Infrastructure.OrgStructure.OrgStructureStore>();
        services.AddScoped<DentalLab.Application.OrgStructure.OrgStructureService>();
        // 2026-11-12: global search, onboarding, role context.
        services.AddScoped<DentalLab.Application.Search.GlobalSearchService>();
        services.AddScoped<DentalLab.Application.Onboarding.OnboardingService>();
        services.AddScoped<DentalLab.Application.Knowledge.ManufacturerService>();
        services.AddScoped<DentalLab.Application.Knowledge.ProductService>();
        services.AddScoped<DentalLab.Application.Knowledge.TechDocService>();
        services.AddScoped<DentalLab.Application.Knowledge.KnowledgeAdvisor>();
        services.AddScoped<DentalLab.Application.KnowledgeAssistant.Ports.IKnowledgeAnswerFeedbackStore,
            KnowledgeAssistant.Stores.KnowledgeAnswerFeedbackStore>();
        services.AddScoped<DentalLab.Application.KnowledgeAssistant.KnowledgeAssistantService>();
        services.AddScoped<DentalLab.Application.KnowledgeAssistant.KnowledgeFeedbackService>();
        services.AddScoped<DentalLab.Application.Automation.Ports.IAutomationStore,
            DentalLab.Infrastructure.Automation.Stores.EfAutomationStore>();
        services.AddScoped<DentalLab.Application.Automation.AutomationScheduleService>();
        services.AddScoped<DentalLab.Application.Automation.AutomationService>();
        services.AddScoped<DentalLab.Application.Automation.AutomationRuntimeService>();
        services.AddScoped<DentalLab.Application.ProductionControl.IProductionControlQueries,
            DentalLab.Infrastructure.ProductionControl.EfProductionControlQueries>();
        services.AddScoped<DentalLab.Application.ProductionControl.ProductionControlService>();
        services.AddScoped<DentalLab.Application.Scheduling.Ports.ISchedulingStore,
            DentalLab.Infrastructure.Scheduling.EfSchedulingStore>();
        services.AddScoped<DentalLab.Application.Scheduling.SchedulingService>();
        // Module 05: advanced production optimization.
        services.AddScoped<DentalLab.Application.Scheduling.Ports.IProductionOptimizationStore,
            DentalLab.Infrastructure.Scheduling.EfProductionOptimizationStore>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionPlanningSnapshotBuilder>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionRoutingService>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionPlanningSetupService>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionOptimizationNotifier>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionOptimizationService>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionOptimizationExecutor>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionSimulationService>();
        services.AddScoped<DentalLab.Application.Scheduling.ProductionPlanningQueryService>();
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Scheduling.ProductionOptimizationJobHandler>();
        services.AddScoped<DentalLab.Application.Events.IIntegrationEventHandler<DentalLab.Application.Audit.AuditRecorded>,
            DentalLab.Infrastructure.Automation.AutomationAuditTriggerHandler>();
        services.AddHostedService<DentalLab.Infrastructure.Automation.AutomationSchedulerService>();
        services.AddScoped<DentalLab.Application.Documents.Ports.IDocumentIntelligenceStore,
            EfDocumentIntelligenceStore>();
        services.AddSingleton<DentalLab.Application.Documents.Ports.IDocumentParser,
            CompositeDocumentParser>();
        services.AddScoped<DentalLab.Application.Documents.DocumentProcessingService>();
        services.AddScoped<DentalLab.Application.Documents.DocumentIntelligenceService>();
        services.AddTransient<IJobHandler, DocumentProcessingJobHandler>();
        // Feature 44: scheduled report execution handler.
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Analytics.ReportRunJobHandler>();
        services.AddScoped<DentalLab.Application.Forecasting.Ports.IForecastDataStore,
            EfForecastDataStore>();
        services.AddScoped<DentalLab.Application.Forecasting.Ports.IForecastStore,
            EfForecastStore>();
        services.AddScoped<DentalLab.Application.Forecasting.ForecastReadinessService>();
        services.AddScoped<DentalLab.Application.Forecasting.VolumeForecastService>();
        services.AddScoped<DentalLab.Application.Forecasting.IndividualForecastService>();
        services.AddScoped<DentalLab.Application.Forecasting.WorkcellForecastService>();
        services.AddScoped<DentalLab.Application.Forecasting.DelayRiskForecastService>();
        services.AddScoped<DentalLab.Application.Forecasting.ScenarioForecastService>();
        services.AddScoped<DentalLab.Application.Forecasting.ForecastHistoryService>();
        services.AddScoped<DentalLab.Application.Forecasting.ForecastSummaryService>();
        services.AddScoped<DentalLab.Application.Forecasting.ForecastMonitoringService>();
        services.AddScoped<DentalLab.Application.Integration.IntegrationService>();
        services.AddScoped<DentalLab.Application.Integration.ExchangeService>();
        services.AddScoped<DentalLab.Application.Integration.IntegrationJobService>();
        services.AddScoped<DentalLab.Application.Quality.QualityTemplateService>();
        services.AddScoped<DentalLab.Application.Quality.NonconformanceService>();
        services.AddScoped<DentalLab.Application.Quality.InvestigationService>();
        services.AddScoped<DentalLab.Application.Quality.QualityHoldService>();
        services.AddScoped<DentalLab.Application.Quality.InspectionReviewService>();
        services.AddScoped<DentalLab.Application.Quality.InspectionWorkspaceService>();
        services.AddScoped<DentalLab.Application.Quality.QualityReleaseService>();
        services.AddScoped<DentalLab.Application.Quality.ProductGenealogyService>();
        services.AddScoped<DentalLab.Application.Quality.QualityMetricsService>();
        // Module 07: advanced quality plans services.
        services.AddScoped<DentalLab.Application.Quality.QualityPlanCatalogService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanTemplateService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanGateService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanHoldService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanNonconformanceService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanInspectionService>();
        services.AddScoped<DentalLab.Application.Quality.QualityPlanAnalyticsService>();
        // Module 08: CAPA & root cause analysis services and persistence.
        services.AddScoped<DentalLab.Application.Capa.Ports.ICapaStore,
            DentalLab.Infrastructure.Capa.Stores.EfCapaStore>();
        services.AddScoped<DentalLab.Application.Capa.Ports.ICapaSourceResolver,
            DentalLab.Infrastructure.Capa.Stores.EfCapaSourceResolver>();
        services.AddScoped<DentalLab.Application.Capa.Ports.ICapaChangeControlVerifier,
            DentalLab.Infrastructure.Capa.Stores.EfCapaChangeControlVerifier>();
        services.AddScoped<DentalLab.Application.Capa.CapaCatalogService>();
        services.AddScoped<DentalLab.Application.Capa.CapaManagementService>();
        services.AddScoped<DentalLab.Application.Capa.CapaContainmentService>();
        services.AddScoped<DentalLab.Application.Capa.CapaRiskService>();
        services.AddScoped<DentalLab.Application.Capa.CapaInvestigationService>();
        services.AddScoped<DentalLab.Application.Capa.CapaActionService>();
        services.AddScoped<DentalLab.Application.Capa.CapaEffectivenessService>();
        services.AddScoped<DentalLab.Application.Capa.CapaClosureService>();
        services.AddScoped<DentalLab.Application.Capa.CapaCollaborationService>();
        services.AddScoped<DentalLab.Application.Capa.CapaAnalyticsService>();
        services.AddScoped<DentalLab.Application.Capa.CapaMaintenanceService>();
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Capa.CapaMaintenanceJobHandler>();
        // Module 09: job costing & profitability.
        services.AddScoped<DentalLab.Application.Costing.Ports.ICostingStore,
            DentalLab.Infrastructure.Costing.Stores.EfCostingStore>();
        services.AddScoped<DentalLab.Application.Costing.Ports.ICostingSourceReader,
            DentalLab.Infrastructure.Costing.Stores.EfCostingSourceReader>();
        services.AddScoped<DentalLab.Application.Costing.CostEntryWriter>();
        services.AddScoped<DentalLab.Application.Costing.CostEntryViewService>();
        services.AddScoped<DentalLab.Application.Costing.CostingCatalogService>();
        services.AddScoped<DentalLab.Application.Costing.CostEstimateService>();
        services.AddScoped<DentalLab.Application.Costing.CostLedgerService>();
        services.AddScoped<DentalLab.Application.Costing.CostLaborEquipmentService>();
        services.AddScoped<DentalLab.Application.Costing.CostOverheadService>();
        services.AddScoped<DentalLab.Application.Costing.CostProfitabilityService>();
        services.AddScoped<DentalLab.Application.Costing.CostFinalizationService>();
        services.AddScoped<DentalLab.Application.Costing.CostingMaintenanceService>();
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Costing.CostingMaintenanceJobHandler>();
        services.AddScoped<DentalLab.Application.QualityIntelligence.Ports.IQualityAnalyticsStore,
            DentalLab.Infrastructure.QualityIntelligence.EfQualityAnalyticsStore>();
        services.AddScoped<DentalLab.Application.QualityIntelligence.Ports.IQualityInsightStore,
            DentalLab.Infrastructure.QualityIntelligence.EfQualityInsightStore>();
        services.AddScoped<DentalLab.Application.QualityIntelligence.QualityPatternService>();
        services.AddScoped<DentalLab.Application.QualityIntelligence.QualityInsightReviewService>();
        services.AddScoped<DentalLab.Application.Enterprise.WorkcellService>();
        services.AddScoped<DentalLab.Application.Enterprise.CaseBranchService>();
        services.AddScoped<DentalLab.Application.Enterprise.ClinicAgreementService>();
        services.AddScoped<DentalLab.Application.Enterprise.EnterpriseService>();
    services.AddScoped<DentalLab.Application.Portal.PortalService>();
    services.AddScoped<DentalLab.Application.Portal.PortalProfileService>();
    services.AddScoped<DentalLab.Application.Portal.PortalBillingService>();
    services.AddScoped<DentalLab.Application.Portal.PortalDashboardService>();
    services.AddScoped<DentalLab.Application.Portal.PortalNotificationPreferenceService>();
    services.AddScoped<DentalLab.Application.Portal.PortalApprovalService>();
    services.AddScoped<DentalLab.Application.Portal.PortalDeliveryService>();
    services.AddScoped<DentalLab.Application.Collaboration.Ports.ICollaborationStore,
        DentalLab.Infrastructure.Collaboration.CollaborationStore>();
    services.AddScoped<DentalLab.Application.Collaboration.CollaborationService>();
    services.AddScoped<DentalLab.Application.Cases.Ports.ICaseWorkspaceStore,
        DentalLab.Infrastructure.Cases.CaseWorkspaceStore>();
    services.AddScoped<DentalLab.Application.Cases.CaseWorkspaceService>();
    services.AddScoped<DentalLab.Application.Prescriptions.Ports.IPrescriptionStore,
        DentalLab.Infrastructure.Prescriptions.PrescriptionStore>();
    services.AddScoped<DentalLab.Application.Prescriptions.PrescriptionLookupService>();
    services.AddScoped<DentalLab.Application.Prescriptions.PrescriptionTemplateService>();
    services.AddScoped<DentalLab.Application.Prescriptions.PrescriptionSubmissionService>();
        services.AddScoped<TaskSavedViewService>();
        services.AddScoped<CasePreflightService>();
        services.AddScoped<CaseChartService>();
        services.AddScoped<CasePresentationService>();
        services.AddScoped<DentalLab.Application.Intake.Ports.ICaseIntakeStore,
            DentalLab.Infrastructure.Intake.Stores.EfCaseIntakeStore>();
        services.AddScoped<DentalLab.Application.Intake.IntakeValidationService>();
        services.AddScoped<DentalLab.Application.Intake.IntakeExtractionService>();
        services.AddScoped<DentalLab.Application.Intake.IntakeReviewService>();
        services.AddScoped<DentalLab.Application.Intake.PortalIntakeService>();
        services.AddScoped<DigitalAssetService>();
        services.AddScoped<DentalLab.Application.Mesh.MeshAnalysisService>();
        services.AddScoped<StudioService>();
        services.AddScoped<PrecisionMeasurementService>();
        services.AddScoped<DentalLab.Application.Comparison.ModelComparisonService>();
        services.AddScoped<DentalLab.Application.Reviews.ReviewService>();
        services.AddScoped<DentalLab.Application.Notifications.NotificationService>();
        services.AddScoped<DentalLab.Application.Workbench.WorkbenchService>();
        services.AddScoped<PricingService>();
        services.AddScoped<FinanceService>();
        services.AddScoped<DentalLab.Application.Commercial.Ports.ICommercialStore,
            DentalLab.Infrastructure.Commercial.Stores.CommercialStore>();
        services.AddScoped<DentalLab.Application.Commercial.CommercialService>();
        services.AddScoped<DentalLab.Application.Analytics.Ports.ICustomerSuccessStore, DentalLab.Infrastructure.Analytics.CustomerSuccessStore>();
        services.AddScoped<DentalLab.Application.Analytics.CustomerSuccessService>();
        services.AddScoped<DentalLab.Application.Branding.BrandingService>();
        services.AddScoped<DentalLab.Application.Branding.BrandingHostResolver>();
        services.AddScoped<DentalLab.Application.Branding.IDnsTxtResolver, DentalLab.Infrastructure.Branding.DnsClientTxtResolver>();
        services.AddScoped<DentalLab.Application.Branding.Ports.IOrganizationBrandingStore, DentalLab.Infrastructure.Branding.OrganizationBrandingStore>();
        services.AddScoped<DentalLab.Application.Branding.Ports.IOrganizationDomainStore, DentalLab.Infrastructure.Branding.OrganizationDomainStore>();
        services.AddScoped<DentalLab.Application.Branding.OrganizationDomainService>();
        services.AddScoped<DentalLab.Application.Portal.CaseTrackingService>();
        services.AddScoped<DentalLab.Application.Portal.ICaseTrackingNotifier>(sp =>
            sp.GetRequiredService<DentalLab.Application.Portal.CaseTrackingService>());
        services.AddScoped<DentalLab.Application.Portal.PortalCollaborationService>();
        services.AddSingleton<DentalLab.Application.Portal.ICaseTrackingRealtimePublisher,
            DentalLab.Application.Portal.NoopCaseTrackingRealtimePublisher>();
        services.AddScoped<DentalLab.Application.Portal.Ports.ICaseTrackingMonitorStore,
            DentalLab.Infrastructure.Cases.Stores.CaseTrackingMonitorStore>();
        services.AddScoped<DentalLab.Application.Reviews.CollaborationAnnotationService>();
        services.AddScoped<DentalLab.Application.Reviews.Ports.ICollaborationAnnotationStore,
            DentalLab.Infrastructure.Reviews.CollaborationAnnotationStore>();
        services.AddOptions<DentalLab.Application.Branding.BrandingOptions>()
            .Bind(configuration.GetSection("Branding"));
        services.AddHostedService<DentalLab.Infrastructure.Processing.CaseTrackingMonitor>();
        // Feature 44: advances due report schedules; enqueues durable jobs.
        services.AddHostedService<DentalLab.Infrastructure.Analytics.ReportScheduleMonitor>();
        // Feature 45: subscription lifecycle worker.
        services.AddHostedService<DentalLab.Infrastructure.Saas.SaasBillingMonitor>();
        services.AddScoped<IInvoicePdfRenderer, Finance.InvoicePdfRenderer>();
        services.AddScoped<InventoryService>();
        services.AddScoped<InventoryIntelligenceService>();
        services.AddScoped<InventoryCountService>();
        services.AddScoped<InventoryDisposalService>();
        services.AddScoped<AdvancedInventoryCatalogService>();
        services.AddScoped<GoodsReceiptService>();
        services.AddScoped<BatchQuarantineService>();
        services.AddScoped<MaterialReservationService>();
        services.AddScoped<IInventoryAvailabilityProvider>(sp => sp.GetRequiredService<MaterialReservationService>());
        services.AddScoped<StockOperationsService>();
        services.AddScoped<TraceabilityRecallService>();
        services.AddScoped<InventoryInsightsService>();
        services.AddTransient<IJobHandler, DentalLab.Infrastructure.Inventory.InventoryMaintenanceJobHandler>();
        services.AddScoped<DentalLab.Application.ProductionExecution.ProductionExecutionService>();
        services.AddScoped<DemandOutlookService>();
        services.AddScoped<DentalLab.Application.Dispatch.ShipmentService>();
        services.AddScoped<DentalLab.Application.Procurement.ProcurementService>();
        services.AddScoped<DentalLab.Application.Procurement.SupplierIntelService>();
        services.AddScoped<DentalLab.Application.Exceptions.ExceptionService>();
        services.AddScoped<DentalLab.Application.Feedback.Ports.ICaseFeedbackStore, Feedback.Stores.CaseFeedbackStore>();
        services.AddScoped<DentalLab.Application.Import.Ports.IImportJobStore, Import.Stores.ImportJobStore>();
        services.AddScoped<DentalLab.Application.Import.ImportService>();
        services.AddScoped<DentalLab.Application.Ops.Ports.IOpsStore, Ops.Stores.OpsStore>();
        services.AddScoped<DentalLab.Application.Ops.OpsService>();
        services.AddScoped<DentalLab.Application.Feedback.FeedbackService>();
        services.AddScoped<DentalLab.Application.Audit.AuditExportService>();
        // Batch 47: AI assistance layer (provider-independent contracts in Application,
        // local deterministic provider in Infrastructure). No external SDKs, no secrets.
        services.AddOptions<AI.AiOptions>()
            .BindConfiguration(AI.AiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // Governance policy mirror for Application enforcement (budget guard +
        // CopilotService kill-switch): same "Ai" section, validated on start.
        services.AddOptions<DentalLab.Application.AI.AiPolicyOptions>()
            .BindConfiguration(DentalLab.Application.AI.AiPolicyOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // Provider selection (default stays local-deterministic). "ollama" talks
        // to a loopback-only Ollama daemon with no API key; "openai-compatible"
        // points at any OpenAI-style endpoint (key from environment only).
        // Any other value keeps the deterministic provider. A failed LLM call
        // never breaks ask: CopilotService falls back to the template answer.
        var aiProvider = configuration.GetValue<string>("Ai:Provider");
        if (string.Equals(aiProvider, AI.OllamaAiProvider.ProviderName, StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<DentalLab.Application.AI.IAiProvider, AI.OllamaAiProvider>();
        else if (string.Equals(aiProvider, AI.OpenAiCompatibleAiProvider.ProviderName, StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<DentalLab.Application.AI.IAiProvider, AI.OpenAiCompatibleAiProvider>();
        else
            services.AddSingleton<DentalLab.Application.AI.IAiProvider, AI.LocalDeterministicAiProvider>();
        services.AddScoped<DentalLab.Application.AI.LaboratoryCopilotService>();
        services.AddScoped<DentalLab.Application.AI.AiAutomationAdvisor>();
        // MP21: typed, read-only copilot tools. The registry is the only way an
        // intent reaches a service; unknown intents are rejected.
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotCaseSummaryTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotCaseSearchTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotProductionTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotWorkflowTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotQualityTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotQualityPatternTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotAttentionTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotAssetsTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotDocumentsTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotKnowledgeAssistantTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotForecastingTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotMaterialsTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotEquipmentTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotCapabilitiesTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotNavigationTool>();
        services.AddScoped<DentalLab.Application.AI.ICopilotTool, DentalLab.Application.AI.CopilotUnknownTool>();
        services.AddScoped<DentalLab.Application.AI.CopilotToolRegistry>();
        // Audit-counted budget enforcement (ADR-0020): pre-flight in Ask and
        // TryCompose; denies keep the template and never call the provider.
        services.AddScoped<DentalLab.Application.AI.IAiBudgetGuard, AI.EfAiBudgetGuard>();
        services.AddScoped<DentalLab.Application.AI.CopilotService>();
        // Moved from Api/Program.cs: every other store port lives here, and the
        // test host builds services from this method (reader was unresolvable there).
        services.AddScoped<DentalLab.Application.Audit.IAuditReader, DentalLab.Infrastructure.Audit.EfAuditReader>();

        // Sender selection honors the real hosting environment first: a published
        // host launched with `--environment Development` sets IHostEnvironment
        // correctly but never sets the ASPNETCORE_ENVIRONMENT config key, so
        // checking configuration alone silently fell back to the LoggingSender
        // (no dev-inbox files, no deliverable tokens) on published dev hosts.
        var hostingSaysDev = hostingEnvironment?.IsDevelopment() ?? false;
        var environment = hostingSaysDev ? Environments.Development
            : configuration["ASPNETCORE_ENVIRONMENT"]
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environments.Production;
        var smtpProvider = configuration["Smtp:Provider"];
        // Link delivery (invite/reset/confirm) follows the same provider truth:
        // Smtp:Provider=Smtp sends for real through the broker; Development
        // without Smtp writes the dev-inbox files; everything else only logs
        // metadata (delivery=manual) — raw tokens never touch logs.
        if (string.Equals(smtpProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Identity.Senders.SmtpLinkSender>();
            services.AddSingleton<IUserTokenSender>(sp => sp.GetRequiredService<Identity.Senders.SmtpLinkSender>());
        }
        else if (string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            // Dev inbox writes full links to a GITIGNORED local dir (operator copies them);
            // production only ever logs metadata (LoggingSender) — raw tokens never touch logs.
            services.AddSingleton<FileDevInbox>();
            services.AddSingleton<IUserTokenSender>(sp => sp.GetRequiredService<FileDevInbox>());
        }
        else
        {
            services.AddSingleton<LoggingSender>();
            services.AddSingleton<IUserTokenSender>(sp => sp.GetRequiredService<LoggingSender>());
        }

        // M35/M36 OTP SMS: explicit provider selection, fail-fast default.
        // Development → FileSmsInbox (dev-inbox dir, mirrors the email flow; E2E reads it).
        // "Test" → TestSmsOutbox, honored ONLY outside Production.
        // Everything else — including unset and Production — resolves to DisabledSmsSender
        // so a missing provider can never look delivered (fail-closed, 503 at the endpoint).
        var smsProvider = configuration["Sms:Provider"];
        if (!string.Equals(environment, Environments.Production, StringComparison.OrdinalIgnoreCase)
            && string.Equals(smsProvider, "Test", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Identity.Senders.TestSmsOutbox>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender>(sp => sp.GetRequiredService<Identity.Senders.TestSmsOutbox>());
        }
        else if (string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Identity.Senders.FileSmsInbox>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender>(sp => sp.GetRequiredService<Identity.Senders.FileSmsInbox>());
        }
        else
        {
            services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender, Identity.Senders.DisabledSmsSender>();
        }
        // M36: OtpOptions binds from the "Otp" section and fails startup on invalid values
        // (empty/short pepper, out-of-range TTL/attempts/cooldown). The singleton accessor
        // keeps existing constructor signatures (OtpService/OtpOptions) unchanged.
        services.AddOptions<DentalLab.Application.Identity.OtpOptions>()
            .BindConfiguration(DentalLab.Application.Identity.OtpOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<DentalLab.Application.Identity.OtpOptions>>().Value);
        // Auth confirmation policy: only require a confirmed email when one can
        // actually be delivered. An installed build has no SMTP provider, so
        // requiring confirmation there strands every new account (login refused
        // forever with no way to confirm). Explicit configuration always wins.
        services.AddSingleton(sp =>
        {
            var configuration = sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
            var environment = sp.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>();
            var explicitValue = configuration.GetValue<bool?>("Auth:RequireEmailConfirmation");
            var smtpConfigured =
                !string.IsNullOrWhiteSpace(configuration["Smtp:Provider"])
                || !string.IsNullOrWhiteSpace(configuration["Smtp:Host"]);
            return new DentalLab.Application.Identity.AuthOptions
            {
                RequireEmailConfirmation = explicitValue ?? (environment.IsDevelopment() || smtpConfigured)
            };
        });
        services.AddScoped<DentalLab.Application.Identity.Ports.IOtpChallengeStore, Identity.Stores.EfOtpChallengeStore>();
        services.AddScoped<DentalLab.Application.Identity.OtpService>();

        // M37: email OTP delivery. Same fail-closed posture as SMS:
        // Smtp:Provider=Smtp sends for real; Development (without Smtp) writes
        // the file inbox the E2E harness reads; everything else — including
        // Production without a provider — throws an explicit operational error
        // that the endpoint surfaces as 503, never a fake 200.
        services.AddOptions<Identity.Senders.SmtpOptions>()
            .BindConfiguration(Identity.Senders.SmtpOptions.SectionName);
        services.AddSingleton<Identity.Senders.SmtpTransport>();
        if (string.Equals(smtpProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Identity.Senders.SmtpEmailSender>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.IEmailOtpSender>(sp => sp.GetRequiredService<Identity.Senders.SmtpEmailSender>());
        }
        else if (string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase)
            || string.Equals(smtpProvider, "File", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Identity.Senders.FileEmailInbox>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.IEmailOtpSender>(sp => sp.GetRequiredService<Identity.Senders.FileEmailInbox>());
        }
        else
        {
            services.AddSingleton<DentalLab.Application.Identity.Ports.IEmailOtpSender, Identity.Senders.DisabledEmailSender>();
        }
        services.AddScoped<DentalLab.Application.Identity.EmailOtpService>();

        var registry = new IntegrationEventRegistry();
        registry.Scan(Assembly.GetExecutingAssembly());
        services.AddSingleton(registry);

        // Registered as singletons AND as hosted services so tests (and ops endpoints)
        // can resolve the workers directly without starting the host loop.
        services.AddSingleton<OutboxRelay>();
        services.AddSingleton<JobRunner>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxRelay>());
        services.AddHostedService(sp => sp.GetRequiredService<JobRunner>());

        return services;
    }

    /// <summary>Extends handler discovery to other assemblies (Api slices, test probes).</summary>
    public static IntegrationEventRegistry ScanHandlers(this IntegrationEventRegistry registry, params Assembly[] assemblies)
    {
        registry.Scan(assemblies);
        return registry;
    }
}
