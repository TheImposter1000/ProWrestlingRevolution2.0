# Commercial Partnerships: Worker Endorsements

Independent automatic gameplay system, outside Investments and separate from Company Sponsorships; shares only Commercial Brands definitions. Unnumbered pending user assignment. The automatic worker system has no negotiation, manual acceptance, employer finance effect, personal finances or independent Push change. Source: supplied 24-section specification, December 8, 2026.

WorkerEndorsementRules.cs implements the five fixed significance awards and allowed durations, four geographical reach classifications using the existing 72-region/11-area geography, arithmetic worldwide Perception thresholds, eligibility at every Perception, no employment requirement, shared Major/Landmark exclusivity, duplicate active brand restrictions, automatic opportunity evaluator input, immediate capped regional popularity and before/after records, immediate Perception recalculation, factual public News and one private single-paragraph email per distinct employer. Agreement dates use calendar months; expiration and approved scandal termination release restrictions and retain historical status without reversing popularity, renewal or communications. No worker or company finances are represented. No repeated gain on existing agreement processing. Durable atomic persistence is required for once-only effects.

Opportunity generation probabilities, personality/Attributes, significance rarity, active agreement probability reduction and market/duration policy remain deferred. Evaluator may return no opportunity; no invented numerical probabilities. Technical conventions awaiting review: International covers multiple complete game areas short of worldwide; expiry exclusive; capped gains described as up to the nominal award; current employers deduplicated by company UID. The supplied geography and popularity must contain matching actual regions. No live editor or database changes. Five tests supplied, compilation and execution unverified.

## Proposed database architecture

Commercial brands editable in Default and copied into Save; agreements generated only in Save. Editor exposes required Brand Name and Endorsement Significance only; UID allocated internally. No additional brand fields. Confirm historical references on brand deletion/editing; do not silently lose historic records.

| Table | Proposed fields and Access types |
|---|---|
| tblCommercialBrand (both) | UID Long Integer, Name Short Text, Significance Byte |
| tblWorkerEndorsement (Save) | UID Long Integer, WorkerUID existing compatible identifier, BrandUID Long Integer, Significance Byte, GeographicalReach Byte, StartDate Date/Time, ExpiryDate Date/Time, TerminationDate nullable Date/Time, Status Byte, PopularityIncrease Byte, PreviousPerception Byte, NewPerception Byte |
| tblWorkerEndorsementRegion (Save) | EndorsementUID Long Integer, RegionUID existing compatible identifier, PreviousPopularity Double, NewPopularity Double |

Unique endorsement/region pair; preserve historical significance separately from editable brand. Proposed significance codes 0 Minor, 1 Moderate, 2 Significant, 3 Major, 4 Landmark. Reach codes 0 Regional, 1 National, 2 International, 3 Worldwide. Status codes 0 Active, 1 Expired, 2 Terminated. Existing Perception mapping unverified; domain enum is not a confirmed stored code. Duration derived from start/expiry dates (calendar month boundaries to verify). No extra tables/fields assumed. See [permanent decision register](../PENDING-DECISIONS.md), PWR-WE-01 through PWR-WE-06.
