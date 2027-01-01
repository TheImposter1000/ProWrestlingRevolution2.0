# Permanent database change register

Baseline: 13 December 2026, through 020C, source commit 14549afa28b4286dd827282ab7594e00b46427c1. Initial baseline covers 35 systems (31 numbered references and four independent systems); updated 14 December 2026 through 021 to cover all 36 systems. This is a migration requirements register, not a migration script or an assertion that columns are missing. Both physical MDBs are gitignored and not available in the inspected repository; legacy lookup/code inspection and earlier documented schema reports are not current physical verification.

## Permanent workflow

- Read this register alongside [PENDING-DECISIONS.md](../Gameplay/PENDING-DECISIONS.md) before implementing another gameplay specification.
- Add a stable PWR-DB identifier for each new system or distinct shared database requirement; update existing entries when a later specification supersedes an earlier one. Never reuse an identifier. Do not count a revision as another system.
- Identify Default, Save, and System data separately; specify existing table/field, action (reuse, add if absent, widen, rename/remove only after approval), Access type, keys/relations, default/null/backfill, source, linked decision IDs and migration status. If a field or type is not documented, mark it unresolved rather than infer from a C# record. No physical changes during rule-first development.
- A checked entry requires inspected actual schema, approved mapping/migration, tested backup-copy migration and recorded verification. No-change entries also remain open until their existing mappings are verified. Record resolved date, actual table/field, commit, tested database/template version and result below; keep prior decisions for audit.
- Keep gameplay decisions in the existing decision register. This register tracks database work only; do not inflate its gameplay-decision count. Default never receives runtime changes; Save starts from approved template and copies starting data with original identity. System data is a separate catalogue. Do not commit private/player saves.

## System checklist (55 open)

Each entry is a system-level reconciliation bundle. The linked implementation document is the authoritative detailed source; schema excerpts below consolidate the exact documented proposals. Existing/proposed status is distinguished from physically verified status. No unchecked item is permission to create a table.

### PWR-DB-001 | 001 Advance Booking

**031 update:** Reuse existing scheduled UID and booking/ticket state for all Event nights, associated TV replacement and moves; approved edition grouping DB-049. No separate announcement/scheduling tables.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Verify starting venue catalogue ManagementType Byte default 2 and HireCost Currency; reconcile System venue catalogue too.

**Save MDB:** Approved schema review: tblAdvanceBooking ScheduleUID Long, Announced Yes/No, AnnouncedDate/CreatedDate Date/Time; tblAdvanceBookingMatchParticipants.Revealed Yes/No; tblDailyShowSchedule Region Integer, Announced Yes/No, AnnouncedDate Date/Time, TicketsSold Long, TicketRevenue Currency, ProjectedAttendance/InitialProjectedAttendance Long, LastTicketProcessing Date/Time, ShowStatus Byte (codes pending); tblAngleHistory.AngleOutput Long Text. Verify tblAdvanceBookingVenue, tblVenueFaith, tblVenueFail.

**Reconciliation / exclusions:** Preserve immutable advertised snapshots and import origin IDs; existing tblPlayerInfo.AdvanceBooking; atomic ticket and venue expense posting. Coordinate DB-015 and DB-035.

**Source:** [Implementation/schema](../Gameplay/RULES-001-002.md); gameplay decisions AB-01–10; SR-03 (PWR-prefixed in the decision register).

### PWR-DB-002 | 002 Alliances

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblAlliance, tblAllianceMembership and predefined membership; verify EligibleCanada/EligibleTerritorial and other Eligible* fields.

**Save MDB:** Reuse historical memberships, existing loan/title request, finance and decision records.

**Reconciliation / exclusions:** No new tables/fields. Common loan identity DB-026.

**Source:** [Implementation/schema](../Gameplay/RULES-001-002.md); gameplay decisions AL-01–07 (PWR-prefixed in the decision register).

### PWR-DB-003 | 003 Alter Egos

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblAlternate, original WorkerUID, name/image, restriction In=1/All But In=2, null Company unrestricted, age/usage.

**Save MDB:** Copy starting definitions and save-local edits; retain active presentation per original contract/roster.

**Reconciliation / exclusions:** No new columns authorized; verify actual contract mapping.

**Source:** [Implementation/schema](../Gameplay/RULES-003-008.md); gameplay decisions AE-01–03 (PWR-prefixed in the decision register).

### PWR-DB-004 | 004 Angle History

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Verify imported historical schema where present; preserve original IDs.

**Save MDB:** Approved widen tblAngleHistory.UID, tblAngleHistoryParticipants.UID and AngleHistory reference to Access Long Integer where needed; preserve relationships, historical ring names, order, seconds and AngleOutput. Reconcile nullable Off Screen-only final participant ratings.

**Reconciliation / exclusions:** Verify PK/FK, AutoNumber/indexes and existing field types; Show History UID separate. DB-030 shares this change.

**Source:** [Implementation/schema](../Gameplay/RULES-003-008.md); gameplay decisions AH-01–03; AR-06 (PWR-prefixed in the decision register).

### PWR-DB-005 | 005 Assistant Notifications

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** No new starting/history data; preserve existing preferences and category mapping.

**Save MDB:** Reuse tblAssistantNotification existing UID/date/category/link/text/priority; stable condition identity and obsolete removal.

**Reconciliation / exclusions:** No new fields, read state or history; verify 11 categories/32 types and Call Up mapping.

**Source:** [Implementation/schema](../Gameplay/RULES-003-008.md); gameplay decisions AS-01–04 (PWR-prefixed in the decision register).

### PWR-DB-006 | 007 Worker Absences

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblStartAway, tblStartInjury; verify reason/Surgery codes and starting health.

**Save MDB:** Reuse tblAway days/reason/recovery/surgery fields and original worker identity; existing daily checkpoint, overlapping absences and resolved-today data for notices.

**Reconciliation / exclusions:** No new fields approved. Domain health decimal/nullability and ten reason mappings pending physical verification.

**Source:** [Implementation/schema](../Gameplay/RULES-003-008.md); gameplay decisions WA-01–05 (PWR-prefixed in the decision register).

### PWR-DB-007 | 008 Worker Behaviour

**028 supersession:** Logical initial Overall Behaviour 50 for newly initialized records only, range 0–100, four existing counters increment by one, ±1/±3 changes, 7/30 day maximum renewal. Reuse original tblBehave and existing global daily/event checkpoint; verify actual physical fields/types and preserve existing saved values. DB-046; BI-06.

**016E update:** 016E Travel Organiser needs the actual existing Overall Behaviour range/projection; no new reliability stat. Actual Behaviour changes only through existing incidents. DB-043.

**016C update:** 016C informal disciplinary reactions reuse the existing actual global Behaviour record and once-per-incident persistence; no new fields. See DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Verify starting initialization; no new hidden editor fields.

**Save MDB:** Reuse tblBehave, one global record per WorkerUID, OverallBehaviour, four counters and BestBehaviour duration; actual types/neutral values and processing marker pending.

**Reconciliation / exclusions:** No independent morale/notification table.

**Source:** [Implementation/schema](../Gameplay/RULES-003-008.md); gameplay decisions WB-01–05 (PWR-prefixed in the decision register).

### PWR-DB-008 | 009 Blacklist

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Unchanged.

**Save MDB:** Reuse tblBlacklist.WorkerUID and BlacklistDate; preserve unique original worker and initial date, atomically remove conflicting Shortlist entry.

**Reconciliation / exclusions:** No new fields, employer ID or expiry.

**Source:** [Implementation/schema](../Gameplay/Recruitment/BLACKLIST-IMPLEMENTATION.md); gameplay decisions BL-01–02 (PWR-prefixed in the decision register).

### PWR-DB-009 | 010 Broadcasting

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblBroadcaster, starting agreements and legacy lookup codes, 72 regional coverage fields categorical 0–8.

**Save MDB:** Reuse tblBroadcaster, tblBroadcasterFail, tblBroadcasterFine, tblBroadcasterNoRenew, tblBroadcastHistory, tblBroadcastingAgreement; preserve CompanyPays, BroadcasterPays, RevenueSplit, Expires, ShowsLeft, rights/payment history and recurring processing.

**Reconciliation / exclusions:** Mapping pending; 019 supersedes provisional overall broadcaster-size exposure multiplier. Owned extensions DB-013; no redundant multiplier.

**Source:** [Implementation/schema](../Gameplay/Broadcasting/IMPLEMENTATION.md); gameplay decisions BC-01–14 (PWR-prefixed in the decision register).

### PWR-DB-010 | 011A Video Game Development

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** No Default/editor developer data. Separate System developer/platform data proposed in VideoGames/PROPOSED-SYSTEM-DATA.md; verify identities, ratings, dates, specialty levels, compatibility and catalogue storage.

**Save MDB:** Project and negotiated terms, payments/progress, roster lock and cover stars, release/sequel identity, reception, monthly/lifetime sales/revenue, financial postings, records and release/award checkpoints.

**Reconciliation / exclusions:** Persistence design pending; no approved table/column definitions or unverified System data.

**Source:** [Implementation/schema](../Gameplay/VideoGames/IMPLEMENTATION.md); gameplay decisions VG-01–15 (PWR-prefixed in the decision register).

### PWR-DB-011 | 011B Child Companies

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Preserve existing parent/child editor relationship, original company/worker/contract identities and regional popularity.

**Save MDB:** Reuse company, relationship, roster/contract, Call Up dates/status, title/lineage, monthly Finance consolidation, closure transfers and independent histories.

**Reconciliation / exclusions:** No new tables authorized; shared temporary assignments DB-026 and seminars DB-012. No separate operating fund, purpose or inherited Popularity.

**Source:** [Implementation/schema](../Gameplay/ChildCompanies/IMPLEMENTATION.md); gameplay decisions CC-01–05; SEM-01–03 (PWR-prefixed in the decision register).

### PWR-DB-012 | 011C Training Facilities

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** No new Default fields under 011C; preserve facility/graduation definitions. Later 016F proposed starting fields DB-025.

**Save MDB:** Proposed tblTrainingFacility FounderWorkerUID Long, ActualOpenedDate/ActualClosedDate/GraduationBlockedUntil Date/Time; tblWorkerTraining AssignmentReason/AssignmentStatus/PhysiqueObjective/TargetBodyType Byte, AssignmentStartDate/AssignmentEndDate/LastTrainingDate Date/Time, TargetWeight Integer. Seven proposed tables: tblTrainingFacilityAffiliation, tblTrainingFacilityCoach, tblTrainingGraduateRecruitment, tblTrainingFacilityMonthly, tblTrainingSeminar, tblTrainingSeminarParticipant, tblWorkerAchievableBodyType.

**Reconciliation / exclusions:** Exact fields for seven tables unresolved. Reuse tblGraduate, tblWorker, tblWorkerDevelopment, tblContract, tblCompanyFinance, tblCompanyFinanceHistory, tblMail, tblWebsiteNews; preserve annual class commitments and once-only expense/skill processing.

**Source:** [Implementation/schema](../Gameplay/TrainingFacilities/IMPLEMENTATION.md); gameplay decisions TF-01–12; SEM-01–03 (PWR-prefixed in the decision register).

### PWR-DB-013 | 011D Owned Broadcasters and Original Programming

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Unchanged.

**Save MDB:** Eleven proposed Save tables: tblBroadcasterManagement, tblBroadcasterCoverageHistory, tblBroadcasterSubscription, tblBroadcasterFinanceHistory, tblBroadcasterPPVPricing, tblBroadcasterProgramming, tblBroadcasterProgrammingSeason, tblBroadcasterProgrammingEpisode, tblBroadcasterProgrammingParticipants, tblBroadcasterProgrammingRotation, tblBroadcasterProgrammingHistory.

**Reconciliation / exclusions:** Exact documented columns in schema detail below. Reuse broadcaster/region IDs and finance, pricing, coverage and subscriber history. Three remaining library tables DB-014. No duplicate catalogue.

**Source:** [Implementation/schema](../Gameplay/Broadcasting/OWNED-BROADCASTERS-SCHEMA.md); gameplay decisions OB-01–06; OP-01–05 (PWR-prefixed in the decision register).

### PWR-DB-014 | 011E Wrestling Libraries

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Unchanged.

**Save MDB:** Proposed tblWrestlingLibrary, tblWrestlingLibraryAgreement, tblWrestlingLibraryHistory; exact columns in schema detail below.

**Reconciliation / exclusions:** One library per original company; preserve content/history, no duplicate show or match rows. Link DB-013 rotation and DB-023 acquisitions.

**Source:** [Implementation/schema](../Gameplay/Broadcasting/OWNED-BROADCASTERS-SCHEMA.md); gameplay decisions WL-01–05 (PWR-prefixed in the decision register).

### PWR-DB-015 | 011F Venues

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** No Default investment additions; verify tblVenuesAndLocations authoritative ID/name/description/region/capacity, coordinate catalogue with System MDB and DB-001.

**Save MDB:** Proposed tblVenueOwnership, tblVenueInvestmentHistory, tblVenueMaintenanceHistory. Verify capacity can store 100,000 (Long if required), compatible VenueUID across all references, unique active owner and venue/month.

**Reconciliation / exclusions:** Exact documented fields below; reuse finance/checkpoints and original reservations; no duplicate venue catalogue. Naming rights DB-032.

**Source:** [Implementation/schema](../Gameplay/Venues/IMPLEMENTATION.md); gameplay decisions VI-01–06 (PWR-prefixed in the decision register).

### PWR-DB-016 | 011G Championship Investments

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Unchanged; preserve title definitions and lineage.

**Save MDB:** Reuse authoritative title owner/original owner and tblTitleLineage; proposed conditional tblChampionshipOwnershipHistory (UID Long, ChampionshipUID compatible, PreviousCompanyUID nullable Long, NewCompanyUID Long, TransferDate Date/Time, TransferType Byte, AcquisitionCost Currency).

**Reconciliation / exclusions:** Reuse history if adequate; preserve UID, Active=1/Retired=2 and lineage. No duplicate title.

