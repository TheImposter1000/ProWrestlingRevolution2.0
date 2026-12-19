using PWR.Gameplay.Preferences;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.CompanyPopularity;

namespace PWR.Gameplay.Ratings;

public enum ShowCardSection { PreShow,MainCard,PostShow }
public enum ShowSegmentKind { Match,Angle }
public enum ShowRatioCategory { Event,Television }
public enum ProductAimRequirement { Storytelling,Comedy,Brawl,HighImpact,Technical }
public enum AnnouncementChangeReason { Voluntary,DisciplinarySuspension,Departure,UnavoidableAbsence,InjuryOrIllness,AuthorizedAbsence }
public sealed record CompletedShowSegment(int UID,int ScheduleUID,ShowCardSection Section,int Order,ShowSegmentKind Kind,
    decimal Minutes,decimal SegmentRating,MatchAim? Aim,AimOutcome? AimOutcome,IReadOnlySet<int> ActiveStorylineUIDs);
public sealed record ProductShowWeights(decimal Matches,decimal Angles);
public sealed record ShowProductionLevels(int Values,int LiveExperience,int Broadcast,int Music);
public sealed record ProductionCompany(int CompanyUID,CompanySize Size,int RegionUID,int CountryUID,int ContinentUID,
    bool Active,ShowProductionLevels Levels);
public sealed record AnnouncementFulfillment(int AnnouncementUID,int ScheduleUID,bool PubliclyAnnounced,bool Delivered,
    IReadOnlySet<int> AdvertisedWorkers,IReadOnlySet<int> ActualWorkers,int? AdvertisedMatchTypeUID,int? ActualMatchTypeUID,
    IReadOnlySet<int> AdvertisedChampionships,IReadOnlySet<int> ActualChampionships,AnnouncementChangeReason Reason);
public sealed record ShowRatingInput(ScheduledShow Show,CompanySizeState Size,IReadOnlyList<CompletedShowSegment> Segments,
    IReadOnlyDictionary<MatchProductFeature,int> Product,ShowRatioCategory RatioCategory,decimal EventMatchRatio,decimal TVMatchRatio,
    bool IsBroadcast,int CommentatorCount,ProductionCompany Production,IReadOnlyList<ProductionCompany> Companies,
    bool PrebookingConsequences,IReadOnlyList<AnnouncementFulfillment> Announcements,IReadOnlyDictionary<int,decimal> AdvertisedRegionalPopularity);
public sealed record ShowRatingResult(int ScheduleUID,int CompanyUID,int MainEventUID,IReadOnlyList<int> QualifyingMatchUIDs,
    decimal MatchRating,decimal? AverageAngleRating,decimal? AdjustedAngleRating,ProductShowWeights Weights,decimal BaseRating,
    decimal ActualMatchRatio,IReadOnlyList<ProductAimRequirement> MissingAims,int MissingStorylines,
    IReadOnlyList<RatingModifier> Modifiers,decimal FinalRating,int DisplayRating,IReadOnlyList<string> Feedback)
{
    public ShowRatingView NormalResults()=>new(DisplayRating,Feedback);
}
public sealed record ShowRatingView(int FinalShowRating,IReadOnlyList<string> Feedback);

