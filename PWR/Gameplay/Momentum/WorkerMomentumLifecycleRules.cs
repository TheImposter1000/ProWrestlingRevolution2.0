using PWR.Booking;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Storylines;

namespace PWR.Gameplay.Momentum;

public readonly record struct MomentumKey(int WorkerUID,int CompanyUID);
public sealed record WorkerMomentumState(MomentumKey Key,decimal STM,decimal LTM,int ApathyCount)
{
    public MomentumClass Classification=>WorkerMomentumRules.Classify(LTM);
}
public sealed record MomentumEmploymentHistory(MomentumKey Key,decimal FinalLTM,DateOnly Departure);
public sealed record MomentumSnapshot(int CompanyUID,IReadOnlyDictionary<int,WorkerMomentumState> Workers,bool Enabled)
{
    public WorkerMomentumState For(int worker)
    {
        if(!Workers.TryGetValue(worker,out var state)||state.Key!=new MomentumKey(worker,CompanyUID))
            throw new InvalidOperationException("Missing authoritative pre-show company Momentum.");
        return WorkerMomentumLifecycleRules.PreserveSaved(state);
    }
    public decimal Crowd(int worker)=>Enabled?MatchRatingRules.MomentumModifier(For(worker).LTM):0m;
    public decimal Popularity(int worker,decimal earned)=>Enabled?WorkerMomentumRules.ModifyPopularity(earned,For(worker).STM):earned;
}
public enum MomentumActivityKind { Match,Angle,Manager,Commentary,StorylineConclusion,GimmickDebut,Turn }
public readonly record struct MomentumOrigin(MomentumActivityKind Kind,int UID);
public sealed record MomentumActivity(MomentumOrigin Origin,decimal Earned,bool Meaningful=false,GimmickClass? NewGimmick=null);
public sealed record MomentumParticipation(int WorkerUID,WorldwidePerception Perception,bool ActiveWrestler,
    bool Available,bool ApprovedAbsence,bool ParentDevelopmentalAssignment,bool ReturnedFromAbsenceOrCallUp,
    bool EligibleParticipant,IReadOnlyList<MomentumActivity> Activities,GimmickTraits? ActiveTraits);
public sealed record MomentumShowContext(WorkerMomentumState Before,IReadOnlyList<MomentumActivity> Activities,
    decimal Earned,decimal ApathyPenalty,bool Reboot,int ApathyCount,bool EligibleParticipant,bool Available);
public sealed record MomentumResolution(decimal STM,decimal LTM);
public sealed record MomentumShowPolicies(Func<decimal,decimal> FractionalGap,
    Func<MomentumShowContext,MomentumResolution> AmbiguousSequence,
    Func<WorkerMomentumState,MomentumParticipation,int> IneligibleApathyCount,
    Func<WorkerMomentumState,MomentumParticipation,bool> ParentAppearanceAllowed,
    Func<MomentumShowContext,decimal> MixedTraitContribution);
public sealed record MomentumWorkerResult(WorkerMomentumState State,bool Applied,decimal Earned,decimal ApathyPenalty,bool Rebooted,
    IReadOnlyList<MomentumOrigin> Origins);
