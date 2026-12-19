using PWR.Gameplay.Ratings;

namespace PWR.Booking;

public enum EventSupplementaryType : byte { CountdownShow=0,EventPostShow=1 }
public enum SupplementaryShowKind { Event,TVSpecial,WeeklyTelevision,HouseShow }
public enum PreShowSection { SelectVenueOrLocation,ChooseBroadcasters,PreShowIncidents,CountdownShow,PreShowPodcast,
    BookingTeamMeeting,LockerRoomIncidents,AddressLockerRoom }
public enum PostShowSection { AddressLockerRoom,InjuryReview,FinancialReport,PopularityRecap,EventPostShow,PostShowPodcast,MediaScrum }
public enum SupplementaryNoticeCategory { MatchDiscussion,WorkerReaction,StorylineReaction,PresenterPerformance,LockerRoomAndCrowd,FanLoyalty,OverallPerformance }
public sealed record EventProgrammeSettings(bool HasCountdownShow,bool HasPostShow);
public readonly record struct SupplementaryCompletionKey(int ScheduleUID,EventSupplementaryType Type);
public sealed record SupplementaryPresenter(int WorkerUID,string Name,bool Eligible,bool Available,
    decimal Microphone,decimal Charisma,decimal StarQuality,decimal Acting,decimal RegionalPopularity,decimal Momentum,decimal AppearancePayment);
public sealed record SupplementaryStoryline(int UID,decimal Heat);
public sealed record SupplementaryMatch(int MatchUID,int ScheduleUID,bool Prebooked,bool Completed,
    string PublicDescription,IReadOnlyList<int> PublicWorkerUIDs,IReadOnlyList<decimal> ParticipantRegionalPopularity,
    decimal? CompletedSegmentRating,IReadOnlyList<SupplementaryStoryline> ActiveStorylines);
public sealed record SupplementaryBooking(int ScheduleUID,EventSupplementaryType Type,int Minutes,int PrimaryHostUID,
    IReadOnlyList<int> PanelistUIDs,IReadOnlyList<int> MatchUIDs);
public sealed record SupplementaryPresenterRating(int WorkerUID,decimal Performance,decimal Crowd,decimal PopularityGain,decimal AppearancePayment);
public sealed record SupplementaryDiscussion(int MatchUID,decimal BaseRating,decimal Rating,decimal MatchHype,IReadOnlyDictionary<int,decimal> StorylineChanges);
public sealed record MatchHype(int ScheduleUID,int CompanyUID,int AdvanceMatchUID,decimal Fraction);
public sealed record SupplementaryNotification(SupplementaryNoticeCategory Category,string Message,IReadOnlyList<int> WorkerUIDs);
public sealed record SupplementaryConsequences(SupplementaryCompletionKey Key,int CompanyUID,int RegionUID,
    IReadOnlyDictionary<int,decimal> StorylineChanges,IReadOnlyList<MatchHype> MatchHype,
    IReadOnlyDictionary<int,decimal> PresenterPopularity,IReadOnlyDictionary<int,decimal> WorkerMorale,
    decimal StartingCrowdHeatChange,decimal FanLoyaltyChange,decimal AppearanceExpenses);
public sealed record EventSupplementaryResult(SupplementaryBooking Booking,decimal PanelPerformance,decimal PanelCrowd,
    IReadOnlyList<SupplementaryPresenterRating> Presenters,IReadOnlyList<SupplementaryDiscussion> Discussions,
    decimal CoveragePenalty,decimal ProgrammeRating,SupplementaryConsequences Consequences,IReadOnlyList<SupplementaryNotification> Notifications);
public sealed record SupplementaryPolicies(Func<SupplementaryPresenter,bool,decimal,decimal> PresenterPerformance,
    Func<int,decimal,IReadOnlyList<decimal>,decimal> RepeatedStorylineChange,
    Func<SupplementaryPresenterRating,bool> PresenterReaction,Func<int,decimal,bool> WorkerReaction);

