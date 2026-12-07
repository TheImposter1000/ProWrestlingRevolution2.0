using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.VideoGames;

// Only GameType and DeveloperLevel are specified numeric identifiers.
// Other enums are gameplay concepts, not approved MDB lookup codes.
public enum GameType : byte
{
    WrestlingSimulation = 1, ArcadeWrestling = 2, Fighting = 3, CollectibleCard = 4,
    Puzzle = 5, RolePlaying = 6, Action = 7, Adventure = 8, Party = 9, Platformer = 10
}
public enum DeveloperLevel : byte { Independent = 1, SmallStudio, EstablishedStudio, MajorStudio, AAAStudio }
public enum GameSize { Mini, Small, Medium, Large, Massive }
public enum InvestmentLevel { Budget, Standard, Enhanced, Premium, Blockbuster }
public enum FundingArrangement { FullyFunded, CoFunded, Licensed }
public enum DevelopmentPaymentMethod { Upfront, Monthly }
public enum ReceptionClass { Disastrous, Poor, Average, Good, Excellent, Acclaimed }
public enum CommercialPerformance { Flop, Underperforming, Average, Successful, BestSeller, Blockbuster }
public enum ProjectStatus { InDevelopment, Released }

public readonly record struct IntRange(int Minimum, int Maximum)
{
    public bool Contains(int value) => value >= Minimum && value <= Maximum;
}
public readonly record struct DecimalRange(decimal Minimum, decimal Maximum)
{
    public bool Contains(decimal value) => value >= Minimum && value <= Maximum;
}

// One developer identity can have multiple different specialization levels.
// Global ratings apply to the whole developer, never individual geographical regions.
public sealed record GameDeveloper(int Id, string Name, string Logo, int Popularity, int Quality,
    int Speed, int Reliability, int Distribution, DateOnly EstablishedOn, DateOnly? ClosedOn,
    IReadOnlyDictionary<GameType, DeveloperLevel> Specializations, IReadOnlySet<int> SupportedPlatformIds);

public sealed record GamingPlatform(int Id, string Manufacturer, string Name, DateOnly AvailableFrom,
    DateOnly? CommercialEnd);

public sealed record NegotiatedFunding(FundingArrangement Arrangement, decimal CompanyContributionRate,
    decimal CompanyRevenueShare);

// Exclusive specializations must be a subset of ContractedSpecializations.
// Existing agreements are passed to negotiation; never impose a release quota.
public sealed record DeveloperAgreement(int Id, int CompanyId, int DeveloperId,
    DateOnly StartsOn, DateOnly ExpiresOn, IReadOnlySet<GameType> ContractedSpecializations,
    IReadOnlySet<GameType> ExclusiveSpecializations, NegotiatedFunding Funding);

public sealed record ConsoleExclusivityProposal(int CompanyId, int ProjectId,
    string Manufacturer, IReadOnlySet<int> AllowedPlatformIds, decimal Compensation);
public sealed record ConsoleExclusivityDecision(bool Accepted, decimal Compensation,
    IReadOnlySet<int> RestrictedPlatforms);

public sealed record GameCommission(int Id, int CompanyId, string Name, GameType Type,
    GameSize Size, InvestmentLevel Investment, IReadOnlyList<int> PlatformIds,
    IReadOnlyList<int> CoverStarIds, DevelopmentPaymentMethod PaymentMethod, int? PreviousGameId);

public readonly record struct DevelopmentQuote(decimal BaseCalculatedCost, decimal AdditionalPlatformCost,
    decimal ContractualAdjustment, decimal TotalDevelopmentCost, decimal CompanyContribution,
    int DevelopmentMonths, DateOnly ExpectedReleaseDate);

public sealed record GameRosterSnapshot(bool IsFinalized, IReadOnlyList<int> WorkerIds);
public sealed record GameProject(GameCommission Commission, int DeveloperId, int AgreementId,
    DateOnly StartedOn, DevelopmentQuote Quote, DateOnly ExpectedReleaseDate,
    decimal CompanyRevenueShare, GameRosterSnapshot Roster, decimal DevelopmentPaid,
    int MonthlyInstallmentsPaid, int ProgressPercent, ProjectStatus Status);

public readonly record struct PaymentResult(decimal AmountDue, decimal PaidAfter,
    int MonthlyInstallmentsPaidAfter);
public readonly record struct GameReception(int CriticalReception, int ConsumerSatisfaction);
public sealed record ReleaseDetails(int GameId, int CompanyId, string GameName, string DeveloperName,
    IReadOnlyList<string> Platforms, IReadOnlyList<string> CoverStars, DateOnly ReleaseDate,
    GameReception Reception, CommercialPerformance Performance, long FirstMonthCopies,
    decimal CompanyRevenueShare, decimal DevelopmentCost, decimal CompanyContribution);
public sealed record ReleasedGame(ReleaseDetails Details, GameProject FinalProject,
    long LifetimeCopies, decimal LifetimeGrossRevenue, decimal LifetimeCompanyRevenue,
    decimal LastMonthlyCompanyRevenue, int LastProcessedSalesMonth);
public readonly record struct SalesResult(long Copies, decimal GrossRevenue, decimal CompanyRevenue);
public sealed record MonthlySalesResult(ReleasedGame Game, SalesResult Sales, bool Applied);
public sealed record GameNews(string Headline, string Article);
public sealed record WorkerPopularityAward(int WorkerId, int Increase);
public sealed record GameReleaseResult(GameProject Project, ReleasedGame Game, GameNews News);
public sealed record RecordCandidate(int GameId, int CompanyId, long FirstMonthCopies,
    long LifetimeCopies, decimal LifetimeGrossRevenue, decimal LifetimeCompanyRevenue, decimal ProfitOrLoss,
    CommercialPerformance CommercialPerformance);
