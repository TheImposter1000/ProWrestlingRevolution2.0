# Company Sponsorships

Separate negotiated company gameplay system, independent of Investments and automatic Worker Endorsements. Reuses Commercial Brands definitions/significance only. Company Office > Business Management > Sponsorships, not Investments. Source: supplied 32-section specification, December 8, 2026. No section number assigned.

CompanySponsorshipRules.cs implements Corporate Partner and Venue Naming Rights, Regional unlock, six duration options for each type, five base annual valuation amounts, supplied negotiated valuation policy, fixed annual/monthly/total value calculations, automatic income supplementation, interval-based combined Major/Landmark limit of two, one company per brand at a time, one naming rights agreement per venue, direct ownership checks, shared pending-decision payload and approval gate, scheduled nonoverlapping renewals in the final 30 days, history/status transitions, voluntary termination penalty of 25% of remaining contractual value, supplied scandal and bankruptcy gates, venue sale termination helper, dynamic venue name projection and expiry notice candidates. Public signing news omits financial terms; private email contains total/monthly value in a single paragraph. Existing starting agreements are preserved without signing or approval events. AI uses same rules; no separate satisfaction, advertising obligation or worker endorsement restrictions.

Actual finance, shared pending decisions, venue sale and Assistant integration remain outstanding. Monthly payments are rule results, not posted ledger entries. Caller supplies earned fraction for the month and existing payment history; finalize partial months and predecessor/successor reconciliation to prevent double payment across renewal boundary. Voluntary penalty uses approved remaining contractual value; sale penalty supplied. Current same-company multiple agreements with one brand permitted, renewal below Regional allowed provisionally, exclusive end date/calendar months, new signings begin immediately. Venue record name remains original; sponsored name resolved dynamically, historical show names must be snapshotted. Venue sale helper terminates active and signed future naming rights; no automatic persistence yet. Assistant candidates retained without guessing category/code; integrate existing architecture after mapping confirmed. Starting editor arbitrary dates/duration compatibility and global rights validation require reconciliation. No new numerical negotiation defaults.

## Proposed database architecture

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

032B supersession: pending approval applies only when the source negotiation reaches an actual delayed final player response, not merely offer creation or notification. DecisionSourceRules.Sponsorship projects the existing payload; the actual authoritative actionable state and source storage must be reconciled before using conditional tblPendingSponsorship. No generic acceptance or duplicate payload. DE-01–05 / DB-050.
