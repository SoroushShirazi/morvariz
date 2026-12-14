# Service Caller Map (Batch101)

Endpoint→service: 31 `Map*` groups each call 1 owning service (verified by map-file inspection). Service→service reads: EnterpriseService/ExecutiveService/CaseOps/Report/Portal/Workbench compose read-only views (no write fan-out). Service→store: owning stores only (no cross-access). Job/relay→scoped services per batch. No caller was found bypassing ownership; DI registrations match ctor requirements (zero missing).