**Source:** [Implementation/schema](../Gameplay/Championships/INVESTMENTS-IMPLEMENTATION.md); gameplay decisions CI-01–05 (PWR-prefixed in the decision register).

### PWR-DB-017 | 011H Charity

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Unchanged.

**Save MDB:** Proposed tblCharityHistory (UID/CompanyUID Long, DonationDate Date/Time, DonationAmount Currency, CharityCause/DonationType Byte, ScheduleUID nullable Long, PrestigeChange/FanLoyaltyChange/LockerRoomChange Double); gameplay event/schedule IsCharityEvent Yes/No and CharityCause nullable Byte.

**Reconciliation / exclusions:** Cause codes 0–14, donation type 1/2; unique event ScheduleUID, derive lifetime/cooldown from history; no redundant date or total.

**Source:** [Implementation/schema](../Gameplay/Charity/IMPLEMENTATION.md); gameplay decisions CH-01–07 (PWR-prefixed in the decision register).

### PWR-DB-018 | 011I Company Headquarters

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Proposed tblCompany.HasCorporateHeadquarters Yes/No, reuse equivalent; preserve starting ownership.

**Save MDB:** Same flag; proposed CorporateHeadquartersConstructionDate nullable Date/Time; reuse Prestige, Administrative Expenses and monthly marker. Company Influence and its investment modifiers withdrawn.

**Reconciliation / exclusions:** No separate headquarters table; starting ownership no duplicate construction or award. December 18 approved removal: remove tblCompany.Influence in both MDBs wherever present after inspecting actual physical schema, references and migration/backup. Do not move old values into Prestige or introduce a replacement statistic. Verify legacy tblDailyShowSchedule.Influence dependency separately; its reported presence is not evidence of a distinct approved mechanic or authorization to drop that separate column without reconciliation.

**Source:** [Implementation/schema](../Gameplay/Investments/CORPORATE-BUILDINGS-IMPLEMENTATION.md); gameplay decisions CB-01–06 (PWR-prefixed in the decision register).

### PWR-DB-019 | 011J Physical Hall of Fame

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCompany.HOF and tblHallOfFame; verify induction codes and ownership.

**Save MDB:** Reuse HOF, Prestige, induction history, Administrative Expenses/monthly marker. Company Influence and its investment modifiers withdrawn.

**Reconciliation / exclusions:** No additional Hall of Fame table/fields; shared building processing DB-018.

**Source:** [Implementation/schema](../Gameplay/Investments/CORPORATE-BUILDINGS-IMPLEMENTATION.md); gameplay decisions CB-01–06 (PWR-prefixed in the decision register).

### PWR-DB-020 | 012 Storylines

**029 update:** Keep existing Storyline management/history structures separate from Feuds. Reconcile approved company-control conversion and historical/segment/participant links, actual Heat mapping and private drafts/plans under DB-047; no new Storyline schema authorized by 029.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reconcile starting definitions/participants: type, status, stage, date, Heat, roles and starting Fan Success; preserve original IDs/values.

**Save MDB:** Extend existing tblStoryline, tblStorylineParticipants, tblStorylineHistory, tblStorylinePast, tblStorylinePastParticipants; seven proposed tables tblStorylinePlan, tblStorylinePlanParticipants, tblStorylineConnection, tblStorylineParticipantHistory, tblStorylineParticipantChange, tblStorylineHeatHistory, tblBookingStoryline. Proposed Segments Byte to Long; review MajorRole/Points replacement and discontinue Alignment only after migration approval.

**Reconciliation / exclusions:** Exact schema below; never reinterpret Points as Fan Success. Preserve live/past histories, segment associations and once-only payoff/final effects. DB-035 uses active-at-execution storylines.

**Source:** [Implementation/schema](../Gameplay/Storylines/PROPOSED-SCHEMA.md); gameplay decisions SL-01–15 (PWR-prefixed in the decision register).

### PWR-DB-021 | 013 Business History

**016E update:** 016E Senior Producer, Senior Referee, Travel Organiser and confidential Stooge do not add formal Business History records or type codes. Appointment tenure separate, DB-043.

**016C update:** 016C informal Leader/Enforcer appointments are not formal Business History employment types. Preserve all six existing type codes and records; role-specific date tracking is separate. See DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblBusinessHistory starting records, worker/company, RecordName, six employment codes 1–6, dates/nulls.

**Save MDB:** Reuse history for appointments/departures, concurrent positions, unknown starting date and ongoing null end; global history IDs.

**Reconciliation / exclusions:** No new columns/tables; verify physical mapping.

**Source:** [Implementation/schema](../Gameplay/History/BUSINESS-HISTORY-IMPLEMENTATION.md); gameplay decisions BH-01–03 (PWR-prefixed in the decision register).

### PWR-DB-022 | 015 Commentary Experience

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCommentaryExperience UID, RecordName, Commentator1, Commentator2, Experience codes 1–4.

**Save MDB:** Proposed ShowsTogether Long Integer in Save; unique unordered pair and completed-show count. 020A thresholds 0–100/101–250/251–500/501+; proposed seed 0/101/251/501 pending approval. Preserve actual counts and migrate derived classes only after review.

**Reconciliation / exclusions:** No new table. 020C commentary provision is calculated, not a stored penalty.

**Source:** [Implementation/schema](../Gameplay/Commentary/IMPLEMENTATION.md); gameplay decisions CE-01–05; MR-06 (PWR-prefixed in the decision register).

### PWR-DB-023 | 016A Company Ownership and Founders

**016E update:** 016E adds rule requirements for four existing Company Power Structure slots; no new ownership or executive employment, no assumed physical schemas, DB-043.

**016C update:** 016C existing Company Power Structure includes eight optional informal slots, not formal ownership roles. Verify shared company UID, saved slot transaction and existing date/checkpoint reuse separately in DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse power structure, ownership codes 1–4, three founder slots with requirement 1 Preferred/2 Mandatory, existing worker business/wealth fields.

**Save MDB:** Reconcile successor, equal owner membership, acquisition/asset transfer, once-only emergency contribution, decisions, Finance, Business History, contract and child relationships.

**Reconciliation / exclusions:** Persistence design pending, no Board table or personal banking fields; existing asset ownership authoritative.

**Source:** [Implementation/schema](../Gameplay/Management/IMPLEMENTATION.md); gameplay decisions CO-01–09 (PWR-prefixed in the decision register).

### PWR-DB-024 | 016B Head Booker, Booking Team and Creative Ideas

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCompanyPower.HeadBooker and BookingTeam1–5 plus HeadBookerBookingReputation, HeadBookerBookingSkill, HeadBookerMinimumAge, HeadBookerHiringPreference, HeadBookerFiringPreference, HeadBookerTitleReigns, HeadBookerSpecialism.

**Save MDB:** Proposed CreativeEnergy Long Integer default 0 and LastBookingTeamMeeting Date/Time if existing checkpoint insufficient; decimal precision unresolved. Proposed/reuse tblIdea UID AutoNumber, CompanyUID Long, Name Text(50), IdeaType Byte, Success Byte, Restriction Long (0 unrestricted), Expires Date/Time. Actual action assignment, draft purchase/consumption and per-show meeting/expenditure result.

**Reconciliation / exclusions:** No runtime idea editor; review rounding, unique names/action IDs and Creative Finish consumption. CE show penalty order pending SR-05.

**Source:** [Implementation/schema](../Gameplay/Management/IMPLEMENTATION.md); gameplay decisions BT-01–05; CI2-01–06 (PWR-prefixed in the decision register).

### PWR-DB-025 | 016F Training and Talent Development

**016E update:** 016E compatible additive wages extend shared trainer/advisor demand (no change to actual compensation); professional mentorship reuses existing relationship/skill progression, DB-043.

**016C update:** 016C cumulative compatible trainer/advisor/Leader/Enforcer/Talent Relations wage demand factors are derived by shared rules; no persisted salary or effectiveness field. Actual negotiation mapping DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCompanyPower.HeadMensTrainer, HeadWomensTrainer, HeadOfTalentDevelopment and eight Potential fields (PotentialPrimary, PotentialMental, PotentialPerformance, PotentialFundamental, PotentialPhysical, PotentialAnnouncing, PotentialColour, PotentialRefereeing), codes 0–8. Proposed facility ManagingCompanyUID Long, TryoutDuration Byte in both.

**Save MDB:** Same fields plus proposed nullable PendingGraduationMonth Byte and GraduationChangeDate Date/Time. Proposed tblTrainingFacilityTryout: UID AutoNumber; FacilityUID, ManagingCompanyUID, HeadOfTalentDevelopmentUID Long; StartDate, EndDate, GraduationDate Date/Time; Duration Byte; Cost Currency; ExpectedGraduates Byte; RecruitmentQuality Double; Status Byte (codes pending). Actual hidden graduates in existing generator; drills and payments/checkpoints.

**Reconciliation / exclusions:** Extend DB-012 same facility; derive lock. No overall Potential, applicant table or permanent effectiveness field.

**Source:** [Implementation/schema](../Gameplay/Management/TALENT-DEVELOPMENT-IMPLEMENTATION.md); gameplay decisions TD-01–10 (PWR-prefixed in the decision register).

### PWR-DB-026 | 017 Company Relationships and Talent Transactions

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCompanyRelationship 23 original fields, Default Opinion Byte 1–11, original pair order, directional flags, mutual NoStealing; review migration/removal of NoSigning.

**Save MDB:** Save Opinion signed Integer -100 to 100. Proposed tblCompanyRelationshipHistory, tblTemporaryTalentAssignment, tblTalentTransaction, tblTalentTransactionWorker. Proposed schedule/history IsCounterprogramming Yes/No, TargetCompanyUID/TargetShowUID nullable Long. Existing decisions, original contracts, roster/base location, loan/recall/expiry, rolling history and finance.

**Reconciliation / exclusions:** Exact documented columns below. Reconcile existing loan/excursion/child records before new table; no duplicate wars/Opinion classification; approved starting conversion needed.

**Source:** [Implementation/schema](../Gameplay/CompanyRelationships/IMPLEMENTATION.md); gameplay decisions CR-01–17 (PWR-prefixed in the decision register).

### PWR-DB-027 | 018 Company Size

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse starting CompanySize/MaximumCompanySize Byte codes 1–7 (maximum 0 unlimited), home and regional Popularity. No transition fields in Default.

**Save MDB:** Reuse operational size/maximum; proposed SizeTransitionStatus Byte 0 none/1 warming/2 cooling and nullable SizeTransitionEndDate Date/Time.

**Reconciliation / exclusions:** No calculated/highest size or size history. Preserve lock on load; initial size no effects; existing statistics updated once.

**Source:** [Implementation/schema](../Gameplay/CompanySizes/IMPLEMENTATION.md); gameplay decisions CS-01–05 (PWR-prefixed in the decision register).

### PWR-DB-028 | 019 Company Popularity

**031 update:** Five Intent codes replace former lookup; read actual pre-show Event Importance and apply positive growth factor once. DB-049.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Retain 72 original whole-number regional fields; verify event classifications and geographic IDs. No Default fraction fields.

**Save MDB:** Conditional proposed tblCompanyPopularityBalance UID AutoNumber, CompanyUID Long, RegionUID compatible, PopularityBalance Decimal with adequate scale; unique company/region, zero seed and signed remainder preserved. Reconcile event classification, recording/airing session, final rating, recap and occurrence checkpoint.

**Reconciliation / exclusions:** No separate recap/history, statistical colour columns or invented Spillover. Decimal scale review; worker Popularity/Fan Loyalty separate from company fraction.

**Source:** [Implementation/schema](../Gameplay/CompanyPopularity/IMPLEMENTATION.md); gameplay decisions CP-01–08 (PWR-prefixed in the decision register).

### PWR-DB-029 | 020A Match Ratings

**030 update:** Read shared tblTagTeamExperience before match rating, update after actual completion through DB-048. Preserve separate Chemistry and existing weighted contribution. Resolve overlapping pair aggregation before runtime.

**016E update:** 016E ordinary producer/referee workload loss reduction consumes actual show supervision, no new permanent staff Skill or rating fields. DB-043.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse Match Type structure 1–67, rules 1–5, entrances 1–2, victory fields, skills/Product/Gimmick/Chemistry starting codes.

**Save MDB:** Reuse booking/results/history, official finish, winner, durations, injury, Storyline, Creative usage, and commentary counts. Reconcile fall sequence, elimination order/entry/time/survival/credit, historical aggregates and evaluated Chemistry pair even neutral (no neutral row generated).

**Reconciliation / exclusions:** No new tables/fields authorized here; do not equate C# result members with columns. Chemistry 014 standalone not implemented; actual stored code and neutral marker mapping pending.

**Source:** [Implementation/schema](../Gameplay/Ratings/IMPLEMENTATION.md); gameplay decisions MR-01–15; CE-01–05 (PWR-prefixed in the decision register).

### PWR-DB-030 | 020B Angle Ratings

**016E update:** 016E producer workload reduction applies to applicable angle via existing shared evaluator; no added persistent rating bonus. DB-043.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse roles/location/type/status/dialogue/content/importance, contract Push 0–7 and six language codes; semantic four-way rating mapping unresolved.

**Save MDB:** Reuse booking parts, participants, actual dialogue/story associations, Angle History and output; Off Screen-only nullable individual score. Preserve completed unimportant angles for overall result calculation without permanent angle history; actual effects/payments/checkpoints.

**Reconciliation / exclusions:** No new independent rating table; DB-004 owns history widening/nullability. No stored colours.

**Source:** [Implementation/schema](../Gameplay/Ratings/ANGLE-IMPLEMENTATION.md); gameplay decisions AR-01–08; AH-01–03 (PWR-prefixed in the decision register).

### PWR-DB-031 | Worker Endorsements

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Proposed tblCommercialBrand UID Long, Name Text, Significance Byte 0–4; shared with DB-032.

