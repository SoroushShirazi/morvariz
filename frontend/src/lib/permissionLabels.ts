// Human labels for every permission scope in PermissionCatalog.All
// (src/DentalLab.Application/Identity/PermissionCatalog.cs). The server catalog
// is authoritative; this map is the single client-side scope → dictionary key
// table. `scripts/check-permissions.mjs` fails when a catalog scope is missing
// here or when a referenced dictionary key is absent from any locale, so adding
// a backend scope means updating the catalog, this map, and all four dictionaries.
//
// Behavior, not vocabulary: labels say what the permission lets a person do
// ("Issue a refund"), never the machine scope. Unknown scopes resolve to null so
// callers can show the honest technical string instead of inventing a label.
//
// External partner API scopes (PartnerEcosystem.PartnerScopes: partner.*) are a
// separate vocabulary with their own approval flow and are not membership
// permissions; they are intentionally not part of this catalog map.
import type { Dict } from '../i18n/strings';

export const PERMISSION_LABELS: Record<string, string> = {
  // Cases and orders
  'cases.read': 'perm_cases_read',
  'cases.create': 'perm_cases_create',
  'cases.update': 'perm_cases_update',
  'cases.cancel': 'perm_cases_cancel',
  'cases.assign': 'perm_cases_assign',
  'cases.export': 'perm_cases_export',
  'orders.approve': 'perm_orders_approve',

  // Catalog and pricing
  'catalog.read': 'perm_catalog_read',
  'catalog.manage': 'perm_catalog_manage',
  'catalog.retire': 'perm_catalog_retire',
  'catalog.export': 'perm_catalog_export',
  'pricing.read': 'perm_pricing_read',
  'pricing.manage': 'perm_pricing_manage',
  'pricing.approve': 'perm_pricing_approve',

  // Digital assets
  'assets.read': 'perm_assets_read',
  'assets.upload': 'perm_assets_upload',
  'assets.version': 'perm_assets_version',
  'assets.delete': 'perm_assets_delete',
  'assets.share': 'perm_assets_share',
  'assets.retention-manage': 'perm_assets_retention_manage',
  'assets.download': 'perm_assets_download',

  // Workflow, organization and production
  'workflow.read': 'perm_workflow_read',
  'workflow.manage': 'perm_workflow_manage',
  'workflow.publish': 'perm_workflow_publish',
  'workflow.execute': 'perm_workflow_execute',
  'workflow.assign': 'perm_workflow_assign',
  'org.structure.read': 'perm_org_structure_read',
  'org.structure.manage': 'perm_org_structure_manage',
  'production.assign': 'perm_production_assign',
  'production.export': 'perm_production_export',

  // Scheduling, tasks and meetings
  'scheduling.read': 'perm_scheduling_read',
  'scheduling.manage': 'perm_scheduling_manage',
  'scheduling.approve': 'perm_scheduling_approve',
  'scheduling.publish': 'perm_scheduling_publish',
  'tasks.read': 'perm_tasks_read',
  'tasks.create': 'perm_tasks_create',
  'tasks.update': 'perm_tasks_update',
  'tasks.cancel': 'perm_tasks_cancel',
  'tasks.assign': 'perm_tasks_assign',
  'meetings.read': 'perm_meetings_read',
  'meetings.organize': 'perm_meetings_organize',
  'meetings.cancel': 'perm_meetings_cancel',
  'minutes.approve': 'perm_minutes_approve',

  // Design, collaboration and messages
  'design.read': 'perm_design_read',
  'design.upload': 'perm_design_upload',
  'design.review': 'perm_design_review',
  'design.decide': 'perm_design_decide',
  'portal.approve': 'perm_portal_approve',
  'messages.internal': 'perm_messages_internal',
  'messages.customer': 'perm_messages_customer',

  // Quality and CAPA
  'quality.read': 'perm_quality_read',
  'quality.inspect': 'perm_quality_inspect',
  'quality.override': 'perm_quality_override',
  'quality.plans.manage': 'perm_quality_plans_manage',
  'quality.plans.approve': 'perm_quality_plans_approve',
  'quality.review': 'perm_quality_review',
  'quality.release': 'perm_quality_release',
  'quality.export': 'perm_quality_export',
  'capa.manage': 'perm_capa_manage',
  'capa.read': 'perm_capa_read',
  'capa.review': 'perm_capa_review',
  'capa.rootcause.review': 'perm_capa_rootcause_review',
  'capa.actions.approve': 'perm_capa_actions_approve',
  'capa.effectiveness.verify': 'perm_capa_effectiveness_verify',
  'capa.close': 'perm_capa_close',
  'capa.reopen': 'perm_capa_reopen',
  'capa.analytics': 'perm_capa_analytics',
  'capa.export': 'perm_capa_export',
  'capa.settings.manage': 'perm_capa_settings_manage',
  'capa.containment.approve': 'perm_capa_containment_approve',

  // Inventory and procurement
  'inventory.read': 'perm_inventory_read',
  'inventory.item.manage': 'perm_inventory_item_manage',
  'inventory.receive': 'perm_inventory_receive',
  'inventory.adjust': 'perm_inventory_adjust',
  'inventory.reserve': 'perm_inventory_reserve',
  'inventory.consume': 'perm_inventory_consume',
  'inventory.export': 'perm_inventory_export',
  'inventory.count.perform': 'perm_inventory_count_perform',
  'inventory.count.approve': 'perm_inventory_count_approve',
  'inventory.valuation.read': 'perm_inventory_valuation_read',
  'inventory.warehouse.manage': 'perm_inventory_warehouse_manage',
  'inventory.receipt.approve': 'perm_inventory_receipt_approve',
  'inventory.batch.manage': 'perm_inventory_batch_manage',
  'inventory.quarantine.manage': 'perm_inventory_quarantine_manage',
  'inventory.quarantine.release': 'perm_inventory_quarantine_release',
  'inventory.recall.manage': 'perm_inventory_recall_manage',
  'inventory.recall.close': 'perm_inventory_recall_close',
  'inventory.traceability.read': 'perm_inventory_traceability_read',
  'inventory.replenishment.manage': 'perm_inventory_replenishment_manage',
  'inventory.storage.record': 'perm_inventory_storage_record',
  'inventory.storage.manage': 'perm_inventory_storage_manage',
  'inventory.adjust.approve': 'perm_inventory_adjust_approve',
  'procurement.request': 'perm_procurement_request',
  'procurement.approve': 'perm_procurement_approve',
  'procurement.order': 'perm_procurement_order',

  // Equipment and maintenance
  'equipment.read': 'perm_equipment_read',
  'equipment.manage': 'perm_equipment_manage',
  'equipment.retire': 'perm_equipment_retire',
  'maintenance.execute': 'perm_maintenance_execute',
  'downtime.record': 'perm_downtime_record',
  'equipment.calibrate.approve': 'perm_equipment_calibrate_approve',
  'equipment.return-to-service': 'perm_equipment_return_to_service',

  // Finance
  'finance.read': 'perm_finance_read',
  'finance.quote': 'perm_finance_quote',
  'finance.invoice.issue': 'perm_finance_invoice_issue',
  'finance.payment.record': 'perm_finance_payment_record',
  'finance.payment.allocate': 'perm_finance_payment_allocate',
  'finance.credit.issue': 'perm_finance_credit_issue',
  'finance.refund': 'perm_finance_refund',
  'finance.export': 'perm_finance_export',

  // Shipping, CRM and support
  'shipping.read': 'perm_shipping_read',
  'shipping.dispatch': 'perm_shipping_dispatch',
  'shipping.confirm': 'perm_shipping_confirm',
  'shipping.claim-manage': 'perm_shipping_claim_manage',
  'shipping.export': 'perm_shipping_export',
  'crm.read': 'perm_crm_read',
  'crm.write': 'perm_crm_write',
  'crm.deactivate': 'perm_crm_deactivate',
  'crm.export': 'perm_crm_export',
  'support.manage': 'perm_support_manage',
  'support.assign': 'perm_support_assign',

  // Notifications, automation and AI
  'notifications.read': 'perm_notifications_read',
  'notifications.manage-templates': 'perm_notifications_manage_templates',
  'notifications.broadcast': 'perm_notifications_broadcast',
  'automation.read': 'perm_automation_read',
  'automation.manage': 'perm_automation_manage',
  'automation.disable': 'perm_automation_disable',
  'automation.approve-gate': 'perm_automation_approve_gate',
  'automation.export': 'perm_automation_export',
  'ai.read': 'perm_ai_read',
  'ai.execute': 'perm_ai_execute',
  'ai.approve-actions': 'perm_ai_approve_actions',

  // Reporting, knowledge and subscription
  'reports.view': 'perm_reports_view',
  'reports.schedule': 'perm_reports_schedule',
  'reports.export': 'perm_reports_export',
  'reports.manage': 'perm_reports_manage',
  'knowledge.read': 'perm_knowledge_read',
  'knowledge.manage': 'perm_knowledge_manage',
  'knowledge.verify': 'perm_knowledge_verify',
  'knowledge.approve': 'perm_knowledge_approve',
  'subscription.view': 'perm_subscription_view',
  'billing.manage': 'perm_billing_manage',
  'saas.read': 'perm_saas_read',
  'saas.manage': 'perm_saas_manage',

  // Integrations, partners and imports
  'integrations.read': 'perm_integrations_read',
  'integrations.manage': 'perm_integrations_manage',
  'integrations.revoke': 'perm_integrations_revoke',
  'imports.execute': 'perm_imports_execute',
  'webhooks.manage': 'perm_webhooks_manage',
  'partners.read': 'perm_partners_read',
  'partners.manage': 'perm_partners_manage',

  // People, roles and administration
  'users.read': 'perm_users_read',
  'users.invite': 'perm_users_invite',
  'users.manage': 'perm_users_manage',
  'users.suspend': 'perm_users_suspend',
  'roles.manage': 'perm_roles_manage',
  'ownership.transfer': 'perm_ownership_transfer',
  'organization.manage': 'perm_organization_manage',
  'branches.manage': 'perm_branches_manage',
  'users.export': 'perm_users_export',
  'audit.read': 'perm_audit_read',
  'audit.export': 'perm_audit_export',
  'retention.manage': 'perm_retention_manage',
  'platform.admin': 'perm_platform_admin',

  // Clinic portal, branding and customer success
  'portal.read': 'perm_portal_read',
  'portal.orders.create': 'perm_portal_orders_create',
  'portal.files.upload': 'perm_portal_files_upload',
  'portal.revision.request': 'perm_portal_revision_request',
  'portal.communicate': 'perm_portal_communicate',
  'portal.profile.manage': 'perm_portal_profile_manage',
  'portal.users.manage': 'perm_portal_users_manage',
  'portal.invoices.read': 'perm_portal_invoices_read',
  'portal.payments.read': 'perm_portal_payments_read',
  'branding.read': 'perm_branding_read',
  'branding.manage': 'perm_branding_manage',
  'customer-success.read': 'perm_customer_success_read',

  // Module 06: workforce and skills management
  'workforce.read': 'perm_workforce_read',
  'workforce.manage': 'perm_workforce_manage',
  'workforce.skills.manage': 'perm_workforce_skills_manage',
  'workforce.assess': 'perm_workforce_assess',
  'workforce.verify': 'perm_workforce_verify',
  'workforce.availability.manage': 'perm_workforce_availability_manage',
  'workforce.development.manage': 'perm_workforce_development_manage',
  'workforce.documents.read': 'perm_workforce_documents_read',
  'workforce.export': 'perm_workforce_export',

  // Module 09: job costing and profitability
  'costing.read': 'perm_costing_read',
  'costing.settings.manage': 'perm_costing_settings_manage',
  'costing.policies.manage': 'perm_costing_policies_manage',
  'costing.policies.approve': 'perm_costing_policies_approve',
  'costing.rates.manage': 'perm_costing_rates_manage',
  'costing.rates.approve': 'perm_costing_rates_approve',
  'costing.estimates.manage': 'perm_costing_estimates_manage',
  'costing.estimates.approve': 'perm_costing_estimates_approve',
  'costing.entries.manual': 'perm_costing_entries_manual',
  'costing.entries.approve': 'perm_costing_entries_approve',
  'costing.entries.adjust': 'perm_costing_entries_adjust',
  'costing.labor.record': 'perm_costing_labor_record',
  'costing.labor.approve': 'perm_costing_labor_approve',
  'costing.equipment.record': 'perm_costing_equipment_record',
  'costing.equipment.approve': 'perm_costing_equipment_approve',
  'costing.overhead.manage': 'perm_costing_overhead_manage',
  'costing.overhead.approve': 'perm_costing_overhead_approve',
  'costing.overhead.run': 'perm_costing_overhead_run',
  'costing.adjustments.approve': 'perm_costing_adjustments_approve',
  'costing.finalize': 'perm_costing_finalize',
  'costing.reopen': 'perm_costing_reopen',
  'costing.profitability.read': 'perm_costing_profitability_read',
  'costing.analytics': 'perm_costing_analytics',
  'costing.export': 'perm_costing_export',
};

/** Localized label for a permission scope, or null when the scope is unknown
 * (or the running build has no dictionary key for it). Callers keep the raw
 * scope visible in a title/tooltip so technical citations stay possible. */
export function permissionLabel(t: Dict, scope: string): string | null {
  const key = PERMISSION_LABELS[scope];
  if (key === undefined) return null;
  const labels = t as unknown as Record<string, string | undefined>;
  return labels[key] ?? null;
}
