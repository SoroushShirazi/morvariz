// Router: public landing + auth + session-gated org workspace (AppShell).
// Every page is code-split. One broken page module can no longer blank the whole
// app (the earlier symptom: a dev-server 500 for a single page took down the
// eager bundle and left an empty root). Route markup below only references lazy
// components, so a failed chunk shows the Suspense fallback instead.
// Studio stays lazy too: three.js ships ONLY to that route.

import { Suspense, lazy, type ComponentType } from 'react';
import { BrowserRouter, Route, Routes } from 'react-router';
import { AuthProvider } from './auth/session';
import { Gate, RequirePortal, RequireSession } from './auth/gate';
import { LangProvider } from './i18n/lang';
import { ThemeProvider } from './theme/theme';
import { DisplayPrefsProvider } from './theme/display';
import { AppShell } from './components/layout';
import { LoadingScreen } from './components/ui/loading-screen';
import { RouteErrorBoundary } from './components/RouteErrorBoundary';
import { BrandingProvider } from './branding/BrandingContext';

/**
 * Turns a named export into a lazy route component.
 * `name` is checked against the module's exports, so a renamed page fails at
 * type-check time instead of at runtime.
 */
function page<
  TModule extends Record<string, unknown>,
  TName extends keyof TModule & string,
>(loader: () => Promise<TModule>, name: TName) {
  return lazy(() =>
    loader().then((module) => ({ default: module[name] as ComponentType<any> })),
  );
}

const LoginPage = page(() => import('./pages/Login'), 'LoginPage');
const RegisterPage = page(() => import('./pages/Register'), 'RegisterPage');
const ForgotPasswordPage = page(() => import('./pages/Password'), 'ForgotPasswordPage');
const ResetPasswordPage = page(() => import('./pages/Password'), 'ResetPasswordPage');
const ConfirmEmailPage = page(() => import('./pages/ConfirmEmail'), 'ConfirmEmailPage');
const NewOrgPage = page(() => import('./pages/Org'), 'NewOrgPage');
const AcceptInvitePage = page(() => import('./pages/AcceptInvite'), 'AcceptInvitePage');
const LandingPage = page(() => import('./pages/Landing'), 'LandingPage');
const NotFoundPage = page(() => import('./pages/NotFound'), 'NotFoundPage');

const HomePage = page(() => import('./pages/Home'), 'HomePage');
const MembersPage = page(() => import('./pages/Members'), 'MembersPage');
const AccountPage = page(() => import('./pages/Account'), 'AccountPage');

const CasesPage = page(() => import('./pages/Cases'), 'CasesPage');
const CaseDetailPage = page(() => import('./pages/Cases'), 'CaseDetailPage');
const Case360WorkspacePage = page(() => import('./pages/Case360Workspace'), 'Case360WorkspacePage');
const CaseChartPage = page(() => import('./pages/Cases'), 'CaseChartPage');
const JobPackPage = page(() => import('./pages/JobPack'), 'JobPackPage');

const ClinicsPage = page(() => import('./pages/Clinics'), 'ClinicsPage');
const ClinicDetailPage = page(() => import('./pages/Clinics'), 'ClinicDetailPage');
const CustomerAccountsPage = page(() => import('./pages/CustomerAccounts'), 'CustomerAccountsPage');
const CustomerAccountDetailPage = page(
  () => import('./pages/CustomerAccounts'),
  'CustomerAccountDetailPage',
);
const CatalogPage = page(() => import('./pages/Catalog'), 'CatalogPage');
const CatalogItemPage = page(() => import('./pages/Catalog'), 'CatalogItemPage');
const PriceListsPage = page(() => import('./pages/Pricing'), 'PriceListsPage');
const CommercialPage = page(() => import('./pages/Commercial'), 'CommercialPage');
const BrandingPage = page(() => import('./pages/Branding'), 'BrandingPage');
const CustomerSuccessWorkspace = page(
  () => import('./pages/CustomerSuccess'),
  'CustomerSuccessWorkspace',
);

const QueuePage = page(() => import('./pages/Queue'), 'QueuePage');
const DeskPage = page(() => import('./pages/Desk'), 'DeskPage');
const ProductionPage = page(() => import('./pages/Production'), 'ProductionPage');
const ProductionControlPage = page(
  () => import('./pages/ProductionControl'),
  'ProductionControlPage',
);
const ProductionExecutionPage = page(
  () => import('./pages/ProductionExecution'),
  'ProductionExecutionPage',
);
const SchedulingPage = page(() => import('./pages/Scheduling'), 'SchedulingPage');
const SchedulePlanPage = page(() => import('./pages/Scheduling'), 'SchedulePlanPage');
const ProductionOptimizationPage = page(() => import('./pages/ProductionOptimization'), 'ProductionOptimizationPage');
const WorkforceManagementPage = page(() => import('./pages/WorkforceManagement'), 'WorkforceManagementPage');