**Save MDB:** Same brand definitions plus proposed tblWorkerEndorsement and tblWorkerEndorsementRegion; exact fields below; historical significance, region before/after Popularity, perception/dates/status, unique endorsement-region.

**Reconciliation / exclusions:** Generated agreements Save only; preserve historical brand links; no finance/Push fields.

**Source:** [Implementation/schema](../Gameplay/CommercialPartnerships/WORKER-ENDORSEMENTS-IMPLEMENTATION.md); gameplay decisions WE-01–06 (PWR-prefixed in the decision register).

### PWR-DB-032 | Company Sponsorships

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblCommercialBrand from DB-031; proposed tblCompanySponsorship starting terms, company/brand, significance/type/value/date, nullable naming-rights venue and names.

**Save MDB:** Same agreement table plus runtime status/termination/previous agreement fields documented below; use existing finance, decisions and histories, preserve exclusive intervals and historical venue names.

**Reconciliation / exclusions:** No second commercial brand table or new negotiation/payment table; derive monthly/total.

**Source:** [Implementation/schema](../Gameplay/CommercialPartnerships/COMPANY-SPONSORSHIPS-IMPLEMENTATION.md); gameplay decisions SP-01–07 (PWR-prefixed in the decision register).

### PWR-DB-033 | Podcasts

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Proposed tblPodcast, tblPodcastHosts, tblPodcastAgreement starting definitions/hosts/distribution, exactly one owner type.

**Save MDB:** Same three plus tblPodcastEpisode, tblPodcastEpisodeParticipants, tblPodcastHostFeedback, tblPodcastContractCompensation (seven total). Exact fields below; release/acquisition, payroll, distribution, exposure and payment checkpoints.

**Reconciliation / exclusions:** Reuse contract compensation if sufficient; no new role. Do not revive old supplementary history proposals.

**Source:** [Implementation/schema](../Gameplay/Podcasts/IMPLEMENTATION.md); gameplay decisions PC-01–10 (PWR-prefixed in the decision register).

### PWR-DB-034 | Event Supplementary Programming

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Verify event/TV Special HasCountdownShow and HasPostShow Yes/No; no predefined panel or hidden historical rating.

**Save MDB:** Reuse occurrence flags; operational booking (duration, primary host, panelists, match IDs), completion key ScheduleUID/type, signed match-origin Hype and consumed marker, committed effects/payment and pending notifications. Existing worker Popularity, company-specific Morale, Storyline Heat, Crowd Heat and Fan Loyalty need precise signed effects.

**Reconciliation / exclusions:** 020C supersedes proposed tblEventSupplementaryProgramme/tblEventSupplementaryParticipants as dedicated historical ratings/guests, global Hype and worldwide exposure. Do not create old structures; inspect if physically present before reconciliation. Minimal operational design pending; no dedicated history.

**Source:** [Implementation/schema](../Gameplay/Ratings/SHOW-IMPLEMENTATION.md); gameplay decisions ES-01–05; SR-06 (PWR-prefixed in the decision register).

### PWR-DB-035 | 020C Overall Show Rating

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse Product features, Event/TV Match Ratio and existing Production. Original codes Values 1–8, Live Event Experience/Broadcast Quality/Music 1–7. No Match Focus/Angle Focus.

**Save MDB:** Reuse completed Show Results/History, chronology pre/main/post, actual segment durations, final whole rating, active-at-execution story links, advertised snapshots and legitimate reasons, broadcast assignments. Commit final rating, Popularity/size effects, history/records/competitive input once per ScheduleUID. Ensure existing Fan Loyalty and worker Popularity support signed fractional adjustments for DB-034.

**Reconciliation / exclusions:** No extra Overall Match/Angle or historical programme ratings. No retroactive post-show changes. CE penalty integration pending. DB-001/028/029/030/034 dependencies.

**Source:** [Implementation/schema](../Gameplay/Ratings/SHOW-IMPLEMENTATION.md); gameplay decisions SR-01–06; AB-03; CP-06; BT-05 (PWR-prefixed in the decision register).

### PWR-DB-036 | 021 Backstage Management

**016E update:** 016E derived terms add no recurring stored factor; actual temporary Stooge exposure uses canonical origin/expiry, completed travel work exception only, no fake attendance or hidden source disclosure. DB-043.

**016C update:** 016C derives current Leader/Enforcer and supplied 016D contributions in OtherFactorTotal without temporary factor records; actual roster/show scopes, shared relationship suitability and unique incident identity require verification, DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Preserve applicable starting policies in tblCompanyBackstage, existing Worker Attribute assignments in tblAttribute and relationships in tblWorkerRelationship. Verify company row identity, types/defaults for all 17 fields and original spelling. Shared Primary Personality definitions/effects belong to the shared Attribute architecture (022), not new company fields or duplicated Save definitions. No new System catalogue/physical field definition authorized in 021.

**Save MDB:** Reuse tblCompanyBackstage, tblLockerRoom (actual purpose/structure to inspect), tblAttribute, tblWorkerRelationship, tblMorale (company-specific), tblBehave (global), tblPendingBackstageIncident, existing company/worker/relationship/ScheduleUID references, completed show/Size/Finance/disciplinary records. Preserve current policies and worker circumstances. Active Other Factor logical requirements: associated company; canonical originating event identity, contribution, activation date, expiration date or authoritative resolution condition, factual description, most recent qualifying show replacement (including neutral), and deduplication after expiry/replacement/resolution. These are logical requirements, NOT approved field definitions or a separate history table. Confirm whether existing structures support them; design minimal additions only after inspection/approval. Commit event effects and processing checkpoint atomically. Reconstruct Atmosphere on load, never persist accumulating numeric Atmosphere. Preserve remaining duration; no runtime writes to Default.

**Reconciliation / exclusions:** 17 existing mappings below from supplied 021; all field types, defaults, keys and physical presence remain unverified. No duplicate columns, no silent imported policy conflict migration (No Drugs / Dirty Doctor), no permanent Locker Room Atmosphere history, no Backstage Strictness, no duplicate Morale/Personality/Relationship/disciplinary history or individual worker statistics. Related bundles DB-006/007 (absence/behaviour), DB-020/027/028/029/030/035 (story, size, Popularity, segment/show effects), shared future 022 and Backstage Incidents. Reuse existing completion identity; no physical table definitions authorized.

| Backstage Rule | Existing MDB field (verify) |
|---|---|
| No Drugs | BackstageDrugs |
| No Alcohol | BackstageAlcohol |
| No Smoking | BackstageSmoking |
| Three Hour Pre Show Arrival | BackstagArrive |
| Nobody Leaves Until Final Match | BackstageLeave |
| Catering Provided | BackstageCatering |
| Masseuse Provided | BackstageMassage |
| Chiropractor Provided | BackstageChiro |
| Transportation Organized | BackstageTransport1 |
| Transportation Paid For | BackstageTransport2 |
| Hotels Organized | BackstageHotel1 |
| Hotels Paid For | BackstageHotel2 |
| Dress Code Enforced | BackstageDressCode |
| No Outsiders Allowed | BackstageOutsiders |
| Dirty Doctor Provided | BackstageDirtyDoctors |
| Medical Staff Provided | MedicalStaffProvided |
| Backstage Security Provided | BackstageSecurityProvided |

**Source:** [021 implementation](../Gameplay/Backstage/IMPLEMENTATION.md), supplied specification sections 23, 24, 37, 39, 41. Gameplay decisions PWR-BS-01 through PWR-BS-14. Legacy WorkerRelationshipAndNameDrafts.cs verifies existing relationship category codes only; actual MDB uninspected.

### PWR-DB-037 | 022 Worker Attributes

**016E update:** 016E uses exact qualifying and existing contextual Attribute UIDs, no new codes; hidden UID131 refusal and eligibility changes need actual source transactions. DB-043.

**016C update:** 016C reuses exact existing Attribute UID sets and primary personality semantics; no additional Attribute IDs, persistent effectiveness or hidden information. Wire actual change lifecycle and slot mapping DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Retain tblAttribute. Logical assignment UID, WorkerUID, AttributeUID, Hidden, Permanent; actual existing field names/types/keys/defaults unknown. Earlier legacy Attribute and AttributeName must be inspected and deterministically mapped by verified name/identifier, never assume old numeric code equals new official UID. Preserve all original data; report invalid, unknown and ambiguous rows and require explicit correction. No physical schema changes authorized. Fixed 500 definitions, categories, effects and compatibility live in C#; no definition table or category All value.

**Save MDB:** Reuse same assignment mapping, preserve flags, unique worker/Attribute assignment, atomic replacements and original IDs. Runtime lifecycle requires assignment-associated fixed acquisition/expiry, renewal state, employer association for 478, signature identity/history for 462, once-career Breakout marker for 495 and verified completed match history for 461. Reuse existing save persistence; actual fields and types to be approved only if needed. No editable duration, Temporary flag, knowledge/discovery, duplicate Attribute definitions, independent morale/skill/popularity records, or System catalogue.

**Reconciliation / exclusions:** No actual MDB edits. Inspect constraints and backfill, invalid-load recovery, legacy name mappings (including revised names 59/92/428), runtime dates/identity and original history. Link DB-029/030/036 and future Gimmicks, Worker Popularity, Momentum, skills, injuries and incidents. Source: [022 implementation](../Gameplay/Attributes/IMPLEMENTATION.md); PWR-AT-01–15.

### PWR-DB-038 | 023 Gimmicks

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse tblWorker.FaceGimmicks, FaceGimmicks_Basis, HeelGimmicks, HeelGimmicks_Basis; tblContract.Gimmick, GimmickBasis, GimmickRating, GimmickStatus, existing Alignment; tblAlternate.Gimmick and GimmickBasis. Preserve free-text names, basis 0 None and 1–15, rating 0 Random and 1–6, status 0 Random and 1–4. Existing field names/types/lengths/defaults/keys require actual MDB inspection. No additional editable fields or library.

**Save MDB:** Same active contract fields; persist logical contract-specific identity and exact fractional Effectiveness, generated lifespan, consumed lifespan, advantage/disadvantage, historical debut/retirement/Legendary dates, adjustment cooldown/history, last turn/debut, planned action/idea, previous character history, qualifying distinct ScheduleUIDs and completed development/month/action checkpoints. Worker-level recognized canonical identities for single AttributeUID 462; reuse tblAttribute assignment and existing Creative Idea outcomes/consumption/history, original worker/contract/company IDs. Actual physical representation/types/indices/transaction mapping pending. No assumed new table or column, no new System catalogue.

**Reconciliation / exclusions:** Existing starting Random resolution and manual classifications require explicit initialization policies. Preserve existing save state; no reroll, invented starting dates or duplicate history. Verify legacy identity/recognition, exact decimal precision, dates and partial months; never overwrite worker face/heel defaults. Profile only displays name, basis, rating, status, advantage/disadvantage. Developmental instructions are logical, no new editable field. Coordinate DB-003, DB-024, DB-029/030, DB-037 and future 024. Source: [023 implementation](../Gameplay/Gimmicks/IMPLEMENTATION.md), supplied 023 sections 17–20; PWR-GI-01–16.

### PWR-DB-039 | 024 Worker Popularity

- [ ] Reconcile and verify database requirements. Status: **Open; physical field definitions unverified.**

**Default MDB:** Reuse existing editable whole-number worker regional Popularity (0–100), authoritative original WorkerUID/RegionUID, current editor. No new editable potential, Perception, worldwide average, fractional balance or Spillover percentage fields. Starting fractions zero; historical inactivity initialization pending. No new System catalogue.

**Save MDB:** Reuse tblWorkerPopularity, tblWorkerPopularityHistory, tblWorkerMinimumPopularity, tblPopularityChanges and existing separate tblCompanyPopularityHistory. Supplied 024 reports table-name strings present in previously inspected PWRSave.mdb; this does not verify types/keys, actual meaning or field availability. Inspect both physical databases. Only identified potentially new Popularity-specific storage is signed per-worker/per-region fractional balance if existing storage insufficient; no approved table/column/type definition yet. Preserve precise decimal remainder (-1,1), whole values, saturation rules, current global identity independent of contracts. Reuse existing historical activity/appearance/Attribute acquisition, result and change records for pre-show snapshots, actual direct change vs minimum, Breakout, last public activity, monthly inactivity checkpoint and durable completed occurrence/worker plus external event/worker identity. Actual key, field, type, backfill, null, migration and transaction mappings pending. Recompute derived worldwide/area average and Perception, do not create independently editable fields. No duplicate reporting/history table or automatic use of tblWorkerMinimumPopularity as Spillover cache.

**Reconciliation / exclusions:** 019 shared StandardSpillover map in C# (DB-028) but separate Company exposure policy, worker additive exposure (DB-009), existing result/history adapters (DB-029/030/035), 022 UID429 correction and single 495 assignment/history (DB-037), 023 actual character context (DB-038), 021 global Perception projection (DB-036). Do not renumber existing incident enums for proposed significance UIDs. Do not duplicate existing contracts, ratings, history or external awards. All runtime fields/keys/types require inspection and approval; no new physical fields authorized. Source: [024 implementation](../Gameplay/Popularity/IMPLEMENTATION.md), supplied 024 sections 16,27–29; PWR-WP-01–16.

### PWR-DB-040 | 025 Worker Momentum

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Reuse existing Contract Editor Momentum classification selection and configured starting contract data. Original ContractEditorLookups values 0 Random,1 Very Cold,2 Cold,3 Cool,4 Neutral,5 Warm,6 Hot,7 Very Hot,8 White Hot; new ten semantic choices and approved initial scores 5/15/25/35/45/55/65/75/85/95. New stored IDs, explicit legacy conversion and Random distribution not approved. Verify both MDBs and original editor/loader mappings before migration. No separate editable STM/LTM/Apathy fields. No new System catalogue.

