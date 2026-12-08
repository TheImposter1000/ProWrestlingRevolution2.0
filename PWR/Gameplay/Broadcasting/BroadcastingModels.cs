using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Broadcasting;

// Confirmed against the original BroadcasterDraft and BroadcastingAgreementDraft lookup lists.
// Other enums are domain concepts, not new MDB lookup identifiers.
public enum BroadcasterSize : byte { Tiny=1, VerySmall, Small, Medium, Big, VeryBig, Huge, Enormous }
public enum BroadcastType : byte
{
    TerrestrialPayPerView=1, TerrestrialCommercial, TerrestrialPublic, TerrestrialSubscription,
    CablePayPerView, CableCommercial, CablePublic, CableSubscription,
    InternetPayPerView, InternetCommercial, InternetPublic, InternetSubscription,
    SatellitePayPerView, SatelliteCommercial, SatellitePublic, SatelliteSubscription
}
public enum BroadcastPlatform { Terrestrial, Cable, Internet, Satellite }
public enum BroadcastRevenueModel { PayPerView, Commercial, Public, Subscription }
public enum WrestlingStance : byte { HighlyAgainst=1, Against, Neutral, Pro, HighlyPro }
public enum BroadcastRisk : byte { VeryLow=1, Low, Medium, High, VeryHigh }
public enum BroadcastStyle : byte
{
    NoFocus=1, Mainstream, PureSports, AllSports, Kids, Adults, SciFi, Horror,
    EdgyEntertainment, GeneralEntertainment, CombatSports, WrestlingExclusive
}
public enum BroadcastClosureType : byte { SoftClose=1, HardClose }
public enum BroadcastTimeSlot : byte
{
    OnDemand=1, EarlyMorning, Morning, EarlyAfternoon, Afternoon, EarlyEvening,
    PrimeTime, LateEvening, LateNight, Graveyard
}
public enum BroadcastPurpose : byte
{
    Default=1, NormalShowsOnly, LesserShowsOnly, ThrowawayShowsOnly, NotNormalShows, NotThrowawayShows
}
public enum BroadcastOwnership { Independent, MediaGroup, Company }
public enum BroadcastAction { Continue, NewAgreement, Renew, ImproveTerms, WeakerTimeSlot, RequestCancellation }
public enum ProgrammeKind { Television, Event, TourHighlights }
public enum BroadcastOfferType { ExistingTelevisionProgramme, NewTelevisionProgramme, EventAgreement, Renewal, CompetingOffer }
public enum OfferResponse { Accept, Negotiate, Reject }
public enum BroadcastPaymentArrangement { BroadcastingRights, PurchasedAirtime, RevenueSharing, HybridAgreement, ExposureAgreement }
public enum BroadcastFailureKind { BelowMinimumRating, ContentViolation, MissedProgramming, CancelledBroadcast, ExclusivityViolation }
public enum BroadcastFailureSeverity { Minor, Moderate, Major, Severe }
public enum BroadcasterSatisfaction { Satisfied, Concerned, Dissatisfied, SeverelyDissatisfied }
public enum BroadcastTerminationReason
{
    NormalExpiration, MutualCancellation, BroadcasterClosure, VoluntaryCancellation,
    ConsistentPoorPerformance, RepeatedContractualFailures, SevereContractualViolations
}
public enum BroadcastReputationImpact { None, PotentialMinor, Negative, SignificantNegative, SevereNegative }
public enum RestrictionCircumstance { MinorContractualIssues, RepeatedPerformanceFailures, SeriousContractualFailures, SevereContractualViolations }
public enum CancellationResponse { Accept, FinancialSettlement, Refuse }
public enum ContentWarningResponse { Modify, Remove, Proceed }
public enum BroadcastNotificationKind { RenewalAvailable, AgreementExpiring, BroadcasterWarning, AgreementRequirements }
public enum PopularityGrowthSource { LiveEvents, Broadcasting, Spillover }

public sealed record BroadcasterRequirements(CompanySize MinimumCompanySize, int? CompanyBaseId,
    int MinimumPopularity, int MinimumRegions, int? OnlyWithinId, int MinimumProductionValues,
    int MinimumBroadcastQuality, int MinimumMusic, int MaximumCompanies, int MaximumBroadcastSlots);

