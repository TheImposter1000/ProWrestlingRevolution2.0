# 011C. Investments: Training Facilities

Status: deterministic rule foundation implemented; not a playable feature.

Source: user-provided 21-section Training Facilities specification, December 7, 2026.
Legacy reference: ProWrestlingRevolution/TrainingFacilityDraft.cs (master), which confirms FacilityType codes 1–3, graduation month 0–12, gender codes 1–5, AI hiring codes 1–4, and closure codes 1–2.

## Implementation boundary

TrainingFacilityRules contains establishment terms and date/funds/authority checks, upgrade costs and caps, downgrade validation, annual graduation capacity and calendar eligibility, percentile role distribution, affiliation eligibility and expense share, true-born eligibility, ownership/closure checks, coaching slots and eligibility, contracted-worker training capacity, assignment and attendance gates, weight loss validation, conditioning tiers and objective completion checks. These are domain rules only. No database numeric values are assumed except the documented legacy lookup codes and specified assignment/loyalty codes. Company size, role, body type, and other enum mappings need the existing lookup tables. The rule methods are not wired to game commands.

Tests cover the numeric tables, thresholds, calendar constraints and eligibility. No simulation or MDB integration has been tested. There is no new interface.

All pending gameplay calculations and decisions are tracked in [the permanent decision register](../PENDING-DECISIONS.md) and corresponding TODO(PWR-ID) comments. Defer unresolved calculations until final balancing.

## Outstanding integration

1. Obtain the actual Default and Save MDB files and inspect the exact tables, field names/types, primary keys, relations and lookup codes. Neither database is present in either inspected repository. The previous inspection described in the user specification is historical, not verification of the current file.
2. Review and approve the proposed Save changes against the actual schema. Do not alter Default. Existing fields and data must survive, and migration must operate on a separate copy.
3. Implement the save lifecycle and company, worker, contract, finance, morale, child company, mail and news services before calling training facility rules from the game. New Game/Load Game are still navigation placeholders.
4. Implement transactional facility creation, rating changes, affiliation, ownership transfer, closure, coaching and assignments. Ensure parent authority, existing contracts, and historical records are preserved. Resolve downgrade handling when current occupancy exceeds a reduced capacity. Do not automatically dismiss workers or coaches without an approved rule.
5. Graduate generation needs approved name pools, age/physical/geographic restrictions, gender weights, starting skill and potential distributions, background odds, and fluid timing. The role distribution is implemented; generation and recruitment are not. Keep annual accounting across schedules, predefined graduates and reloads. Existing facilities are exempt from the establishment date restriction.
6. Worker Development must own actual training progress, role eligibility, morale reactions, physique constraints, ring rust, seminar experience and hidden style-dependent modifiers. Do not invent values. Get Into Shape has only Change Body Type and Lose Weight.
7. Financial integration must use the existing Training category and the three existing expense fields named by the specification. Operating expense formula and AI investment policies remain unspecified. No new financial category. Coaching wages stay in contracts. Child company results are included before net transfer.
8. Persist processing markers and side effects atomically to avoid duplicate graduates, skill gains, charges, reports or mail. Use grouped annual graduation notices, monthly meaningful training reports, completion emails and seminar news/emails to both parent and child without duplicate gains.
9. Build the approved Training Facilities interface with the shared PWR canvas only after the relevant management navigation and save context exist.

## Proposed schema (not applied)

Extend tblTrainingFacility: FounderWorkerUID (Long), ActualOpenedDate, ActualClosedDate, GraduationBlockedUntil (Date/Time).
Extend tblWorkerTraining: AssignmentReason, AssignmentStatus, PhysiqueObjective, TargetBodyType (Byte); AssignmentStartDate, AssignmentEndDate, LastTrainingDate (Date/Time); TargetWeight (Integer).
Proposed new tables: tblTrainingFacilityAffiliation, tblTrainingFacilityCoach, tblTrainingGraduateRecruitment, tblTrainingFacilityMonthly, tblTrainingSeminar, tblTrainingSeminarParticipant, tblWorkerAchievableBodyType. Exact columns, keys, relationships, nullability, migration/backfill and status codes require schema review and approval.
Retain tblGraduate, tblWorker, tblWorkerDevelopment, tblContract, tblCompanyFinance, tblCompanyFinanceHistory, tblMail and tblWebsiteNews. No database change has been made.
