# Workflow Integrations (Workbench × Modules)

All navigation targets are existing authorized routes; all actions are existing endpoints.
Nothing here duplicates a detail page or reimplements a transition.

| Source | Workbench surface | Continues at |
|---|---|---|
| Production task (assigned, any active status) | My-tasks buckets, expand → case link | Case 360° `/cases/{id}`; Start via `/tasks/{id}/start` |
| Rework task | My-rework bucket (reason varies by status) | Same as tasks |
| Support ticket (owned, active) | My-tickets buckets | Case link (desk pattern); Start via `/tickets/{id}/start` |
| Assigned case (Accepted/Submitted) | My-cases bucket (real case number) | Case 360° |
| Open review on my case | My-reviews bucket (request Body excerpt) | Case link; resolve/reject on the case page |
| Notifications (unread/recent) | Notifications card → inbox | Batch68 inbox (`/notifications`) |
| Case 360° (Batch66) | Open-record links from every expanded row | No timeline duplication |
| Asset Library / Studio (Batch65/67) | Not embedded; case page owns file access | No second viewer |

## Concurrency & integrity preserved
Task/ticket start honors existing state machines (server validates; 409 → refresh + explain).
QC history stays append-only (no workbench writes to inspections). Design pin/version state
untouched. Suspended orgs: workbench reads allowed (scoped reads); start actions blocked
server-side by the existing write gates (403 surfaces honestly).
