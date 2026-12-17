using PWR.Validation;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Alliances;

namespace PWR.Gameplay.Broadcasting;

public enum CoverageLevel : byte { None=0,Tiny,VerySmall,Small,Medium,Big,VeryBig,Huge,Enormous }
public enum PpvPrice { Budget,Affordable,Low,Standard,Premium,High,Expensive,Luxury }
public enum SubscriptionPrice { Budget,Affordable,Standard,Premium,Expensive,Luxury }
public enum OperatingExpenseTier { Lowest,Low,Moderate,Highest }
public sealed record SubscriptionPricing(SubscriptionPrice Current,SubscriptionPrice? Pending=null,DateOnly? EffectiveOn=null);
public sealed record OwnedBroadcaster(BroadcasterDefinition Definition,DateOnly EstablishedOn,DateOnly? ClosedOn,
    SubscriptionPricing? Pricing,DateOnly? LastMonthlyProcessing);
public sealed record CoverageInvestment(AllianceArea Area,CoverageLevel Previous,CoverageLevel New,decimal Cost,DateOnly Date);
public sealed record OwnedBroadcasterInvestment(OwnedBroadcaster Broadcaster,decimal FundsAfter,IReadOnlyList<CoverageInvestment> Changes);
public sealed record OwnedBroadcasterClosure(OwnedBroadcaster Broadcaster,IReadOnlyList<BroadcastTermination> Terminations,decimal Refund);
public sealed record RegionalSubscribers(int Region,long Active);
public sealed record SubscriberMovement(int Region,long Previous,long New,long Lost,long Active);
public sealed record SubscriptionMonth(OwnedBroadcaster Broadcaster,IReadOnlyList<SubscriberMovement> Regions,
    long Active,long New,long Lost,decimal Price,decimal Revenue,bool Applied);
public sealed record BroadcasterFinance(decimal SubscriptionRevenue,decimal AdvertisingRevenue,decimal PayPerViewRevenue,
    decimal OperatingExpenses,decimal ProgrammingExpenses,decimal LibraryExpenses)
{
    public decimal NetProfit=>SubscriptionRevenue+AdvertisingRevenue+PayPerViewRevenue-
        OperatingExpenses-ProgrammingExpenses-LibraryExpenses;
}
public sealed record PpvEventPrice(int BroadcasterUID,int ScheduleUID,PpvPrice Category,decimal Price);

public static class OwnedBroadcasterRules
{
    // TODO(PWR-OB-01): Verify categorical storage, all 72 region IDs, company-size to broadcaster-size mapping.
    // TODO(PWR-OB-02): Review initial cumulative coverage cost and historical Economy pricing.
    // TODO(PWR-OB-03): Finalize type-change compatibility, pending price handling and programming/catalogue rights.
    // TODO(PWR-OB-04): Finalize regional subscriber gains/losses, billing timing and break-even balancing.
    // TODO(PWR-OB-05): Finalize advertising/PPV revenue, operating costs and monthly finance reconciliation.
    // TODO(PWR-OB-06): Finalize AI investments, expansion and closure decisions, save persistence.
    public static bool Supported(BroadcastType type)=>type is BroadcastType.InternetPayPerView or
        BroadcastType.InternetCommercial or BroadcastType.InternetPublic or BroadcastType.InternetSubscription;
    public static bool HasProgramming(BroadcastType type)=>type is BroadcastType.InternetCommercial or BroadcastType.InternetSubscription;
    public static bool CanEstablish(CompanySize size)=>ChildCompanyRules.MeetsParentSize(size);
    public static bool Operational(OwnedBroadcaster b,DateOnly date)=>date>=b.EstablishedOn&&b.ClosedOn is null;

