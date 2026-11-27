# Complete Product Domain Map (Batch97 — generated from source)

23 Domain modules → Application services (public-method counts) → 31 endpoint maps → 50+ pages:

- Analytics (1 entity) → ReportQuality 4, Executive 4, Q/M/F 6, C/S/B 3 → MapAnalytics → AnalyticsPage
- Cases (11) → Case 20, Production 28, SupportDesk 10, Manufacturing 5, Handoff/Approval/Revision/SavedView 4 each, QualityObs 2, CaseOps 2, Preflight 1, Chart 1 → MapCases → Cases/CaseDetail/Chart/JobPack/Queue/Production pages
- Catalog (1) → Catalog 7, Pricing 8 → MapCrm(price-lists?) → Catalog/PriceLists pages
- Crm (4) → Crm 11, Contact 5, Timeline 3, Onboarding 2, Relationship 1, Commercial 1 → MapCrm/MapCustomer → Clinics/ClinicDetail
- Dispatch (1) → Shipment 9 → MapShipments → Shipments
- Equipment (2) → Equipment 17 → MapEquipment → Equipment
- Feedback (1) → Feedback 3 → (Desk threads)
- Files (1) → DigitalAsset 11 → MapAssets(MapFiles?) → Assets
- Finance (1) → Finance 8 → MapFinance → Finance/Reports
- Governance (1) → Insights 14, Services 10 → MapGovernance/MapGovernanceRecords → Records/Governance pages
- Identity (4) → Auth 13, Membership 12, Organization 9, Skill 7, Role 6, Leave 6, Otp 2, HomeLayout 2 → MapAuth → Members/Roles/Invitations/Account
- Import (1) → Import 4 → MapImports → Import
- Integration (2) → Subscription 9, Partner 7, PartnerApi 7, Integration 6, Job 5, Exchange 4 → MapIntegration/MapPartners/MapPartnerV1 → Integrations/Partners
- Inventory (1) → Inventory 23, DemandOutlook 1 → MapInventory → Inventory
- Knowledge (2) → TechDoc 16, Product 5, Manufacturer 4, Advisor 2 → MapKnowledge → Knowledge
- Notifications (1) → Notification 5 → MapNotifications → Notifications
- Organization (1) → via Identity.OrganizationService 9 → (Branches/Audit in Governance pages)
- Procurement (2) → Procurement 18, SupplyServices 6, SupplyInsights 4, SupplierIntel 1 → MapProcurement/MapSupply → Procurement
- Quality (2) → Template 11, Investigation 9, NCR 6, Hold 3, Genealogy 3, Metrics 1 → MapQuality → QualityCenter/DataQuality
- Saas (1) → Tenant 4, Export 5, Entitlement 5, Subscription 3, Usage 1 → MapSaas → SaasPage
- Studio (1) → Studio 4 → MapStudio → Studio (lazy three.js)
- Workforce (1) → AssessmentAuth 12, SkillTraining 8 → MapWorkforce → Academy
- App-only: AI, Audit, Enterprise, Events, Exceptions, Ops, Outbox, Portal, Queue, Tenancy, Workbench (composition, no new tables except Audit/Outbox)

DB: 149 tables / 26 schemas (cases 33, identity 29, governance 10, integration 8, procurement 7, knowledge 6, quality 6, crm 5, equipment 5, saas 4, …). Overlap: none duplicated — each business operation has one owning service (e.g., receipts only in ReceivingService; subscription only in SaasSubscriptionService vs webhook SubscriptionService — names differ, domains disjoint).
