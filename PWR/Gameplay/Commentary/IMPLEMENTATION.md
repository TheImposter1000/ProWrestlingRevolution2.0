# 015 Commentary Experience

Separate from Chemistry and individual skills. Original CommentaryExperienceDraft.cs and CommentaryExperienceEditorView.xaml.cs confirm codes, thresholds, worker selection, unordered duplicate checking and RecordName length 255. Physical MDB schema unverified.

| Code | Level | Completed shows together | Proposed starting count | Rating effect |
|---|---|---|---:|---|
| 1 | Very Low | 1 to 25 | 1 | Moderate penalty |
| 2 | Low | 26 to 75 | 26 | Minor penalty |
| 3 | Adequate | 76 to 150 | 76 | No modifier |
| 4 | Excellent | 151 or more | 151 | Moderate bonus |

Rules implement assignment validation (zero to three distinct workers), unordered pair identity, classification, explicit proposed new game initialization, exact save count preservation, highest Play By Play and Colour separately, strongest shared pair, qualitative effects, and actual completed show processing. Three commentators produce three increments. No employer-specific experience or decay. Solo receives no shared modifier. Both skills may come from one worker. Nonbroadcast assignments develop experience and individual skill eligibility, but do not generate commentary rating effects. Missing commentary penalty condition depends only on actual occurrence broadcast status.

Technical conventions pending review: pre-completion experience evaluation, zero appearances unclassified with numerical treatment unresolved, invalid/duplicate saved pairings rejected rather than silently repaired. Preserve existing record names/order/UID; new pair canonicalized and named by supplied policy. Existing exact counts never reset on loading. Caller provides actual workers, global UID allocator and durable processed ScheduleUIDs; persist updates and skill development atomically with existing checkpoint. No separate processing ledger.

Reuse tblCommentaryExperience, with proposed ShowsTogether Long Integer in Save only. No Default addition; initial counts remain provisional. Retain original editor. Actual assignments, AI, Chemistry, skill effects and numeric modifiers remain integration work. Five tests added; compilation and execution unverified. See PWR-CE-01 through PWR-CE-05 in [permanent register](../PENDING-DECISIONS.md). No MDB or interface changes.
