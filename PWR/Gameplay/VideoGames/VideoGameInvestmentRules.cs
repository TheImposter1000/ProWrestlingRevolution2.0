using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.VideoGames;

public static class VideoGameInvestmentRules
{
    // TODO(PWR-VG-01): Verify developer identities/dates, global ratings, specialization levels and platform support.
    // TODO(PWR-VG-02): Verify platform launch dates and commercial lifespans before activating system data.
    // TODO(PWR-VG-03): Finalize negotiated funding/revenue ranges, exclusivity premiums, agreement fees and annual payments.
    // TODO(PWR-VG-04): Finalize base cost, popularity modifiers, platform adjustments and development pricing.
    // TODO(PWR-VG-05): Finalize development duration calculation from genre, size, budget, speed and platforms.
    // TODO(PWR-VG-13): Finalize AI investment/negotiation/selection decisions under identical eligibility rules.
    public static bool MeetsCompanySize(CompanySize size) => size is CompanySize.Regional or
        CompanySize.National or CompanySize.Continental or CompanySize.International or CompanySize.Global;

    internal static void ValidateRating(int rating)
    {
        if (rating is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(rating));
    }

    internal static void ValidateRate(decimal rate)
    {
        if (rate is < 0m or > 1m) throw new ArgumentOutOfRangeException(nameof(rate));
    }

    public static bool DeveloperAvailable(GameDeveloper developer, DateOnly date) =>
        date >= developer.EstablishedOn && (!developer.ClosedOn.HasValue || date < developer.ClosedOn.Value);

    public static bool PlatformAvailable(GamingPlatform platform, DateOnly date) =>
        date >= platform.AvailableFrom && (!platform.CommercialEnd.HasValue || date < platform.CommercialEnd.Value);

    public static DeveloperLevel LevelFor(GameDeveloper developer, GameType type) =>
        developer.Specializations.TryGetValue(type, out var level) && Enum.IsDefined(level)
            ? level : throw new InvalidOperationException("Developer does not support this specialization.");

    // TODO(PWR-VG-03): Confirm expiry boundary and the treatment of projects continuing after agreement expiry/closure.
    public static bool AgreementActive(DeveloperAgreement agreement, DateOnly date) =>
        date >= agreement.StartsOn && date < agreement.ExpiresOn;

    public static bool SpecializationAvailable(int companyId, int developerId, GameType type,
        DateOnly date, IEnumerable<DeveloperAgreement> agreements) =>
        !agreements.Any(a => a.DeveloperId == developerId && a.CompanyId != companyId &&
            AgreementActive(a, date) && a.ExclusiveSpecializations.Contains(type));

    // Check overlap for the entire proposed term, including existing future-dated agreements.
    public static bool CanNegotiate(CompanySize companySize, GameDeveloper developer,
        DeveloperAgreement proposed, IEnumerable<DeveloperAgreement> existing)
    {
        if (!MeetsCompanySize(companySize) || proposed.DeveloperId != developer.Id ||
            proposed.ExpiresOn <= proposed.StartsOn || !DeveloperAvailable(developer, proposed.StartsOn) ||
            proposed.ContractedSpecializations.Count == 0 || !FundingWithinProposedRange(proposed.Funding) ||
            proposed.ContractedSpecializations.Any(t => !developer.Specializations.ContainsKey(t)) ||
            !proposed.ExclusiveSpecializations.IsSubsetOf(proposed.ContractedSpecializations))
            return false;
        return !existing.Any(a => a.Id != proposed.Id && a.DeveloperId == developer.Id &&
            a.CompanyId != proposed.CompanyId && a.StartsOn < proposed.ExpiresOn &&
            proposed.StartsOn < a.ExpiresOn &&
            (a.ExclusiveSpecializations.Overlaps(proposed.ContractedSpecializations) ||
             proposed.ExclusiveSpecializations.Overlaps(a.ContractedSpecializations)));
    }

    // Provisional negotiation bands, not final balance values.
    public static (DecimalRange Contribution, DecimalRange RevenueShare) FundingRanges(FundingArrangement arrangement) =>
        arrangement switch
        {
            FundingArrangement.FullyFunded => (new(1m,1m), new(.70m,.90m)),
            FundingArrangement.CoFunded => (new(.30m,.70m), new(.40m,.60m)),
            FundingArrangement.Licensed => (new(0m,0m), new(.05m,.25m)),
            _ => throw new ArgumentOutOfRangeException(nameof(arrangement))
        };

    public static bool FundingWithinProposedRange(NegotiatedFunding funding)
    {
        var ranges = FundingRanges(funding.Arrangement);
        return ranges.Contribution.Contains(funding.CompanyContributionRate) &&
            ranges.RevenueShare.Contains(funding.CompanyRevenueShare);
    }