public static class OverallShowRatingRules
{
    // TODO(PWR-SR-01): Confirm fractional bands, final midpoint rounding, noninteger Product averages and ratio mapping.
    // TODO(PWR-SR-02): Reconcile actual production level ranks and authoritative location/size mapping.
    // TODO(PWR-SR-03): Snapshot advertised information and authoritative reasons; do not infer excuses from player inputs.
    // TODO(PWR-SR-04): Integrate actual completed segments, active storyline at execution and once-only result/history/popularity transaction.
    // TODO(PWR-SR-05): Reconcile earlier Creative Energy final-show penalty with the specified Part C modifier order.
    public static bool CanRun(IEnumerable<(ShowCardSection Section,ShowSegmentKind Kind,bool Valid)> card)=>
        card.Any(s=>s.Section==ShowCardSection.MainCard&&s.Kind==ShowSegmentKind.Match&&s.Valid);
    public static ProductShowWeights ProductWeights(IReadOnlyDictionary<MatchProductFeature,int> product)
    {
        var weights=MatchRatingRules.Product(product);
        return new(weights.Wrestling,weights.Crowd);
    }
    public static CompletedShowSegment FromMatch(ScheduledShow show,ShowCardSection section,int order,decimal minutes,
        MatchRatingResult result,IReadOnlySet<int> activeStories)=>
        new(result.MatchUID,show.ScheduleUID,section,order,ShowSegmentKind.Match,minutes,result.SegmentRating,
            result.Aim.Aim,result.Aim.Outcome,activeStories);
    public static CompletedShowSegment FromAngle(ScheduledShow show,ShowCardSection section,int order,AngleRatingResult result,
        IReadOnlySet<int> activeStories)
    {
        if(result.CompanyUID!=show.CompanyUID)throw new ArgumentException("Angle belongs to another company.");
        return new(result.AngleUID,show.ScheduleUID,section,order,ShowSegmentKind.Angle,result.Minutes,result.FinalRating,null,null,activeStories);
    }
    public static IReadOnlyList<CompletedShowSegment> QualifyingMatches(IReadOnlyList<CompletedShowSegment> segments)
    {
        var main=segments.Where(s=>s.Kind==ShowSegmentKind.Match&&s.Section==ShowCardSection.MainCard)
            .OrderByDescending(s=>s.Order).FirstOrDefault()??throw new InvalidOperationException("At least one valid main card match is required.");
        return Array.AsReadOnly(new[]{main}.Concat(segments.Where(s=>s.Kind==ShowSegmentKind.Match&&s.UID!=main.UID)
            .OrderByDescending(s=>s.SegmentRating).ThenBy(s=>s.Section).ThenBy(s=>s.Order).Take(2)).ToArray());
    }
    public static decimal AngleBonus(decimal average)=>MatchWorkerRules.Score(average) switch
    {<=60m=>0m,<=70m=>.025m,<=80m=>.05m,<=90m=>.075m,_=>.10m};
    public static decimal MatchRatioPenalty(decimal actual,decimal expected)
    {
        decimal gap=Math.Abs(MatchWorkerRules.Score(actual)-MatchWorkerRules.Score(expected));
        return gap switch {<=10m=>0m,<=20m=>.025m,<=30m=>.05m,<=40m=>.075m,<=50m=>.10m,_=>.15m};
    }
    public static IReadOnlyList<ProductAimRequirement> Requirements(IReadOnlyDictionary<MatchProductFeature,int> product)=>
        Array.AsReadOnly(product.Where(p=>p.Value==5).Select(p=>p.Key switch
        {
            MatchProductFeature.Traditional or MatchProductFeature.Mainstream=>(ProductAimRequirement?)ProductAimRequirement.Storytelling,
            MatchProductFeature.Comedy=>ProductAimRequirement.Comedy,
            MatchProductFeature.Cult or MatchProductFeature.Hardcore=>ProductAimRequirement.Brawl,
            MatchProductFeature.Modern or MatchProductFeature.LuchaLibre or MatchProductFeature.Daredevil=>ProductAimRequirement.HighImpact,
            MatchProductFeature.Pure=>ProductAimRequirement.Technical,_=>null
        }).Where(x=>x.HasValue).Select(x=>x!.Value).Distinct().ToArray());
    public static bool Satisfies(ProductAimRequirement requirement,MatchAim aim)=>requirement switch
    {
        ProductAimRequirement.Storytelling=>aim==MatchAim.Storytelling,ProductAimRequirement.Comedy=>aim==MatchAim.Comedy,
        ProductAimRequirement.Brawl=>aim is MatchAim.WildBrawl or MatchAim.CarCrash or MatchAim.Mayhem,
        ProductAimRequirement.HighImpact=>aim is MatchAim.HighSpots or MatchAim.CarCrash or MatchAim.StealShow,
        ProductAimRequirement.Technical=>aim==MatchAim.TechnicalMasterclass,_=>false
    };
    public static int StorylinesRequired(CompanySize size,IReadOnlyDictionary<MatchProductFeature,int> product)
    {
        if(product.GetValueOrDefault(MatchProductFeature.Traditional)!=5&&product.GetValueOrDefault(MatchProductFeature.Mainstream)!=5)return 0;
        return size switch {CompanySize.Local or CompanySize.Territorial=>1,CompanySize.Regional or CompanySize.National=>2,
            CompanySize.Continental or CompanySize.International or CompanySize.Global=>3,_=>throw new ArgumentOutOfRangeException(nameof(size))};
    }
    public static decimal CommentaryPenalty(bool broadcast,int count)
    {
        if(count is <0 or >3)throw new ArgumentOutOfRangeException(nameof(count));
        return !broadcast?0m:count==0?.10m:count==1?.05m:0m;
    }
    public static bool EligibleRival(ProductionCompany own,ProductionCompany rival)
    {
        if(!rival.Active||own.CompanyUID==rival.CompanyUID)return false;
        return own.Size switch
        {
            CompanySize.Local=>rival.Size==CompanySize.Local&&own.RegionUID==rival.RegionUID,
            CompanySize.Territorial=>(rival.Size is CompanySize.Local or CompanySize.Territorial)&&own.RegionUID==rival.RegionUID,
            CompanySize.Regional=>(rival.Size is CompanySize.Territorial or CompanySize.Regional)&&own.CountryUID==rival.CountryUID,
            CompanySize.National=>(rival.Size is CompanySize.Regional or CompanySize.National)&&own.CountryUID==rival.CountryUID,
            CompanySize.Continental=>(rival.Size is CompanySize.National or CompanySize.Continental)&&own.ContinentUID==rival.ContinentUID,
            CompanySize.International or CompanySize.Global=>rival.Size is CompanySize.Continental or CompanySize.International or CompanySize.Global,
            _=>throw new ArgumentOutOfRangeException(nameof(own))
        };
    }
    public static decimal ProductionPenalty(ProductionCompany own,IEnumerable<ProductionCompany> companies,bool broadcast)
    {
        var rivals=companies.Where(r=>EligibleRival(own,r)).ToArray();
        if(rivals.Length==0)return 0m;
        decimal Gap(int current,int highest,bool major)=>highest<=current?0m:Math.Min(3,highest-current)*.02m+(major?.01m:0m);
        var p=own.Levels;
        return Math.Min(.10m,Gap(p.Values,rivals.Max(r=>r.Levels.Values),true)+
            Gap(p.LiveExperience,rivals.Max(r=>r.Levels.LiveExperience),false)+
            (broadcast?Gap(p.Broadcast,rivals.Max(r=>r.Levels.Broadcast),true):0m)+Gap(p.Music,rivals.Max(r=>r.Levels.Music),false));
    }
    public static decimal AdvertisedPenalty(decimal popularity)=>MatchWorkerRules.Score(popularity) switch
    {<=20m=>0m,<=30m=>.01m,<=40m=>.02m,<=50m=>.03m,<=60m=>.04m,<=70m=>.05m,<=80m=>.06m,<=90m=>.08m,_=>.10m};
    public static decimal PrebookingPenalty(bool enabled,int scheduleUID,IEnumerable<AnnouncementFulfillment> announcements,
        IReadOnlyDictionary<int,decimal> regionalPopularity)
    {
        if(!enabled)return 0m;
        var rows=announcements.Where(a=>a.ScheduleUID==scheduleUID&&a.PubliclyAnnounced).ToArray();
        if(rows.Select(a=>a.AnnouncementUID).Distinct().Count()!=rows.Length||rows.Any(a=>a.AnnouncementUID<=0||!Enum.IsDefined(a.Reason)))
            throw new ArgumentException("One authoritative fulfillment record per public announcement is required.");
        return Math.Min(.20m,rows.Where(a=>!a.Delivered||!a.AdvertisedWorkers.IsSubsetOf(a.ActualWorkers)||
            a.AdvertisedMatchTypeUID.HasValue&&a.AdvertisedMatchTypeUID!=a.ActualMatchTypeUID||
            !a.AdvertisedChampionships.IsSubsetOf(a.ActualChampionships)).Sum(a=>
            AdvertisedPenalty(a.AdvertisedWorkers.Select(w=>MatchWorkerRules.Score(regionalPopularity[w])).DefaultIfEmpty(0m).Average())*
            (a.Reason is AnnouncementChangeReason.UnavoidableAbsence or AnnouncementChangeReason.InjuryOrIllness?.50m:1m)));
    }

