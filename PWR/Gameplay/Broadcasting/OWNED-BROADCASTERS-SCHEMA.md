# 011D and 011E proposed save-only schema

From the supplied specification. No migration applied. Verify the current physical MDB and existing fields before creating or extending tables. No modifications to PWRDefault.mdb or Database Editor. Reuse tblBroadcaster, tblBroadcastingAgreement, tblBroadcastHistory, tblCompany, tblCompanyFinance, tblCompanyFinanceHistory, tblCompanyRelationship and tblWorker. Existing broadcaster coverage fields remain categorical and uniform across each game area for company-owned broadcasters.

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
