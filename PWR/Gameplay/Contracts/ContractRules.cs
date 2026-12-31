namespace PWR.Gameplay.Contracts;

public enum ContractKind { Written = 1, Handshake = 2 }
public enum ContractPay { PerAppearance = 1, Monthly = 2 }
public enum ContractBonus { None, PerShow, PerEvent, PerTelevision, PerMajorEvent }
public enum ContractShows { All = 1, NoHouseShows, EventsAndATelevision, EventsOnly }
public enum ContractShowKind { House, Event, MajorEvent, ATelevision, OtherTelevision }
public enum ContractRole { Wrestler = 1, Manager, Personality, PlayByPlay, Colour, Referee, Producer }
public enum ContractTravel { SameRegion, DomesticSpillover, DomesticOther, NeighbouringArea, International, LongInternational }

public sealed record ContractTerms(
    ContractKind Kind, ContractPay Pay, decimal Wage, int Months, bool Exclusive,
    int? Appearances, decimal Downside, ContractBonus Bonus, decimal BonusAmount,
    int MerchandiseCut, int RosterUsage, int IntendedRole, ContractShows Shows,
    bool IronClad, bool CreativeControl, bool HiringVeto, bool WageMatching, bool TravelCover,
    decimal SigningBonus = 0m, bool Touring = false);

public sealed record ActiveContract(int Uid, int WorkerUid, int CompanyUid, DateOnly Begins, ContractTerms Terms,
    bool OnLoan = false, bool Developmental = false)
{
    public DateOnly? Expires => Terms.Kind == ContractKind.Written && Terms.Months > 0
        ? Begins.AddMonths(Terms.Months) : null;
    public bool IsActive(DateOnly date) => date >= Begins && (Expires is null || date < Expires)
        && Terms.Appearances != 0;
}

public static class ContractRules
{
    public static IReadOnlyList<int> FixedMonths { get; } = Array.AsReadOnly(new[] { 1,3,6,9,12,18,24,36,48,60,72,84,96,108,120 });
    private static readonly decimal[] AppearanceAnchors = [100,200,350,600,1000,2000,4000,8000,16000,35000];
    private const decimal MonthlyMarketMultiplier = 12m;
    public static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static void Validate(ContractTerms t)
    {
        if (!Enum.IsDefined(t.Kind) || !Enum.IsDefined(t.Pay) || !Enum.IsDefined(t.Bonus) || !Enum.IsDefined(t.Shows)
            || t.Wage < 0 || t.Downside < 0 || t.BonusAmount < 0 || t.SigningBonus < 0
            || t.MerchandiseCut is < 0 or > 100 || t.MerchandiseCut % 5 != 0
            || t.RosterUsage is < 0 or > 8 || t.IntendedRole is < 0 or > 21
            || t.Appearances is < 1 or > 10
            || (t.Kind == ContractKind.Written ? !FixedMonths.Contains(t.Months) : t.Months != -1)
            || (t.Pay == ContractPay.Monthly && t.Downside != 0)
            || (t.Bonus == ContractBonus.None && t.BonusAmount != 0))
            throw new ArgumentException("Contract terms contain an invalid duration, payment, clause or classification.");
    }

    // One verified popularity value per region of the employer's home Game Area.
    // Approved automatic wage floor: $100 per appearance and twelve times that for monthly.
    public static decimal MarketValue(IEnumerable<decimal> regionalPopularity, ContractPay pay)
    {
        var values = regionalPopularity.ToArray();
        if (values.Length == 0 || values.Any(v => v < 0 || v > 100) || !Enum.IsDefined(pay))
            throw new ArgumentException("Market value requires complete regional popularity and a valid payment type.");
        var p = Math.Max(10m, values.Average());
        var lower = (int)(p / 10m) - 1;
        var appearance = lower == 9 ? AppearanceAnchors[9] :
            Money(AppearanceAnchors[lower] + (AppearanceAnchors[lower + 1] - AppearanceAnchors[lower]) * (p % 10m) / 10m);
        return pay == ContractPay.Monthly ? Money(appearance * MonthlyMarketMultiplier) : appearance;
    }

    public static bool CanRenew(ActiveContract c, DateOnly date) =>
        c.IsActive(date) && !c.OnLoan && !c.Developmental
        && (c.Terms.Kind == ContractKind.Handshake || c.Expires is DateOnly end && end.DayNumber - date.DayNumber <= 30);
    public static bool ExpiryAlert(ActiveContract c, DateOnly date) =>
        c.IsActive(date) && c.Expires is DateOnly end && end.DayNumber - date.DayNumber == 30;
    public static bool AppearanceAlert(int? remaining) => remaining is 3 or 1;