**Save MDB:** Supplied 025 reports Unicode strings Momentum, tblContract, tblContractOffer, tblContractTermination and tblWorkerHistory in prior physical MDB inspection; this establishes names only. Logical worker/company unique relationship with decimal STM/LTM 0–100, nonnegative whole Apathy count, former employment final LTM and departure date; continuous employment across contract changes and independent employers. Reuse existing completion/history identities for show, match, angle, storyline/participant final award, Gimmick debut, turn and Final Boss acquisition/removal provenance. Angle participant Outcome is optional Neutral default (seven semantic outcomes); verify booking/history data and existing field support before proposing additions. Preserve existing actual scores and prior awards; no dedicated Momentum History or independently stored editable classification. Actual field types, keys, precision, null/default/backfill and transaction boundaries require inspection and approval. No physical new fields or tables authorized.

**Reconciliation / exclusions:** DB-020 Storylines, DB-029/030 Ratings/Angle, DB-036 Backstage, DB-037 Attributes UID440, DB-038 Gimmicks, DB-039 Popularity, contract/child company histories and future settings. Actual state independent of contract UID across continuous worker/company employment. Reuse actual legacy employment history, not inferred date or neutral prior value. Existing Enable Momentum setting binding pending; no new switch. Source: [025 implementation](../Gameplay/Momentum/IMPLEMENTATION.md), supplied 025 sections 22–24; PWR-WM-01–16.

### PWR-DB-041 | 026 Worker Morale

**016E update:** 016E approved actual individual reactions and refusal reuse company-specific 026 ledger and existing PoliticalExclusion/authority/criticism reason; no starting or passive award, no duplicate events. DB-043.

**016C update:** 016C actual reactions reuse this ledger's standard terms, canonical source and worker/company identity; existing appointment copy generates no starting incident, no duplicate court/intervention/support consequence. See DB-042.

- [ ] Reconcile and verify database requirements. Status: **Open; actual physical schema unverified.**

**Default MDB:** Reuse Contract Editor starting Morale classification, Neutral default. Approved ten midpoint values 5/15/25/35/45/55/65/75/85/95. Resolve actual starting field, classification codes, type/default/null, migration and imported contract values. Convert selected value once to signed difference from 55 in a 90-day initial incident, no Personality adjustment; Neutral no incident. No global Worker Editor morale field. Initial significance grouping pending MO-02.

**Save MDB:** Reuse existing individual incident architecture if supported. Historical TEW inventory references tblMorale (UID Long Integer, RecordName Short Text, WorkerUID Long Integer, FedUID Long Integer, MoraleType Byte, Level1/2/3/4 Integer, MoraleDate Date/Time, ShowName Short Text); these are reference-only, not verified PWR fields or Level meanings. Logical requirements: unique incident UID, actual worker/employer pair, semantic circumstance, descriptive text, universal significance, initial signed decimal magnitude, actual date, adjusted duration, ongoing/resolution state, origin reference and actual show reference. Multiple incidents per worker/company; unique durable source and unresolved grievance identity; retain enough history for duplicate prevention and rehire. Derived Morale, not an independently accumulated stat. Persist daily consecutive eligibility/streak and prior weekly/immediate evaluations, existing Pending Decisions and employment availability for release/notice/sitting-out, actual payment and promise identities. Existing tblContract, tblBehave, tblWorkerRelationship, tblLockerRoom, tblCompanyBackstage, tblPendingBackstageIncident, tblAssistantNotification reference responsibilities require physical inspection; no verified field or table existence claim. Reuse existing enable setting, existing history and checkpoints; no separate Morale History UI/table or new System catalogue.

**Reconciliation / exclusions:** Actual employer/loan ownership, source group/magnitude/duration, initial incident significance, exact decimal storage, source/event/checkpoint idempotence and transaction boundaries, finance same-day aggregation, Assistant condition identity and private profile scope. Integrate existing 007/011/012/016/018/020/021/022/023/024/025 registers and future Employment/Finance/Relationships/Promises. No physical new fields or tables authorized. Source: [026 implementation](../Gameplay/Morale/IMPLEMENTATION.md), supplied 026 stages 28–30, PWR-MO-01–16.

### PWR-DB-042 | 016C Locker Room Leaders and Chief Enforcers

**016E update:** 016E prohibits Stooge with Leader/Enforcer or Head of Talent Relations/Morale Officer; same company actual compatibility and shared tenure/review state; nonzero cross-section derived Atmosphere overlap was unapproved until 016G (now shared resolver, DB-044). DB-043.

- [ ] Reconcile and verify database requirements. Status: **Open; physical Default and Save schema unverified.**

**Default MDB:** Historical original-code references identify tblCompanyPower.LockerRoomLeader1, LockerRoomLeader2, LockerRoomLeader3, LockerRoomLeader4, LockerRoomLeader5, ChiefEnforcer1, ChiefEnforcer2, ChiefEnforcer3. Verify actual table/field availability, company and Worker UID references, Access types, indexes/referential constraints, vacancy representation (NULL versus zero or other encoding unresolved), valid starting appointments and relationship/contract/Attribute mappings. Do not infer from logical nullable slot/date projections. Preserve existing Morale Officer and all unrelated fields. Copy starting assignments using approved New Game mapping without appointment emails or Morale incidents.

**Save MDB:** Reuse eight company-specific slots, actual employee/contract UID, consent, replacement/removal transaction, current game date and actual shared management appointment tracking. Durable start date must be available per company, worker and role for the 90-day stability rule. Actual table/field and Access type not verified, no approved column/table addition; legacy no-date initialization unresolved. Reuse existing once-per-month and three-month review markers; no arbitrary generated historical dates or new calendar fields without approval. Preserve appointment and incident/history records across reload. Reuse current worker Respect, Toughness, Reputation, Attribute assignments and five existing relationship categories; never persist derived role Effectiveness or suitability as a new Skill. No additional ongoing stored Atmosphere factor for derived terms. Reuse existing actual disciplinary incident/Passive Court, email, individual company Morale, global Behaviour, temporary collective factor and relationship-event identities; no duplicate court/discipline notification or reward; keep transactions atomic. Shared wage demand is derived for the employer, no new contract pay/expense field.

**System data:** Existing UID, Attribute, Skill and relationship class catalogues only; no new lookup codes, persistent Management Trust, new Business History employment type or record for informal appointments. Existing classification/incident identity mapping pending future incident/relationship systems. No new UI or physical schema approved.

**Source and shared dependencies:** [016C implementation](../Gameplay/Management/LOCKER-ROOM-IMPLEMENTATION.md), supplied final 016C sections 15–16; PWR-LR-01–14. Cross-reference DB-007 Behaviour, DB-021 Business History, DB-023 Company Power Structure, DB-025 Talent Development, DB-036 Backstage, DB-037 Attributes, DB-041 Worker Morale; actual 016D service, Worker Relationships, Backstage Incidents, contracts and AI mapping remain outstanding. No physical MDB changes.

### PWR-DB-043 | 016E Senior Officials and Backstage Staff

- [ ] Reconcile and verify database requirements. Status: **Open; physical Default and Save schema unverified.**

**Default MDB:** Historical original source references tblCompanyPower.SeniorRoadAgent (legacy field for PWR Senior Producer), SeniorReferee, TravelOrganiser, Stooge. One Worker UID reference per optional company appointment. Verify actual field existence, physical Access types, Company UID/Worker UID PK/FK, vacancy sentinel/nullability/default, enabled roles, contract ownership, actual Skills, Attribute assignments and existing values. Do not silently resolve incompatible or invalid imported slots; approve validation and legacy handling. Preserve distinct MoraleOfficer and unrelated slots. Valid starting appointments transfer without Emails, Morale/relationship reward or compensation changes. No new starting data fields approved.

**Save MDB:** Reuse four slots and existing company/worker role/contract and relationship records, management appointment dates and monthly/quarterly processing checkpoints, preserving known tenure and not inventing unknown historical dates. Exact physical date/checkpoint mapping/type unresolved, no approved new field or table. Authoritative Skills and Overall Behaviour (actual tblBehave range and 0–100 projection pending), 016D coworker and booker relationship scope, existing organized transport/hotel policy and expense records. Actual completed arrangements identity/activity, relevant show and completion availability, existing finance expense transaction/once-only processing; resolve existing storage fit before any proposed migration. No new revenue, salary, wage, stored role suitability/effectiveness, or permanent reliability/Trust field. Current derived Atmosphere terms not persisted as expiring factors. Reuse existing active factor origin/points/activation/expiry, actual recipient Morale/Behaviour/relationship event identities and notifications.

**Confidential incident/report state:** Map underlying actual development and materially changed revision identity, already processed discovery attempt (including failures), actual discovery/accuracy decisions and report outcome/recipient/content, restrictions for actor visibility, exposure/awareness/temporary consequence and investigation identity to existing incident, Email and saved processing machinery where possible. Actual physical representation, types, indices, keys, retention and atomicity unverified. No assumption an Email is a complete durable checkpoint; no approved new table/field or duplicate incident code. Confidential Stooge information must not leak to unrelated workers/companies, public News/Business History or AI truth access. Actual saved data lifecycle and starting/imported role confidentiality verified before launch.

**System data:** Reuse exact existing Attribute, Worker Skill, ordinary professional role, relationship and incident classifications. Do not introduce new Attribute UIDs, additional positions or Business History values; preserve all six original formal employment types. MoraleOfficer independent; 016G subsequent rule implementation and existing reference verification DB-044.

**Source:** [016E implementation](../Gameplay/Management/SENIOR-STAFF-IMPLEMENTATION.md), supplied final 016E sections 12–13; PWR-SO-01–16. Shared DB-007, 021, 023, 025, 029, 030, 036, 037, 041 and 042. Requires actual Default/Save/contract/role/relationship/finance/incident/Email and AI mapping, backed-up migration testing if required, actual saved-game verification. No physical MDB changes.

### PWR-DB-044 | 016G Morale Officer

- [ ] Reconcile and verify database requirements. Status: **Open; physical Default and Save schema unverified.**

**Default MDB:** Original tblCompanyPower.MoraleOfficer reference, distinct from HeadOfTalentRelations. One optional Worker UID per company. Verify field presence, physical Access type, referenced key, constraints, null/default/vacancy representation, contract and unique primary mapping, editor validation and exact New Game mapping. Current nullable C# projection is not an approved MDB sentinel/type. Starting valid appointment imported without reward, introductory Email, relationship effect or wage amendment. Reject malformed/conflicting imported appointments according to approved validation, never substitute automatically.

**Save MDB:** Reuse existing appointment and contract/company/worker references; actual start date, consent, removal, known or unknown legacy tenure, monthly vacancy/quarterly incumbent checkpoints and transaction identities through shared management persistence. Verify existing field fit, types, keys and date anchors. Reuse 021 OtherFactor storage for actual completed activities: unique origin, activity kind, factual description, original adjusted decimal points at execution, activation and original expiry. Preserve original contribution after changes/removal/reload. Single approved expense and factor in existing financial/activity transactions; no separate salary, budget, fee or new activity code. Existing recommendation/advice/checkpoint, actual individual company Morale ledger and Personal/Professional relationship progression/event identities; preserve settings and actual shared outcome/dedup. No durable effectiveness/suitability/probability, direct role contribution or worker Skill. No new table/column approved by this specification; any missing mapping must be separately approved.

**System data:** Reuse official primary and supporting Attribute UIDs, existing activity/relationship/incident classifications, and six Business History employment types. Morale Officer alone creates no formal Business History entry or UID 7. Distinct concurrent formal roles retain existing history. No new lookup catalogue.

**Source and shared dependencies:** [016G implementation](../Gameplay/Management/MORALE-OFFICER-IMPLEMENTATION.md), supplied final specification sections 11–12; PWR-OFF-01–12. DB-021, DB-023, DB-025, DB-036, DB-037, DB-041, DB-042, DB-043 and actual 016D service; SO-10 resolved design portion. No physical MDB changes.

### PWR-DB-045 | 027 Worker Relationships

- [ ] Reconcile and verify database requirements. Status: **Open; physical Default and Save schema unverified.**

**Default MDB:** Verify existing tblWorkerRelationship and exact original primary identity, two permanent Worker references, independent original Family 0–11, Personal 0–9, Professional 0–9, Romantic 0–6 and Mentor/Protégé 0/1 code mappings, orientation and directional roles. Reconcile valid explicit editor configuration, conflicting nonzero duplicate records, nonexistent/self workers and exact New Game copy. Starting counters derive only from approved classification values; no initial event or Morale. Physical field names/types, keys, null/default representation and original role direction are unverified.

**Save MDB:** Preserve original identities/orientation, global unordered pair uniqueness, independent classifications, directional family/mentor facts and exact bounded Personal/Professional/Romantic counters (including neutral visible classification with nonzero progress), canonical source origin/category/pair, original outcome, date and durable dedup history. Logical requirements only; no new fields/tables authorized. Reuse actual 026 employer-ledger grievances and 021 relationship projection; actual roster, attendance, employment interest, Behaviour and management use the same facts. All completed changes and owning-system effects require authorized transaction/retry behavior; preview/load must not mutate or reroll. Verify sparse storage rather than materializing all worker pairs.

**System data:** Reuse existing classification codes, Attribute UIDs and original catalogue; no new codes or Attribute definitions. Existing 5,000-character descriptive text and Producer terminology prerequisites apply where appropriate. No separate relationship Chemistry, company relationships, wage modifier or new UI schema. Reconcile DB-036, DB-037, DB-041, DB-042–044 and relevant actual contract, training and event services.

**Source:** [027 domain implementation](../Gameplay/Relationships/IMPLEMENTATION.md); PWR-WR-01–13. No physical migration authorized or applied.

### PWR-DB-046 | 028 Backstage Incidents

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** Verify existing starting world references and policy/worker/Attribute configuration; no generated incidents, hidden field additions or starting history inferred.