const InventoryPage = page(() => import('./pages/Inventory'), 'InventoryPage');
const InventoryCenterPage = page(() => import('./pages/InventoryCenter'), 'InventoryCenterPage');
const EquipmentPage = page(() => import('./pages/Equipment'), 'EquipmentPage');
const EquipmentCenterPage = page(() => import('./pages/EquipmentCenter'), 'EquipmentCenterPage');
const AssetsPage = page(() => import('./pages/Assets'), 'AssetsPage');

const ShipmentsPage = page(() => import('./pages/Shipments'), 'ShipmentsPage');
const ProcurementPage = page(() => import('./pages/Procurement'), 'ProcurementPage');
const ExceptionsPage = page(() => import('./pages/Exceptions'), 'ExceptionsPage');
const DataQualityPage = page(() => import('./pages/DataQuality'), 'DataQualityPage');
const ImportPage = page(() => import('./pages/Import'), 'ImportPage');

const FinancePage = page(() => import('./pages/Finance'), 'FinancePage');
const ReportsPage = page(() => import('./pages/Reports'), 'ReportsPage');
const SaasPage = page(() => import('./pages/Saas'), 'SaasPage');
const AnalyticsPage = page(() => import('./pages/Analytics'), 'AnalyticsPage');

const QualityCenterPage = page(() => import('./pages/QualityCenter'), 'QualityCenterPage');
const CapaPage = page(() => import('./pages/Capa'), 'CapaPage');
const CostingPage = page(() => import('./pages/Costing'), 'CostingPage');
const QualityPlansPage = page(() => import('./pages/QualityPlans'), 'QualityPlansPage');
const QualityIntelligencePage = page(
  () => import('./pages/QualityIntelligence'),
  'QualityIntelligencePage',
);
const WorkflowIntelligencePage = page(
  () => import('./pages/WorkflowIntelligence'),
  'WorkflowIntelligencePage',
);
const DocumentIntelligencePage = page(
  () => import('./pages/DocumentIntelligence'),
  'DocumentIntelligencePage',
);
const OrgStructurePage = page(() => import('./pages/OrgStructure'), 'OrgStructurePage');
const WorkflowListPage = page(() => import('./pages/WorkflowList'), 'WorkflowListPage');
const WorkflowBuilderPage = page(
  () => import('./pages/WorkflowBuilder'),
  'WorkflowBuilderPage',
);
const WorkflowInstancePage = page(
  () => import('./pages/WorkflowInstance'),
  'WorkflowInstancePage',
);
const MyTasksPage = page(() => import('./pages/MyTasks'), 'MyTasksPage');
const OnboardingPage = page(() => import('./pages/Onboarding'), 'OnboardingPage');
const SearchPage = page(() => import('./pages/Search'), 'SearchPage');
const ProductionForecastingPage = page(
  () => import('./pages/ProductionForecasting'),
  'ProductionForecastingPage',
);

const KnowledgePage = page(() => import('./pages/Knowledge'), 'KnowledgePage');
const KnowledgeAssistantPage = page(
  () => import('./pages/KnowledgeAssistant'),
  'KnowledgeAssistantPage',
);
const AcademyPage = page(() => import('./pages/Academy'), 'AcademyPage');
const AutomationsPage = page(() => import('./pages/AutomationBuilder'), 'AutomationsPage');
const AutomationBuilderPage = page(
  () => import('./pages/AutomationBuilder'),
  'AutomationBuilderPage',
);
const IntegrationsPage = page(() => import('./pages/Integrations'), 'IntegrationsPage');
const EnterpriseCenterPage = page(
  () => import('./pages/EnterpriseCenter'),
  'EnterpriseCenterPage',
);
const PartnersPage = page(() => import('./pages/Partners'), 'PartnersPage');