    public static ShowRatingResult Evaluate(ShowRatingInput input,IReadOnlySet<int> processedScheduleUIDs,PlayerPreferenceContext? preferences=null)
    {
        var show=input.Show;var segments=input.Segments;
        if(show.Status!=ScheduledShowStatus.Completed||show.ScheduleUID<=0||show.CompanyUID<=0||
            processedScheduleUIDs.Contains(show.ScheduleUID)||input.Size.CompanyUID!=show.CompanyUID||
            input.Production.CompanyUID!=show.CompanyUID||input.Production.Size!=input.Size.CurrentSize||
            !Enum.IsDefined(input.RatioCategory)||
            segments.Any(s=>s.ScheduleUID!=show.ScheduleUID||s.UID<=0||s.Order<0||s.Minutes<=0m||
                s.SegmentRating is <0m or >100m||!Enum.IsDefined(s.Kind)||!Enum.IsDefined(s.Section)||
                s.Kind==ShowSegmentKind.Match&&(!s.Aim.HasValue||!s.AimOutcome.HasValue)||
                s.Kind==ShowSegmentKind.Angle&&(s.Aim.HasValue||s.AimOutcome.HasValue))||
            segments.Select(s=>(s.Kind,s.UID)).Distinct().Count()!=segments.Count||
            segments.Select(s=>(s.Section,s.Order)).Distinct().Count()!=segments.Count)
            throw new InvalidOperationException("Use one authoritative completed show and its completed segments.");
        CompanySizeRules.PreserveSaved(input.Size);
        var matches=QualifyingMatches(segments);
        decimal matchRating=matches.Average(s=>s.SegmentRating);
        var angles=segments.Where(s=>s.Kind==ShowSegmentKind.Angle).ToArray();
        decimal? average=angles.Length==0?null:angles.Average(s=>s.SegmentRating);
        decimal? adjusted=average.HasValue?Math.Min(100m,average.Value*(1m+AngleBonus(average.Value))):null;
        var product=ProductWeights(input.Product);
        decimal basis=adjusted.HasValue?matchRating*product.Matches+adjusted.Value*product.Angles:matchRating;
        decimal ratio=100m*segments.Where(s=>s.Kind==ShowSegmentKind.Match).Sum(s=>s.Minutes)/segments.Sum(s=>s.Minutes);
        decimal expected=input.RatioCategory==ShowRatioCategory.Event?input.EventMatchRatio:input.TVMatchRatio;
        var missing=Requirements(input.Product).Where(r=>!segments.Any(s=>s.Kind==ShowSegmentKind.Match&&s.AimOutcome==AimOutcome.Success&&Satisfies(r,s.Aim!.Value))).ToArray();
        int missingStories=Math.Max(0,StorylinesRequired(input.Size.CurrentSize,input.Product)-segments.SelectMany(s=>s.ActiveStorylineUIDs).Distinct().Count());
        bool Enabled(PlayerPreference preference,bool legacy=true)=>PlayerPreferenceRules.Enabled(preferences,show.CompanyUID,preference,legacy);
        var modifiers=new List<RatingModifier>();var feedback=new List<string>();
        void Penalty(string name,decimal amount,string message){if(amount>0m){modifiers.Add(new(name,-amount));feedback.Add(message);}}
        if(Enabled(PlayerPreference.MatchRatioRequirements))Penalty("Match Ratio",MatchRatioPenalty(ratio,expected),"The show did not meet the Product's expected Match Ratio.");
        if(Enabled(PlayerPreference.MatchAimRequirements))foreach(var aim in missing)Penalty("Required Match Aim: "+aim,.05m,"The show did not successfully execute the required "+aim+" Match Aim.");
        if(Enabled(PlayerPreference.StorylineRequirements))Penalty("Storyline coverage",missingStories*.05m,"The show featured too few active storylines.");
        Penalty("Commentary provision",CommentaryPenalty(input.IsBroadcast,input.CommentatorCount),"The broadcast had insufficient commentary provision.");
        if(Enabled(PlayerPreference.ProductionQualityPenalties))Penalty("Production quality",ProductionPenalty(input.Production,input.Companies,input.IsBroadcast),"Production quality fell below eligible rivals.");
        Penalty("Undelivered announcements",PrebookingPenalty(Enabled(PlayerPreference.AdvanceBookingPenalties,input.PrebookingConsequences),show.ScheduleUID,input.Announcements,input.AdvertisedRegionalPopularity),
            "The show failed to deliver publicly advertised content.");
        decimal final=MatchRatingRules.FinalSegment(basis,modifiers);
        return new(show.ScheduleUID,show.CompanyUID,matches[0].UID,Array.AsReadOnly(matches.Select(m=>m.UID).ToArray()),
            matchRating,average,adjusted,product,basis,ratio,Array.AsReadOnly(missing),missingStories,modifiers.AsReadOnly(),final,
            MatchRatingRules.Display(final),feedback.AsReadOnly());
    }
    // The authoritative whole-number rating feeds the existing regional service, not a second formula.
    public static CompanyPopularityPostShowResult ProcessPopularity(ShowRatingResult result,ScheduledShow show,CompanyPopularityState state,
        CompanySizeState size,string homeRegion,IReadOnlyDictionary<int,string> geography,PopularityShowType type,
        IEnumerable<RegionalBroadcastExposure> broadcasts,IReadOnlySet<int> processedScheduleUIDs,
        Func<IReadOnlyList<RegionalBroadcastExposure>,RegionalBroadcastExposure> chooseTied,
        Func<RegionalBroadcastExposure,decimal> unresolvedDelayedPolicy,
        Func<IReadOnlyList<RegionalCompanyPopularity>,IReadOnlyDictionary<int,int>> spilloverFloors,
        Func<CompanySize,CompanySize,CompanySize> declinePolicy,string companyName,bool playerControlled,bool newsEnabled,bool emailEnabled)
    {
        if(result.ScheduleUID!=show.ScheduleUID||result.CompanyUID!=show.CompanyUID||result.DisplayRating!=MatchRatingRules.Display(result.FinalRating))
            throw new InvalidOperationException("Show result does not match the completed occurrence.");
        return CompanyPopularityRules.CompleteShow(show,state,size,homeRegion,geography,type,result.DisplayRating,broadcasts,
            processedScheduleUIDs,chooseTied,unresolvedDelayedPolicy,spilloverFloors,declinePolicy,companyName,playerControlled,newsEnabled,emailEnabled);
    }
    // 024 shared standard map; no change to 019 strongest-source exposure or final show rating.
    public static CompanyPopularityPostShowResult ProcessPopularityWithStandardSpillover(ShowRatingResult result,ScheduledShow show,CompanyPopularityState state,
        CompanySizeState size,string homeRegion,IReadOnlyDictionary<int,string> geography,PopularityShowType type,
        IEnumerable<RegionalBroadcastExposure> broadcasts,IReadOnlySet<int> processedScheduleUIDs,
        Func<IReadOnlyList<RegionalBroadcastExposure>,RegionalBroadcastExposure> chooseTied,
        Func<RegionalBroadcastExposure,decimal> unresolvedDelayedPolicy,Func<decimal,int> roundFractionalFloor,
        Func<CompanySize,CompanySize,CompanySize> declinePolicy,string companyName,bool playerControlled,bool newsEnabled,bool emailEnabled)
    {
        if(result.ScheduleUID!=show.ScheduleUID||result.CompanyUID!=show.CompanyUID||result.DisplayRating!=MatchRatingRules.Display(result.FinalRating))
            throw new InvalidOperationException("Show result does not match the completed occurrence.");
        return CompanyPopularityRules.CompleteShowWithStandardSpillover(show,state,size,homeRegion,geography,type,result.DisplayRating,broadcasts,
            processedScheduleUIDs,chooseTied,unresolvedDelayedPolicy,roundFractionalFloor,declinePolicy,companyName,playerControlled,newsEnabled,emailEnabled);
    }
}