    public static decimal BaseDevelopmentCost(DeveloperLevel level) => level switch
    {
        DeveloperLevel.Independent => 100_000m, DeveloperLevel.SmallStudio => 350_000m,
        DeveloperLevel.EstablishedStudio => 1_250_000m, DeveloperLevel.MajorStudio => 4_000_000m,
        DeveloperLevel.AAAStudio => 10_000_000m, _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    public static decimal SizeMultiplier(GameSize size) => size switch
    {
        GameSize.Mini => .25m, GameSize.Small => .50m, GameSize.Medium => 1m,
        GameSize.Large => 2m, GameSize.Massive => 4m, _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public static decimal InvestmentMultiplier(InvestmentLevel investment) => investment switch
    {
        InvestmentLevel.Budget => .50m, InvestmentLevel.Standard => 1m, InvestmentLevel.Enhanced => 1.50m,
        InvestmentLevel.Premium => 2m, InvestmentLevel.Blockbuster => 3m,
        _ => throw new ArgumentOutOfRangeException(nameof(investment))
    };

    public static decimal PopularityMultiplier(int popularity)
    {
        ValidateRating(popularity);
        return popularity switch
        {
            < 10 => .50m, < 20 => .65m, < 30 => .75m, < 40 => .85m, < 50 => .95m,
            < 60 => 1m, < 70 => 1.15m, < 80 => 1.30m, < 90 => 1.50m, _ => 2m
        };
    }

    public static IntRange DurationRange(DeveloperLevel level) => level switch
    {
        DeveloperLevel.Independent => new(6,12), DeveloperLevel.SmallStudio => new(8,16),
        DeveloperLevel.EstablishedStudio => new(12,24), DeveloperLevel.MajorStudio => new(18,30),
        DeveloperLevel.AAAStudio => new(24,36), _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    // The final duration and additive platform/contract adjustments are supplied by approved policies.
    // TODO(PWR-VG-06): Finalize currency rounding, installment dates and delay/budget complication policies.
    public static DevelopmentQuote Quote(DeveloperLevel level, GameSize size, InvestmentLevel investment,
        int popularity, NegotiatedFunding funding, decimal platformCost, decimal contractualAdjustment,
        int developmentMonths, DateOnly start)
    {
        if (!FundingWithinProposedRange(funding))
            throw new ArgumentException("Negotiated funding is outside the proposed ranges.", nameof(funding));
        ArgumentOutOfRangeException.ThrowIfNegative(platformCost);
        if (developmentMonths <= 0) throw new ArgumentOutOfRangeException(nameof(developmentMonths));
        var baseCost = BaseDevelopmentCost(level) * SizeMultiplier(size) *
            InvestmentMultiplier(investment) * PopularityMultiplier(popularity);
        var total = baseCost + platformCost + contractualAdjustment;
        if (total < 0m) throw new ArgumentOutOfRangeException(nameof(contractualAdjustment));
        return new(baseCost, platformCost, contractualAdjustment, total,
            decimal.Round(total * funding.CompanyContributionRate, 2, MidpointRounding.AwayFromZero),
            developmentMonths, start.AddMonths(developmentMonths));
    }

    public static bool CompatiblePlatforms(GameDeveloper developer, IReadOnlyList<int> selected,
        IReadOnlyDictionary<int, GamingPlatform> platforms, DateOnly date,
        IReadOnlySet<int>? exclusivePlatforms = null) =>
        selected.Count > 0 && selected.Distinct().Count() == selected.Count &&
        selected.All(id => developer.SupportedPlatformIds.Contains(id) &&
            platforms.TryGetValue(id, out var platform) && PlatformAvailable(platform, date) &&
            (exclusivePlatforms is null || exclusivePlatforms.Contains(id)));

    public static bool CanCommission(CompanySize companySize, GameCommission commission,
        GameDeveloper developer, DeveloperAgreement agreement, DateOnly date,
        IReadOnlyDictionary<int, GamingPlatform> platforms, IEnumerable<DeveloperAgreement> existingAgreements,
        IReadOnlySet<int>? exclusivePlatforms = null) =>
        MeetsCompanySize(companySize) && !string.IsNullOrWhiteSpace(commission.Name) &&
        agreement.CompanyId == commission.CompanyId && agreement.DeveloperId == developer.Id &&
        AgreementActive(agreement, date) && DeveloperAvailable(developer, date) &&
        agreement.ContractedSpecializations.Contains(commission.Type) &&
        developer.Specializations.ContainsKey(commission.Type) &&
        SpecializationAvailable(commission.CompanyId, developer.Id, commission.Type, date, existingAgreements) &&
        CompatiblePlatforms(developer, commission.PlatformIds, platforms, date, exclusivePlatforms) &&
        commission.CoverStarIds.Distinct().Count() == commission.CoverStarIds.Count;

    // TODO(PWR-VG-03): Finalize console offer negotiation, compensation and payment timing.
    // Accepting restricts the selected release platforms; rejecting has no financial effect.
    public static ConsoleExclusivityDecision DecideConsoleOffer(ConsoleExclusivityProposal offer, bool accept)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offer.Compensation);
        if (offer.AllowedPlatformIds.Count == 0)
            throw new ArgumentException("Offer requires at least one platform.", nameof(offer));
        return accept
            ? new(true, offer.Compensation, new HashSet<int>(offer.AllowedPlatformIds))
            : new(false, 0m, new HashSet<int>());
    }
}