    public static int RegionCount(AllianceArea area)=>area switch
    {
        AllianceArea.UnitedStates=>11,AllianceArea.Canada=>7,AllianceArea.Mexico=>6,
        AllianceArea.SouthAmerica=>5,AllianceArea.BritishIsles=>6,AllianceArea.Europe=>8,
        AllianceArea.Japan=>8,AllianceArea.India=>4,AllianceArea.ContinentalAsia=>5,
        AllianceArea.Oceania=>7,AllianceArea.Africa=>5,_=>throw new ArgumentOutOfRangeException(nameof(area))
    };
    public static void ValidateGeography(IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography)
    {
        if(geography.Count!=11||Enum.GetValues<AllianceArea>().Any(a=>!geography.TryGetValue(a,out var ids)||ids.Count!=RegionCount(a))||
            geography.Values.SelectMany(x=>x).Distinct().Count()!=72)
            throw new ArgumentException("Supply the established 72-region geography, grouped into eleven areas.");
    }
    public static decimal UpgradeCost(CoverageLevel current)=>current switch
    {
        CoverageLevel.None=>250000m,CoverageLevel.Tiny=>500000m,CoverageLevel.VerySmall=>1000000m,
        CoverageLevel.Small=>2500000m,CoverageLevel.Medium=>5000000m,CoverageLevel.Big=>10000000m,
        CoverageLevel.VeryBig=>25000000m,CoverageLevel.Huge=>50000000m,
        _=>throw new ArgumentOutOfRangeException(nameof(current))
    };
    // Initial purchases use the sum of one-step upgrade prices; review at final balancing.
    public static decimal InitialCoverageCost(CoverageLevel level)
    {
        if(!Enum.IsDefined(level))throw new ArgumentOutOfRangeException(nameof(level));
        return Enumerable.Range(0,(int)level).Sum(i=>UpgradeCost((CoverageLevel)i));
    }
    public static BroadcasterSize SizeFor(CompanySize ownerSize,Func<CompanySize,BroadcasterSize> mapping)
    {
        var size=mapping(ownerSize);
        if(!Enum.IsDefined(size))throw new InvalidOperationException("Invalid company size mapping.");
        return size;
    }
    public static OwnedBroadcaster SyncSize(OwnedBroadcaster b,CompanySize size,Func<CompanySize,BroadcasterSize> mapping)=>
        b with {Definition=b.Definition with {Size=SizeFor(size,mapping)}};