public static class EventSupplementaryProgrammeRules
{
    // TODO(PWR-ES-01): Reconcile minimum operational persistence; replace proposed old history and Hype fields.
    // TODO(PWR-ES-02): Actual presenter suitability, payments, expenses, shared panel policy and performance modifiers.
    // TODO(PWR-ES-03): Authoritative match/heat facts, mystery-safe output, repeated storylines, regional exposure and fractional loyalty.
    // TODO(PWR-ES-04): Map prebooked match identity to actual imported match; commit Hype once in Crowd Rating.
    // TODO(PWR-ES-05): Integrate event stages, signed effects, notifications and atomic completion; no Inspire implementation.
    // TODO(PWR-SR-06): Finalize fractional programme thresholds and meaningful feedback, AI selection and duration/payment UI.

    public static bool Eligible(SupplementaryShowKind kind)=>kind is SupplementaryShowKind.Event or SupplementaryShowKind.TVSpecial;
    public static ScheduledShow Snapshot(ScheduledShow show,EventProgrammeSettings settings,SupplementaryShowKind kind)
    {
        if(show.Status!=ScheduledShowStatus.Scheduled)throw new InvalidOperationException("Use a scheduled occurrence.");
        return show with {HasCountdownShow=Eligible(kind)&&settings.HasCountdownShow,HasPostShow=Eligible(kind)&&settings.HasPostShow};
    }
    public static IReadOnlyList<PreShowSection> PreShowSections(ScheduledShow show,bool eligiblePodcast)=>
        Array.AsReadOnly(Enum.GetValues<PreShowSection>().Where(s=>s switch
        {PreShowSection.CountdownShow=>show.HasCountdownShow,PreShowSection.PreShowPodcast=>eligiblePodcast,_=>true}).ToArray());
    public static IReadOnlyList<PostShowSection> PostShowSections(ScheduledShow show,bool eligiblePodcast,bool eligibleMediaScrum)=>
        Array.AsReadOnly(Enum.GetValues<PostShowSection>().Where(s=>s switch
        {PostShowSection.EventPostShow=>show.HasPostShow,PostShowSection.PostShowPodcast=>eligiblePodcast,
            PostShowSection.MediaScrum=>eligibleMediaScrum,_=>true}).ToArray());
    public static bool Available(ScheduledShow show,SupplementaryShowKind kind,EventSupplementaryType type)=>
        Eligible(kind)&&(type switch
        {
            EventSupplementaryType.CountdownShow=>show.HasCountdownShow&&show.Status==ScheduledShowStatus.Scheduled,
            EventSupplementaryType.EventPostShow=>show.HasPostShow&&show.Status==ScheduledShowStatus.Completed,_=>false
        });
    public static int RecommendedMatches(int minutes)=>minutes switch
    {15=>1,30=>2,45=>3,60=>4,90=>6,120=>8,_=>throw new ArgumentOutOfRangeException(nameof(minutes))};
    public static bool MatchEligible(ScheduledShow show,EventSupplementaryType type,SupplementaryMatch match)=>
        match.MatchUID>0&&match.ScheduleUID==show.ScheduleUID&&(type switch
        {EventSupplementaryType.CountdownShow=>match.Prebooked,EventSupplementaryType.EventPostShow=>match.Completed,_=>false});
    public static decimal CoveragePenalty(int minutes,int selected)
    {
        if(selected<0)throw new ArgumentOutOfRangeException(nameof(selected));
        decimal coverage=100m*selected/RecommendedMatches(minutes);
        return coverage switch {<=20m=>.40m,<=40m=>.30m,<=60m=>.20m,<=80m=>.10m,_=>0m};
    }
    public static decimal PresenterPerformance(SupplementaryPresenter p,bool host)
    {
        decimal S(decimal v)=>MatchWorkerRules.Score(v);
        return host?.40m*S(p.Microphone)+.30m*S(p.Charisma)+.20m*S(p.StarQuality)+.10m*S(p.Acting):
            .30m*S(p.Microphone)+.25m*S(p.Charisma)+.40m*S(p.StarQuality)+.05m*S(p.Acting);
    }
    public static decimal PresenterCrowd(SupplementaryPresenter p)=>MatchWorkerRules.Clamp(
        (.70m*MatchWorkerRules.Score(p.RegionalPopularity)+.30m*MatchWorkerRules.Score(p.StarQuality))*
        (1m+MatchRatingRules.MomentumModifier(p.Momentum)));
    public static decimal PanelPerformance(IReadOnlyList<SupplementaryPresenterRating> presenters,int host)
    {
        if(presenters.Count is <2 or >4||presenters.Select(p=>p.WorkerUID).Distinct().Count()!=presenters.Count||
            presenters.Count(p=>p.WorkerUID==host)!=1)throw new ArgumentException("A presenting team requires one host and one to three panelists.");
        return .50m*MatchWorkerRules.Score(presenters.Single(p=>p.WorkerUID==host).Performance)+
            .50m*presenters.Where(p=>p.WorkerUID!=host).Average(p=>MatchWorkerRules.Score(p.Performance));
    }
    public static decimal BaseDiscussion(EventSupplementaryType type,SupplementaryMatch match)
    {
        decimal basis=type switch
        {
            EventSupplementaryType.CountdownShow when match.ParticipantRegionalPopularity.Count>0=>
                match.ParticipantRegionalPopularity.Average(MatchWorkerRules.Score),
            EventSupplementaryType.EventPostShow when match.CompletedSegmentRating.HasValue=>MatchWorkerRules.Score(match.CompletedSegmentRating.Value),
            _=>throw new InvalidOperationException("Missing required match discussion data.")
        };
        if(match.ActiveStorylines.Any(s=>s.UID<=0)||match.ActiveStorylines.Select(s=>s.UID).Distinct().Count()!=match.ActiveStorylines.Count)
            throw new ArgumentException("Invalid active storyline snapshot.");
        return match.ActiveStorylines.Count==0?basis:.60m*basis+.40m*match.ActiveStorylines.Average(s=>MatchWorkerRules.Score(s.Heat));
    }
    public static decimal DiscussionRating(decimal performance,decimal crowd,decimal basis)=>
        .40m*MatchWorkerRules.Score(performance)+.30m*MatchWorkerRules.Score(crowd)+.30m*MatchWorkerRules.Score(basis);
    public static decimal StorylineChange(decimal rating,decimal heat)
    {
        decimal difference=MatchWorkerRules.Score(rating)-MatchWorkerRules.Score(heat);
        decimal change=Math.Sign(difference)*Math.Min(10m,2m*Math.Ceiling(Math.Abs(difference)/10m));
        return MatchWorkerRules.Clamp(heat+change)-heat;
    }
    private static int Band(decimal rating)=>Math.Max(0,(int)Math.Ceiling(MatchWorkerRules.Score(rating)/10m)-1);
    public static decimal Hype(decimal rating)=>(Band(rating)-5)*.02m;
    public static decimal StartingHeatChange(decimal rating)=>(Band(rating)-5)*5m;
    public static decimal MoraleChange(decimal rating)=>Band(rating)-5;
    public static decimal PresenterPopularity(decimal performance)=>Math.Max(0,Band(performance)-5)*.05m;
    public static decimal FanLoyaltyChange(decimal rating)=>(Band(rating)-5)*.10m;
    public static decimal ApplyStartingHeat(decimal standard,bool crowdManagement,SupplementaryConsequences effects,ScheduledShow show)
    {
        if(effects.Key.ScheduleUID!=show.ScheduleUID||effects.CompanyUID!=show.CompanyUID||
            effects.Key.Type!=EventSupplementaryType.CountdownShow||show.Status!=ScheduledShowStatus.Scheduled)
            throw new InvalidOperationException("Countdown consequences belong only to the associated pending event.");
        return crowdManagement?MatchWorkerRules.Clamp(MatchWorkerRules.Score(standard)+effects.StartingCrowdHeatChange):50m;
    }
    // The actual imported match's originating AdvanceSegment UID must be resolved by the booking service.
    // Never read a different occurrence, consumed match or completed/cancelled event.
    public static decimal MatchCrowdHype(ScheduledShow show,int advanceMatchUID,IEnumerable<MatchHype> effects,
        IReadOnlySet<int> consumedAdvanceMatchUIDs)
    {
        if(show.Status!=ScheduledShowStatus.Scheduled||!show.HasCountdownShow||advanceMatchUID<=0||
            consumedAdvanceMatchUIDs.Contains(advanceMatchUID))return 0m;
        var effect=effects.SingleOrDefault(x=>x.ScheduleUID==show.ScheduleUID&&x.CompanyUID==show.CompanyUID&&x.AdvanceMatchUID==advanceMatchUID);
        if(effect is null)return 0m;
        if(effect.Fraction is <-.10m or >.08m)throw new InvalidOperationException("Invalid Countdown Hype.");
        return effect.Fraction;
    }

