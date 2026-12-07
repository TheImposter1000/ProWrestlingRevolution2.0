namespace PWR.Gameplay.VideoGames;

public static class VideoGameProjectRules
{
    // TODO(PWR-VG-06): Finalize development progress, monthly due dates, delays, cost overruns,
    // insufficient-funds handling and agreement expiry. No extra agreement charge for project costs.
    // TODO(PWR-VG-07): Finalize cover-star eligibility and departed-star handling at roster lock.
    // TODO(PWR-VG-12): Finalize franchise development advantage and historical sequel relationship handling.
    // TODO(PWR-INT-02): Persist independent projects, exact payments, immutable roster snapshots and release events atomically.

    public static DateOnly RosterLockDate(DateOnly start, DateOnly expectedRelease)
    {
        if (expectedRelease < start) throw new ArgumentOutOfRangeException(nameof(expectedRelease));
        // Exactly six months also locks at commissioning. Calendar-month arithmetic, not 180 days.
        return expectedRelease <= start.AddMonths(6) ? start : expectedRelease.AddMonths(-6);
    }

    public static GameRosterSnapshot UpdateRoster(GameRosterSnapshot roster, DateOnly date,
        DateOnly start, DateOnly expectedRelease, IEnumerable<int> eligibleContractedWrestlers)
    {
        if (roster.IsFinalized) return roster;
        return new(date >= RosterLockDate(start, expectedRelease),
            Array.AsReadOnly(eligibleContractedWrestlers.Distinct().ToArray()));
    }

    public static bool CanAffordUpfront(decimal funds, DevelopmentQuote quote) =>
        funds >= quote.CompanyContribution;

    // A commissioning eligibility decision from VideoGameInvestmentRules is required before this function.
    // Caller supplies the contract roster and available funds. No project count limit.
    public static GameProject Begin(GameCommission commission, GameDeveloper developer,
        DeveloperAgreement agreement, DevelopmentQuote quote, DateOnly date,
        IEnumerable<int> eligibleContractedWrestlers, decimal funds, bool commissionEligible)
    {
        if (!commissionEligible || agreement.DeveloperId != developer.Id ||
            agreement.CompanyId != commission.CompanyId ||
            quote.ExpectedReleaseDate != date.AddMonths(quote.DevelopmentMonths) ||
            quote.DevelopmentMonths <= 0 || quote.CompanyContribution < 0 ||
            quote.CompanyContribution > quote.TotalDevelopmentCost ||
            !Enum.IsDefined(commission.PaymentMethod))
            throw new InvalidOperationException("Project is not eligible for commissioning.");
        var required = commission.PaymentMethod == DevelopmentPaymentMethod.Upfront ? quote.CompanyContribution : 0m;
        if (funds < required) throw new InvalidOperationException("Insufficient funds for upfront contribution.");
        // Copy collection inputs so a UI edit cannot alter the historical project.
        var settings = commission with
        {
            PlatformIds = Array.AsReadOnly(commission.PlatformIds.ToArray()),
            CoverStarIds = Array.AsReadOnly(commission.CoverStarIds.ToArray())
        };
        var roster = UpdateRoster(new(false, Array.Empty<int>()), date, date, quote.ExpectedReleaseDate,
            eligibleContractedWrestlers);
        // Upfront amount is charged through the caller's atomic commissioning transaction.
        return new(settings, developer.Id, agreement.Id, date, quote, quote.ExpectedReleaseDate,
            agreement.Funding.CompanyRevenueShare, roster, required, 0, 0, ProjectStatus.InDevelopment);
    }