    public static OwnedBroadcasterInvestment Establish(BroadcasterDefinition proposed,CompanySize ownerSize,
        DateOnly date,decimal funds,IReadOnlyDictionary<AllianceArea,CoverageLevel> selected,
        IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography,SubscriptionPrice? price,
        Func<CompanySize,BroadcasterSize> sizeMapping)
    {
        DescriptiveTextRules.Validate(proposed.Profile,nameof(proposed.Profile));
        ValidateGeography(geography);
        if(!CanEstablish(ownerSize)||!Supported(proposed.Type)||!proposed.OwnerCompanyId.HasValue||
            proposed.Id<=0||string.IsNullOrWhiteSpace(proposed.Name)||!Enum.IsDefined(proposed.Style)||
            selected.Any(p=>!geography.ContainsKey(p.Key)||!Enum.IsDefined(p.Value))||
            !selected.Values.Any(v=>v!=CoverageLevel.None)||
            (proposed.Type==BroadcastType.InternetSubscription)!=price.HasValue||
            price.HasValue&&!Enum.IsDefined(price.Value))
            throw new InvalidOperationException("Invalid new owned broadcaster.");
        var changes=selected.Where(p=>p.Value!=CoverageLevel.None)
            .Select(p=>new CoverageInvestment(p.Key,CoverageLevel.None,p.Value,InitialCoverageCost(p.Value),date)).ToArray();
        var cost=changes.Sum(c=>c.Cost);
        if(funds<cost)throw new InvalidOperationException("Insufficient investment funds.");
        var regional=geography.SelectMany(p=>p.Value.Select(id=>(id,level:(int)selected.GetValueOrDefault(p.Key))))
            .ToDictionary(p=>p.id,p=>p.level);
        var definition=proposed with {Size=SizeFor(ownerSize,sizeMapping),OpensOn=date,ClosesOn=null,
            ClosureType=BroadcastClosureType.HardClose,RegionalCoverage=new System.Collections.ObjectModel.ReadOnlyDictionary<int,int>(regional)};
        return new(new(definition,date,null,price.HasValue?new SubscriptionPricing(price.Value):null,null),
            funds-cost,Array.AsReadOnly(changes));
    }
    public static CoverageLevel AreaCoverage(OwnedBroadcaster b,IReadOnlyList<int> regionIDs)
    {
        var levels=regionIDs.Select(id=>b.Definition.RegionalCoverage.GetValueOrDefault(id)).Distinct().ToArray();
        if(levels.Length!=1||levels[0] is <0 or >8)throw new InvalidOperationException("Owned area coverage must be uniform and categorical.");
        return (CoverageLevel)levels[0];
    }
    public static OwnedBroadcasterInvestment ChangeCoverage(OwnedBroadcaster b,AllianceArea area,CoverageLevel target,
        DateOnly date,decimal funds,IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography)
    {
        ValidateGeography(geography);
        if(!Operational(b,date)||!Enum.IsDefined(target))throw new InvalidOperationException("Invalid coverage change.");
        var previous=AreaCoverage(b,geography[area]);
        if((int)target>(int)previous+1)throw new InvalidOperationException("Upgrade one level at a time.");
        if(previous==target)return new(b,funds,Array.Empty<CoverageInvestment>());
        var cost=target>previous?UpgradeCost(previous):0m;
        if(funds<cost)throw new InvalidOperationException("Insufficient investment funds.");
        var regional=new Dictionary<int,int>(b.Definition.RegionalCoverage);
        foreach(var id in geography[area])regional[id]=(int)target;
        return new(b with {Definition=b.Definition with {RegionalCoverage=new System.Collections.ObjectModel.ReadOnlyDictionary<int,int>(regional)}},
            funds-cost,Array.AsReadOnly(new[]{new CoverageInvestment(area,previous,target,cost,date)}));
    }
    public static OwnedBroadcaster ChangeType(OwnedBroadcaster b,BroadcastType target,DateOnly date,
        SubscriptionPrice? initialPrice,bool existingAgreementsCompatible)
    {
        if(!Operational(b,date)||!Supported(target)||!existingAgreementsCompatible)
            throw new InvalidOperationException("Review existing agreements before changing type.");
        if(target==b.Definition.Type)return b;
        if(target==BroadcastType.InternetSubscription&&(!initialPrice.HasValue||!Enum.IsDefined(initialPrice.Value)))
            throw new InvalidOperationException("Subscription price required.");
        return b with {Definition=b.Definition with {Type=target},
            Pricing=target==BroadcastType.InternetSubscription?new SubscriptionPricing(initialPrice!.Value):null};
    }
    public static decimal EventPrice(PpvPrice p)=>p switch
    {
        PpvPrice.Budget=>4.99m,PpvPrice.Affordable=>9.99m,PpvPrice.Low=>14.99m,PpvPrice.Standard=>19.99m,
        PpvPrice.Premium=>29.99m,PpvPrice.High=>39.99m,PpvPrice.Expensive=>49.99m,PpvPrice.Luxury=>59.99m,
        _=>throw new ArgumentOutOfRangeException(nameof(p))
    };
    public static PpvEventPrice SelectEventPrice(OwnedBroadcaster b,int scheduleUID,PpvPrice category,DateOnly date)
    {
        if(!Operational(b,date)||b.Definition.Type!=BroadcastType.InternetPayPerView||scheduleUID<=0)
            throw new InvalidOperationException("Only a PPV service can charge a separate event purchase price.");
        return new(b.Definition.Id,scheduleUID,category,EventPrice(category));
    }
    public static decimal MonthlyPrice(SubscriptionPrice p)=>p switch
    {
        SubscriptionPrice.Budget=>4.99m,SubscriptionPrice.Affordable=>7.99m,SubscriptionPrice.Standard=>9.99m,
        SubscriptionPrice.Premium=>14.99m,SubscriptionPrice.Expensive=>19.99m,SubscriptionPrice.Luxury=>24.99m,
        _=>throw new ArgumentOutOfRangeException(nameof(p))
    };
    public static DateOnly MonthStart(DateOnly date)=>new(date.Year,date.Month,1);
    public static OwnedBroadcaster SchedulePrice(OwnedBroadcaster b,SubscriptionPrice price,DateOnly date)
    {
        if(!Operational(b,date)||b.Definition.Type!=BroadcastType.InternetSubscription||b.Pricing is null||!Enum.IsDefined(price))
            throw new InvalidOperationException("Only an active subscription service has monthly pricing.");
        return b with {Pricing=b.Pricing with {Pending=price,EffectiveOn=MonthStart(date).AddMonths(1)}};
    }
    public static int BreakEvenReference(CoverageLevel level)=>level switch
    {
        CoverageLevel.Tiny=>30,CoverageLevel.VerySmall=>40,CoverageLevel.Small=>50,CoverageLevel.Medium=>60,
        CoverageLevel.Big=>65,CoverageLevel.VeryBig=>70,CoverageLevel.Huge=>75,CoverageLevel.Enormous=>80,
        _=>throw new ArgumentOutOfRangeException(nameof(level))
    };
    public static OperatingExpenseTier ExpenseTier(BroadcastType type)=>type switch
    {
        BroadcastType.InternetPublic=>OperatingExpenseTier.Lowest,BroadcastType.InternetCommercial=>OperatingExpenseTier.Low,
        BroadcastType.InternetPayPerView=>OperatingExpenseTier.Moderate,BroadcastType.InternetSubscription=>OperatingExpenseTier.Highest,
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    // One regional calculation per billing period. Gains/losses supplied by approved policy;
    // regions withdrawn from coverage lose their remaining subscribers. No separate PPV fees.
    public static SubscriptionMonth BillSubscription(OwnedBroadcaster b,DateOnly date,IEnumerable<RegionalSubscribers> previous,
        Func<int,CoverageLevel,long,decimal,(long New,long Lost)> evaluator)
    {
        if(date.Day!=1||!Operational(b,date)||b.Definition.Type!=BroadcastType.InternetSubscription||b.Pricing is null)
            throw new InvalidOperationException("Not an active subscription billing cycle.");
        var old=previous.ToDictionary(p=>p.Region,p=>p.Active);
        if(old.Values.Any(v=>v<0))throw new ArgumentException("Invalid subscriber count.");
        if(b.LastMonthlyProcessing.HasValue&&date<=b.LastMonthlyProcessing.Value)
            return new(b,Array.Empty<SubscriberMovement>(),old.Values.Sum(),0,0,MonthlyPrice(b.Pricing.Current),0m,false);
        if(b.LastMonthlyProcessing.HasValue&&date!=MonthStart(b.LastMonthlyProcessing.Value).AddMonths(1))
            throw new InvalidOperationException("Process billing months in sequence.");
        var pricing=b.Pricing;
        if(pricing.Pending.HasValue&&pricing.EffectiveOn<=date)pricing=new(pricing.Pending.Value);
        decimal price=MonthlyPrice(pricing.Current);
        var rows=b.Definition.RegionalCoverage.Keys.Union(old.Keys).Select(region=>
        {
            long prior=old.GetValueOrDefault(region);
            int raw=b.Definition.RegionalCoverage.GetValueOrDefault(region);
            if(raw is <0 or >8)throw new InvalidOperationException("Invalid coverage code.");
            var movement=raw==0?(New:0L,Lost:prior):evaluator(region,(CoverageLevel)raw,prior,price);
            if(movement.New<0||movement.Lost<0||movement.Lost>prior)throw new InvalidOperationException("Invalid subscriber movement.");
            return new SubscriberMovement(region,prior,movement.New,movement.Lost,checked(prior+movement.New-movement.Lost));
        }).ToArray();
        long active=rows.Sum(r=>r.Active);
        return new(b with {Pricing=pricing,LastMonthlyProcessing=date},Array.AsReadOnly(rows),active,
            rows.Sum(r=>r.New),rows.Sum(r=>r.Lost),price,active*price,true);
    }
    public static BroadcasterFinance Finance(BroadcastType type,decimal subscription,decimal advertising,decimal ppv,
        decimal operating,decimal production,decimal library)
    {
        if(!Supported(type)||new[]{subscription,advertising,ppv,operating,production,library}.Any(v=>v<0m)||
            type!=BroadcastType.InternetSubscription&&subscription!=0m||
            type!=BroadcastType.InternetCommercial&&advertising!=0m||
            type!=BroadcastType.InternetPayPerView&&ppv!=0m||
            !HasProgramming(type)&&(production!=0m||library!=0m))
            throw new InvalidOperationException("Revenue/expense category incompatible with service.");
        return new(subscription,advertising,ppv,operating,production,library);
    }
    public static OwnedBroadcasterClosure Close(OwnedBroadcaster b,DateOnly date,IEnumerable<BroadcastingAgreement> agreements)
    {
        if(!Operational(b,date))throw new InvalidOperationException("Broadcaster already closed or not established.");
        var terminated=BroadcastComplianceRules.CloseBroadcaster(b.Definition.Id,date,agreements);
        return new(b with {ClosedOn=date,Definition=b.Definition with {ClosesOn=date,ClosureType=BroadcastClosureType.HardClose}},terminated,0m);
    }
}
