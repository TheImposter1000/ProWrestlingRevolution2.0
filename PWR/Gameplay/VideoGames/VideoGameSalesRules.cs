namespace PWR.Gameplay.VideoGames;

public static class VideoGameSalesRules
{
    // TODO(PWR-VG-08): Finalize independent critical/consumer reception formulas, expectations and rating bands.
    // TODO(PWR-VG-09): Finalize expected sales and commercial multiplier selection; use global rather than regional sales.
    // TODO(PWR-VG-10): Finalize distributable per-copy revenue, long-tail monthly sales variation and sequel cannibalization.
    // TODO(PWR-VG-11): Finalize company popularity/prestige/momentum/fan loyalty and worker popularity/morale effects.
    // TODO(PWR-VG-14): Finalize finance categories, news triggers and worldwide Records categories.
    // TODO(PWR-VG-15): Review integer sales rounding and monthly sales period boundaries.

    public static ReceptionClass ClassifyReception(int rating)
    {
        VideoGameInvestmentRules.ValidateRating(rating);
        return rating switch
        {
            < 20 => ReceptionClass.Disastrous, < 40 => ReceptionClass.Poor, < 60 => ReceptionClass.Average,
            < 75 => ReceptionClass.Good, < 90 => ReceptionClass.Excellent, _ => ReceptionClass.Acclaimed
        };
    }

    // Separate evaluators: critical quality and consumer expectations must not be collapsed.
    public static GameReception EvaluateReception(Func<int> criticalEvaluator, Func<int> consumerEvaluator)
    {
        var critical = criticalEvaluator();
        var consumer = consumerEvaluator();
        VideoGameInvestmentRules.ValidateRating(critical);
        VideoGameInvestmentRules.ValidateRating(consumer);
        return new(critical, consumer);
    }

    public static IntRange ExpectedSalesRange(GameSize size) => size switch
    {
        GameSize.Mini => new(5_000,50_000), GameSize.Small => new(25_000,150_000),
        GameSize.Medium => new(100_000,500_000), GameSize.Large => new(250_000,1_500_000),
        GameSize.Massive => new(500_000,3_000_000), _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public static IntRange PerformancePercentRange(CommercialPerformance performance) => performance switch
    {
        CommercialPerformance.Flop => new(0,24), CommercialPerformance.Underperforming => new(25,74),
        CommercialPerformance.Average => new(75,124), CommercialPerformance.Successful => new(125,174),
        CommercialPerformance.BestSeller => new(175,249), CommercialPerformance.Blockbuster => new(250,400),
        _ => throw new ArgumentOutOfRangeException(nameof(performance))
    };

    public static CommercialPerformance ClassifyPerformance(int multiplierPercent)
    {
        if (multiplierPercent is < 0 or > 400) throw new ArgumentOutOfRangeException(nameof(multiplierPercent));
        return multiplierPercent switch
        {
            < 25 => CommercialPerformance.Flop, < 75 => CommercialPerformance.Underperforming,
            < 125 => CommercialPerformance.Average, < 175 => CommercialPerformance.Successful,
            < 250 => CommercialPerformance.BestSeller, _ => CommercialPerformance.Blockbuster
        };
    }

    // TODO(PWR-VG-15): Whole-copy flooring is a provisional technical rounding convention.
    public static long FirstMonthCopies(GameSize size, long expectedCopies, int multiplierPercent)
    {
        var range = ExpectedSalesRange(size);
        if (expectedCopies < range.Minimum || expectedCopies > range.Maximum)
            throw new ArgumentOutOfRangeException(nameof(expectedCopies));
        _ = ClassifyPerformance(multiplierPercent);
        return (long)decimal.Floor(expectedCopies * (decimal)multiplierPercent / 100m);
    }

    public static DecimalRange RevenuePerCopyRange(GameSize size) => size switch
    {
        GameSize.Mini => new(3m,8m), GameSize.Small => new(8m,15m), GameSize.Medium => new(15m,25m),
        GameSize.Large => new(25m,40m), GameSize.Massive => new(40m,60m),
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    // Fractions of initial release-month copies. No forced sales cutoff.
    public static DecimalRange LifetimeSalesFractionRange(int salesMonth)
    {
        if (salesMonth < 1) throw new ArgumentOutOfRangeException(nameof(salesMonth));
        return salesMonth switch
        {
            1 => new(1m,1m), 2 => new(.50m,.75m), 3 => new(.35m,.60m),
            <= 6 => new(.20m,.40m), <= 12 => new(.10m,.25m), <= 24 => new(.05m,.15m),
            <= 36 => new(.02m,.08m), <= 60 => new(.01m,.04m), <= 120 => new(.0025m,.02m),
            _ => new(0m,.01m)
        };
    }

    public static SalesResult MonthlySales(GameSize size, long firstMonthCopies, int salesMonth,
        decimal salesFraction, decimal distributableRevenuePerCopy, decimal companyRevenueShare)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstMonthCopies);
        if (!LifetimeSalesFractionRange(salesMonth).Contains(salesFraction))
            throw new ArgumentOutOfRangeException(nameof(salesFraction));
        if (!RevenuePerCopyRange(size).Contains(distributableRevenuePerCopy))
            throw new ArgumentOutOfRangeException(nameof(distributableRevenuePerCopy));
        VideoGameInvestmentRules.ValidateRate(companyRevenueShare);
        var copies = (long)decimal.Floor(firstMonthCopies * salesFraction);
        var gross = copies * distributableRevenuePerCopy;
        return new(copies, gross, decimal.Round(gross * companyRevenueShare, 2, MidpointRounding.AwayFromZero));
    }

