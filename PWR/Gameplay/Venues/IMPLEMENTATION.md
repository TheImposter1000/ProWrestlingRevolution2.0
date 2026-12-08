# 011F Investments: Venues

Rule-first gameplay implementation. VenueInvestmentRules.cs uses the existing NamedVenue record in PWR/Booking/VenueReservationRules.cs, now with name and description projections. The ownership record stores ownership/investment data only. No second venue catalogue, separate reservations, acquisition of independent venues, UI redesign or MDB changes.

Construction unlocks at Regional; existing ownership/management does not depend on size. Unlimited venue ownership, validated existing region, required name, optional description, immediate creation and payment at $500 per seat, provisional 250–100,000 bounds. Owner-only edit of name/description, immutable region. Independent 10/15/20% expansion quotes based on current capacity, additional seats at $500, immediate expansion/payment and accumulated cost. Resale 75% of construction plus expansions (not maintenance), immediate credit, close ownership while retaining original venue record and history. Maintenance = current capacity × standard Ticket Pricing price × adjustable 0.10; deduplicated by venue/month; owner pays even without shows. A sold venue no longer generates maintenance.

Existing VenueReservationRules uses the same ownership access policy: owner/direct child permitted, unrelated companies denied, no alliance exception. Owned use zero fee and zero independent attendance requirement, bypasses management and Faith, no failure records; normal date conflict and geographic/alliance rules remain. Independent rules apply again after sale. Existing calling signatures allow no ownership rows for independent venues; future gameplay calls must supply full authoritative ownership and parent relationship context. No automatic ticket demand increase; keep capacity ceiling and ordinary show costs. Child home arena eligibility is an access gate, not actual persisted designation.

Technical decisions: nearest whole seat midpoint up, reject expansion above maximum, default Balanced management/null hire cost for new venue (hidden while owned), exclusive end date, maintenance uses caller's actual processing date and rounds to cents, immediate construction affordability only; review maintenance affordability and AI decisions. Pre-sale confirmed reservations and home arena changes require policy review. Financial effects are pure returned results, not actual MDB deductions; atomic persisted history/checkpoints required. No build/test execution verified.

## Proposed save-only schema

Use authoritative tblVenuesAndLocations, existing reservation, company relationship, show schedule and finance tables. Verify identifier and capacity types against actual MDB; no Default investment changes.

| Table | Proposed fields and Access types |
|---|---|
| tblVenueOwnership | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, OwnershipStartDate Date/Time, OwnershipEndDate Date/Time, ConstructionCost Currency, TotalExpansionCost Currency, SalePrice Currency |
| tblVenueInvestmentHistory | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, TransactionDate Date/Time, TransactionType Byte, PreviousCapacity Long Integer, NewCapacity Long Integer, TransactionAmount Currency |
| tblVenueMaintenanceHistory | UID Long Integer, VenueUID existing compatible identifier, CompanyUID Long Integer, ProcessingMonth Date/Time, VenueCapacity Long Integer, StandardTicketPrice Currency, MaintenanceCost Currency |

Transaction codes: 1 Construction, 2 Minor Expansion, 3 Medium Expansion, 4 Major Expansion, 5 Sale. One active ownership per venue; unique venue/processing month. SalePrice is calculated, not a competing value; reconcile whether stored. Reuse an existing reliable finance processing table for maintenance if appropriate. No new unapproved columns or tables. See [PENDING-DECISIONS.md](../PENDING-DECISIONS.md), PWR-VI-01–06 and matching TODOs.