**Save MDB:** Inspect tblPendingBackstageIncident, tblLockerRoom, tblCompanyBackstage, tblMorale, tblBehave, tblWorkerRelationship and tblAttribute; reconcile existing identities, actual source/occurrence/date/company/show, participants and directional roles, significance, lifecycle, actual decision maker, authority, action, outcomes, knowledge and distinct recipient/effect checkpoints. Reuse existing financial, contract, absence, health, decision, news and history storage. Verify all types, keys, null/default semantics, indexes, uniqueness and backfill; no physical names beyond referenced existing tables authorized.

**System data:** Reconcile existing incident/discipline/significance labels and lookups against actual System definitions, retaining original IDs; semantic C# enums are not verified storage codes.

**Reconciliation / exclusions:** DB-007 Behaviour values superseded logically only; DB-036 collective factors and expiry, DB-037 Attributes, DB-041 Morale, DB-042/043/044 management, DB-045 Relationships remain authoritative. No duplicate Morale/Relationship/Behaviour/Atmosphere/Health/Chemistry engine, no new physical schema, no fixed fine or suspension, no physical migration. Preserve actual history after expiry and commit canonical origin/purpose/recipient scope atomically with owning state; no reroll on load. 016D full appointment rule service remains outstanding.

**Source:** [028 implementation](../Gameplay/Incidents/IMPLEMENTATION.md); BI-01–09, WB-01–05.

### PWR-DB-047 | 029 Feuds

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default MDB:** No additional starting definition or physical change approved; inspect actual applicable references and starting narrative mappings if present.

**Save MDB:** Retain separate tblFeud and tblFeudHistory, distinct from the existing Storyline tables (DB-020). Proposed tblFeudParticipants association links the actual Feud UID and original Worker UID without the legacy four-worker limit. Preserve Worker1UID through Worker4UID until equivalent associations are verified; preserve all historical participants, inspect whether separate historical relation is required. Reuse company, championship and worker references. Verify existing start/end information, public recap/stakes mapping, actual keys/constraints/types/nulls/defaults, history, stable identity, source transaction and checkpoint linkage. No physical changes or extra fields authorized.

**Earlier recorded mappings, not physically verified:** tblFeud: UID, CompanyUID, Worker1UID through Worker4UID, MajorShows, MaximumMonths, FeudLevel, FeudStartDate, TagTeamBreakup, FeudRecap, RefreshText, Count1, Count2, Count3, ThisShow. tblFeudHistory: UID, CompanyUID, Worker1UID through Worker4UID, FeudStartDate, FeudEndDate, MonthsLeft. Do not assign numeric meanings or remove legacy fields without approved inspection.

**System data:** No additional Feud progression lookup, rating or calculation catalogue approved.

**Reconciliation / exclusions:** Transfer introduced ongoing narratives on authorized company control change once; preserve original date, public context, participants, stakes, histories and reward checkpoints. Do not maintain duplicate active records or require private former-player creative plans. Draft/held/transitioned handling, Heat/Level and identity/history mappings pending. In-memory receipt/archival representation is not a physical new table proposal. No new Heat formula, five-stage system, or full second Storyline editor. See FE-01–07, SL-01/02/15.

**Source:** [029 implementation](../Gameplay/Feuds/IMPLEMENTATION.md), approved 029 specification.

### PWR-DB-048 | 030 Tag Teams

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unverified.**

**Default and Save MDB:** Retain tblTagTeam: UID, RecordName, TeamName, Partner1, Partner2, Company (optional; blank global), TeamType (1–6), Formed, Disbanded, Reformed, Manager, Finisher, FinisherDescription, Biography. Verify actual physical names/types, optional conventions and 5,000-character descriptive capacity. Existing Experience is a legacy migration source only; do not retire until validated. Preserve original team IDs, ordered partner references and all identity/history rows.

**Approved new tblTagTeamExperience: exactly three fields:** Worker1 (required integer reference, lower original Worker ID), Worker2 (required integer reference, higher original Worker ID), Experience (required exact decimal 0–100 supporting 0.05 increments and fractional values). Composite primary key (Worker1, Worker2); no UID, Company, TeamUID, name, classification, manager, match count or receipt field. Verify actual Access types and enforce distinct valid references, canonical order, uniqueness and range. Each save has its own mutable world-wide shared pair ledger initialized from its selected Default. No physical modification performed.

**Migration:** Normalize all legacy partner IDs. Identical values collapse into one authoritative row. Conflicting, invalid or unreadable values or references require explicit report and resolution; preserve source rows, no max/average/sum or silent repair. Dry-run rule report provided. Validate retrieval from every team identity before retiring legacy field. Existing match completion transaction/checkpoint must handle once-only updates; no extra columns authorized in the three-field table. Preserve shared values when identity changes or becomes inactive.

**Reconciliation / exclusions:** Existing 020A weighted pair contribution, separate Chemistry and UID217 Attribute logic; overlapping rating aggregation pending. No stable/relationship/morale changes or added numerical AI rules. Actual editor, AI and finalized match integration pending TT-01–07.

**Source:** [030 implementation](../Gameplay/TagTeams/IMPLEMENTATION.md), approved 030 specification.

### PWR-DB-049 | 031 Events

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unchanged.**

**Source metadata:** 031 specification reports inspected PWRSave.mdb tblEvent (27 fields): UID Long, Name Text, Company Long, Logo Text, Brand Long, FixVenue Long, FixAreaRegion Integer, AvoidHolidays Byte, EventType Byte, AssociatedTVShow Long, Status Byte, Schedule Byte, PositioningShift Integer, BaseMonth Byte, NextScheduled Date/Time, MultiDayEvent Date/Time, Revives Date/Time, GoesDormant Date/Time, Length Integer, Intent Byte, Importance Byte, SeasonFinale Boolean, StartOfTour Boolean, EndOfTour Boolean, NamePostfix Byte, NextPostfixNumber Integer, AIInstructions Byte. Verify Default and actual Save before migration; retain all original fields/identities.

**Approved changes:** Importance Byte to Decimal (0–100, preserve fractions); add ImportanceGrowthYear Integer and ImportanceGrowthThisYear Decimal (0–4 actual positive annual growth), reset annual counter without altering permanent Importance. Apply new five Intent codes 1 Regular,2 Special,3 Major,4 Flagship,5 Throwaway without legacy conversion. Schedule 1 Annual,2 Monthly,3 Weekly,4 One Time,5 Biweekly,6 Bimonthly,7 Quarterly,8 Semiannual. Length 60–480 by 30. Preserve existing two EventType codes, optional AssociatedTVShow and SeasonFinale Boolean. No EventClassification, SchedulePattern, ScheduleAnchorDate or Event biography column.

**tblDailyShowSchedule:** Existing reported UID Long, CompanyUID Long, PlayerControlled Byte, EventUID Long, TVShowUID Long, ShowOrder Byte, ShowImportance Long, Influence Long, TapingOrder Byte, ScheduledDate Date/Time. Add only approved EventEditionUID Long (first existing schedule UID in each edition) and EventNight Byte (1–3). Ordinary TV no edition; associated TV special references both EventUID and TVShowUID on same original UID. Retain 001 booking/ticket/announcement relationships.

**tblShowHistory:** Reuse reported 16 existing fields RecordName Text, UID Integer, ShowName Text, Company Long, ShowType Byte, ShowUID Long, Brand Long, ShowDate Date/Time, BroadcastDate Date/Time, Region Integer, Venue Long, Attendance Long, OverallRating Integer, SellOut Boolean, ShowDuration Integer, ShowDescription Memo. Preserve historical snapshots and 5,000-character descriptive convention; verify ShowUID/ShowType mapping, retained edition grouping, scheduled classification lock, completed edition receipt and durable atomic completion. No new history fields/table approved; propose minimal reconciliation if necessary.

**Exclusions:** No separate Event, Edition, Importance or history table; no added legacy Intent mapping; no extra recurrence fields. Existing Supplementary Programmes and Advance Booking requirements remain independent. EV-01–10, CP-02, AB-05.

**Source:** [031 implementation](../Gameplay/Events/IMPLEMENTATION.md), approved 031 specification.

### PWR-DB-050 | 032B Decisions

- [ ] Reconcile and verify database requirements. Status: **Open; physical schema unchanged.**

**Save MDB:** Reuse source-owned pending tables identified by 032B: tblPendingBackstageIncident, tblPendingCompanyRelationship, tblPendingHiring, tblPendingMedia, tblPendingRenegotiation, tblPendingTrade. Verify actual fields, primary identities, WaitingForUser or equivalent, source status, current player/company scope, and durable actionable/resolved transitions. Reuse tblContractOffer for actual offers and tblContractTermination for actual termination, not a pending resignation/release request. No recreation of discarded redundant pending tables.

**Approved renegotiation scope clarification:** tblPendingRenegotiation serves both worker contract renegotiations and Joint Promotion Event edition renewal negotiations. Verify existing table structure, source identity/discriminator and reference compatibility; no new columns or separate event pending table approved. Do not duplicate the same renewal in tblPendingCompanyRelationship. Initial proposals and renewal workflows remain distinct.

**Conditional candidates only:** tblPendingSponsorship (if existing sponsorship negotiation storage cannot represent a final player-actionable response), tblPendingContractExit (if existing employment storage cannot represent pending resignation/release independently from completed termination). No exact new fields, types, IDs, indexes or migrations approved. Resolve against source storage first. No universal tblDecision, stored count/toggle or duplicated proposal payload. No Default MDB/editor runtime decisions.

**Integrity:** Source effects and pending resolution must commit atomically; rebuild player-only outstanding projection on load/refresh, no duplicate processing or source payload. Ignore Mail settings for required decisions. Existing source proposals, history and finance remain authoritative. DE-01–05, 032C advancement, 032A Mail and source systems.

**Source:** [032B implementation](../Gameplay/Decisions/IMPLEMENTATION.md), approved 032B specification.

### PWR-DB-051 | 032C Game Advancement (reuse only)

- [ ] Verify existing physical mappings and transactional integration. Status: **Open; no structural change approved.**

**Save MDB:** Reuse tblGameInfo CurrentGameDate, GameStartDate, GamePhase, GameStage, PreProcessingComplete, StopForMail, ReturnToOffice as reported in 032C inspected source. Verify actual types, original phase/stage codes, preprocessing semantics, valid resume state and transaction boundaries. Logical AM/PM domain values are not physical codes. 032H resolves StopForMail/ReturnToOffice, AutoSave/AnnualBackup boundaries (DB-053). Use existing schedule, Decisions, Mail, source-specific progress/processing state, history and transactions. Persist successful PM source effects and rollover with appropriate existing checkpoints; no duplicate processing, date, calendar, advancement table, universal history table, saved destination, cancellation flag or indicator. Preserve AM/PM and actual stage on load; do not restart old operation. No Default changes. GA-01–06 / DE-05.

### PWR-DB-052 | 032D Preferences

- [ ] Reconcile approved schema and source mappings. Status: **Open; physical schema unchanged.**

**Save MDB tblPlayerInfo:** reported original 14 fields. Retain UID Long, WorkerUID Long, CompanyUID Long, Role Byte, EmploymentDate Date/Time; retain AutoSave, Scouting, MainEventAtTop Boolean as separate existing settings. Retain Morale, Momentum, AdvanceBookingReminder Boolean. Rename/replace LockerRoom -> BackstageAtmosphere, RoadAgentTips -> ProducerTips, AdvanceBooking -> AdvanceBookingBonuses (Boolean); verify legacy semantics before migration including independent penalties, no duplicate old/new flags.

**19 approved new Boolean fields:** GimmickEffects, ChemistryEffects, WorkerRelationshipEffects, StorylineHeatEffects, CrowdManagement, CrowdBurnout, OverusePenalties, RepetitiveBookingPenalties, AdvanceBookingPenalties, MatchRatioRequirements, MatchAimRequirements, StorylineRequirements, ProductionQualityPenalties, WorkerFatigueEffects, RingRustEffects, CreativeEnergyRequirements, Colours, DirtSheet, OveruseWarnings. Total 33 fields: five identity/employment, three retained other settings, 25 Preferences (20 gameplay + five presentation). All 20 gameplay default true unless explicit saved defaults; verify five presentation defaults. No OwnerGoals, RandomBackstageIncidents, Generated Worker Indicators or tblPlayerPreferences.

**Reconciliation:** original tblGameInfo Chemistry meaning/scope and mapping to player ChemistryEffects, distinguish StorylineRestrictions, 032H approves removal of Chemistry/StorylineRestrictions and rename DisplayGeneratedWorkers -> NewWorkerHighlights, resolves StopForMail/ReturnToOffice; DB-053. Do not physically remove/migrate unverified fields. Keep tblPlayerMailSettings distinct. Application-level explicit defaults storage to be verified separately, no new table approved. Current save and future defaults distinct; preserve existing save values/identity/records and unrelated AI behavior. Verify types, legacy migration, existing source references, transactions, load/default initialization and round-trip on copy before migration. No Default MDB structural changes. PF-01–06.

### PWR-DB-053 | 032H Game Settings

- [ ] Verify approved 38-field tblGameInfo migration and settings persistence. Status: **Open; physical schema unchanged.**

**Save MDB:** original reported 34 fields. Remove StorylineRestrictions Boolean, CompanyPopularityLimit Byte, Chemistry Boolean after verified legacy semantics/mapping; rename DisplayGeneratedWorkers Boolean -> NewWorkerHighlights Boolean (legacy behavior not presumed equivalent). Add seven Booleans: AutoBalanceWorkforce True, PictureRequirement False, OrganicBiographies True, CompanyRankingEffects True, LoadingScreenProfiles True, BackgroundLogos True, DefaultBackdrop True.

