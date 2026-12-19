# 011I Company Headquarters and 011J Physical Hall of Fame

Rule-first implementation in CorporateBuildingRules.cs. Both investments are permanent and share existing company state and finance concepts. No property management, construction delays, upgrades, staffing or visitor revenue. No new size restriction.

| Terms | Corporate Headquarters | Physical Hall of Fame |
|---|---:|---:|
| Construction | $15,000,000 | $10,000,000 |
| Monthly administrative expense | $25,000 | $15,000 |
| Relative one-time Prestige increase | 10% | 5% |
| Required company inductees | None | 15 |
| Maximum | 1 | 1 |

Construction returns immediate financial deduction, ownership update and relative Prestige increase capped at 100. Current company state prevents repeated construction; atomic persistence required. Existing starting ownership is preserved without construction expenditure or Prestige increase, including unknown HQ construction date. Monthly combined expense is $40,000 if both are owned. The finance caller supplies an existing per-company monthly processing checkpoint; no extra table or field. Exact monthly timing, mid-month construction and catch-up remain unresolved. Mandatory monthly expenses may cause a deficit.

December 18, 2026 supersession: Company Influence is removed as an independent statistic. Both building Influence bonuses and the proposed combined modifier are withdrawn, without converting them into additional Prestige or another hidden statistic. Preserve the existing one-time relative Prestige increases (HQ 10%, Hall of Fame 5%, capped at 100), construction costs and administrative expenses. No new show processing priority rule is authorized.

The legacy HallOfFameDraft.cs and DatabaseUpdates/HallOfFame.md describe tblHallOfFame and its four induction types. The actual physical schema and counting convention remain unverified. Construction uses the confirmed company inductee count supplied by the future Hall of Fame system; does not invent counting rules or confuse achievement points with inductees. Prestige retained as decimal pending actual MDB precision. AI decisions remain deferred, with no extra financial thresholds.

## Database reconciliation

| Field | Database | Status |
|---|---|---|
| HOF | Existing company fields | Reuse, verify physical type |
| Prestige | Existing company fields | Reuse, verify precision |
| Influence | tblCompany in either MDB if present | Approved removal; verify schema/dependencies before migration |
| HasCorporateHeadquarters | Both | Proposed Yes/No; reuse equivalent if present |
| CorporateHeadquartersConstructionDate | Save | Proposed nullable Date/Time; reuse equivalent if present |

No additional Hall of Fame fields or tables. No separate headquarters table. Reuse existing Administrative Expenses and construction expenditure accounting. Editor may specify starting ownership of both buildings once integrated. No database or interface modifications now. See [permanent decision register](../PENDING-DECISIONS.md) PWR-CB-01–03 and CB-05–06 and corresponding source TODOs; CB-04 closed by removal. Five automated tests supplied; actual Windows compilation and test execution unverified.

All ten 011 investment categories now have rule implementations. Marketing excluded as specified. This does not imply full playable integration or finalized balancing.