    // Process sequentially, once per sales month. Persist record and company income atomically.
    public static MonthlySalesResult ProcessMonth(ReleasedGame game, int salesMonth,
        decimal salesFraction, decimal distributableRevenuePerCopy)
    {
        if (salesMonth < 1) throw new ArgumentOutOfRangeException(nameof(salesMonth));
        if (salesMonth <= game.LastProcessedSalesMonth) return new(game, new(0,0m,0m), false);
        if (salesMonth != game.LastProcessedSalesMonth + 1)
            throw new InvalidOperationException("Sales months must be processed in sequence.");
        var sales = MonthlySales(game.FinalProject.Commission.Size, game.Details.FirstMonthCopies,
            salesMonth, salesFraction, distributableRevenuePerCopy, game.Details.CompanyRevenueShare);
        return new(game with
        {
            LifetimeCopies = checked(game.LifetimeCopies + sales.Copies),
            LifetimeGrossRevenue = game.LifetimeGrossRevenue + sales.GrossRevenue,
            LifetimeCompanyRevenue = game.LifetimeCompanyRevenue + sales.CompanyRevenue,
            LastMonthlyCompanyRevenue = sales.CompanyRevenue,
            LastProcessedSalesMonth = salesMonth
        }, sales, true);
    }

    // Direct project return; agreement fees and console income belong to finance integration.
    public static decimal ProjectProfitOrLoss(ReleasedGame game) =>
        game.LifetimeCompanyRevenue - game.Details.CompanyContribution;

    public static int MaximumWorkerPopularityGain(bool featured, bool coverStar) =>
        coverStar ? 20 : featured ? 5 : 0;

    // One award per distinct featured worker at release, never a monthly sales effect.
    // Exact popularity and morale formulas are deferred; caller evaluates individual gain.
    public static IReadOnlyList<WorkerPopularityAward> WorkerPopularityAwards(GameProject finalProject,
        Func<int, int, int> evaluateGain, bool alreadyAwarded)
    {
        if (alreadyAwarded) return Array.Empty<WorkerPopularityAward>();
        if (finalProject.Status != ProjectStatus.Released || !finalProject.Roster.IsFinalized)
            throw new InvalidOperationException("Popularity awards require a released game.");
        var covers = finalProject.Commission.CoverStarIds.ToHashSet();
        return Array.AsReadOnly(finalProject.Roster.WorkerIds.Concat(covers).Distinct().Select(id =>
        {
            var cap = MaximumWorkerPopularityGain(true, covers.Contains(id));
            var gain = evaluateGain(id, cap);
            if (gain < 0 || gain > cap)
                throw new InvalidOperationException("Worker gain exceeds the specified release cap.");
            return new WorkerPopularityAward(id, gain);
        }).Where(a => a.Increase > 0).ToArray());
    }

    public static GameNews ReleaseNews(string companyName, ReleaseDetails release)
    {
        var platforms = string.Join(", ", release.Platforms);
        var covers = release.CoverStars.Count == 0 ? "" :
            $" Cover stars: {string.Join(", ", release.CoverStars)}.";
        return new($"{companyName} releases {release.GameName}",
            $"{companyName} has released {release.GameName}, developed by {release.DeveloperName}, for {platforms}." +
            covers + $" Initial critical reception is {ClassifyReception(release.Reception.CriticalReception)}; " +
            $"consumer satisfaction is {ClassifyReception(release.Reception.ConsumerSatisfaction)}.");
    }

    // Candidate values for the worldwide Records service; final categories/ranking are not invented.
    public static RecordCandidate RecordsCandidate(ReleasedGame game) =>
        new(game.Details.GameId, game.Details.CompanyId, game.Details.FirstMonthCopies,
            game.LifetimeCopies, game.LifetimeGrossRevenue, game.LifetimeCompanyRevenue,
            ProjectProfitOrLoss(game), game.Details.Performance);
}