const NotificationsPage = page(() => import('./pages/Notifications'), 'NotificationsPage');
const WorkbenchPage = page(() => import('./pages/Workbench'), 'WorkbenchPage');
const OverviewPage = page(() => import('./pages/Overview'), 'OverviewPage');
const ExecutivePage = page(() => import('./pages/Executive'), 'ExecutivePage');
const ReleasePage = page(() => import('./pages/Release'), 'ReleasePage');
const OpsPage = page(() => import('./pages/Ops'), 'OpsPage');
const AuditPage = page(() => import('./pages/Governance'), 'AuditPage');
const RolesPage = page(() => import('./pages/Governance'), 'RolesPage');
const InvitationsPage = page(() => import('./pages/Governance'), 'InvitationsPage');
const BranchesPage = page(() => import('./pages/Governance'), 'BranchesPage');
const RecordsPage = page(() => import('./pages/Records'), 'RecordsPage');

const PortalShell = page(() => import('./pages/Portal'), 'PortalShell');
const PortalCasesPage = page(() => import('./pages/Portal'), 'PortalCasesPage');
const PortalCasePage = page(() => import('./pages/Portal'), 'PortalCasePage');
const PortalCaseWorkspacePage = page(
  () => import('./pages/Case360Workspace'),
  'PortalCaseWorkspacePage',
);
const PortalOrderPage = page(() => import('./pages/PortalOrder'), 'PortalOrderPage');
const PortalTeamPage = page(() => import('./pages/PortalTeam'), 'PortalTeamPage');
const PortalProfilePage = page(() => import('./pages/PortalProfile'), 'PortalProfilePage');
const PortalInvoicesPage = page(() => import('./pages/PortalInvoices'), 'PortalInvoicesPage');
const PortalApprovalsPage = page(() => import('./pages/PortalApprovals'), 'PortalApprovalsPage');
const PortalShipmentsPage = page(() => import('./pages/PortalShipments'), 'PortalShipmentsPage');
const PortalPrescriptionsPage = page(() => import('./pages/PortalPrescriptions'), 'PortalPrescriptionsPage');
const PortalPrescriptionDetailPage = page(() => import('./pages/PortalPrescriptions'), 'PortalPrescriptionDetailPage');
const PortalPrescriptionFillPage = page(() => import('./pages/PortalPrescriptionFill'), 'PortalPrescriptionFillPage');
const PortalPrescriptionAmendPage = page(() => import('./pages/PortalPrescriptionFill'), 'PortalPrescriptionAmendPage');
const PrescriptionTemplatesPage = page(() => import('./pages/PrescriptionTemplates'), 'PrescriptionTemplatesPage');
const PrescriptionTemplateBuilderPage = page(() => import('./pages/PrescriptionTemplateBuilder'), 'PrescriptionTemplateBuilderPage');

const CopilotPage = page(() => import('./pages/Copilot'), 'CopilotPage');
const IntakePage = page(() => import('./pages/Intake'), 'IntakePage');
const ReviewRoomPage = page(() => import('./pages/ReviewRoom'), 'ReviewRoomPage');
const CasePresentationPage = page(() => import('./pages/CasePresentation'), 'CasePresentationPage');
const CadCamPage = page(() => import('./pages/CadCam'), 'CadCamPage');

const StudioPage = page(() => import('./pages/Studio'), 'StudioPage');
const StudioCommandCenterPage = page(
  () => import('./pages/StudioCommandCenter'),
  'StudioCommandCenterPage',
);
const ToothSelectionPage = page(
  () => import('./pages/ToothSelection'),
  'ToothSelectionPage',
);
const DesignWorkspacePage = page(() => import('./pages/Design'), 'DesignWorkspacePage');
const MeshIntelligencePage = page(() => import('./pages/MeshIntelligence'), 'MeshIntelligencePage');
const PrecisionMeasurementPage = page(
  () => import('./pages/PrecisionMeasurement'),
  'PrecisionMeasurementPage',
);
const ModelComparisonPage = page(() => import('./pages/ModelComparison'), 'ModelComparisonPage');