    public static bool CanApproachRival(ActiveContract c, DateOnly date, bool authorizedAssignment = false) =>
        authorizedAssignment || !c.IsActive(date) || !c.Terms.Exclusive
        || c.Terms.Kind == ContractKind.Handshake || c.Expires is DateOnly end && end.DayNumber - date.DayNumber <= 30;
    public static bool CanSign(ContractTerms proposed, int companyUid, DateOnly date,
        IEnumerable<ActiveContract> otherContracts, bool authorizedAssignment = false) =>
        authorizedAssignment || !otherContracts.Any(c => c.CompanyUid != companyUid && c.IsActive(date)
            && (c.Terms.Exclusive || proposed.Exclusive));

    // Old editor codes must stay explicitly mapped until the actual source database is migrated.
    // 4/5 in that schema have no equivalent in the new catalogue: do not reinterpret them.
    public static ContractShows FromLegacyShows(int code) => code is >= 0 and <= 3
        ? (ContractShows)(code + 1)
        : throw new InvalidOperationException($"Legacy Shows Control code {code} requires review before migration.");
    public static int ToLegacyShows(ContractShows value) => Enum.IsDefined(value)
        ? (int)value - 1 : throw new ArgumentOutOfRangeException(nameof(value));

    public static bool AllowsShow(ContractShows shows, ContractShowKind kind) => shows switch
    {
        ContractShows.All => Enum.IsDefined(kind),
        ContractShows.NoHouseShows => Enum.IsDefined(kind) && kind != ContractShowKind.House,
        ContractShows.EventsAndATelevision => kind is ContractShowKind.Event or ContractShowKind.MajorEvent or ContractShowKind.ATelevision,
        ContractShows.EventsOnly => kind is ContractShowKind.Event or ContractShowKind.MajorEvent,
        _ => false
    };
    public static bool AllowsRole(int usage, ContractRole role, bool otherwiseEligible) =>
        otherwiseEligible && Enum.IsDefined(role) && (usage == 0 || usage == (int)role || usage == 8 && role != ContractRole.Wrestler);
    public static bool CanBook(ActiveContract c, DateOnly date, ContractShowKind show, ContractRole role, bool otherwiseEligible) =>
        c.IsActive(date) && AllowsShow(c.Terms.Shows, show) && AllowsRole(c.Terms.RosterUsage, role, otherwiseEligible);

    public static decimal ShowBonus(ContractTerms t, ContractShowKind show) => t.Bonus switch
    {
        ContractBonus.PerShow => t.BonusAmount,
        ContractBonus.PerEvent when show is ContractShowKind.Event or ContractShowKind.MajorEvent => t.BonusAmount,
        ContractBonus.PerTelevision when show is ContractShowKind.ATelevision or ContractShowKind.OtherTelevision => t.BonusAmount,
        ContractBonus.PerMajorEvent when show == ContractShowKind.MajorEvent => t.BonusAmount,
        _ => 0m
    };
    public static decimal AppearanceWage(ContractTerms t) => t.Pay == ContractPay.PerAppearance ? t.Wage : 0m;
    public static decimal MerchRoyalty(ContractTerms t, decimal grossIndividualSales, decimal standardPercent)
    {
        if (grossIndividualSales < 0 || standardPercent is < 0 or > 100) throw new ArgumentOutOfRangeException();
        return Money(grossIndividualSales * (t.MerchandiseCut == 0 ? standardPercent : t.MerchandiseCut) / 100m);
    }
    // Geography and economy classification are supplied by the existing world. No invented region adjacency.
    public static decimal TravelExpense(ContractTerms t, ContractTravel distance, decimal economyMultiplier = 1m)
    {
        if (economyMultiplier < 0) throw new ArgumentOutOfRangeException(nameof(economyMultiplier));
        if (!t.TravelCover || t.Touring) return 0m;
        return Money((distance switch
        {
            ContractTravel.SameRegion => 0m, ContractTravel.DomesticSpillover => 25m,
            ContractTravel.DomesticOther => 75m, ContractTravel.NeighbouringArea => 150m,
            ContractTravel.International => 250m, ContractTravel.LongInternational => 350m,
            _ => throw new ArgumentOutOfRangeException(nameof(distance))
        }) * economyMultiplier);
    }