    // Cumulative installment calculation reconciles the final cent and is idempotent
    // when the caller supplies the same due-count and persists the returned paid total.
    public static PaymentResult CalculatePayment(GameProject project, int installmentsDue)
    {
        if (installmentsDue < 0 || installmentsDue > project.Quote.DevelopmentMonths)
            throw new ArgumentOutOfRangeException(nameof(installmentsDue));
        if (project.Commission.PaymentMethod == DevelopmentPaymentMethod.Upfront)
            return new(0m, project.DevelopmentPaid, project.MonthlyInstallmentsPaid);
        if (installmentsDue <= project.MonthlyInstallmentsPaid)
            return new(0m, project.DevelopmentPaid, project.MonthlyInstallmentsPaid);
        var expectedPaid = decimal.Round(project.Quote.CompanyContribution * installmentsDue /
            project.Quote.DevelopmentMonths, 2, MidpointRounding.AwayFromZero);
        var due = Math.Max(0m, expectedPaid - project.DevelopmentPaid);
        return new(due, project.DevelopmentPaid + due, installmentsDue);
    }

    public static GameProject ApplyPayment(GameProject project, int installmentsDue, decimal availableFunds)
    {
        var payment = CalculatePayment(project, installmentsDue);
        if (payment.AmountDue > availableFunds)
            throw new InvalidOperationException("Insufficient funds for payment; apply approved financial policy.");
        return project with { DevelopmentPaid = payment.PaidAfter,
            MonthlyInstallmentsPaid = payment.MonthlyInstallmentsPaidAfter };
    }

    // Caller supplies progress from approved development policy and any revised estimate.
    // A locked roster stays locked even if the expected release is delayed.
    public static GameProject Advance(GameProject project, DateOnly date, int progressPercent,
        DateOnly expectedRelease, IEnumerable<int> eligibleContractedWrestlers)
    {
        if (project.Status != ProjectStatus.InDevelopment || date < project.StartedOn ||
            expectedRelease < project.StartedOn || progressPercent < project.ProgressPercent ||
            progressPercent > 100)
            throw new InvalidOperationException("Invalid development progression.");
        var roster = UpdateRoster(project.Roster, date, project.StartedOn, expectedRelease,
            eligibleContractedWrestlers);
        return project with { ExpectedReleaseDate = expectedRelease, ProgressPercent = progressPercent, Roster = roster };
    }

    public static bool ReadyToRelease(GameProject project) =>
        project.Status == ProjectStatus.InDevelopment && project.ProgressPercent == 100;

    // Actual completion triggers release; expected date is an estimate, not a separate manual launch.
    public static GameReleaseResult Release(GameProject project, DateOnly date, string companyName,
        string developerName, IReadOnlyList<string> platformNames, IReadOnlyList<string> coverStarNames,
        GameReception reception, long expectedFirstMonthCopies, int commercialMultiplierPercent,
        IEnumerable<int> eligibleContractedWrestlers)
    {
        if (!ReadyToRelease(project) || date < project.StartedOn)
            throw new InvalidOperationException("Project is not ready for automatic release.");
        VideoGameInvestmentRules.ValidateRating(reception.CriticalReception);
        VideoGameInvestmentRules.ValidateRating(reception.ConsumerSatisfaction);
        var copies = VideoGameSalesRules.FirstMonthCopies(project.Commission.Size, expectedFirstMonthCopies,
            commercialMultiplierPercent);
        var performance = VideoGameSalesRules.ClassifyPerformance(commercialMultiplierPercent);
        var roster = project.Roster.IsFinalized ? project.Roster :
            new GameRosterSnapshot(true, Array.AsReadOnly(eligibleContractedWrestlers.Distinct().ToArray()));
        var final = project with { Status = ProjectStatus.Released, Roster = roster };
        var details = new ReleaseDetails(project.Commission.Id, project.Commission.CompanyId,
            project.Commission.Name, developerName, Array.AsReadOnly(platformNames.ToArray()),
            Array.AsReadOnly(coverStarNames.ToArray()), date, reception, performance, copies,
            project.CompanyRevenueShare, project.Quote.TotalDevelopmentCost, project.Quote.CompanyContribution);
        var released = new ReleasedGame(details, final, 0, 0m, 0m, 0m, 0);
        return new(final, released, VideoGameSalesRules.ReleaseNews(companyName, details));
    }
}
