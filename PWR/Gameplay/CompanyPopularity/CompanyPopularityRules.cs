using PWR.Gameplay.Popularity;
using PWR.Booking;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Events;

namespace PWR.Gameplay.CompanyPopularity;

// 031: approved five Intent codes; show types are separate domain values.
public enum EventClassification : byte { Regular=1,Special=2,Major=3,Flagship=4,Throwaway=5 }
public enum PopularityShowType { RegularEvent,SpecialEvent,MajorEvent,FlagshipEvent,ATelevision,BTelevision,Touring,Throwaway,House }
public enum PopularityBroadcastStatus { Live,Taped }
public sealed record RegionalCompanyPopularity(int RegionUID,int Popularity,decimal Balance);
public sealed record CompanyPopularityState(int CompanyUID,IReadOnlyList<RegionalCompanyPopularity> Regions);
public sealed record TelevisionTaping(DateOnly RecordingDate,IReadOnlyList<DateOnly> BroadcastDates);
public sealed record RegionalBroadcastExposure(int BroadcasterUID,int RegionUID,CoverageLevel Coverage,
    bool RightsAuthorized,DateOnly BroadcastDate,decimal ViewershipEffectiveness,TelevisionTaping? Taping=null,int? EpisodePosition=null);
public sealed record RegionalPopularityAdjustment(int RegionUID,int PreviousPopularity,decimal Direct,decimal Broadcast,
    int SpilloverFloor,int NewPopularity,decimal PreviousBalance,decimal NewBalance);
public sealed record PopularityRecapRow(int RegionUID,string Area,string Region,int PreviousPopularity,int CurrentPopularity)
{
    public string DisplayText=>PreviousPopularity==CurrentPopularity?CurrentPopularity.ToString(
        System.Globalization.CultureInfo.InvariantCulture):$"{PreviousPopularity} > {CurrentPopularity}";
}
public sealed record PopularityRecap(IReadOnlyList<PopularityRecapRow> Regions,int PositiveRegions,int NegativeRegions,string Explanation);
public sealed record CompanyPopularityPostShowResult(int ScheduleUID,bool Applied,CompanyPopularityState State,
    IReadOnlyList<RegionalPopularityAdjustment> Adjustments,PopularityRecap? Recap,CompanySizeChange? SizeChange);

public static class CompanyPopularityRules
{
    // TODO(PWR-CP-01): Reconcile original region IDs/fields and proposed Save-only decimal balances.
    // TODO(PWR-CP-02): Bind approved 031 Event Intent and pre-show Importance; rating precision and delayed events remain pending.
    // TODO(PWR-CP-03): Finalize viewership/buyrate effectiveness, authorized regional rights and equal-coverage selection.
    // TODO(PWR-CP-04): Finalize Television taping where first episode is not Live; actual session/date mapping.
    // TODO(PWR-CP-05): 024 approves shared StandardSpillover map; floor rounding/propagation/remainder policy still pending.
    // TODO(PWR-CP-06): Connect actual Post Show episode processing, recap and atomic persistence with Company Size.
    // TODO(PWR-CP-07): Integrate external gameplay adjustments and AI expansion without automatic decay.

    private static void ValidateGeography(IReadOnlyDictionary<int,string> geography)
    {
        if(geography.Count!=72||geography.Keys.Any(id=>id<=0)||
            !CompanySizeCalculator.RegionKeys.ToHashSet(StringComparer.Ordinal).SetEquals(geography.Values))
            throw new ArgumentException("Use the complete original 72-region catalogue with authoritative region IDs.");
    }
    private static bool Valid(RegionalCompanyPopularity r)=>r.RegionUID>0&&r.Popularity is >=0 and <=100&&
        r.Balance is >-1m and <1m&&!(r.Popularity==0&&r.Balance<0m)&&!(r.Popularity==100&&r.Balance>0m);
    public static CompanyPopularityState PreserveSaved(CompanyPopularityState state,IReadOnlyDictionary<int,string> geography)
    {
        ValidateGeography(geography);
        if(state.CompanyUID<=0||state.Regions.Count!=72||state.Regions.Any(r=>!Valid(r))||
            !geography.Keys.ToHashSet().SetEquals(state.Regions.Select(r=>r.RegionUID)))
            throw new ArgumentException("Invalid or incomplete saved regional popularity.");
        return state with {Regions=Array.AsReadOnly(state.Regions.ToArray())};
    }
    public static CompanyPopularityState Initialize(int companyUID,IReadOnlyDictionary<int,int> starting,
        IReadOnlyDictionary<int,string> geography)=>PreserveSaved(new(companyUID,
            starting.Select(p=>new RegionalCompanyPopularity(p.Key,p.Value,0m)).ToArray()),geography);