    // [from, until) calendar-day proration, excluding only unauthorized absence / unpaid suspension.
    // The exact partial monthly wage settlement is a provisional policy documented in the handoff.
    public static decimal Prorate(decimal monthly, DateOnly from, DateOnly until,
        IEnumerable<DateOnly>? unpaidDays = null)
    {
        if (monthly < 0 || until < from) throw new ArgumentOutOfRangeException();
        var unpaid = unpaidDays?.ToHashSet() ?? [];
        decimal result = 0;
        for (var date = from; date < until;)
        {
            var monthEnd = new DateOnly(date.Year, date.Month, 1).AddMonths(1);
            var end = until < monthEnd ? until : monthEnd;
            var days = end.DayNumber - date.DayNumber - unpaid.Count(d => d >= date && d < end);
            result += monthly * days / DateTime.DaysInMonth(date.Year, date.Month);
            date = end;
        }
        return Money(result);
    }
    public static decimal MonthlySettlement(ActiveContract c, DateOnly monthStart, DateOnly until,
        decimal paidAppearanceWages, IEnumerable<DateOnly> unauthorizedOrUnpaidDays)
    {
        if (monthStart.Day != 1 || until < monthStart || until > monthStart.AddMonths(1) || paidAppearanceWages < 0)
            throw new ArgumentException("Expected one calendar month and actual appearance wage payments.");
        var from = c.Begins > monthStart ? c.Begins : monthStart;
        var end = c.Expires is DateOnly expiry && expiry < until ? expiry : until;
        if (end <= from) return 0m;
        var amount = Prorate(c.Terms.Pay == ContractPay.Monthly ? c.Terms.Wage : c.Terms.Downside, from, end, unauthorizedOrUnpaidDays);
        return c.Terms.Pay == ContractPay.Monthly ? amount : Math.Max(0m, amount - paidAppearanceWages);
    }
    public static decimal TerminationFee(ActiveContract c, DateOnly departure, bool scandal = false, bool voluntaryRelease = false)
    {
        if (!c.Terms.IronClad || scandal || voluntaryRelease || !c.IsActive(departure)) return 0m;
        var guaranteed = c.Terms.Pay == ContractPay.Monthly ? c.Terms.Wage : c.Terms.Downside;
        if (guaranteed == 0) return 0m;
        if (c.Expires is not DateOnly expiry)
            throw new InvalidOperationException("Ongoing Iron Clad agreements have no approved remaining-term fee policy.");
        return Prorate(guaranteed, departure, expiry);
    }
    public static IReadOnlyDictionary<int, decimal> WageMatching(IEnumerable<ActiveContract> roster, DateOnly date)
    {
        var active = roster.Where(c => c.IsActive(date)).ToArray();
        return active.GroupBy(c => (c.CompanyUid, c.Terms.Pay)).SelectMany(g =>
        {
            var highest = g.Max(c => c.Terms.Wage);
            return g.Where(c => c.Terms.WageMatching && c.Terms.Wage < highest)
                .Select(c => (c.Uid, highest));
        }).ToDictionary(x => x.Uid, x => x.highest);
    }
    // At show completion, count distinct contracts, never the number of segments.
    public static IReadOnlyList<(ActiveContract Contract, decimal Wage, decimal Bonus, bool Expires)> CompletedShow(
        IEnumerable<ActiveContract> appearances, DateOnly date, ContractShowKind show)
        => appearances.DistinctBy(c => c.Uid).Where(c => c.IsActive(date) && AllowsShow(c.Terms.Shows, show))
            .Select(c => (c with { Terms = c.Terms with { Appearances = c.Terms.Appearances - 1 } },
                AppearanceWage(c.Terms), ShowBonus(c.Terms, show), c.Terms.Appearances == 1)).ToArray();

    // A conflict is decided by local company popularity, not pay or size.
    public static IReadOnlyList<int> PriorityCompanies(IEnumerable<(int CompanyUid, decimal RegionalPopularity)> candidates)
    {
        var eligible = candidates.ToArray();
        if (eligible.Length == 0) return [];
        var max = eligible.Max(c => c.RegionalPopularity);
        // A tie is left for the scheduling source rather than inventing an advantage.
        return eligible.Where(c => c.RegionalPopularity == max).Select(c => c.CompanyUid).Distinct().ToArray();
    }
}
