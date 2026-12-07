namespace PWR.Gameplay.Broadcasting;

public static class BroadcastAgreementRules
{
    public const int MaximumContractMonths = 60;
    public const int RenewalWindowDays = 30;
    // TODO(PWR-BC-07): Finalize negotiation/offer valuations, acceptance and programme-specific scheduling.
    // TODO(PWR-BC-08): Finalize date/episode expiry conventions, partial periods and currency rounding.
    // TODO(PWR-BC-09): Finalize annual rights, purchased airtime, audience revenue formulas and finance categories.
    // TODO(PWR-BC-10): Resolve worldwide/area protection scope and own-broadcaster exceptions against legacy mappings.
    // TODO(PWR-INT-01): Do not reinterpret CompanyPays, BroadcasterPays, RevenueSplit, Expires or ShowsLeft in MDB.
    // TODO(PWR-INT-02): Persist agreements, transactions and individual broadcast histories atomically.

    public static DateOnly ExpirationFromMonths(DateOnly startsOn, int months)
    {
        if (months <1 || months >MaximumContractMonths) throw new ArgumentOutOfRangeException(nameof(months));
        return startsOn.AddMonths(months);
    }

    public static bool ValidTerm(DateOnly startsOn, DateOnly expiresOn) =>
        expiresOn > startsOn && expiresOn <= startsOn.AddMonths(MaximumContractMonths);

    // Date-limited agreements use ExpiresOn; show-limited estimates derive from remaining scheduled dates.
    // The caller must supply the complete applicable schedule. null indicates insufficient schedule information.
    public static DateOnly? EstimateShowLimitedExpiry(DateOnly date, int remainingShows,
        IEnumerable<DateOnly> remainingScheduledBroadcasts)
    {
        if (remainingShows <1) return date;
        var dates = remainingScheduledBroadcasts.Where(d => d >= date).OrderBy(d => d).Take(remainingShows).ToArray();
        return dates.Length == remainingShows ? dates[^1].AddDays(1) : null;
    }

    public static bool Active(BroadcastingAgreement agreement, DateOnly date) =>
        date >= agreement.StartsOn && date < agreement.ExpiresOn &&
        (!agreement.TerminatedOn.HasValue || date < agreement.TerminatedOn.Value) &&
        (!agreement.ShowsLeft.HasValue || agreement.ShowsLeft.Value > 0);

    public static DateOnly EffectiveExpiry(BroadcastingAgreement agreement, DateOnly? scheduleExpiry) =>
        scheduleExpiry.HasValue && scheduleExpiry.Value < agreement.ExpiresOn
            ? scheduleExpiry.Value : agreement.ExpiresOn;

    public static bool InRenewalWindow(BroadcastingAgreement agreement, DateOnly date, DateOnly? scheduleExpiry = null)
    {
        var expires = EffectiveExpiry(agreement,scheduleExpiry);
        return Active(agreement,date) && date < expires && expires.DayNumber-date.DayNumber <= RenewalWindowDays;
    }

    public static bool MayNegotiateReplacement(BroadcastingAgreement current, DateOnly date,
        DateOnly replacementStart, DateOnly? scheduleExpiry = null) =>
        InRenewalWindow(current,date,scheduleExpiry) && replacementStart >= EffectiveExpiry(current,scheduleExpiry);

    public static bool ProtectedRightsConflict(BroadcastingAgreement existing, BroadcastingAgreement proposed,
        IReadOnlySet<int> existingBroadcastRegions, IReadOnlySet<int> proposedBroadcastRegions,
        bool proposedIsOwnBroadcaster, bool existingIsOwnBroadcaster)
    {
        if (existing.Id == proposed.Id || existing.CompanyId != proposed.CompanyId ||
            existing.Programme != proposed.Programme || existing.BroadcasterId == proposed.BroadcasterId)
            return false;
        var existingEnd = existing.TerminatedOn.HasValue && existing.TerminatedOn.Value < existing.ExpiresOn
            ? existing.TerminatedOn.Value : existing.ExpiresOn;
        if (existing.StartsOn >= proposed.ExpiresOn || proposed.StartsOn >= existingEnd) return false;
        bool Blocks(BroadcastExclusivity protection, IReadOnlySet<int> opposingRegions, bool opposingIsOwn) =>
            !(protection.OwnBroadcasterException && opposingIsOwn) &&
            ((protection.Worldwide && opposingRegions.Count > 0) || protection.ProtectedRegionIds.Overlaps(opposingRegions));
        return Blocks(existing.Exclusivity,proposedBroadcastRegions,proposedIsOwnBroadcaster) ||
            Blocks(proposed.Exclusivity,existingBroadcastRegions,existingIsOwnBroadcaster);
    }