**Full proposed 38-field inventory:** Long Integer: UID, RunningShowUID, RunningShowAttendance, RunningShowMood, TV_Rating_Unit, PPV_Rating_Unit. Text: PictureFolder. Date/Time: CurrentGameDate, GameStartDate, LastNewCompanyDate. Byte: GamePhase, GameStage, Restrictions, InjuryFrequency, RandomEventFrequency, DeathFrequency, RunningShowReferees, RunningShowNote. Boolean: PreProcessingComplete, NewWorkerHighlights, BoomBust, StopForMail, ReturnToOffice, WorkerRegeneration, DirtyTricks, OrganicWorkerGeneration, OrganicCompanyGeneration, Oversaturation, Graduation, CelebrityGeneration, AnnualBackup, AutoBalanceWorkforce, PictureRequirement, OrganicBiographies, CompanyRankingEffects, LoadingScreenProfiles, BackgroundLogos, DefaultBackdrop. 12 runtime fields retained, 26 editable settings. No runtime state in application defaults.

**Approved defaults and codes:** InjuryFrequency/RandomEventFrequency Byte 0 None, 1 Low, 2 Normal (default), 3 High, 4 Extreme; DeathFrequency Byte 0 None, 1 Low, 2 Normal (default), 3 High only; Restrictions Byte 0 None, 1 Partial (default), 2 Full. TV_Rating_Unit 750000; PPV_Rating_Unit 500000 (positive Long Integer). PictureFolder compatible selected collection. BoomBust False, ReturnToOffice False, PictureRequirement False; all other editable Boolean settings True. AutoSave True remains tblPlayerInfo only. No Skin, battles, Kenny deaths, universal growth limit, extra game settings/backup table.

**Reconciliation:** existing actual MDB types, codes and migration on copy; DB-052 player ChemistryEffects and independent StorylineRequirements/Heat; preserve state/history, actual underlying mechanics and Mail category settings. StopForMail master interrupts only new Important Mail when enabled, still consumes notification processing state, no mandatory stop bypass. ReturnToOffice False -> News; True -> Company Office. Separate safe active-save/annual recovery file copy with durable source idempotence, no automatic deletion; exact paths/naming/config persistence pending. No Default MDB changes. GS-01–06 / GA-01–06.

### PWR-DB-054 | End of Year Awards

- [ ] Rule layer implemented; physical schema audited on supplied copies only. On January 1, 2027, user explicitly directed implementation of rules first and deferred persistence. No approval for DDL or database changes.

**Default MDB and Save MDB:** Both supplied copies have tblEndOfYearAwards (40 fields, 30 historical rows) and tblEndOfYearCompanyAwards (36 fields, 688 historical rows). Preserve existing yearly historical winners, field types, category mappings, UID values and existing 0/None presentation. Worldwide identity is AwardsYear (Integer); company identity is FedUID (Long) and AwardsYear (Integer), with RecordName (Text). Existing winner UID fields are Long; MatchOfTheYearTeam1 through 6 are Byte. Do not reinterpret the existing match/card definition references as Show History or Match History UIDs. See verified field names in [AwardHistoryMappings.cs](../Gameplay/Awards/AwardHistoryMappings.cs). No database changes were made.

**Save-only reconciliation, pending approval:** Supply existing authoritative award program activation date/year, company configuration and immutable custom name/asset snapshots, purchase transaction and ownership, frozen top-five evidence and all-category pending selections, canonical per-company/year completion identity and atomic advancement/decision checkpoints, original match/show history identities, complete historical participant/side snapshots and final scores. Verify actual defaults, Access types, uniqueness, source ownership and existing finance/decision storage before proposing exact fields. Current wide history rows cannot preserve all those facts; do not silently overload fields. Historical starting records remain untouched. Store state only in the active database's own SaveGames directory.

**Historical evidence:** tblShowHistory (ShowDate, FedUID, OverallRating Byte); tblMatchHistory (ShowHistory, MatchType, MatchRating Byte); tblMatchHistoryCompetitors (MatchHistory, Worker, WorkerName, Side, IndividualRating Byte); tblAngleHistory/Participants (IndividualRating Byte, no historical participant role). Actual staff role/rating per match and managerial angle role, contemporaneous operational company size and archived recognized team identity must be available before annual processing. tblTagTeam contains current membership and dates but does not establish every historical match's team UID. tblCompanyPopularity has Over1 through Over72, current Byte values only; authoritative beginning/closing annual snapshots are needed. Neither supplied copy has the award activation/frozen nomination stores or a complete live finance/decision/advancement mapping. No fictional baselines, current skill substitutions or recalculated historical winners. PWR-EYA-01 through 05.

**Source:** PWR_End_Of_Year_Awards_Gameplay_Implementation.md, sections 1–22; [rule implementation and audit](../Gameplay/Awards/IMPLEMENTATION.md).

### PWR-DB-055 | Figurehead and Figurehead Heir

- [ ] Read-only physical inspection of supplied Default/Save copies completed; widening and runtime processing require approval/reconciliation. Neither MDB modified.

**Default and Save:** verified tblCompany.FedUID (Long), TheFace (Long), Heir (Long), TheFaceLength (Byte), HeirLength (Byte). Both contain 92 company rows with null or zero role/counter values. Byte counters cannot represent the approved 360-day threshold or 1,800+ days. Propose widening those two existing fields to Long Integer, preserving actual values; do not add duplicate tenure counters/dates or reinterpret stored numbers. Verify editor seed options including current 365/366/731 etc. against approved 360-day convention, then migrate and round-trip on authorized copies only. Manual assignment uses same fields if values are representable; runtime daily tenure persistence is not complete.

**Save source mapping:** tblContract Employee/Employer Long, ContractBegins Date/Time, ExpiresIn Integer, Push/Alignment Byte, Wrestler/PartTime Yes/No; tblWorker Active/Wrestler/Part_Time/NonWrestler/Retired/Deceased/LeftTheBusiness; tblWorkerSkills StarQuality/Charisma Byte, tblWorkerPopularity and tblCompanyPopularity Over1..Over72 Byte; tblAttribute Attribute Integer, WorkerUID Long, Permanent Yes/No. Reuse existing company/date source, contract expiry semantics, official fixed attribute IDs and row identities. Missing worker-skill data (one row in each supplied copy) is not zero. Verified 0 Neutral, 1 Face, 2 Heel, 3 Tweener. Existing Advance Booking and actual completed appearance, morale, relationship, AI checkpoint evidence to reconcile with owning systems. No dedicated preference or duplicate financial/history source. FH-01–05.

**Source:** PWR_Figurehead_Implementation.md, [rule implementation and audit](../Gameplay/Management/FIGUREHEAD-IMPLEMENTATION.md).

## Shared descriptive text storage requirement (not an additional gameplay system)

- [ ] **PWR-DB-TEXT-01** — Verify every editable long-form biography, profile, description, narrative and free-form notes field in Default and Save and applicable editable catalogue data. Application limit: 5,000 characters inclusive per field. Use existing Long Text/Memo fields where adequate; any actual short-field conversion or provider/parameter binding change must follow inspected, approved mapping and backed-up migration tests. Access Short Text is not a Text(5000) storage design. Inventory actual field names/types/validation rules; check long multiline and non-ASCII round-trip at full length and rejected over-limit writes without truncation. Review historical data exceeding 5,000 or source fields too narrow explicitly; preserve source text and do not silently discard/trim it. Existing short names, paths, IDs, codes and generated/read-only historical outputs keep their own storage requirements. No new table, schema or actual MDB change authorized by this rule alone. See PWR-TEXT-01 and DEVELOPMENT.md.

## Shared Producer terminology and legacy storage mapping (not an additional gameplay system)

- [ ] **PWR-DB-TERM-01** — PWR uses Producer for the ordinary professional role and Senior Producer for its 016E appointment. Inspect Default/Save MDB worker-role, contract, booking note, show assignment, management appointment, Attribute and historical reference fields and lookup values. Preserve identity, keys, ordinal/lookup values and existing records; map verified legacy field names (including original-code tblCompanyPower.SeniorRoadAgent) to the Producer/SeniorProducer runtime names. Do not assume a physical field named SeniorProducer exists; do not add a second role or appointment or rename physical fields without inspected approved migration. Verify UID-preserving Attribute name aliases for 240–253 and 401 and historical descriptive text without rewriting it silently. No physical MDB changes applied. See PWR-TERM-01 and PWR-SO-01.

## Shared migration prerequisites (not additional gameplay systems)

- [ ] Obtain actual clean copies of PWRDefault.mdb, PWRSave.mdb and relevant System catalogues; inventory tables, columns, DAO/OleDb types, widths, nullability, defaults, indexes, PK/FK relationships and existing rows. Compare both structures and historical schema reports before classifying any proposed field as missing. PWR-INT-01.
- [ ] Approve New Game transfer mapping per table and field, preserving UID references, starting definitions, historical records and real null semantics; distinguish starting state from generated/runtime data. Never use a player's live save as template.
- [ ] Resolve shared identity and type compatibility: Access Integer is signed 16-bit, Long Integer signed 32-bit; do not silently widen AutoNumber or change its generation behavior. Match all references, especially venue capacity/UID, angle history IDs, region IDs and original worker/contract IDs. Map legacy lookup codes explicitly rather than casting enum ordinals.
- [ ] Approve numerical storage/round-trip precision for decimal company and worker Popularity, fractional Fan Loyalty, Creative Energy, Prestige, Heat and money. No silent loss, overflow or duplicate independent stats; keep whole-number display separate from persisted precision.
- [ ] Reuse existing decisions, finance, history, processing/completion keys, News/Mail, schedule and transaction structures. Require atomic writes and uniqueness for monthly/daily/show/segment/transaction outcomes and save/load/reopen; do not add a checkpoint column per rule merely because code accepts a processed-ID set.
- [ ] Approve migration order, backups, reversible or forward-copy procedure, lossless transforms, orphan/duplicate handling, data verification and Windows Access tests. Approve each destructive change individually. Preserve existing user records and unrelated legacy tables.

## Detailed schema proposals transcribed from repository documentation

These excerpts are historical proposals, not verified DDL. Where proposals conflict with later rules, use the system entries above and resolve through approval. Reuse existing equivalent structures; do not create duplicates. Exact physical key/nullability/default/index/backfill remains open unless explicitly documented.

### PWR-DB-001 schema details

Source: [RULES-001-002.md](../Gameplay/RULES-001-002.md)

Approved schema, to verify against actual MDB before applying:
- tblAdvanceBooking: ScheduleUID Long, Announced Yes/No, AnnouncedDate Date/Time, CreatedDate Date/Time.
- tblAdvanceBookingMatchParticipants: Revealed Yes/No.
- tblDailyShowSchedule: Region Integer, Announced Yes/No, AnnouncedDate Date/Time, TicketsSold Long, TicketRevenue Currency, ProjectedAttendance Long, InitialProjectedAttendance Long, LastTicketProcessing Date/Time, ShowStatus Byte (codes unresolved).
- tblVenuesAndLocations: ManagementType Byte default 2, HireCost Currency (editor and System MDB also support).
- tblAngleHistory: AngleOutput Long Text.
- tblAdvanceBookingVenue (save only): UID Long PK, ScheduleUID Long, CompanyUID Long, VenueUID Integer, BookingDate Date/Time, BookingFee Currency, RequiredAttendance Long, Status Byte 0 confirmed/1 cancelled/2 completed, CancellationDate Date/Time.
- tblVenueFaith (save only): CompanyUID Long and VenueUID Integer composite PK, Faith Byte.
- tblVenueFail (save only): UID Long PK, ReservationUID Long, CompanyUID Long, VenueUID Integer, FailureDate Date/Time, FailureType Byte, FailureSeverity Byte, ExpiryDate Date/Time. Codes and severity unresolved.

### PWR-DB-012 schema details

Source: [TrainingFacilities/IMPLEMENTATION.md](../Gameplay/TrainingFacilities/IMPLEMENTATION.md)

#### Proposed schema (not applied)

Extend tblTrainingFacility: FounderWorkerUID (Long), ActualOpenedDate, ActualClosedDate, GraduationBlockedUntil (Date/Time).
Extend tblWorkerTraining: AssignmentReason, AssignmentStatus, PhysiqueObjective, TargetBodyType (Byte); AssignmentStartDate, AssignmentEndDate, LastTrainingDate (Date/Time); TargetWeight (Integer).
Proposed new tables: tblTrainingFacilityAffiliation, tblTrainingFacilityCoach, tblTrainingGraduateRecruitment, tblTrainingFacilityMonthly, tblTrainingSeminar, tblTrainingSeminarParticipant, tblWorkerAchievableBodyType. Exact columns, keys, relationships, nullability, migration/backfill and status codes require schema review and approval.
Retain tblGraduate, tblWorker, tblWorkerDevelopment, tblContract, tblCompanyFinance, tblCompanyFinanceHistory, tblMail and tblWebsiteNews. No database change has been made.

### PWR-DB-013 / 014 schema details

Source: [Broadcasting/OWNED-BROADCASTERS-SCHEMA.md](../Gameplay/Broadcasting/OWNED-BROADCASTERS-SCHEMA.md)