export function App() {
  return (
    <LangProvider>
      <ThemeProvider>
        <DisplayPrefsProvider>
          <AuthProvider>
            <BrowserRouter>
              {/* Boundary sits outside Suspense so a failed page chunk (or a
                  crash inside a page) shows a recoverable message, not a blank
                  document. It clears on nav without remounting the shell; the
                  shell also wraps its own outlet boundary so a page crash keeps
                  navigation usable. */}
              <RouteErrorBoundary>
                <Suspense fallback={<LoadingScreen variant="boot" />}>
                  <Routes>
                  {/* Product shell entry: authenticated members land in their
                      workspace, everyone else starts at sign-in — like any
                      installed app. Marketing lives at /welcome. */}
                  <Route path="/" element={<Gate />} />
                  <Route path="/welcome" element={<LandingPage />} />
                  <Route path="/login" element={<LoginPage />} />
                  <Route path="/register" element={<RegisterPage />} />
                  <Route path="/forgot-password" element={<ForgotPasswordPage />} />
                  <Route path="/reset-password" element={<ResetPasswordPage />} />
                  <Route path="/confirm-email" element={<ConfirmEmailPage />} />
                  <Route path="/gate" element={<Gate />} />
                  <Route path="/invitations/accept" element={<AcceptInvitePage />} />
                  <Route
                    path="/portal"
                    element={
                      <RequireSession>
                        <RequirePortal>
                          <BrandingProvider>
                            <PortalShell />
                          </BrandingProvider>
                        </RequirePortal>
                      </RequireSession>
                    }
                  >
                    <Route index element={<PortalCasesPage />} />
                    <Route path="order" element={<PortalOrderPage />} />
                    <Route path="team" element={<PortalTeamPage />} />
                    <Route path="profile" element={<PortalProfilePage />} />
                    <Route path="invoices" element={<PortalInvoicesPage />} />
                    <Route path="approvals" element={<PortalApprovalsPage />} />
                    <Route path="shipments" element={<PortalShipmentsPage />} />
                    <Route path="prescriptions" element={<PortalPrescriptionsPage />} />
                    <Route path="prescriptions/fill/:draftId" element={<PortalPrescriptionFillPage />} />
                    <Route path="prescriptions/submissions/:submissionId" element={<PortalPrescriptionDetailPage />} />
                    <Route path="prescriptions/submissions/:submissionId/amend" element={<PortalPrescriptionAmendPage />} />
                    <Route path="cases/:caseId" element={<PortalCasePage />} />
                    <Route path="cases/:caseId/workspace" element={<PortalCaseWorkspacePage />} />
                    <Route
                      path="cases/:caseId/presentation"
                      element={<CasePresentationPage audience="clinic" />}
                    />
                  </Route>
                  <Route
                    path="/orgs/new"
                    element={
                      <RequireSession>
                        <NewOrgPage />
                      </RequireSession>
                    }
                  />
                  <Route path="/org/:orgId" element={<AppShell />}>
                    <Route index element={<HomePage />} />
                    <Route path="members" element={<MembersPage />} />
                    <Route path="account" element={<AccountPage />} />
                    <Route path="clinics" element={<ClinicsPage />} />
                    <Route path="clinics/:clinicId" element={<ClinicDetailPage />} />
                    <Route path="customer-accounts" element={<CustomerAccountsPage />} />
                    <Route
                      path="customer-accounts/:accountId"
                      element={<CustomerAccountDetailPage />}
                    />
                    <Route path="catalog" element={<CatalogPage />} />
                    <Route path="catalog/:itemId" element={<CatalogItemPage />} />
                    <Route path="cases" element={<CasesPage />} />
                    <Route path="cases/:caseId" element={<CaseDetailPage />} />
                    <Route path="cases/:caseId/workspace" element={<Case360WorkspacePage />} />
                    <Route path="intake" element={<IntakePage />} />
                    <Route path="intake/:caseId" element={<IntakePage />} />
                    <Route path="prescriptions" element={<PrescriptionTemplatesPage />} />
                    <Route path="prescriptions/:templateId" element={<PrescriptionTemplateBuilderPage />} />
                    <Route path="workflow" element={<WorkflowIntelligencePage />} />
                    <Route
                      path="cases/:caseId/presentation"
                      element={<CasePresentationPage audience="internal" />}
                    />
                    <Route path="cases/:caseId/chart" element={<CaseChartPage />} />
                    <Route path="cases/:caseId/job-pack" element={<JobPackPage />} />
                    <Route path="queue" element={<QueuePage />} />
                    <Route path="production" element={<ProductionPage />} />
                    <Route path="control-tower" element={<ProductionControlPage />} />
                    <Route path="scheduling" element={<SchedulingPage />} />
                    <Route path="scheduling/:planId" element={<SchedulePlanPage />} />
                    <Route path="production-planning" element={<ProductionOptimizationPage />} />
                    <Route path="workforce" element={<WorkforceManagementPage />} />
                    <Route path="cadcam" element={<CadCamPage />} />
                    <Route path="copilot" element={<CopilotPage />} />
                    <Route path="shipments" element={<ShipmentsPage />} />
                    <Route path="procurement" element={<ProcurementPage />} />
                    <Route path="finance" element={<FinancePage />} />
                    <Route path="reports" element={<ReportsPage />} />
                    <Route path="exceptions" element={<ExceptionsPage />} />
                    <Route path="quality" element={<DataQualityPage />} />
                    <Route path="desk" element={<DeskPage />} />
                    <Route path="release" element={<ReleasePage />} />
                    <Route path="imports" element={<ImportPage />} />
                    <Route path="assets" element={<AssetsPage />} />
                    <Route path="documents" element={<DocumentIntelligencePage />} />
                    <Route path="documents/:documentId" element={<DocumentIntelligencePage />} />
                    <Route path="forecasting" element={<ProductionForecastingPage />} />
                    <Route path="notifications" element={<NotificationsPage />} />
                    <Route path="work" element={<WorkbenchPage />} />
                    <Route path="overview" element={<OverviewPage />} />
                    <Route path="overview/executive" element={<ExecutivePage />} />
                    <Route path="ops" element={<OpsPage />} />
                    <Route path="price-lists" element={<PriceListsPage />} />
                    <Route path="commercial" element={<CommercialPage />} />
                    <Route path="branding" element={<BrandingPage />} />
                    <Route path="customer-success" element={<CustomerSuccessWorkspace />} />
                    <Route path="inventory" element={<InventoryPage />} />
                    <Route path="inventory-center" element={<InventoryCenterPage />} />
                    <Route path="execution-center" element={<ProductionExecutionPage />} />
                    <Route path="equipment" element={<EquipmentPage />} />
                    <Route path="equipment-center" element={<EquipmentCenterPage />} />
                    <Route
                      path="equipment-center/:equipmentId"
                      element={<EquipmentCenterPage />}
                    />
                    <Route path="knowledge" element={<KnowledgePage />} />
                    <Route path="knowledge-assistant" element={<KnowledgeAssistantPage />} />
                    <Route path="automations" element={<AutomationsPage />} />
                    <Route path="automations/:automationId" element={<AutomationBuilderPage />} />
                    <Route path="integrations" element={<IntegrationsPage />} />
                    <Route path="quality-center" element={<QualityCenterPage />} />
                    <Route path="quality-plans" element={<QualityPlansPage />} />
                    <Route path="capa" element={<CapaPage />} />
                    <Route path="costing" element={<CostingPage />} />
                    <Route path="quality-intelligence" element={<QualityIntelligencePage />} />
                    <Route path="enterprise" element={<EnterpriseCenterPage />} />
                    <Route path="academy" element={<AcademyPage />} />
                    <Route path="analytics" element={<AnalyticsPage />} />
                    <Route path="partners" element={<PartnersPage />} />
                    <Route path="subscription" element={<SaasPage />} />
                    <Route path="roles" element={<RolesPage />} />
                    <Route path="invitations" element={<InvitationsPage />} />
                    <Route path="branches" element={<BranchesPage />} />
                    <Route path="audit" element={<AuditPage />} />
                    <Route path="records" element={<RecordsPage />} />
                    <Route path="studio" element={<StudioPage />} />
                    <Route path="studio-home" element={<StudioCommandCenterPage />} />
                    <Route path="tooth-map" element={<ToothSelectionPage />} />
                    <Route path="design/:caseId" element={<DesignWorkspacePage />} />
                    <Route
                      path="assets/:assetId/intelligence"
                      element={<MeshIntelligencePage />}
                    />
                    <Route
                      path="cases/:caseId/measure/:assetId"
                      element={<PrecisionMeasurementPage />}
                    />
                    <Route path="assets/:assetId/compare" element={<ModelComparisonPage />} />
                    <Route path="reviews/new" element={<ReviewRoomPage />} />
                    <Route path="reviews/:sessionId" element={<ReviewRoomPage />} />
                    <Route path="org-structure" element={<OrgStructurePage />} />
                    <Route path="org-structure/:unitId" element={<OrgStructurePage />} />
                    <Route path="workflows" element={<WorkflowListPage />} />
                    <Route path="workflows/:definitionId" element={<WorkflowBuilderPage />} />
                    <Route
                      path="workflow-instances/:instanceId"
                      element={<WorkflowInstancePage />}
                    />
                    <Route path="tasks" element={<MyTasksPage />} />
                    <Route path="onboarding" element={<OnboardingPage />} />
                    <Route path="search" element={<SearchPage />} />
                    {/* Unknown module/record path keeps the shell and shows a real 404. */}
                    <Route path="*" element={<NotFoundPage />} />
                  </Route>
                  <Route path="*" element={<NotFoundPage />} />
                </Routes>
                </Suspense>
              </RouteErrorBoundary>
            </BrowserRouter>
          </AuthProvider>
        </DisplayPrefsProvider>
      </ThemeProvider>
    </LangProvider>
  );
}