    // Negotiations require all independent gates; caller supplies resolved eligibility,
    // exclusivity conflict and restriction information rather than inventing a negotiation score.
    public static bool CanNegotiate(BroadcastingAgreement proposed, bool eligible,
        bool industryRestricted, bool protectedRightsConflict, bool productCompatible,
        bool renewalOrReplacementTimingAllowed) =>
        eligible && !industryRestricted && !protectedRightsConflict && productCompatible &&
        renewalOrReplacementTimingAllowed && ValidTerm(proposed.StartsOn,proposed.ExpiresOn) &&
        ValidFinancialTerms(proposed.FinancialTerms) &&
        (!proposed.ShowsLeft.HasValue || proposed.ShowsLeft.Value > 0) &&
        (!proposed.MinimumShowRating.HasValue || proposed.MinimumShowRating.Value is >=0 and <=100);

    public static bool ValidFinancialTerms(BroadcastFinancialTerms terms)
    {
        if (terms.AnnualGuaranteedIncome <0m || terms.AnnualPurchasedAirtime <0m ||
            terms.CompanyRevenueShare is <0m or >1m) return false;
        return terms.Arrangement switch
        {
            BroadcastPaymentArrangement.BroadcastingRights => terms.AnnualPurchasedAirtime == 0m &&
                terms.AnnualGuaranteedIncome > 0m && terms.CompanyRevenueShare == 0m,
            BroadcastPaymentArrangement.PurchasedAirtime => terms.AnnualPurchasedAirtime > 0m &&
                terms.AnnualGuaranteedIncome == 0m && terms.CompanyRevenueShare == 0m,
            BroadcastPaymentArrangement.RevenueSharing => terms.AnnualGuaranteedIncome == 0m &&
                terms.AnnualPurchasedAirtime == 0m && terms.CompanyRevenueShare > 0m,
            BroadcastPaymentArrangement.HybridAgreement => terms.AnnualGuaranteedIncome > 0m &&
                terms.AnnualPurchasedAirtime == 0m && terms.CompanyRevenueShare > 0m,
            BroadcastPaymentArrangement.ExposureAgreement => terms.AnnualGuaranteedIncome == 0m &&
                terms.AnnualPurchasedAirtime == 0m && terms.CompanyRevenueShare == 0m,
            _ => false
        };
    }

    // Exact partial-period fraction is a supplied policy decision. No guessed day-count convention.
    public static ContractValues CalculateContractValues(BroadcastFinancialTerms terms, decimal approvedYearFraction)
    {
        if (!ValidFinancialTerms(terms) || approvedYearFraction is <=0m or >5m)
            throw new ArgumentException("Invalid contract terms or duration.");
        return new(decimal.Round(terms.AnnualGuaranteedIncome*approvedYearFraction,2,MidpointRounding.AwayFromZero),
            decimal.Round(terms.AnnualPurchasedAirtime*approvedYearFraction,2,MidpointRounding.AwayFromZero),
            terms.AnnualGuaranteedIncome/12m, terms.AnnualPurchasedAirtime/12m);
    }

    public static ContractValues CalculateWholeMonthValues(BroadcastFinancialTerms terms, int months)
    {
        if (months <1 || months >MaximumContractMonths) throw new ArgumentOutOfRangeException(nameof(months));
        return CalculateContractValues(terms,months/12m);
    }

