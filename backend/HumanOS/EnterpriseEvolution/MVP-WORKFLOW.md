# MVP Workflow and Build Order

Reference document for the Enterprise Evolution MVP application/service layer
(API design), built on top of the schema in this folder. Each numbered step is
a single business operation that must be implemented as one atomic database
transaction — all listed writes succeed together, or none do.

This is not a database table. It is the sequence of operations the services/
API layer must implement next, using the 7 business tables + `audit.AuditEvent`
already built:

- `cm.TransformationInitiative`
- `cm.ChangeNarrativeVersion`
- `cm.ChangeScope`
- `cm.TargetBehavior`
- `cm.OutcomeMetric`
- `cm.ChangeDecision`
- `evidence.EvidenceItem`
- `audit.AuditEvent` (shared; written alongside nearly every step)

| Step | Business operation | Atomic writes |
|---|---|---|
| 1 | Create change | `TransformationInitiative` + `AuditEvent`. |
| 2 | Create draft narrative | `ChangeNarrativeVersion` v1 + update `TransformationInitiative.CurrentDraftNarrativeVersionId` + `AuditEvent`. |
| 3 | Define scope and behavior | `ChangeScope` + `TargetBehavior` rows + `AuditEvent`. |
| 4 | Define success | `OutcomeMetric` rows for cycle time, loss rate, model performance, capacity, and customer experience. |
| 5 | Attach evidence | `EvidenceItem` rows linked to narrative, outcome metric, or decision. |
| 6 | Submit narrative | Version → `IN_REVIEW` + submission metadata + `AuditEvent`. |
| 7 | Record decision | `ChangeDecision` + conditions/evidence + `AuditEvent`. |
| 8 | Approve | Version → `APPROVED` + update `TransformationInitiative.CurrentApprovedNarrativeVersionId` + `AuditEvent`. |
| 9 | Revise later | Create new version; do not overwrite the approved version (approved versions are immutable). |

## Notes for implementation

- Steps 3, 4, and 5 are not strictly sequential — they can be edited/iterated
  in any order while the narrative version is still `DRAFT`.
- Steps 2 and 8 are why `TransformationInitiative` carries direct
  `CurrentDraftNarrativeVersionId`/`CurrentApprovedNarrativeVersionId` pointers:
  those columns are updated in the same transaction that creates/approves the
  version, not as a separate step.
- Step 9 confirms the immutability rule already enforced on
  `ChangeNarrativeVersion`: once `APPROVED`, a version is never edited — a new
  version row is created instead, linked via `SupersedesVersionId`.
- Nearly every step writes an `AuditEvent` row — this is the application-level
  contract that makes the shared, append-only audit table meaningful (see
  `Audit/Models/AuditEvent.cs`).
