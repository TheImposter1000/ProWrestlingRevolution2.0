using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Broadcasting;

public static class BroadcasterRules
{
    // TODO(PWR-BC-01): Verify physical legacy 0–8 coverage mappings and exceptional stored values. 011D supersedes numerical coverage.
    // TODO(PWR-BC-02): Finalize ownership exceptions, media-group preference and eligibility/production mappings.
    // TODO(PWR-BC-03): Finalize investment costs, expansion costs, operating expenses and dynamic coverage policy.
    // TODO(PWR-BC-04): Finalize product/style/stance compatibility and content-risk consequences.
    // TODO(PWR-BC-05): Finalize actual audience, overlap, competition, platform and on-demand factors.
    // TODO(PWR-BC-06): Balance popularity ceilings/multipliers and connect regional popularity/era/fan loyalty.
    // TODO(PWR-BC-12): Finalize AI broadcaster and company decisions using the same eligibility rules.

    private static void Rating(int value)
    {
        if (value is <0 or >100) throw new ArgumentOutOfRangeException(nameof(value));
    }

    public static (BroadcastPlatform Platform, BroadcastRevenueModel RevenueModel) TypeComponents(BroadcastType type)
    {
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        int index = (int)type - 1;
        return ((BroadcastPlatform)(index / 4), (BroadcastRevenueModel)(index % 4));
    }

    public static BroadcastOwnership Ownership(BroadcasterDefinition b) =>
        b.OwnerCompanyId.HasValue ? BroadcastOwnership.Company :
        b.MediaGroupId.HasValue ? BroadcastOwnership.MediaGroup : BroadcastOwnership.Independent;

    public static bool OwnershipAllows(BroadcasterDefinition b, BroadcastingCompany c) =>
        !b.OwnerCompanyId.HasValue || b.OwnerCompanyId == c.Id || b.OwnerCompanyId == c.ParentCompanyId;

    public static bool MediaGroupPreference(BroadcasterDefinition b, BroadcastingCompany c) =>
        Ownership(b) == BroadcastOwnership.MediaGroup && b.MediaGroupId == c.MediaGroupId;

    // Soft closure is determined by the initial game date, not the current date.
    public static bool IsOperational(BroadcasterDefinition b, DateOnly gameStart, DateOnly date,
        bool permanentlyClosed = false)
    {
        if (date < gameStart) throw new ArgumentOutOfRangeException(nameof(date));
        if (!Enum.IsDefined(b.ClosureType)) throw new ArgumentOutOfRangeException(nameof(b));
        if (permanentlyClosed || (b.OpensOn.HasValue && date < b.OpensOn.Value)) return false;
        if (!b.ClosesOn.HasValue) return true;
        return b.ClosureType == BroadcastClosureType.SoftClose
            ? gameStart < b.ClosesOn.Value : date < b.ClosesOn.Value;
    }

    // Region IDs, base membership and production levels are resolved by existing systems.
    // Owner exceptions are explicit policy inputs rather than an invented universal exemption.
    // For a renewal/terms change supply capacity counts excluding the agreement being replaced.
    public static EligibilityResult EvaluateEligibility(BroadcasterDefinition b, BroadcastingCompany c,
        bool operational, bool baseMatches, IReadOnlySet<int>? allowedRegions,
        IReadOnlySet<int> otherContractedCompanyIds, int occupiedOtherSlots,
        bool ownerMinimumRequirementsExempt, bool ownerCapacityExempt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(occupiedOtherSlots);
        var r = b.Requirements;
        Rating(r.MinimumPopularity);
        if (r.MinimumRegions is <0 or >72 || r.MaximumCompanies <0 || r.MaximumBroadcastSlots <0)
            throw new ArgumentOutOfRangeException(nameof(b));
        foreach (var value in b.RegionalCoverage.Values) ValidateCoverage(value);
        var owner = b.OwnerCompanyId.HasValue && OwnershipAllows(b,c);
        var exempt = owner && ownerMinimumRequirementsExempt;
        var capacityExempt = owner && ownerCapacityExempt;
        var qualifying = b.RegionalCoverage.Count(pair => pair.Value > 0 &&
            (r.OnlyWithinId is null || (allowedRegions is not null && allowedRegions.Contains(pair.Key))) &&
            c.RegionalPopularity.TryGetValue(pair.Key, out var pop) && pop >= r.MinimumPopularity);
        return new(OwnershipAllows(b,c), operational,
            exempt || c.Size >= r.MinimumCompanySize,
            exempt || r.CompanyBaseId is null || baseMatches,
            exempt || qualifying >= r.MinimumRegions,
            exempt || c.ProductionValues >= r.MinimumProductionValues,
            exempt || c.BroadcastQuality >= r.MinimumBroadcastQuality,
            exempt || c.Music >= r.MinimumMusic,
            capacityExempt || r.MaximumCompanies == 0 || otherContractedCompanyIds.Contains(c.Id) ||
                otherContractedCompanyIds.Count < r.MaximumCompanies,
            capacityExempt || r.MaximumBroadcastSlots == 0 || occupiedOtherSlots < r.MaximumBroadcastSlots,
            qualifying);
    }

    public static bool AllowsAction(bool eligible, bool activeAgreement, BroadcastAction action) => action switch
    {
        BroadcastAction.Continue or BroadcastAction.WeakerTimeSlot or BroadcastAction.RequestCancellation => activeAgreement,
        BroadcastAction.NewAgreement => eligible,
        BroadcastAction.Renew or BroadcastAction.ImproveTerms => eligible && activeAgreement,
        _ => false
    };

