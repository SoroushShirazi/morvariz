# Feature 39 — SECURITY.md

## Threat model

Clinic and laboratory users share cases, but internal laboratory content
(sessions pinned to internal assets, staff identities, internal notes,
unshared files) must never reach the clinic through API, notification,
history, search, counts or real-time payloads. Clinic A must never reach
Clinic B's resources by id guessing.

## Controls

1. **Authentication**: all endpoints `RequireAuthorization`; portal routes
   additionally require `perm:portal.read` (`portal.orders.create` for ticket
   creation). Anonymous → 401.
2. **Server-side clinic scope**: `PortalClinicId` is re-read from the
   `DentistPortalScope` row on every request (membership + token version
   revalidated). No client-supplied clinic id is trusted.
3. **Case ownership**: own-clinic check on every read and write; blind 404s
   for foreign/other-clinic/unknown ids.
4. **Participation gate**: session/item/comment/annotation reads require an
   active (non-removed) participant row; writes additionally require
   `Joined` (except join itself, which requires an invitation row).
5. **Asset visibility gate**: session access and annotation targets require
   a portal-visible case link (or the caller's own upload for creation).
6. **Account gates**: closed accounts lose reads; read-only accounts lose
   all content mutations (new test `Portal_ReadOnly_Account_Can_View_But_Not_Contribute`).
7. **Staff/clinic separation**: no portal scope → portal endpoints 403; no
   lab permission → staff collaboration endpoints 403 (new test
   `Portal_Staff_Only_Actions`).
8. **Projection hygiene**: portal DTOs expose `isMine`/`side` only — no
   membership ids, user ids, uploader identities, or internal reasons.
9. **Notification privacy**: inbox filters Tracking ∪ Collaboration per row
   through `CanAccessSessionAsync`/`CanAccessTicketAsync`; targeted SSE
   delivery only to listed memberships; `ticket-waiting` fans out only to
   the ticket clinic's active portal users.
10. **Content safety**: comment/annotation/ticket/reason lengths enforced
    server-side; file uploads keep the existing pipeline validation
    (type/size/signature); no executable exposure; downloads stay behind
    authorized endpoints; no predictable public links.

## IDOR verification (integration tests, real SQL)

- Other clinic: session list empty on own scope; direct session/ticket/
  annotation/history/file access → 404 (`Participation_Gated`,
  `Ticket_List_Create_Respond`, `Annotation_Crud`, `History_Files_Participants`).
- Internal asset: invited participant still gets 404
  (`Cannot_See_Session_Pinned_To_Internal_Asset`).
- Note attachment: unknown asset id → 404, never linked
  (`Note_With_Attachment_Requires_Visible_Case_File`).
- Approval version binding + isolation (`Approval_Decision_Is_Version_Bound`).
- SSE: targeted hint reaches the invited clinic; revoked scope stops the
  stream (integration + Feature 37 revocation test).
- E2E browser: dentist A opening dentist B's case sees the not-found state;
  screenshots `collab-isolation-fa.png`.

## Non-goals / no new attack surface

No public/anonymous collaboration URLs, no external sharing links, no new
auth mechanism, no email/SMS content (in-app notifications only), no patient
records in collaboration payloads (patientRef only where the portal already
shows it).