    // Inputs are authoritative snapshots, not player-editable reasons or free-text private match details.
    // PublicDescription/PublicWorkerUIDs must contain only information allowed for the programme audience.
    // No actual world mutation; commit effects, payments and completion key together before showing notifications.
    public static EventSupplementaryResult Process(ScheduledShow show,SupplementaryShowKind kind,DateOnly date,
        SupplementaryBooking booking,IReadOnlyDictionary<int,SupplementaryPresenter> presenters,
        IReadOnlyList<SupplementaryMatch> availableMatches,IReadOnlySet<int> eligibleBookedWorkers,
        ShowRatingResult? completedShow,IReadOnlySet<SupplementaryCompletionKey> processed,SupplementaryPolicies policies)
    {
        var key=new SupplementaryCompletionKey(show.ScheduleUID,booking.Type);
        bool countdown=booking.Type==EventSupplementaryType.CountdownShow;
        if(show.ScheduleUID<=0||show.CompanyUID<=0||show.Region<=0||booking.ScheduleUID!=show.ScheduleUID||
            date!=show.ShowDate||!Available(show,kind,booking.Type)||processed.Contains(key)||
            !countdown&&(completedShow is null||completedShow.ScheduleUID!=show.ScheduleUID||completedShow.CompanyUID!=show.CompanyUID)||
            countdown&&completedShow is not null)
            throw new InvalidOperationException("Programme unavailable or already processed.");
        _=RecommendedMatches(booking.Minutes);
        var ids=new[]{booking.PrimaryHostUID}.Concat(booking.PanelistUIDs).ToArray();
        if(ids.Length is <2 or >4||ids.Distinct().Count()!=ids.Length||ids.Any(id=>id<=0||!presenters.TryGetValue(id,out var p)||
            p.WorkerUID!=id||!p.Eligible||!p.Available||p.AppearancePayment<0m||string.IsNullOrWhiteSpace(p.Name)))
            throw new InvalidOperationException("Select two to four eligible presenters, including one primary host.");
        var matches=availableMatches.Where(m=>MatchEligible(show,booking.Type,m)).ToDictionary(m=>m.MatchUID);
        if(booking.MatchUIDs.Count==0||booking.MatchUIDs.Distinct().Count()!=booking.MatchUIDs.Count||
            booking.MatchUIDs.Any(id=>!matches.ContainsKey(id)))
            throw new InvalidOperationException("Select at least one eligible match from this occurrence.");
        if(eligibleBookedWorkers.Any(id=>id<=0))throw new ArgumentException("Invalid booked worker.");
        var ratings=ids.Select(id=>
        {
            var p=presenters[id];bool host=id==booking.PrimaryHostUID;
            decimal performance=MatchWorkerRules.Score(policies.PresenterPerformance(p,host,PresenterPerformance(p,host)));
            return new SupplementaryPresenterRating(id,performance,PresenterCrowd(p),PresenterPopularity(performance),p.AppearancePayment);
        }).ToArray();
        decimal performanceRating=PanelPerformance(ratings,booking.PrimaryHostUID);
        decimal crowdRating=AngleRatingRules.PrincipalWeighted(ratings.Select(p=>p.Crowd).ToArray(),false);
        var discussions=booking.MatchUIDs.Select(id=>
        {
            var match=matches[id];decimal basis=BaseDiscussion(booking.Type,match),rating=DiscussionRating(performanceRating,crowdRating,basis);
            return new SupplementaryDiscussion(id,basis,rating,countdown?Hype(rating):0m,
                match.ActiveStorylines.ToDictionary(s=>s.UID,s=>StorylineChange(rating,s.Heat)));
        }).ToArray();
        decimal coverage=CoveragePenalty(booking.Minutes,discussions.Length);
        decimal overall=MatchWorkerRules.Clamp(discussions.Average(d=>d.Rating)*(1m-coverage));
        var snapshots=booking.MatchUIDs.SelectMany(id=>matches[id].ActiveStorylines).GroupBy(s=>s.UID).ToDictionary(g=>g.Key,g=>
        {
            if(g.Select(s=>s.Heat).Distinct().Count()!=1)throw new InvalidOperationException("Use a consistent pre-programme Heat snapshot.");
            return g.First().Heat;
        });
        var changes=discussions.SelectMany(d=>d.StorylineChanges).GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>
        {
            decimal before=snapshots[g.Key];var values=g.Select(x=>x.Value).ToArray();
            decimal delta=values.Length==1?values[0]:policies.RepeatedStorylineChange(g.Key,before,Array.AsReadOnly(values));
            return MatchWorkerRules.Clamp(before+delta)-before;
        });
        decimal morale=countdown?MoraleChange(overall):0m,heat=countdown?StartingHeatChange(overall):0m,loyalty=countdown?0m:FanLoyaltyChange(overall);
        var effects=new SupplementaryConsequences(key,show.CompanyUID,show.Region,changes,
            countdown?Array.AsReadOnly(discussions.Select(d=>new MatchHype(show.ScheduleUID,show.CompanyUID,d.MatchUID,d.MatchHype)).ToArray()):Array.Empty<MatchHype>(),
            ratings.ToDictionary(p=>p.WorkerUID,p=>p.PopularityGain),countdown?eligibleBookedWorkers.ToDictionary(id=>id,_=>morale):new Dictionary<int,decimal>(),
            heat,loyalty,ratings.Sum(p=>p.AppearancePayment));
        var notices=new List<SupplementaryNotification>();
        string title=countdown?"Countdown Show":"Event Post Show";
        void Notice(SupplementaryNoticeCategory category,string message,IReadOnlyList<int> workers)=>notices.Add(new(category,message,workers));
        foreach(var d in discussions)
        {
            var match=matches[d.MatchUID];
            string description=string.IsNullOrWhiteSpace(match.PublicDescription)?"a selected match":match.PublicDescription;
            string reaction=countdown?(d.MatchHype>0m?" generated additional excitement.":d.MatchHype<0m?" left the audience underwhelmed.":" maintained the existing anticipation."):
                " reflected on the completed match.";
            Notice(SupplementaryNoticeCategory.MatchDiscussion,"The panel's discussion of "+description+reaction,match.PublicWorkerUIDs);
        }
        if(countdown)
        {
            foreach(var p in effects.WorkerMorale.Where(p=>p.Value!=0m&&policies.WorkerReaction(p.Key,p.Value)))
                Notice(SupplementaryNoticeCategory.WorkerReaction,p.Value>0m?"The worker appears motivated by the Countdown Show.":"The worker appears discouraged by the Countdown Show.",new[]{p.Key});
        }
        else
            foreach(var story in changes.Where(x=>x.Value!=0m))
                Notice(SupplementaryNoticeCategory.StorylineReaction,story.Value>0m?"Discussion reinforced an associated storyline.":"Discussion weakened an associated storyline.",Array.Empty<int>());
        foreach(var p in ratings.Where(p=>p.PopularityGain>0m&&policies.PresenterReaction(p)))
            Notice(SupplementaryNoticeCategory.PresenterPerformance,presenters[p.WorkerUID].Name+" received a positive audience response.",new[]{p.WorkerUID});
        if(countdown&&(morale!=0m||heat!=0m))
            Notice(SupplementaryNoticeCategory.LockerRoomAndCrowd,morale>0m?"The programme created excitement and a positive locker room atmosphere.":"The programme left the audience and locker room underwhelmed.",Array.Empty<int>());
        if(!countdown&&loyalty!=0m)
            Notice(SupplementaryNoticeCategory.FanLoyalty,loyalty>0m?"The programme strengthened fan loyalty.":"The programme weakened fan loyalty.",Array.Empty<int>());
        Notice(SupplementaryNoticeCategory.OverallPerformance,"The "+title+" received an overall "+MatchRatingRules.Description(MatchRatingRules.Display(overall)).ToLowerInvariant()+" response.",ids);
        return new(booking,performanceRating,crowdRating,Array.AsReadOnly(ratings),Array.AsReadOnly(discussions),coverage,overall,effects,notices.AsReadOnly());
    }
}
