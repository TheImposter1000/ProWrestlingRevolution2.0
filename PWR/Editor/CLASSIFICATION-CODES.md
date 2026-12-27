# Database Editor classification corrections

This change restores confirmed persisted code/label mappings in the editor, using the approved gameplay enum values and original PWR storage catalogues as documented in the December 27 classification audit. Repeated production, company-size, closure and commercial significance lists now have a single source. The existing Access field types and table structure are unchanged. Event type 3 is recognized as Joint Promotion in the event definition; the full joint-promotion negotiation and booking flow is not implemented by this classification change.

## Existing MDB records

Back up every database before using the corrected editor. No MDB was changed by this commit. A valid numeric code may have been given a different meaning by the old editor; for example, chemistry 1 was displayed as Poor even though its approved meaning is Great. It is impossible to determine a user's intended meaning from overlapping codes alone. Do not run an automatic offset or bulk conversion. Reconcile records created with the erroneous editor separately, using their original intended meaning. Out-of-range codes are rejected on save rather than clamped to a different classification. Neutral chemistry code 3 remains a legacy starting-database classification and does not create an active gameplay chemistry effect. Fan Success and training/facilities are actual 0–100 scores. Commentary Experience stores a 1–4 classification.

## Deliberately unresolved fields

Unverified storage mappings for starting storyline status and importance, grouped morale/significance, contract momentum/random initialization and alignment, worker styles and extended body types, podcast release frequency, starting absence/injury classifications, excursion durations, and geography/game-area codes are not renumbered. These require authoritative confirmed storage mappings or the current MDB and record provenance. Legacy-only show history and match catalogues are distinct from gameplay's exact finish enum. No history, save data, or schema migration has been performed.

The regression tests compare persisted IDs and labels against explicit gameplay enums, check the 67 match structures, production and size catalogues, score ranges, event lengths, and invalid-code handling. Run the Windows build and MSTest workflow and verify save/reopen in a copy of the current MDB.
