# UAT-11 Multi-Branch Access (Batch99 closure)

Purpose: branch scoping without tenant leakage. Actors: owner, branch-scoped members. Entry: branches/enterprise pages. API: branch create/deactivate, member scoping, branch-attributed procurement/production; OrganizationService/EnterpriseService; records Branch/Membership.BranchId/CaseBranchTransfer.
Expected: cross-branch visibility enforced, finance attribution per branch, cross-org blind denial. Actual: EXECUTED live (batch97 E2E-10 4/4) + enterprise suites. Branches are routing scopes, never security boundaries fragmenting OrgId.