public sealed record MomentumShowResult(int ScheduleUID,bool Applied,IReadOnlyList<MomentumWorkerResult> Workers);
public static class WorkerMomentumLifecycleRules
{
    // TODO(PWR-WM-01): Verify legacy codes, existing relationship history and configured Random distribution.
    // TODO(PWR-WM-03): House simulation exception, show significance and chronological same-day ordering.
    // TODO(PWR-WM-04): Mixed cap/reset/trait/Apathy sequencing; explicit resolution, no speculative default.
    // TODO(PWR-WM-12): Perception/role eligibility streak policy, unbooked LTM, absence/developmental overlaps.
    // TODO(PWR-WM-13): Actual staff role ratings and neutral staff LTM eligibility.
    // TODO(PWR-WM-14): Future AI/Talent Development/Merchandise/Morale/Figurehead/Stable integration.
    // TODO(PWR-WM-15): Disabled effects gating in future consumers, display and feedback.
    // TODO(PWR-WM-16): Actual persistence, canonical identities and transaction/checkpoint integration.
    public static WorkerMomentumState PreserveSaved(WorkerMomentumState state)
    {
        if(state.Key.WorkerUID<=0||state.Key.CompanyUID<=0||state.ApathyCount<0)throw new ArgumentException("Invalid worker/company relationship.");
        _=WorkerMomentumRules.Score(state.STM);_=WorkerMomentumRules.Score(state.LTM);return state;
    }
    public static WorkerMomentumState Initialize(MomentumKey key,MomentumClass? configured=null,Func<MomentumClass>? random=null)
    {
        if(configured.HasValue&&random is not null)throw new ArgumentException("Choose configured or random initialization, not both.");
        decimal start=WorkerMomentumRules.StartingScore(configured??(random is null?MomentumClass.Neutral:random()));
        return PreserveSaved(new(key,start,start,0));
    }
    public static WorkerMomentumState ImportLegacy(MomentumKey key,int legacyCode,Func<int,MomentumClass> convert,Func<MomentumClass> random)
    {
        if(legacyCode is <0 or >8)throw new ArgumentOutOfRangeException(nameof(legacyCode));
        return Initialize(key,legacyCode==0?random():convert(legacyCode));
    }
    public static WorkerMomentumState ContinueEmployment(WorkerMomentumState state,MomentumKey key)
    {
        if(state.Key!=key)throw new ArgumentException("Continuous employment must retain the same worker/company identity.");
        return PreserveSaved(state);
    }
    public static MomentumEmploymentHistory Depart(WorkerMomentumState state,DateOnly date)=>
        new(PreserveSaved(state).Key,state.LTM,date);
    public static WorkerMomentumState Rehire(MomentumKey key,MomentumEmploymentHistory history,DateOnly date)
    {
        if(key!=history.Key)throw new ArgumentException("Use the former employer's actual history.");
        decimal score=WorkerMomentumRules.ReturningScore(history.FinalLTM,history.Departure,date);
        return PreserveSaved(new(key,score,score,0));
    }
    public static WorkerMomentumState ReturnFromAbsenceOrCallUp(WorkerMomentumState state)=>PreserveSaved(state) with {ApathyCount=0};
    public static WorkerMomentumState Reboot(WorkerMomentumState state,GimmickClass newRating)=>
        WorkerMomentumRules.Reboot(PreserveSaved(state).LTM,newRating)?state with {STM=55m,LTM=55m}:state;
    public static MomentumResolution Advance(WorkerMomentumState state,decimal earned,Func<decimal,decimal> fractionalGap)
    {
        PreserveSaved(state);
        decimal stm=Math.Clamp(state.STM+Math.Clamp(earned,-25m,25m),0m,100m);
        return new(stm,WorkerMomentumRules.AdvanceLongTerm(stm,state.LTM,fractionalGap));
    }
    private static MomentumWorkerResult Unchanged(WorkerMomentumState state)=>new(state,false,0m,0m,false,Array.Empty<MomentumOrigin>());
    // Once per completed occurrence per relationship. Input must include eligible available unbooked workers.
    // Awards from completed storylines, gimmicks, turns and segments must originate in owning services.
    public static MomentumShowResult CompleteShow(ScheduledShow show,PopularityShowType type,MomentumSnapshot snapshot,
        IReadOnlyList<MomentumParticipation> participants,IReadOnlySet<(int ScheduleUID,MomentumKey Key)> processed,
        IReadOnlySet<(MomentumKey Key,MomentumOrigin Origin)> processedOrigins,MomentumShowPolicies policies)
    {
        if(show.Status!=ScheduledShowStatus.Completed||show.ScheduleUID<=0||show.CompanyUID!=snapshot.CompanyUID||
            !Enum.IsDefined(type)||participants.Select(x=>x.WorkerUID).Distinct().Count()!=participants.Count)
            throw new ArgumentException("Use a completed occurrence and one record per worker/company.");
        if(type==PopularityShowType.House)
        {
            if(participants.Any(p=>p.Activities.Count>0))throw new InvalidOperationException("Simulated House Show outcomes pending.");
            return new(show.ScheduleUID,false,Array.Empty<MomentumWorkerResult>());
        }
        if(participants.Count==0||participants.All(p=>processed.Contains((show.ScheduleUID,new MomentumKey(p.WorkerUID,show.CompanyUID)))))
            return new(show.ScheduleUID,false,Array.Empty<MomentumWorkerResult>());
        if(participants.Any(p=>processed.Contains((show.ScheduleUID,new MomentumKey(p.WorkerUID,show.CompanyUID)))))
            throw new InvalidOperationException("Partial occurrence replay must load original results.");
        var results=new List<MomentumWorkerResult>();
        foreach(var p in participants)
        {
            var original=snapshot.For(p.WorkerUID);
            if(!Enum.IsDefined(p.Perception)||p.Activities.Any(a=>a.Origin.UID<=0||!Enum.IsDefined(a.Origin.Kind)||
                a.NewGimmick.HasValue&&(a.Origin.Kind!=MomentumActivityKind.GimmickDebut||a.NewGimmick==GimmickClass.Random)||
                a.Origin.Kind==MomentumActivityKind.GimmickDebut&&a.Earned!=0m)||
                p.Activities.Select(a=>a.Origin).Distinct().Count()!=p.Activities.Count)
                throw new ArgumentException("Invalid completed activity identity or duplicate segment.");
            if(p.Activities.Any(a=>processedOrigins.Contains((original.Key,a.Origin))))
                throw new InvalidOperationException("Activity already processed; retrieve original event.");
            if(p.ApprovedAbsence&&!p.ReturnedFromAbsenceOrCallUp)
            {
                if(p.Activities.Count>0)throw new InvalidOperationException("Resolve overlapping absence and actual participation.");
                results.Add(Unchanged(original));continue;
            }
            if(p.ParentDevelopmentalAssignment&&p.Activities.Count==0&&!p.ReturnedFromAbsenceOrCallUp)
            {results.Add(Unchanged(original));continue;}
            if(p.ParentDevelopmentalAssignment&&p.Activities.Count>0&&!policies.ParentAppearanceAllowed(original,p))
                throw new InvalidOperationException("Resolve parent appearance during developmental assignment.");
            if(!p.Available&&p.Activities.Count>0)throw new InvalidOperationException("Resolve actual activity/availability conflict.");
            if(!p.Available&&!p.ReturnedFromAbsenceOrCallUp){results.Add(Unchanged(original));continue;}
            if(p.ReturnedFromAbsenceOrCallUp&&(p.ApprovedAbsence||p.ParentDevelopmentalAssignment||!p.Available))
                throw new InvalidOperationException("Resolve overlapping return and current absence/assignment.");
            var state=p.ReturnedFromAbsenceOrCallUp?ReturnFromAbsenceOrCallUp(original):original;
            var activities=p.Activities;
            var newGimmicks=activities.Where(a=>a.NewGimmick.HasValue).ToArray();
            bool reboot=newGimmicks.Any(a=>WorkerMomentumRules.Reboot(state.LTM,a.NewGimmick!.Value));
            bool meaningful=activities.Any(a=>a.Meaningful);
            int count=state.ApathyCount;decimal penalty=0m;
            bool apathyEligible=p.ActiveWrestler&&p.Perception!=WorldwidePerception.Unknown&&!p.ParentDevelopmentalAssignment;
            if(meaningful)count=0;
            else if(apathyEligible&&WorkerMomentumRules.AdvancesApathy(type))
            {count=checked(count+1);penalty=WorkerMomentumRules.ApathyPenalty(count,p.Perception);}
            else if(!apathyEligible&&count>0&&!p.ParentDevelopmentalAssignment)
            {count=policies.IneligibleApathyCount(state,p);if(count<0)throw new InvalidOperationException("Invalid count policy.");}
            decimal earned=activities.Sum(a=>a.Earned);
            var context=new MomentumShowContext(state,activities,earned,penalty,reboot,count,p.EligibleParticipant,p.Available);
            decimal trait=p.ActiveTraits is null?0m:GimmickRules.TraitEffects(p.ActiveTraits).PositiveMomentum;
            if(trait!=0m)
            {
                earned=activities.Any(a=>a.Earned<0m)&&activities.Any(a=>a.Earned>0m)?policies.MixedTraitContribution(context):
                    WorkerMomentumRules.PositiveTrait(earned,p.ActiveTraits);
                context=context with {Earned=earned};
            }
            // Ordinary uncomplicated shows use the approved net cap and single LTM movement.
            // Apathy cap interaction, unbooked/exempt catch-up, multiple resets and trait+reset ordering remain explicit.
            bool ambiguous=newGimmicks.Length>1||penalty!=0m&&earned!=0m||!p.EligibleParticipant||reboot&&trait!=0m;
            MomentumResolution next;
            if(ambiguous)
            {
                next=policies.AmbiguousSequence(context);
                _=WorkerMomentumRules.Score(next.STM);_=WorkerMomentumRules.Score(next.LTM);
                decimal initial=reboot?55m:state.STM;
                if(Math.Abs(next.STM-initial)>25m+Math.Abs(penalty))throw new InvalidOperationException("Resolved sequence exceeds show cap and separate Apathy amount.");
            }
            else
            {
                var basis=reboot?state with {STM=55m,LTM=55m}:state;
                next=Advance(basis,earned+penalty,policies.FractionalGap);
            }
            results.Add(new(PreserveSaved(state with {STM=next.STM,LTM=next.LTM,ApathyCount=count}),true,earned,penalty,reboot,
                Array.AsReadOnly(activities.Select(a=>a.Origin).ToArray())));
        }
        return new(show.ScheduleUID,true,results.AsReadOnly());
    }
    // Outside-show conclusion/departure cap and catch-up policy explicitly supplied; no automatic second ordinary show award.
    public static MomentumWorkerResult ApplyOutsideStoryline(WorkerMomentumState state,Storyline story,StorylineMomentumAward award,
        IReadOnlySet<(MomentumKey Key,MomentumOrigin Origin)> processed,Func<WorkerMomentumState,decimal,MomentumResolution> policy)
    {
        PreserveSaved(state);
        if(story.CompanyUID!=state.Key.CompanyUID||award.WorkerUID!=state.Key.WorkerUID||award.StorylineUID!=story.UID||
            !story.Participants.Any(p=>p.WorkerUID==award.WorkerUID&&p.FinalMomentumProcessed&&p.FinalMomentumAdjustment==award.Adjustment))
            throw new ArgumentException("Use the completed owning storyline award.");
        var origin=new MomentumOrigin(MomentumActivityKind.StorylineConclusion,story.UID);
        if(processed.Contains((state.Key,origin)))return Unchanged(state);
        var next=policy(state,award.Adjustment);
        return new(PreserveSaved(state with {STM=next.STM,LTM=next.LTM}),true,award.Adjustment,0m,false,new[]{origin});
    }
}