    public static bool RequiresContentWarning(BroadcastRisk contentRisk, BroadcastRisk broadcasterLimit)
    {
        if (!Enum.IsDefined(contentRisk) || !Enum.IsDefined(broadcasterLimit))
            throw new ArgumentOutOfRangeException(nameof(contentRisk));
        return contentRisk > broadcasterLimit;
    }

    public static ContentWarningResult RespondToContentWarning(bool exceedsLimit, ContentWarningResponse response)
    {
        if (!Enum.IsDefined(response)) throw new ArgumentOutOfRangeException(nameof(response));
        if (!exceedsLimit) return new(false,true,false,false,false);
        return response switch
        {
            ContentWarningResponse.Modify => new(true,false,true,false,false),
            ContentWarningResponse.Remove => new(true,false,false,true,false),
            _ => new(true,true,false,false,true)
        };
    }

    private static void ValidateCoverage(int code)
    {
        if(code is <0 or >8)throw new ArgumentOutOfRangeException(nameof(code),"Coverage uses None through Enormous, codes 0–8.");
    }

    // Independent broadcaster natural growth/decline is supplied as a categorical step change.
    // Owned broadcasters use OwnedBroadcasterRules for paid area-wide changes instead.
    public static int ApplyCoverageChange(int current, int approvedChange)
    {
        ValidateCoverage(current);
        return (int)Math.Clamp((long)current + approvedChange, 0L, 8L);
    }

    // Coverage levels are categories, not percentages. Audience reach is a separate computed
    // quantity; translate categories using the approved audience policy before applying overlap.
    public static decimal CombinedRegionalReach(IEnumerable<int> coverage,
        Func<CoverageLevel,decimal> reachEvaluator,Func<IReadOnlyList<decimal>,decimal> overlapEvaluator)
    {
        var codes=coverage.ToArray();
        foreach(var code in codes)ValidateCoverage(code);
        var values=codes.Where(code=>code>0).Select(code=>reachEvaluator((CoverageLevel)code)).ToArray();
        if(values.Any(v=>v<0m||v>100m))throw new InvalidOperationException("Invalid audience reach percentage.");
        if(values.Length==0)return 0m;
        if(values.Length==1)return values[0];
        var result=overlapEvaluator(Array.AsReadOnly(values));
        if(result<values.Max()||result>Math.Min(100m,values.Sum()))
            throw new InvalidOperationException("Combined audience reach outside possible bounds.");
        return result;
    }

    public static IReadOnlyDictionary<int,decimal> CombinedReach(IEnumerable<int> regionIds,
        IEnumerable<BroadcasterDefinition> activeBroadcasters,Func<CoverageLevel,decimal> reachEvaluator,
        Func<IReadOnlyList<decimal>,decimal> overlapEvaluator)
    {
        var sources=activeBroadcasters.GroupBy(b=>b.Id).Select(g=>g.First()).ToArray();
        var result=regionIds.Distinct().ToDictionary(id=>id,
            id=>CombinedRegionalReach(sources.Select(b=>b.RegionalCoverage.GetValueOrDefault(id)),reachEvaluator,overlapEvaluator));
        return new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(result);
    }

    // Provisional tables from the approved design, not automatic gains.
    public static decimal BaseGrowthCeiling(CompanySize size) => size switch
    {
        CompanySize.Local => .45m, CompanySize.Territorial => .40m, CompanySize.Regional => .35m,
        CompanySize.National => .30m, CompanySize.Continental => .25m, CompanySize.International => .20m,
        CompanySize.Global => .15m, _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public static decimal PopularityMultiplier(BroadcasterSize size) => size switch
    {
        BroadcasterSize.Tiny => 1.25m, BroadcasterSize.VerySmall => 1.50m, BroadcasterSize.Small => 2m,
        BroadcasterSize.Medium => 3m, BroadcasterSize.Big => 4m, BroadcasterSize.VeryBig => 6m,
        BroadcasterSize.Huge => 8m, BroadcasterSize.Enormous => 10m,
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public static decimal StrongestRegionalMultiplier(int regionId, IEnumerable<BroadcasterDefinition> carryingShow)
    {
        // Zero means no broadcast exposure; the live event/spillover channels are separate.
        return carryingShow.Where(b => b.RegionalCoverage.GetValueOrDefault(regionId) > 0)
            .Select(b => PopularityMultiplier(b.Size)).DefaultIfEmpty(0m).Max();
    }

    public static bool CompeteForScheduledAudience(BroadcastTimeSlot first, BroadcastTimeSlot second,
        bool timesOverlap, bool regionsOverlap) => timesOverlap && regionsOverlap &&
        first != BroadcastTimeSlot.OnDemand && second != BroadcastTimeSlot.OnDemand;

    // Actual audience calculation is supplied by the approved policy, not derived from coverage alone.
    public static BroadcastAudience EvaluateAudience(BroadcastType type, Func<BroadcastAudience> evaluator)
    {
        var audience = evaluator();
        var revenue = TypeComponents(type).RevenueModel;
        if (audience.Viewers < 0 || audience.PayPerViewPurchases is <0 ||
            (revenue != BroadcastRevenueModel.PayPerView && audience.PayPerViewPurchases.HasValue))
            throw new InvalidOperationException("Invalid audience result for broadcaster type.");
        return audience;
    }
}
