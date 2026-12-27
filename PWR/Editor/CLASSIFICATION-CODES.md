# PWR Database Editor Master Classification Catalogue

The single source of fixed numerical classification definitions is [DatabaseClassificationCatalog.cs](DatabaseClassificationCatalog.cs). Its `All` index exposes the documented sets by category and field. Worker and company consumers now reference the master catalogue directly; the redundant WorkerEditorLookups, WorkerDropdownCatalog, CompanyRecordLookups and unused WorkerBodyTypeCatalog files have been removed. Contract and individual editor binding properties continue to delegate to the master without their own fixed definitions. New classifications and corrections belong in the master catalogue. Existing WPF bindings are unchanged.

A classification ID belongs to a field or category, not to one universal numeric sequence. For example, Economy code 1 and Chemistry code 1 mean different things. Keep sparse codes, null sentinels, actual numeric ranges, and field-specific region/month codes intact. Dynamic record UIDs (workers, companies, events, titles, attributes, etc.) remain queries/reference data, not fixed code lists.

## Database Details

Economy and Wrestling Industry use the original PWR DatabaseDetailsLookups codes. These are separate fields with the same fixed classification options, so they can be configured independently. 0 Random, 1 High and Rising, 2 High and Falling, 3 Average and Rising, 4 Average and Falling, 5 Low and Rising, 6 Low and Falling. Area Status is 0 Inactive, 1 Active. Independent Show Frequency is 0 None, 1 Very Infrequent, 2 Infrequent, 3 Average, 4 Frequent, 5 Very Frequent. Restricted Areas uses the approved 0 None, 1 Partial, 2 Full. The Database Details button now opens the existing full-screen editor with a designer preview. The storage adapter supports the current 69-field tblDatabaseInfo layout, earlier wide singleton tblInfo/tblGameAreaStatus layout, and older tblDatabaseDetails layout when all named columns are present. Saves are transactional and change only edited fields on existing rows; a missing, incompatible or multi-row schema is rejected instead of being silently rewritten. No economic cycle rules or MDB schema migrations are introduced.

## Previous reconciliation notes

This change restores confirmed persisted code/label mappings in the editor, using the approved gameplay enum values and original PWR storage catalogues as documented in the December 27 classification audit. Repeated production, company-size, closure and commercial significance lists now have a single source. The existing Access field types and table structure are unchanged. Event type 3 is recognized as Joint Promotion in the event definition; the full joint-promotion negotiation and booking flow is not implemented by this classification change.

## Existing MDB records

Back up every database before using the corrected editor. No MDB was changed by this commit. A valid numeric code may have been given a different meaning by the old editor; for example, chemistry 1 was displayed as Poor even though its approved meaning is Great. It is impossible to determine a user's intended meaning from overlapping codes alone. Do not run an automatic offset or bulk conversion. Reconcile records created with the erroneous editor separately, using their original intended meaning. Out-of-range codes are rejected on save rather than clamped to a different classification. Neutral chemistry code 3 remains a legacy starting-database classification and does not create an active gameplay chemistry effect. Fan Success and training/facilities are actual 0–100 scores. Commentary Experience stores a 1–4 classification.

## Reconciled against original approved specifications

The original design specifications, not implementation TODOs, are authoritative for approved classifications.

* Worker Popularity 024 and Worker Morale 026: Incident Significance 1 Insignificant, 2 Minor, 3 Moderate, 4 Significant, 5 Major, 6 Exceptional, 7 Phenomenal. Starting Morale uses these IDs, including suggested significance and the Moderate default. Morale class IDs are unchanged.
* Original Storylines specification: Minor, Standard, Major. Preserve existing editor IDs 1, 2, 3 and remove the unsupported Main Event option. All six approved statuses are available: existing 1 Active, 2 On Hold, 3 Completed (previously Concluded), plus Draft 0, Abandoned 4 and Transitioned 5, matching the existing gameplay enum. The retrieved design specifies labels but does not print all storage IDs, so extending the existing storage list using the compatible gameplay enum is an implementation choice, not a newly approved classification.
* Original podcast specification: Weekly, Every Two Weeks, Monthly, Manual. Retain existing weekly/fortnightly/monthly IDs 2, 3, 4, and use the existing unscheduled ID 5 for Manual. Daily and Twice Weekly are not approved release frequencies. Event Coverage is show-triggered rather than regularly scheduled.
* Original ContractEditorLookups: Alignment 0 Neutral, 1 Face, 2 Heel, 3 Tweener. The original Gimmicks specification requires preserving original identifiers.
* Original ExcursionEditorLookups: Ends 0 Specific Date, 1–36 remaining months. The approved company relationship negotiation duration choices 1–6 denote 6, 12, 18, 24, 30 and 36 months; those are distinct from tblExcursion.Ends.
* Existing contract momentum classifications match the original 025 specification. Random generation is an implementation task, not an unverified dropdown classification. Existing extended worker body type IDs 101–107 match the original storage catalogue; do not shift them to sequential 8–14. Worker style and match style classify different objects.

## Storage crosswalks not established by retrieved source

Grouped morale circumstance/action identifiers, starting absence/injury identifiers and geography/game-area crosswalks likewise require exact original storage-ID references before renumbering. These are implementation/storage reconciliation issues, not requests for the user to reapprove gameplay classifications. Legacy-only show history and match catalogues are distinct from gameplay's exact finish enum. No history, save data, or schema migration has been performed.

The regression tests compare persisted IDs and labels against explicit gameplay enums, check the 67 match structures, production and size catalogues, score ranges, event lengths, and invalid-code handling. Run the Windows build and MSTest workflow and verify save/reopen in a copy of the current MDB.
