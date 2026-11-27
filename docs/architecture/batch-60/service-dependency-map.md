# Service Dependency Map (Verified From Constructors + Call Sites)

```mermaid
graph TD
    Api[Api endpoints<br/>18 files]
    PortalSvc[PortalService]
    CaseSvc[CaseService]
    CatalogSvc[CatalogService]
    DigitalSvc[DigitalAssetService]
    ImportSvc[ImportService]
    ExceptionSvc[ExceptionService]
    FeedbackSvc[FeedbackService]
    AuthSvc[AuthService]
    OtpSvc[OtpService]
    ProdSvc[ProductionService]
    FinSvc[FinanceService]
    InvSvc[InventoryService]
    ProcSvc[ProcurementService]
    OpsSvc[OpsService]
    Copilot[LaboratoryCopilotService]
    Stores[(Port stores<br/>~60 interfaces<br/>+ EF impls)]

    Api --> CaseSvc
    Api --> ProdSvc
    Api --> FinSvc
    PortalSvc --> CaseSvc
    PortalSvc --> CatalogSvc
    PortalSvc --> DigitalSvc
    ImportSvc --> CatalogSvc
    ExceptionSvc --> FeedbackSvc
    AuthSvc --> OtpSvc
    CaseSvc --> Stores
    ProdSvc --> Stores
    FinSvc --> Stores
    InvSvc --> Stores
    ProcSvc --> Stores
    Copilot --> Stores
    OpsSvc --> Stores
```

Hubs (most depended-upon through stores): `ICaseStore`, `ICaseHistoryStore`, `IOrganizationStore`, `IMembershipStore`, `IAuditWriter`, `IUnitOfWork`. Bottleneck assessment: no runtime bottleneck — dependencies are interface-based stores over indexed tables; the only fan-in risk is conceptual (ProductionService's 15 deps), rated P3 (see debt register). No cycles (build-enforced). No DbContext leakage outside Infrastructure stores. Background path: `IJobQueue`/`IOutboxWriter` → workers (no service depends on workers; handlers resolve per-scope).
