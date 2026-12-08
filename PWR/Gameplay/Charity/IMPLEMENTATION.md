# 011H Investments: Charity

Rule-first implementation of the 21-section user specification. CharityRules.cs supplies fifteen initial cause definitions with proposed codes and explicit benefit flags, expandable catalogue resolution, direct donation affordability and 90-day eligibility, derived last/next direct date and lifetime total, immediate returned expenditure, occurrence-level charity designation on existing ScheduledShow, completion-only full actual ticket revenue donation, event net result calculation, duplicate contribution/occurrence gates, separate company and per-worker effect evaluators, public news and meaningful individual email generation.

No company size restriction. No direct cooldown on charity events. Ordinary event revenue and expenses remain in existing Finance/Attendance systems; deduct only actual ticket revenue once, not projected amounts or ticket revenue plus duplicated expenses. Preserve full contribution even when benefit evaluators reduce effects. No charitable financial returns, new charity reputation, foundation management, separate event booking, or guaranteed benefit. AI shares the same rules; decisions are deferred.

Technical decisions for review: event proceeds are an obligation even if event expenses create a negative balance; a completed zero-ticket charity event records zero contribution with no benefits, allowing unique occurrence processing. Processing date currently matches the show date. Duplicate attempts throw before evaluating benefits, but durable deduplication requires atomic database transactions. Company/worker effect outputs must be applicable to the cause and nonnegative. Cause resolution supports additional codes. Actual worker eligibility, relationship targets, diminishing returns, benefit magnitude, news significance and AI policy are supplied by future systems. No invented numerical effect defaults. Source data uses US dollar news formatting. Historical records are returned, not persisted yet.

## Proposed Save schema

PWRDefault.mdb unchanged; no Database Editor additions. Verify existing physical schema before any changes.

| tblCharityHistory field | Proposed Access type |
|---|---|
| UID | Long Integer |
| CompanyUID | Long Integer |
| DonationDate | Date/Time |
| DonationAmount | Currency |
| CharityCause | Byte |
| DonationType | Byte |
| ScheduleUID | Long Integer, Nullable |
| PrestigeChange | Double |
| FanLoyaltyChange | Double |
| LockerRoomChange | Double |

DonationType 1 Direct Donation, 2 Charity Event. Cause codes 0–14 in CharityRules.InitialCauses, preserve exact labels. Extend existing gameplay event/schedule records as necessary: IsCharityEvent Yes/No; CharityCause Byte, Nullable. Each occurrence retains its own designation/cause. Unique charity event ScheduleUID in history, unique history UID, transactional company cooldown enforcement, existing finance and worker effect posting. No redundant last/next donation dates or lifetime total. Existing event definition propagation and final receipt reconciliation are future integration. See [decision register](../PENDING-DECISIONS.md) PWR-CH-01 through 07. Five tests supplied; compile/execution unverified.