| Proposed table | Proposed fields and Access types |
|---|---|
| tblBroadcasterManagement | BroadcasterUID Long, EstablishedDate Date/Time, ClosedDate Date/Time, PricingCategory Byte, PendingPricingCategory Byte, PriceChangeDate Date/Time |
| tblBroadcasterCoverageHistory | UID Long, BroadcasterUID Long, GameArea Byte, PreviousCoverage Byte, NewCoverage Byte, InvestmentCost Currency, ChangeDate Date/Time |
| tblBroadcasterSubscription | UID Long, BroadcasterUID Long, Region Byte, ActiveSubscribers Long, LastProcessedDate Date/Time |
| tblBroadcasterFinanceHistory | UID Long, BroadcasterUID Long, RecordDate Date/Time, ActiveSubscribers Long, NewSubscribers Long, LostSubscribers Long, SubscriptionPrice Currency, SubscriptionRevenue Currency, AdvertisingRevenue Currency, PayPerViewRevenue Currency, OperatingExpenses Currency, ProgrammingExpenses Currency, LibraryExpenses Currency, NetProfit Currency |
| tblBroadcasterPPVPricing | UID Long, BroadcasterUID Long, ScheduleUID Long, PricingCategory Byte, PurchasePrice Currency |
| tblBroadcasterProgramming | UID Long, BroadcasterUID Long, ProgrammeName Text(255), Description Long Text, ProgrammingType Byte, ProductionFormat Byte, CreatedDate Date/Time, ProgrammeStatus Byte |
| tblBroadcasterProgrammingSeason | UID Long, ProgrammeUID Long, SeasonNumber Integer, EpisodeCount Integer, ProductionMethod Byte, ReleaseStrategy Byte, ProductionStartDate Date/Time, ProductionEndDate Date/Time, ProductionCost Currency, SeasonStatus Byte |
| tblBroadcasterProgrammingEpisode | UID Long, SeasonUID Long, EpisodeNumber Integer, EpisodeName Text(255), Description Long Text, EpisodeStatus Byte, ProductionStartDate Date/Time, ProductionEndDate Date/Time, ScheduledReleaseDate Date/Time, ActualReleaseDate Date/Time, SubjectType Byte, SubjectUID Long, Reception Double, InitialViewership Long |
| tblBroadcasterProgrammingParticipants | UID Long, ProgrammeUID Long, EpisodeUID Long (optional), WorkerUID Long |
| tblBroadcasterProgrammingRotation | UID Long, BroadcasterUID Long, ProgrammeUID Long, LibraryUID Long, Active Yes/No, AddedDate Date/Time, LastBroadcastDate Date/Time |
| tblBroadcasterProgrammingHistory | UID Long, BroadcasterUID Long, EpisodeUID Long, LibraryUID Long, BroadcastDate Date/Time, IsRerun Yes/No, Viewership Long, AdvertisingRevenue Currency |
| tblWrestlingLibrary | UID Long, OriginalCompanyUID Long, OwnerCompanyUID Long, AcquisitionDate Date/Time, AcquisitionType Byte, AcquisitionCost Currency |
| tblWrestlingLibraryAgreement | UID Long, LibraryUID Long, LicensorCompanyUID Long, LicenseeCompanyUID Long, StartDate Date/Time, ExpiryDate Date/Time, AgreementValue Currency, MonthlyPayment Currency, Exclusive Yes/No, AgreementStatus Byte |
| tblWrestlingLibraryHistory | UID Long, LibraryUID Long, PreviousOwnerUID Long, NewOwnerUID Long, TransferDate Date/Time, TransferType Byte, TransferCost Currency |

These are fourteen proposed tables, not finalized migration definitions. Confirm keys, foreign references, nullability, regional IDs, enum mappings and compatibility with existing tables. Only explicit programming type codes 1–7 and legacy coverage/broadcaster type codes are assumed; other enum ordinals are not approved storage IDs. In-memory records and processing checkpoints do not authorize new columns. Preserve historical ownership, episode releases, payments, coverage, subscriber and finance histories; prevent duplicate postings on load. Reconcile global monthly checkpoint and per-region subscriber dates with the save architecture.

### PWR-DB-015 schema details

Source: [Venues/IMPLEMENTATION.md](../Gameplay/Venues/IMPLEMENTATION.md)

#### Proposed save-only schema

Use authoritative tblVenuesAndLocations, existing reservation, company relationship, show schedule and finance tables. Verify identifier and capacity types against actual MDB; no Default investment changes.

| Table | Proposed fields and Access types |
|---|---|
| tblVenueOwnership | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, OwnershipStartDate Date/Time, OwnershipEndDate Date/Time, ConstructionCost Currency, TotalExpansionCost Currency, SalePrice Currency |
| tblVenueInvestmentHistory | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, TransactionDate Date/Time, TransactionType Byte, PreviousCapacity Long Integer, NewCapacity Long Integer, TransactionAmount Currency |
| tblVenueMaintenanceHistory | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, ProcessingMonth Date/Time, VenueCapacity Long Integer, StandardTicketPrice Currency, MaintenanceCost Currency |

Transaction codes: 1 Construction, 2 Minor Expansion, 3 Medium Expansion, 4 Major Expansion, 5 Sale. One active ownership per venue; unique venue/processing month. SalePrice is calculated, not a competing value; reconcile whether stored. Reuse an existing reliable finance processing table for maintenance if appropriate. No new unapproved columns or tables. See [PENDING-DECISIONS.md](../Gameplay/PENDING-DECISIONS.md), PWR-VI-01–06 and matching TODOs.

### PWR-DB-016 schema details

Source: [Championships/INVESTMENTS-IMPLEMENTATION.md](../Gameplay/Championships/INVESTMENTS-IMPLEMENTATION.md)

#### Proposed save-only history

Reuse an existing ownership-history structure if adequate; otherwise reconcile the proposed tblChampionshipOwnershipHistory:

| Field | Proposed Access type |
|---|---|
| UID | Long Integer |
| ChampionshipUID | Existing compatible identifier type |
| PreviousCompanyUID | Long Integer |
| NewCompanyUID | Long Integer |
| TransferDate | Date/Time |
| TransferType | Byte |
| AcquisitionCost | Currency |

TransferType 1 Championship Acquisition; 2 Company Takeover. PreviousCompanyUID is nullable in the domain projection pending verification of null semantics. No new unapproved fields, no changes to PWRDefault.mdb. See [PENDING-DECISIONS.md](../Gameplay/PENDING-DECISIONS.md), PWR-CI-01 through 05 and corresponding TODOs. Four automated tests supplied; compilation and execution not verified.

### PWR-DB-017 schema details

Source: [Charity/IMPLEMENTATION.md](../Gameplay/Charity/IMPLEMENTATION.md)

#### Proposed Save schema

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

### PWR-DB-018 / 019 schema details

Source: [Investments/CORPORATE-BUILDINGS-IMPLEMENTATION.md](../Gameplay/Investments/CORPORATE-BUILDINGS-IMPLEMENTATION.md)

#### Database reconciliation

| Field | Database | Status |
|---|---|---|
| HOF | Existing company fields | Reuse, verify physical type |
| Prestige | Existing company fields | Reuse, verify precision |
| Influence | tblCompany in either MDB if present | Approved removal; physical dependency/migration verification pending |
| HasCorporateHeadquarters | Both | Proposed Yes/No; reuse equivalent if present |
| CorporateHeadquartersConstructionDate | Save | Proposed nullable Date/Time; reuse equivalent if present |

No additional Hall of Fame fields or tables. No separate headquarters table. Reuse existing Administrative Expenses and construction expenditure accounting. Editor may specify starting ownership of both buildings once integrated. No database or interface modifications now. See [permanent decision register](../Gameplay/PENDING-DECISIONS.md) PWR-CB-01–03 and CB-05–06 and corresponding source TODOs; CB-04 closed by removal. Five automated tests supplied; actual Windows compilation and test execution unverified.

### PWR-DB-020 schema details

Source: [Storylines/PROPOSED-SCHEMA.md](../Gameplay/Storylines/PROPOSED-SCHEMA.md)

#### Existing tables and proposed extensions

| Table | Existing fields (type as reported) |
|---|---|
| tblStoryline | UID Long, CompanyUID Long, StorylineName Text(50), Description Long Text, StartDate Date/Time, Heat Integer, EndDate Date/Time, ShowsSinceActive Byte, ShowsSinceMajorChange Byte, Furthered Yes/No, FurtheredStakes Yes/No, ToDelete Yes/No, LastActive Text(75), LastMajor Text(75), Analysis Yes/No |
| tblStorylineParticipants | UID Long, StorylineUID Long, CompanyUID Long, WorkerUID Long, MajorRole Yes/No, Alignment Byte, JoinDate Date/Time, Points Integer, Segments Byte, TemporaryRole Byte, LeaveDate Date/Time |
| tblStorylineHistory | UID Long, StorylineUID Long, MatchHistoryUID Long, AngleHistoryUID Long |
| tblStorylinePast | UID Long, CompanyUID Long, StorylineName Text(50), Description Long Text, StartDate Date/Time, EndDate Date/Time, FinalHeat Long |
| tblStorylinePastParticipants | UID Long, StorylineUID Long, CompanyUID Long, WorkerUID Long, MajorRole Yes/No, Alignment Byte, JoinDate Date/Time |

| Table | Proposed additions |
|---|---|
| tblStoryline | StorylineType Byte, StorylineStatus Byte, ProgressionStage Byte, Importance Byte, CreatedDate Date/Time, PlannedConclusionDate Date/Time, PlannedConclusionScheduleUID Long, StartingHeat Integer, PeakHeat Integer, AverageHeat Double, StageStartDate Date/Time, LastActiveDate Date/Time, LastMajorDevelopmentDate Date/Time, LastProgressionDate Date/Time, OnHoldDate Date/Time, StagnationLevel Byte |
| tblStorylineParticipants | ParticipantRole Byte, ParticipantStatus Byte, FanSuccess Integer, FanSuccessSamples Long, TemporaryLeaveDate Date/Time, ReturnDate Date/Time, DepartureType Byte, DepartureExplained Yes/No, FinalMomentumProcessed Yes/No |
| tblStorylineHistory | SegmentDate Date/Time, SegmentRating Double, DevelopmentType Byte, DevelopmentDescription Long Text, PreviousProgression Byte, ResultingProgression Byte, HeatBefore Integer, HeatAfter Integer, IsPayoff Yes/No |
| tblStorylinePast | OriginalStorylineUID Long, StorylineType Byte, ConclusionType Byte, FinalProgressionStage Byte, FinalImportance Byte, StartingHeat Integer, PeakHeat Integer, AverageHeat Double, PayoffHistoryUID Long, FanLoyaltyAdjustment Double |
| tblStorylinePastParticipants | ParticipantRole Byte, LeaveDate Date/Time, FinalFanSuccess Integer, TotalSegments Long, DepartureType Byte, DepartureExplained Yes/No, FinalMomentumAdjustment Double |

Heat remains Current Heat. Review existing temporary flags/counters before removal; one authoritative value per mechanic. Replace functionality of MajorRole and Points, discontinue Alignment, do not reinterpret existing Points as Fan Success. Proposed Segments expansion Byte to Long. Preserve historical IDs and links; each history row references exactly one match/angle and the pair of storyline and segment is unique.

#### Seven proposed new tables

| Table | Fields |
|---|---|
| tblStorylinePlan | UID Long, StorylineUID Long, DevelopmentName Text(255), Description Long Text, PlannedDate Date/Time, ScheduleUID Long, PlanStatus Byte, CompletedDate Date/Time, StorylineHistoryUID Long |
| tblStorylinePlanParticipants | UID Long, PlanUID Long, WorkerUID Long |
| tblStorylineConnection | UID Long, PreviousStorylineUID Long, NextStorylineUID Long, ContinuityType Byte, InheritedHeat Integer, ConnectionDate Date/Time |
| tblStorylineParticipantHistory | UID Long, StorylineHistoryUID Long, WorkerUID Long, ParticipantRole Byte, FanSuccessBefore Integer, FanSuccessAfter Integer, IndividualPerformance Double |
| tblStorylineParticipantChange | UID Long, StorylineUID Long, WorkerUID Long, ChangeDate Date/Time, ChangeType Byte, PreviousRole Byte, NewRole Byte, DepartureExplained Yes/No, StorylineHistoryUID Long |
| tblStorylineHeatHistory | UID Long, StorylineUID Long, RecordDate Date/Time, Heat Integer, ChangeReason Byte, StorylineHistoryUID Long |
| tblBookingStoryline | UID Long, BookingSegmentUID Long, StorylineUID Long, DevelopmentType Byte, TargetProgression Byte, PlanUID Long, IsPayoff Yes/No |

Exact booking segment reference, keys/relations, nullable values, status codes and migration/backfill to verify. Runtime record members are not proposed columns. In particular, resolution evidence, payoff identity, once-only effects and departure histories must reconcile against approved storage, not silently add fields.

#### Database responsibilities

PWRDefault.mdb supports starting definitions and predefined participants: Company, Storyline Name, Description, Storyline Type, Starting Date, Starting Heat, Current Progression Stage, Storyline Status, Participants, Participant Roles, Starting Fan Success. PWRSave.mdb preserves starting values and all ongoing gameplay, private plans, associations, historical developments, final Momentum and Fan Loyalty. Preserve existing active starting storylines at their current stage and Heat. No gameplay writes to Default.

### PWR-DB-025 schema details

Source: [Management/TALENT-DEVELOPMENT-IMPLEMENTATION.md](../Gameplay/Management/TALENT-DEVELOPMENT-IMPLEMENTATION.md)

#### Proposed schema reconciliation

Reuse tblCompanyPower.HeadMensTrainer, HeadWomensTrainer, HeadOfTalentDevelopment and existing skills/attributes/contracts/Potential fields: PotentialPrimary, PotentialMental, PotentialPerformance, PotentialFundamental, PotentialPhysical, PotentialAnnouncing, PotentialColour, PotentialRefereeing. Codes 0 Random, 1 Very Low, 2 Low, 3 Below Average, 4 Average, 5 Above Average, 6 High, 7 Very High, 8 Exceptional. Facility extensions where absent: ManagingCompanyUID Long Integer, TryoutDuration Byte (1/2/3 days) in both; PendingGraduationMonth Byte, GraduationChangeDate Date/Time Save only, nullable pending values. Proposed tblTrainingFacilityTryout (Save only): UID AutoNumber; FacilityUID, ManagingCompanyUID, HeadOfTalentDevelopmentUID Long Integer; StartDate, EndDate, GraduationDate Date/Time; Duration Byte; Cost Currency; ExpectedGraduates Byte; RecruitmentQuality Double; Status Byte. Domain statuses Scheduled, In Progress, Awaiting Graduation, Completed; stored status codes not approved. No separate lock field; derive from cycle. Preserve hidden graduate commitments in existing generator data, no invented additional fields or table. Editor only starting settings; runtime data hidden. No MDB or UI changes. Six tests supplied, compilation/execution unverified. See PWR-TD-01 through PWR-TD-10.

### PWR-DB-026 schema details

Source: [CompanyRelationships/IMPLEMENTATION.md](../Gameplay/CompanyRelationships/IMPLEMENTATION.md)

