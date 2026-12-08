namespace PWR.Gameplay.Podcasts;

// Only explicitly supplied lookup codes are storage codes. Other enums are domain classifications.
public enum PodcastType : byte { Interviews=0, EventCoverage=1 }
public enum PodcastFormat : byte { AudioOnly=0, AudioAndVideo=1 }
public enum PodcastEpisodeContext : byte { StandardEpisode=0, PreShow=1, PostShow=2 }
public enum PodcastParticipantType : byte { Host=0, Guest=1 }
public enum PodcastAgreementType : byte { Distribution=0, Acquisition=1 }
public enum PodcastFrequency { Weekly, EveryTwoWeeks, Monthly, Manual }
public enum PodcastAgreementStatus { Scheduled, Active, Expired, Terminated, Completed }
public enum PodcastEpisodeStatus { Planned, Released, Cancelled }
public enum HostFeedbackClass { Excellent, Positive, Neutral, Negative, VeryNegative }
public sealed record Podcast(int UID,string Name,string? Description,string? Logo,PodcastType Type,PodcastFormat Format,
    int? OwnerCompanyUID,int? OwnerWorkerUID,DateOnly EstablishmentDate,DateOnly? ClosureDate,
    PodcastFrequency? Frequency,DateOnly? NextReleaseDate,int? AssociatedEventUID,int? AssociatedTVShowUID,bool IsActive);
public sealed record PodcastHost(int UID,int PodcastUID,int WorkerUID,DateOnly AssignmentStartDate,DateOnly? AssignmentEndDate);
public sealed record PodcastAgreement(int UID,int PodcastUID,int CompanyUID,PodcastAgreementType Type,DateOnly StartDate,
    DateOnly? ExpiryDate,decimal MonthlyCompensation,decimal AcquisitionCost,PodcastAgreementStatus Status,
    DateOnly? TerminationDate=null);
public sealed record PodcastCreation(Podcast Podcast,IReadOnlyList<PodcastHost> Hosts,decimal EstablishmentExpense,decimal FundsAfter);
public sealed record PodcastUpgrade(Podcast Podcast,decimal Expense,decimal FundsAfter);
public sealed record PodcastHostContractOffer(int WorkerUID,int ContractUID,bool ExistingContract,DateOnly ExpiryDate,int GrossRevenuePercentage,
    bool Agreed);
public sealed record PodcastContractCompensation(int UID,int ContractUID,int PodcastUID,int GrossRevenuePercentage,
    DateOnly EffectiveDate,DateOnly? EndDate);
public sealed record PodcastEmploymentInstruction(PodcastHostContractOffer Offer,bool AddPersonalityRole,
    PodcastContractCompensation Compensation);
public sealed record PodcastAcquisition(Podcast Podcast,PodcastAgreement Agreement,
    IReadOnlyList<PodcastEmploymentInstruction> Employment,decimal FundsAfter);
public sealed record PodcastDecisionPayload(int DecisionUID,int PodcastUID,int CompanyUID,PodcastAgreementType Type,
    int? DurationMonths,decimal Value,IReadOnlyList<PodcastHostContractOffer> HostOffers);
public sealed record PodcastEpisodePlan(int UID,int PodcastUID,DateOnly EpisodeDate,PodcastEpisodeContext Context,
    int? ScheduleUID,IReadOnlyList<int> Hosts,IReadOnlyList<int> Guests,PodcastEpisodeStatus Status);
public sealed record PodcastEpisode(int UID,int PodcastUID,int? ScheduleUID,DateOnly EpisodeDate,PodcastEpisodeContext Context,
    string DiscussionSummary,ProgrammeReception Reception,decimal ProductionCost,decimal AdvertisingRevenue,
    decimal GuestAppearanceExpenses,PodcastEpisodeStatus Status);
public sealed record PodcastEpisodeParticipant(int UID,int EpisodeUID,int WorkerUID,PodcastParticipantType Type,
    decimal PopularityIncrease,decimal AppearancePayment);
public sealed record PodcastHostFeedback(int UID,int PodcastUID,int EpisodeUID,int HostUID,int GuestUID,
    HostFeedbackClass Classification,string FeedbackText,DateOnly FeedbackDate);
public sealed record PodcastEpisodeResult(Podcast Podcast,PodcastEpisode Episode,IReadOnlyList<PodcastEpisodeParticipant> Participants,
    IReadOnlyList<ProgrammeExposure> Exposure,IReadOnlyList<PodcastHostFeedback> Feedback,
    int? RevenueCompanyUID,string NewsHeadline,string NewsBody,string PrivateEmailBody);
public sealed record PodcastDistributionPayment(int AgreementUID,int CompanyUID,DateOnly Month,decimal Amount);
public sealed record PodcastPayrollAmount(int ContractUID,int PodcastUID,DateOnly Month,decimal BasePay);
