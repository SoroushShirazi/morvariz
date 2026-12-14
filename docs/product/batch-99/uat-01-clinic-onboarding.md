# UAT-01 Clinic Onboarding & First Prescription (Batch99 closure)

Purpose: authorized clinic user reaches a submitted case. Preconditions: org + clinic + roster dentist + Dentist invite accepted (portal membership). Actor/perm: clinic user `portal.orders.create` (own clinic). Entry: `/portal` → order wizard. API: POST invitations → accept → POST cases → submit; services Auth/Membership/Crm/CaseService; records Invitation/Membership/Case/CaseEvent.
Expected: stored identity+revision+org+files; case Submitted; events. Actual: EXECUTED live (batch97 4/4: contact General, dentist, invite-accept, item, submit, events>0) + portal wizard 8/8. Gap: clinical-judgment parts HUMAN; file-attach covered separately.