#### Proposed database reconciliation

Reuse existing tblCompanyRelationship (23 original fields) including UID, RecordName, Company1/2, Company1/2Opinion, ownership, Friendly, Hostile, DeclaredWar, NoStealing, AcceptExcursions, AcceptDevelopmentals, SisterCompanies, TalentTrading. Consolidate NoStealing and remove/migrate NoSigning only after approved schema review. Default Opinion Byte codes 1–11; Save signed Integer -100 to +100, derive display. No redundant rating.

Proposed Save tblCompanyRelationshipHistory: UID AutoNumber, RelationshipUID Long, InitiatingCompanyUID Long, ReceivingCompanyUID Long, ActionType Byte, ActionDate Date/Time, PreviousOpinion Integer, NewOpinion Integer, FinancialAmount Currency, RelatedActionUID Long nullable. Existing decision/history architecture must persist rejected proposals and processed/recovery markers; confirm codes and linkage, no additional unapproved tables.

Proposed shared Save tblTemporaryTalentAssignment: UID AutoNumber, WorkerUID Long, ContractUID Long, SendingCompanyUID Long, ReceivingCompanyUID Long, AssignmentType Byte, StartDate Date/Time, ExpirationDate Date/Time nullable, AgreedAppearances Byte, CompletedAppearances Byte, CompensationAmount Currency, CompensationType Byte, OriginalBaseLocation existing type, Status Byte, PreviousAssignmentUID Long nullable, ActualEndDate Date/Time nullable. Reconcile existing loan and excursion data and developmental assignments before adding tables. Preserve original active geographical areas and extension/callup/notice history via existing architecture where possible.

Proposed Save tblTalentTransaction: UID AutoNumber, Company1UID Long, Company2UID Long, TransactionType Byte, ProposalDate Date/Time, AcceptanceDate Date/Time nullable, FinancialAmount Currency, PayingCompanyUID Long nullable, Status Byte. tblTalentTransactionWorker: UID AutoNumber, TransactionUID Long, WorkerUID Long, OriginalContractUID Long, SendingCompanyUID Long, ReceivingCompanyUID Long, AssignmentUID Long nullable, ConsentStatus Byte. Domain codes unapproved unless explicitly numbered in specification. Proposed schedule/history IsCounterprogramming Yes/No, TargetCompanyUID Long nullable, TargetShowUID Long nullable. No physical modifications.

See PWR-CR-01 through PWR-CR-17 in permanent register. Eleven tests authored across two files, compilation/execution unverified. All calculations not approved remain explicitly supplied or documented; these functions are not a playable integrated simulation.

### PWR-DB-031 schema details

Source: [CommercialPartnerships/WORKER-ENDORSEMENTS-IMPLEMENTATION.md](../Gameplay/CommercialPartnerships/WORKER-ENDORSEMENTS-IMPLEMENTATION.md)

#### Proposed database architecture

Commercial brands editable in Default and copied into Save; agreements generated only in Save. Editor exposes required Brand Name and Endorsement Significance only; UID allocated internally. No additional brand fields. Confirm historical references on brand deletion/editing; do not silently lose historic records.

| Table | Proposed fields and Access types |
|---|---|
| tblCommercialBrand (both) | UID Long Integer, Name Short Text, Significance Byte |
| tblWorkerEndorsement (Save) | UID Long Integer, WorkerUID existing compatible identifier, BrandUID Long Integer, Significance Byte, GeographicalReach Byte, StartDate Date/Time, ExpiryDate Date/Time, TerminationDate nullable Date/Time, Status Byte, PopularityIncrease Byte, PreviousPerception Byte, NewPerception Byte |
| tblWorkerEndorsementRegion (Save) | EndorsementUID Long Integer, RegionUID existing compatible identifier, PreviousPopularity Double, NewPopularity Double |

Unique endorsement/region pair; preserve historical significance separately from editable brand. Proposed significance codes 0 Minor, 1 Moderate, 2 Significant, 3 Major, 4 Landmark. Reach codes 0 Regional, 1 National, 2 International, 3 Worldwide. Status codes 0 Active, 1 Expired, 2 Terminated. Existing Perception mapping unverified; domain enum is not a confirmed stored code. Duration derived from start/expiry dates (calendar month boundaries to verify). No extra tables/fields assumed. See [permanent decision register](../Gameplay/PENDING-DECISIONS.md), PWR-WE-01 through PWR-WE-06.

### PWR-DB-032 schema details

Source: [CommercialPartnerships/COMPANY-SPONSORSHIPS-IMPLEMENTATION.md](../Gameplay/CommercialPartnerships/COMPANY-SPONSORSHIPS-IMPLEMENTATION.md)

#### Proposed database architecture

Reuse tblCommercialBrand in both databases. tblCompanySponsorship supports starting definitions in Default and active/scheduled/historical agreements in Save. Runtime termination/status history fields needed only in Save; verify physical schema and starting status mapping.

| Field | Proposed Access type |
|---|---|
| UID | Long Integer |
| CompanyUID | Long Integer |
| BrandUID | Long Integer |
| Significance | Byte |
| SponsorshipType | Byte |
| AnnualValue | Currency |
| StartDate | Date/Time |
| ExpiryDate | Date/Time |
| VenueUID | Existing compatible identifier, Nullable |
| OriginalVenueName | Short Text, Nullable |
| SponsoredVenueName | Short Text, Nullable |
| Status | Byte |
| TerminationDate | Date/Time, Nullable |
| TerminationReason | Byte, Nullable |
| TerminationPenalty | Currency |
| PreviousAgreementUID | Long Integer, Nullable |

Sponsorship type codes 0 Corporate Partner, 1 Venue Naming Rights. Status 0 Active, 1 Expired, 2 Terminated, 3 Scheduled. Termination reason 0 None, 1 Voluntary Company Termination, 2 Commercial Brand Termination, 3 Company Bankruptcy, 4 Venue Sale. Preserve historical significance independently of brand edits. Derive monthly and total value; do not store redundant values. Reuse existing negotiation, finance and history architecture. No separate pending decision/email or payment table authorized. Persist atomic effects and validate conflicting intervals transactionally.

See [permanent decisions](../PENDING-DECISIONS.md) PWR-SP-01 through PWR-SP-07 and matching source TODOs. Six tests supplied; Windows compilation/test execution unverified. Neither MDB nor UI modified.

### PWR-DB-033 schema details

Source: [Podcasts/IMPLEMENTATION.md](../Gameplay/Podcasts/IMPLEMENTATION.md)

#### Proposed schema (not a migration)

| Table | Fields and proposed types |
|---|---|
| tblPodcast | UID Long, Name Short Text, Description Long Text, Logo Short Text, PodcastType Byte, ProductionFormat Byte, OwnerCompanyUID Long nullable, OwnerWorkerUID compatible nullable, EstablishmentDate Date/Time, ClosureDate nullable Date/Time, ReleaseFrequency Byte, NextReleaseDate nullable Date/Time, AssociatedEventUID compatible nullable, AssociatedTVShowUID compatible nullable, IsActive Yes/No |
| tblPodcastHosts | UID Long, PodcastUID Long, WorkerUID compatible, AssignmentStartDate Date/Time, AssignmentEndDate nullable Date/Time |
| tblPodcastAgreement | UID Long, PodcastUID Long, CompanyUID Long, AgreementType Byte, StartDate Date/Time, ExpiryDate nullable Date/Time, MonthlyCompensation Currency, AcquisitionCost Currency, Status Byte, TerminationDate nullable Date/Time |
| tblPodcastEpisode | UID Long, PodcastUID Long, ScheduleUID nullable Long, EpisodeDate Date/Time, EpisodeContext Byte, DiscussionSummary Long Text, Reception Byte, ProductionCost Currency, AdvertisingRevenue Currency, GuestAppearanceExpenses Currency, Status Byte |
| tblPodcastEpisodeParticipants | UID Long, EpisodeUID Long, WorkerUID compatible, ParticipantType Byte, PopularityIncrease Double, AppearancePayment Currency |
| tblPodcastHostFeedback | UID Long, PodcastUID Long, EpisodeUID Long, HostUID compatible, GuestUID compatible, FeedbackClassification Byte, FeedbackText Long Text, FeedbackDate Date/Time |
| tblPodcastContractCompensation | UID Long, ContractUID compatible, PodcastUID Long, GrossRevenuePercentage Byte, EffectiveDate Date/Time, EndDate nullable Date/Time |

Default: starting podcasts, hosts and distribution agreements; event definition HasCountdownShow/HasPostShow Yes/No. Save: all gameplay records, occurrence flags and histories. Explicit codes: PodcastType 0 Interviews/1 Event Coverage; format 0 Audio Only/1 Audio and Video; episode context 0 Standard/1 Pre Show/2 Post Show; participant 0 Host/1 Guest; agreement 0 Distribution/1 Acquisition. Supplementary type 0 Countdown/1 Event Post Show retained in domain; old proposed supplementary history/participant types superseded, operational storage pending. Other enum values are not confirmed storage codes. Resolve planned episode storage, acquisition/ownership history, post show outcomes and checkpoints using approved architecture, not silently add fields. No MDB or UI changes. See PWR-PC-01 through 10 and PWR-ES-01 through 05 in permanent register. Five tests supplied; compilation and execution unverified.

## Resolution history

January 1, 2027: DB-055 records physically verified Byte tenure storage limitation; no MDB edits or DDL. Figurehead role/assessment rules and existing screen integration, with pending full tenure/runtime persistence.

January 1, 2027: DB-054 records physically inspected supplied Default/Save award and history schemas; user authorized rule-first implementation only. Persistence and migration remain pending; neither MDB modified.
December 18, 2026: Approved removal of Company Influence from tblCompany wherever present; DB-018/019 updated rather than creating duplicate bundle. Removed building Influence calculation and modifiers in code, retain Prestige awards and costs. Physical MDB migration and separate legacy schedule field dependency verification pending. No other influence terminology or mechanics removed.
December 18, 2026: DB-053 records approved 38-field tblGameInfo proposal (three removals, one rename, seven additions), player-owned AutoSave retained. 53 open system bundles; neither MDB modified.
December 18, 2026: DB-052 records 032D 33-field tblPlayerInfo proposal (19 Boolean additions and three renames/replacements); 52 open system bundles. Neither MDB modified.
December 18, 2026: DB-051 records 032C reuse-only tblGameInfo and source-specific persistence verification. 51 open system bundles; no schema changes authorized.
December 18, 2026: DB-050 records 032B reuse of six pending source tables and two conditional candidates; no generic decision table or exact additions approved. 50 open system bundles. Neither MDB modified.
December 18, 2026: DB-049 records 031 approved decimal Importance, two annual growth fields and two scheduled edition grouping fields; 49 open system bundles. No physical database changes.
December 18, 2026: DB-048 added for 030 Tag Teams; 48 open system bundles. Approved exact three-field composite key specification retained; no physical MDB changes.
December 18, 2026: DB-047 added for 029 Feuds; 47 open system bundles. DB-020 cross-referenced; physical schema and conversion persistence unverified. No MDB changes.
December 18, 2026: DB-046 added for 028 Backstage Incidents; 46 open system bundles. DB-007 logical Behaviour supersession recorded; no physical MDB modifications.

No physical schema inspections or migrations completed for this baseline. All initial 35 system bundles and shared prerequisites remain open. Initial register created from current repository documentation; 020C supersession and cross-system reuse explicitly recorded. Record later changes here without deleting old requirements or silently marking them resolved.

December 14, 2026: PWR-DB-036 added for 021 Backstage Management. 36 system bundles open. No new physical tables/fields authorized; all existing mappings and logical factor persistence require review.

December 14, 2026: PWR-DB-037 added for 022 Worker Attributes; 37 system bundles open. No new physical tables/columns authorized.

December 14, 2026: PWR-DB-038 added for 023 Gimmicks; 38 system bundles open. No new physical tables/columns authorized.

December 14, 2026: PWR-DB-039 added for 024 Worker Popularity; 39 system bundles open. Existing Popularity table names documented, complete schema unverified. 019 Spillover map resolved in C#, no physical changes.

December 15, 2026: PWR-DB-040 added for 025 Worker Momentum; 40 system bundles open. Legacy 0–8 classification conversion and runtime relationship state pending physical reconciliation. No MDB changes.

December 15, 2026: PWR-DB-041 added for 026 Worker Morale; 41 system bundles open. Reference tblMorale schema is not verified PWR schema. No physical changes.

December 16, 2026: PWR-DB-042 added for 016C Locker Room Leaders and Chief Enforcers; 42 system bundles open. Existing eight slot field names are historical references only; actual vacancy representation, date/checkpoint reuse and physical schema require verification. No MDB changes.

December 16, 2026: PWR-DB-043 added for 016E Senior Officials and Backstage Staff; 43 system bundles open. Four historical field references and actual completed-arrangement/report/tenure/checkpoint requirements only; physical mappings and confidentiality verification remain outstanding. No MDB changes.

December 16, 2026: PWR-DB-044 added for 016G Morale Officer; 44 open system bundles. Existing MoraleOfficer reference and actual activity, appointment, origin/checkpoint persistence remain unverified. No new physical storage or MDB modifications.

December 17, 2026: PWR-DB-045 added for 027 Worker Relationships; 45 open system bundles. Original tblWorkerRelationship mapping, role direction, counters, origin/checkpoint and editor/save lifecycle require physical verification. No MDB modifications.

## Contracts runtime reconciliation

See [Contracts implementation](../Gameplay/Contracts/IMPLEMENTATION.md). Verify actual installed tblContract field types, tblContractOffer (required runtime offer metadata; create only if absent in the save, with backup), tblJobHistory date/identity mapping, current finance/absence/appearance transaction identities, and all departure/assignment dependencies. Existing physical ShowsControl 0–3 explicitly map to logical 1–4; 4/5 and unversioned migrations require review. No source MDB is modified and no old persisted codes are silently reinterpreted.