    // cumulativeEarnedFraction represents elapsed contractual entitlement, not viewership.
    // Caller persists returned paid amounts atomically; repeated processing yields zero.
    public static ContractPayment CalculatePayment(ContractValues values, decimal cumulativeEarnedFraction,
        decimal incomeAlreadyPaid, decimal airtimeAlreadyPaid)
    {
        if (cumulativeEarnedFraction is <0m or >1m || incomeAlreadyPaid <0m || airtimeAlreadyPaid <0m ||
            incomeAlreadyPaid > values.TotalGuaranteedIncome || airtimeAlreadyPaid > values.TotalPurchasedAirtime)
            throw new ArgumentOutOfRangeException(nameof(cumulativeEarnedFraction));
        decimal Due(decimal total, decimal paid) =>
            Math.Max(0m,decimal.Round(total*cumulativeEarnedFraction,2,MidpointRounding.AwayFromZero)-paid);
        var income = Due(values.TotalGuaranteedIncome,incomeAlreadyPaid);
        var expense = Due(values.TotalPurchasedAirtime,airtimeAlreadyPaid);
        return new(income,expense,incomeAlreadyPaid+income,airtimeAlreadyPaid+expense);
    }

    public static BroadcastAudienceRevenue AudienceRevenue(decimal generatedRevenue, decimal negotiatedCompanyShare)
    {
        if (generatedRevenue <0m || negotiatedCompanyShare is <0m or >1m)
            throw new ArgumentOutOfRangeException(nameof(generatedRevenue));
        return new(generatedRevenue,decimal.Round(generatedRevenue*negotiatedCompanyShare,2,MidpointRounding.AwayFromZero));
    }

    public static BroadcastOfferEmail CreateOfferEmail(BroadcastOffer offer, string broadcasterName,
        string companyName, string programmeName)
    {
        var a=offer.ProposedAgreement;
        return new($"{broadcasterName}: {offer.Type} broadcasting proposal",
            $"{broadcasterName} has submitted a contractual proposal to {companyName} for {programmeName}.\n"+
            $"Term: {a.StartsOn:yyyy-MM-dd} to {a.ExpiresOn:yyyy-MM-dd}\n"+
            $"Time slot: {a.TimeSlot}\nArrangement: {a.FinancialTerms.Arrangement}\n"+
            $"Annual rights income: {a.FinancialTerms.AnnualGuaranteedIncome:0.00}\n"+
            $"Annual purchased airtime: {a.FinancialTerms.AnnualPurchasedAirtime:0.00}\n"+
            $"Company revenue share: {a.FinancialTerms.CompanyRevenueShare:P0}\n"+
            $"Minimum show rating: {a.MinimumShowRating?.ToString() ?? "None"}",
            offer);
    }

    public static bool AcceptOffer(BroadcastOffer offer, OfferResponse response, bool currentNegotiationEligible) =>
        response == OfferResponse.Accept && currentNegotiationEligible &&
        ValidTerm(offer.ProposedAgreement.StartsOn,offer.ProposedAgreement.ExpiresOn) &&
        ValidFinancialTerms(offer.ProposedAgreement.FinancialTerms);

    // Call only after a uniquely identified completed broadcast is recorded.
    public static BroadcastingAgreement DeliverBroadcast(BroadcastingAgreement agreement, DateOnly date)
    {
        if (!Active(agreement,date)) throw new InvalidOperationException("Agreement is not active.");
        return agreement.ShowsLeft.HasValue ? agreement with { ShowsLeft = agreement.ShowsLeft.Value-1 } : agreement;
    }

    public static BroadcastHistoryEntry CreateHistory(BroadcastingAgreement agreement, int showId, DateOnly date,
        BroadcastAudience audience)
    {
        if (!Active(agreement,date) || audience.Viewers <0 || audience.PayPerViewPurchases is <0)
            throw new InvalidOperationException("Invalid completed broadcast.");
        return new(showId,agreement.Id,agreement.BroadcasterId,agreement.CompanyId,date,
            audience.Viewers,audience.PayPerViewPurchases);
    }
}
