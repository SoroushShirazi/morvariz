# Phase 35 — Operations

## Review an inspection result

1. Open **Quality center → Inspection review**.
2. Select a pending inspection. Verify Case/task identity, verdict, reason,
   inspector and pinned template revision.
3. If the template requires evidence, confirm each required checklist item has
   an observation with an evidence asset.
4. Enter a review note and choose **Approve result**, **Reject result** or
   **Request changes**.
5. Approval does not release the product. It only confirms the recorded result.

An inspector who is not the organization owner cannot approve their own result.
If the result is rejected/changes requested, the inspection stays in the queue
and cannot be used as approved final-inspection evidence.

## Evaluate product quality release

1. Open **Quality center → Product release**.
2. Enter the Case ID and choose **Evaluate readiness**.
3. Review every check. Blocked checks identify their source domain, record and
   required state. Common blockers: no final inspection, pending review, open NCR,
   active hold, unverified corrective action, open production task.
4. A release cannot be requested while the decision is Blocked or Unknown.

## Request and approve release

1. With `quality.inspect`, enter a decision note and choose **Request release**.
2. A Pending release is created; repeated requests return the existing pending
   record.
3. With `quality.override` and a different identity (or owner), choose **Approve
   release** or **Reject release**.
4. Approval re-evaluates live readiness. If a hold, NCR or review state changed,
   approval is rejected with the current blockers.
5. Approved release is a quality authorization only. Shipment dispatch remains
   in the shipment workflow.

## Restrict a released product

1. Open the approved release row.
2. Enter a restriction reason and choose **Restrict release**.
3. The release becomes Restricted; the original request/approval fields remain.
4. Apply the appropriate Case/Task/Lot hold through Quality Holds. Restriction
   alone does not create a hold automatically.

## Escalation

Use the existing Quality Center NCR/hold workflows. Phase 35 did not add
notification or escalation automation; source quality decisions remain audited.