// RegionalCoverage values use the existing categorical CoverageLevel codes 0–8, not 0–100 ratings.
public sealed record BroadcasterDefinition(int Id, string Name, string Logo, string Profile,
    int? MediaGroupId, int? OwnerCompanyId, BroadcasterSize Size, BroadcastType Type,
    BroadcastStyle Style, WrestlingStance Stance, BroadcastRisk Risk,
    DateOnly? OpensOn, DateOnly? ClosesOn, BroadcastClosureType ClosureType,
    BroadcasterRequirements Requirements, IReadOnlyDictionary<int,int> RegionalCoverage);

public sealed record BroadcastingCompany(int Id, int? ParentCompanyId, int? MediaGroupId, CompanySize Size,
    int BaseRegionId, int ProductionValues, int BroadcastQuality, int Music,
    IReadOnlyDictionary<int,decimal> RegionalPopularity);

public sealed record EligibilityResult(bool OwnershipAllowed, bool Operating, bool MeetsSize,
    bool MeetsBase, bool MeetsPopularity, bool MeetsProduction, bool MeetsBroadcastQuality,
    bool MeetsMusic, bool HasCompanyCapacity, bool HasSlotCapacity, int QualifyingRegions)
{
    public bool Eligible => OwnershipAllowed && Operating && MeetsSize && MeetsBase && MeetsPopularity &&
        MeetsProduction && MeetsBroadcastQuality && MeetsMusic && HasCompanyCapacity && HasSlotCapacity;
}

// Exactly one programme per contract; geography is resolved to actual region IDs by the existing geography service.
public readonly record struct ProgrammeReference(ProgrammeKind Kind, int Id);
public sealed record BroadcastExclusivity(bool Worldwide, IReadOnlySet<int> ProtectedRegionIds, bool OwnBroadcasterException);
public sealed record BroadcastFinancialTerms(BroadcastPaymentArrangement Arrangement, decimal AnnualGuaranteedIncome,
    decimal AnnualPurchasedAirtime, decimal CompanyRevenueShare);
public sealed record BroadcastingAgreement(int Id, int BroadcasterId, int CompanyId, ProgrammeReference Programme,
    DateOnly StartsOn, DateOnly ExpiresOn, int? ShowsLeft, BroadcastTimeSlot TimeSlot, int? MinimumShowRating,
    BroadcastPurpose Purpose, BroadcastFinancialTerms FinancialTerms, BroadcastExclusivity Exclusivity,
    DateOnly? TerminatedOn = null);
public sealed record BroadcastOffer(int Id, BroadcastOfferType Type, bool BroadcasterInitiated,
    BroadcastingAgreement ProposedAgreement, DateOnly OfferedOn);
public sealed record BroadcastOfferEmail(string Subject, string Message, BroadcastOffer Proposal);

public readonly record struct ContractValues(decimal TotalGuaranteedIncome, decimal TotalPurchasedAirtime,
    decimal ApproximateMonthlyIncome, decimal ApproximateMonthlyAirtime);
public readonly record struct ContractPayment(decimal GuaranteedIncomeDue, decimal AirtimeExpenseDue,
    decimal GuaranteedIncomePaidAfter, decimal AirtimePaidAfter);
public readonly record struct BroadcastAudience(long Viewers, long? PayPerViewPurchases);
public readonly record struct BroadcastAudienceRevenue(decimal GeneratedRevenue, decimal CompanyShare);
public sealed record BroadcastHistoryEntry(int ShowId, int AgreementId, int BroadcasterId, int CompanyId,
    DateOnly BroadcastDate, long Viewership, long? PayPerViewPurchases);
public sealed record BroadcastFailure(int AgreementId, int BroadcasterId, int CompanyId, int? ShowId,
    DateOnly Date, BroadcastFailureKind Kind, BroadcastFailureSeverity Severity);
public sealed record BroadcastFine(int AgreementId, int BroadcasterId, int CompanyId, DateOnly Date, decimal Amount);
public sealed record NegotiationRestriction(int CompanyId, BroadcasterSize MinimumRestrictedSize,
    DateOnly StartsOn, DateOnly ExpiresOn, RestrictionCircumstance Circumstance);
public sealed record BroadcastTermination(BroadcastingAgreement Agreement, BroadcastTerminationReason Reason,
    BroadcastReputationImpact ReputationImpact, decimal Settlement);
public sealed record BroadcastNotification(int BroadcasterId, int AgreementId, BroadcastNotificationKind Kind);
public sealed record ContentWarningResult(bool Warn, bool MayPerformForLiveAudience, bool RequiresSegmentRevision,
    bool RemoveSegment, bool MayRefuseBroadcastOrPenalize);