    // Shared signed balance. Truncate toward zero, not round/floor, and discard outward
    // remainder at either cap. A large external adjustment cannot stockpile growth or loss.
    public static RegionalCompanyPopularity Accumulate(RegionalCompanyPopularity region,decimal adjustment)
    {
        if(!Valid(region))throw new ArgumentException("Invalid regional popularity.");
        // Bound input before addition to avoid decimal overflow; anything beyond these bounds
        // necessarily reaches the corresponding cap regardless of the existing fraction.
        decimal balance=region.Balance+Math.Clamp(adjustment,-101m,101m);
        decimal whole=decimal.Truncate(balance);
        int popularity=(int)Math.Clamp(region.Popularity+whole,0m,100m);
        decimal remainder=balance-whole;
        if(popularity==100&&remainder>0m||popularity==0&&remainder<0m)remainder=0m;
        return region with {Popularity=popularity,Balance=remainder};
    }
    public static decimal BaseModifier(CompanySize size)=>BroadcasterRules.BaseGrowthCeiling(size);
    public static PopularityShowType EventType(EventClassification classification)=>classification switch
    {
        EventClassification.Regular=>PopularityShowType.RegularEvent,EventClassification.Special=>PopularityShowType.SpecialEvent,
        EventClassification.Major=>PopularityShowType.MajorEvent,EventClassification.Flagship=>PopularityShowType.FlagshipEvent,
        EventClassification.Throwaway=>PopularityShowType.Throwaway,
        _=>throw new ArgumentOutOfRangeException(nameof(classification))
    };
    public static decimal ShowMultiplier(PopularityShowType type)=>type switch
    {
        PopularityShowType.RegularEvent=>1m,PopularityShowType.SpecialEvent=>1.25m,
        PopularityShowType.MajorEvent=>1.50m,PopularityShowType.FlagshipEvent=>2m,
        PopularityShowType.ATelevision=>.50m,PopularityShowType.BTelevision or PopularityShowType.Touring=>.25m,
        PopularityShowType.Throwaway or PopularityShowType.House=>0m,
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    // Whole-number rating input: the Show Ratings system must supply its approved final rating.
    public static decimal PerformanceMultiplier(int difference)
    {
        if(difference is <0 or >100)throw new ArgumentOutOfRangeException(nameof(difference));
        return difference switch {<=5=>0m,<=10=>.25m,<=20=>.50m,<=30=>.75m,_=>1m};
    }
    public static decimal PerformanceAdjustedBase(CompanySize size,PopularityShowType type,int finalRating,int regionalPopularity,decimal? eventImportance=null)
    {
        if(finalRating is <0 or >100||regionalPopularity is <0 or >100)throw new ArgumentOutOfRangeException(nameof(finalRating));
        int difference=finalRating-regionalPopularity;
        decimal ordinary=BaseModifier(size)*ShowMultiplier(type)*PerformanceMultiplier(Math.Abs(difference))*Math.Sign(difference);
        if(eventImportance.HasValue)
        {
            if(type is not (PopularityShowType.RegularEvent or PopularityShowType.SpecialEvent or PopularityShowType.MajorEvent or PopularityShowType.FlagshipEvent or PopularityShowType.Throwaway))
                throw new ArgumentException("Event Importance applies only to Event Intent.");
            return EventImportanceRules.PositiveGrowth(ordinary,eventImportance.Value);
        }
        return ordinary;
    }
    public static PopularityBroadcastStatus BroadcastStatus(DateOnly recorded,DateOnly broadcast)
    {
        if(broadcast<recorded)throw new ArgumentException("Broadcast cannot precede recording.");
        return recorded==broadcast?PopularityBroadcastStatus.Live:PopularityBroadcastStatus.Taped;
    }
    public static void ValidateTaping(TelevisionTaping session)
    {
        if(session.BroadcastDates.Count is <1 or >4||session.BroadcastDates.Any(d=>d<session.RecordingDate)||
            session.BroadcastDates[0]==session.RecordingDate&&session.BroadcastDates.Skip(1).Any(d=>d==session.RecordingDate))
            throw new ArgumentException("A television taping has one to four episodes; later episodes after a live first episode must be taped.");
    }
    public static decimal ExposureMultiplier(DateOnly recordingDate,PopularityShowType type,RegionalBroadcastExposure exposure,
        Func<RegionalBroadcastExposure,decimal> unresolvedDelayedPolicy)
    {
        var status=BroadcastStatus(recordingDate,exposure.BroadcastDate);
        bool television=type is PopularityShowType.ATelevision or PopularityShowType.BTelevision;
        if(exposure.Taping is {} session)
        {
            ValidateTaping(session);
            if(!television||session.RecordingDate!=recordingDate||exposure.EpisodePosition is not int position||
                position<1||position>session.BroadcastDates.Count||session.BroadcastDates[position-1]!=exposure.BroadcastDate)
                throw new ArgumentException("Invalid television taping episode.");
            if(status==PopularityBroadcastStatus.Live)return 1m;
            if(session.BroadcastDates[0]==recordingDate)
                return position switch {2=>.90m,3=>.80m,4=>.70m,_=>throw new InvalidOperationException("Invalid taped episode position.")};
        }
        else
        {
            if(exposure.EpisodePosition.HasValue)throw new ArgumentException("Episode position requires a taping session.");
            if(status==PopularityBroadcastStatus.Live)return 1m;
        }
        // First episode not live, or a delayed show without the approved live-first session:
        // no default exposure invented. Supply approved Television/Events policy.
        decimal factor=unresolvedDelayedPolicy(exposure);
        if(factor is <0m or >1m)throw new InvalidOperationException("Invalid delayed exposure multiplier.");
        return factor;
    }
    private static RegionalBroadcastExposure? Strongest(IEnumerable<RegionalBroadcastExposure> eligible,
        Func<IReadOnlyList<RegionalBroadcastExposure>,RegionalBroadcastExposure> chooseTied)
    {
        var rows=eligible.ToArray();
        if(rows.Length==0)return null;
        int maximum=rows.Max(r=>(int)r.Coverage);
        var ties=rows.Where(r=>(int)r.Coverage==maximum).ToArray();
        if(ties.Length==1)return ties[0];
        var chosen=chooseTied(Array.AsReadOnly(ties));
        if(!ties.Contains(chosen))throw new InvalidOperationException("Select one of the highest eligible regional coverage sources.");
        return chosen;
    }

    // Provisional minimum recognition behavior, not additive spillover. Actual floors must be
    // supplied from the approved 024 StandardSpillover map and explicit rounding, not size adjacency.
    public static RegionalCompanyPopularity ApplySpilloverFloor(RegionalCompanyPopularity region,int floor)
    {
        if(!Valid(region)||floor is <0 or >100)throw new ArgumentException("Invalid spillover floor.");
        if(floor<=region.Popularity)return region;
        // Retain the independent signed fractional balance, except outward growth at 100.
        return region with {Popularity=floor,Balance=floor==100?Math.Min(0m,region.Balance):region.Balance};
    }
    // Additional events use this shared signed accumulation, with no daily fluctuation or inactivity decay.
    public static CompanyPopularityState ApplyExternal(CompanyPopularityState state,IReadOnlyDictionary<int,string> geography,
        IReadOnlyDictionary<int,decimal> adjustments)
    {
        state=PreserveSaved(state,geography);
        if(adjustments.Keys.Any(id=>!geography.ContainsKey(id)))throw new ArgumentException("Unknown adjustment region.");
        return state with {Regions=Array.AsReadOnly(state.Regions.Select(r=>Accumulate(r,adjustments.GetValueOrDefault(r.RegionUID))).ToArray())};
    }

    // One completed occurrence, including a single episode of a taping. Use pre-show operational
    // size and pre-adjustment whole popularity for every region. The caller supplies actual
    // authorized distribution, audience effectiveness and durable processed occurrence IDs.
    // Persist result, recap, size change and checkpoint in the same transaction; never run again at airing.
    public static CompanyPopularityPostShowResult CompleteShow(ScheduledShow show,CompanyPopularityState state,
        CompanySizeState size,string homeRegion,IReadOnlyDictionary<int,string> geography,PopularityShowType type,int finalRating,
        IEnumerable<RegionalBroadcastExposure> broadcasts,IReadOnlySet<int> processedScheduleUIDs,
        Func<IReadOnlyList<RegionalBroadcastExposure>,RegionalBroadcastExposure> chooseTied,
        Func<RegionalBroadcastExposure,decimal> unresolvedDelayedPolicy,
        Func<IReadOnlyList<RegionalCompanyPopularity>,IReadOnlyDictionary<int,int>> spilloverFloors,
        Func<CompanySize,CompanySize,CompanySize> declinePolicy,string companyName,bool playerControlled,bool newsEnabled,bool emailEnabled,EventPopularityContext? eventContext=null)
    {
        state=PreserveSaved(state,geography);
        CompanySizeRules.PreserveSaved(size);
        if(show.Status!=ScheduledShowStatus.Completed||show.ScheduleUID<=0||show.CompanyUID!=state.CompanyUID||
            size.CompanyUID!=state.CompanyUID||!geography.ContainsKey(show.Region)||
            !CompanySizeCalculator.HasHomeRegion(homeRegion)||finalRating is <0 or >100||!Enum.IsDefined(type))
            throw new InvalidOperationException("Use authoritative completed show and company data.");
        if(processedScheduleUIDs.Contains(show.ScheduleUID))
            return new(show.ScheduleUID,false,state,Array.Empty<RegionalPopularityAdjustment>(),null,null);
        if(eventContext is not null)
        {
            var night=eventContext.Night;
            if(night.Show.ScheduleUID!=show.ScheduleUID||night.Show.CompanyUID!=show.CompanyUID||night.Show.ShowDate!=show.ShowDate||
                EventType(night.Intent)!=type)
                throw new InvalidOperationException("Use the Event edition's single actual occurrence and Intent.");
            _=EventImportanceRules.Benefits(eventContext.PreShowImportance);
        }
        var sources=broadcasts.ToArray();
        if(sources.Any(b=>b.BroadcasterUID<=0||!geography.ContainsKey(b.RegionUID)||!Enum.IsDefined(b.Coverage))||
            sources.Select(b=>(b.BroadcasterUID,b.RegionUID)).Distinct().Count()!=sources.Length)
            throw new ArgumentException("Invalid or duplicate regional broadcast sources.");
        var directAndBroadcast=new Dictionary<int,(decimal Direct,decimal Broadcast)>();
        var intermediate=state.Regions.Select(region=>
        {
            decimal a=PerformanceAdjustedBase(size.CurrentSize,type,finalRating,region.Popularity,eventContext?.PreShowImportance);
            decimal direct=region.RegionUID==show.Region?a:0m;
            decimal broadcast=0m;
            if(a!=0m)
            {
                var selected=Strongest(sources.Where(b=>b.RegionUID==region.RegionUID&&b.RightsAuthorized&&b.Coverage!=CoverageLevel.None),chooseTied);
                if(selected is not null)
                {
                    if(selected.ViewershipEffectiveness is <0m or >1m)throw new InvalidOperationException("Viewership effectiveness must be an approved reduction from full exposure.");
                    broadcast=a*BroadcasterRules.PopularityMultiplier(selected.Coverage)*
                        ExposureMultiplier(show.ShowDate,type,selected,unresolvedDelayedPolicy)*selected.ViewershipEffectiveness;
                }
            }
            directAndBroadcast.Add(region.RegionUID,(direct,broadcast));
            return Accumulate(region,direct+broadcast);
        }).ToArray();
        var floors=spilloverFloors(Array.AsReadOnly(intermediate));
        if(floors.Keys.Any(id=>!geography.ContainsKey(id))||floors.Values.Any(f=>f<0||f>100))
            throw new InvalidOperationException("Invalid supplied spillover floors.");
        var updated=intermediate.Select(r=>ApplySpilloverFloor(r,floors.GetValueOrDefault(r.RegionUID))).ToArray();
        var before=state.Regions.ToDictionary(r=>r.RegionUID);
        var adjustments=updated.Select(r=>
        {
            var old=before[r.RegionUID];var parts=directAndBroadcast[r.RegionUID];
            return new RegionalPopularityAdjustment(r.RegionUID,old.Popularity,parts.Direct,parts.Broadcast,
                floors.GetValueOrDefault(r.RegionUID),r.Popularity,old.Balance,r.Balance);
        }).ToArray();
        var recap=CreateRecap(adjustments,geography);
        // Only whole-number values feed the existing operational size calculator after the show.
        var sizeRatings=updated.ToDictionary(r=>geography[r.RegionUID],r=>r.Popularity,StringComparer.Ordinal);
        var sizeChange=CompanySizeRules.Evaluate(size,homeRegion,sizeRatings,show.ShowDate,companyName,
            playerControlled,newsEnabled,emailEnabled,declinePolicy);
        return new(show.ScheduleUID,true,state with {Regions=Array.AsReadOnly(updated)},Array.AsReadOnly(adjustments),recap,sizeChange);
    }
    // Production adapter: approved shared geography, existing Company exposure and accumulator unchanged.
    // Fractional floor conversion remains supplied until WP-05 is resolved.
    public static CompanyPopularityPostShowResult CompleteShowWithStandardSpillover(ScheduledShow show,CompanyPopularityState state,
        CompanySizeState size,string homeRegion,IReadOnlyDictionary<int,string> geography,PopularityShowType type,int finalRating,
        IEnumerable<RegionalBroadcastExposure> broadcasts,IReadOnlySet<int> processedScheduleUIDs,
        Func<IReadOnlyList<RegionalBroadcastExposure>,RegionalBroadcastExposure> chooseTied,
        Func<RegionalBroadcastExposure,decimal> unresolvedDelayedPolicy,Func<decimal,int> roundFractionalFloor,
        Func<CompanySize,CompanySize,CompanySize> declinePolicy,string companyName,bool playerControlled,bool newsEnabled,bool emailEnabled,EventPopularityContext? eventContext=null)=>
        CompleteShow(show,state,size,homeRegion,geography,type,finalRating,broadcasts,processedScheduleUIDs,chooseTied,
            unresolvedDelayedPolicy,regions=>StandardSpillover.CompanyFloors(regions,geography,roundFractionalFloor),
            declinePolicy,companyName,playerControlled,newsEnabled,emailEnabled,eventContext);

    // UI-facing projection deliberately omits every fractional balance and calculation multiplier.
    public static PopularityRecap CreateRecap(IEnumerable<RegionalPopularityAdjustment> adjustments,IReadOnlyDictionary<int,string> geography)
    {
        ValidateGeography(geography);
        var rows=adjustments.ToDictionary(r=>r.RegionUID);
        if(rows.Count!=72||!geography.Keys.ToHashSet().SetEquals(rows.Keys)||
            rows.Values.Any(r=>r.PreviousPopularity is <0 or >100||r.NewPopularity is <0 or >100))
            throw new ArgumentException("Recap requires all 72 regions.");
        var idByKey=geography.ToDictionary(p=>p.Value,p=>p.Key,StringComparer.Ordinal);
        var view=CompanySizeCalculator.RegionKeys.Select(key=>
        {
            var r=rows[idByKey[key]];int slash=key.IndexOf('/');
            string area=key[..slash] switch {"America"=>"United States","Asia"=>"Continental Asia",var other=>other};
            return new PopularityRecapRow(r.RegionUID,area,key[(slash+1)..],r.PreviousPopularity,r.NewPopularity);
        }).ToArray();
        // Compare effective movement, including retained fractions but excluding clipped gains.
        decimal Change(RegionalPopularityAdjustment r)=>r.NewPopularity-r.PreviousPopularity+r.NewBalance-r.PreviousBalance;
        int positive=rows.Values.Count(r=>Change(r)>0m),negative=rows.Values.Count(r=>Change(r)<0m);
        string explanation=positive==0&&negative==0?"The company's programming maintained its regional Popularity.":
            positive>0&&negative>0?$"The company's Popularity was positively affected in {positive} regions and negatively affected in {negative} regions.":
            positive>0?$"The company's programming positively affected its Popularity in {positive} regions.":
            $"The company's programming negatively affected its Popularity in {negative} regions.";
        return new(Array.AsReadOnly(view),positive,negative,explanation);
    }
}
