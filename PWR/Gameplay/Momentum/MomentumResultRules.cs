using PWR.Booking;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Storylines;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Attributes;

namespace PWR.Gameplay.Momentum;

public sealed record MomentumOpponent(int WorkerUID,bool Defeated,bool FinalBoss);
public sealed record MomentumMatchFacts(MomentumMatchResult Result,IReadOnlyList<MomentumOpponent> Opposition,
    IReadOnlyList<MomentumTitleOutcome> Titles,bool MeaningfulStoryline=false);
public sealed record MomentumMatchCombination(MomentumComponents Components,IndividualFocus Focus,FinishSelection Finish,
    MomentumMatchResult Result,bool DefeatedFinalBoss,IReadOnlyList<MomentumTitleOutcome> Titles);
public sealed record MomentumAngleSelection(BookingOutcome Outcome,decimal? Performance,bool Reduced);
public sealed record StaffMomentumSample(int SegmentUID,int WorkerUID,decimal IndividualPerformance);
public sealed record FinalBossSinglesResult(int MatchUID,int WorkerUID,int CompanyUID,DateOnly Date,
    MomentumMatchResult Result,FinishSelection Finish,bool Singles);
public static class MomentumResultRules
{
    // TODO(PWR-WM-05): Actual atypical opposition/fall/No Contest mapping.
    // TODO(PWR-WM-06): Mixed Focus/title/finish/Final Boss components.
    // TODO(PWR-WM-07): Actual reduced role and multipart reconciliation.
    // TODO(PWR-WM-08): Unusual and multi-title outcomes.
    // TODO(PWR-WM-09): Authoritative Fan Success and storyline posting.
    // TODO(PWR-WM-10): Successful reset/turn thresholds; actual reception supplied.
    // TODO(PWR-WM-11): Final Boss provenance, denominator, cadence, removal order and disabled-mode gating.
    // TODO(PWR-WM-13): Individual staff output, manager aggregation and mixed role deduplication.
    public static MomentumActivity FromMatch(MatchRatingInput input,MatchRatingResult result,int workerUID,MomentumMatchFacts facts,
        IReadOnlyDictionary<int,WorldwidePerception> preShowPerception,
        Func<MomentumMatchCombination,decimal> resolveCombination,Func<IReadOnlyList<MomentumTitleOutcome>,decimal> resolveTitles)
    {
        if(input.MatchUID!=result.MatchUID||result.MatchUID<=0||!Enum.IsDefined(facts.Result))
            throw new ArgumentException("Use actual completed match result.");
        var worker=input.Workers.Single(x=>x.UID==workerUID);
        var individual=result.Participants.Single(x=>x.WorkerUID==workerUID);
        var focus=input.Focus.GetValueOrDefault(workerUID,new());
        var finish=result.OfficialFinish;
        bool won=facts.Result==MomentumMatchResult.Victory,defeat=facts.Result==MomentumMatchResult.Defeat;
        if((won||defeat)!=finish.WinningSide.HasValue||won&&finish.WinningSide!=worker.Side||defeat&&finish.WinningSide==worker.Side||
            !result.Progression.TryGetValue(workerUID,out var progression)||progression!=MatchWorkerRules.Progression(focus)||
            result.ResultProgressionFactor!=MatchBookingRules.ResultProgressionFactor(finish))
            throw new InvalidOperationException("Actual result/progression mismatch.");
        var valid=input.Workers.Where(w=>w.Side!=worker.Side&&result.Participants.Any(p=>p.WorkerUID==w.UID)).Select(w=>w.UID).ToHashSet();
        if(facts.Opposition.Select(x=>x.WorkerUID).Distinct().Count()!=facts.Opposition.Count||
            facts.Opposition.Any(o=>!valid.Contains(o.WorkerUID)||!preShowPerception.ContainsKey(o.WorkerUID)||o.Defeated&&!won)||
            (won||defeat)&&facts.Opposition.Count==0)
            throw new ArgumentException("Use actual eligible opposing participants, not teammates.");
        var perceptions=facts.Opposition.Select(o=>preShowPerception[o.WorkerUID]).ToArray();
        decimal points=WorkerMomentumRules.ResultPoints(facts.Result,perceptions,finish,focus);
        decimal performance=WorkerMomentumRules.Performance(individual.Performance);
        if(facts.Titles.Any(t=>!Enum.IsDefined(t.Result)||t.Prestige is <0m or >100m||t.Result is MomentumTitleResult.Won or MomentumTitleResult.Defended&&!won))
            throw new ArgumentException("Use actual championship outcomes, winning defences only.");
        decimal title=facts.Titles.Count switch {0=>0m,1=>WorkerMomentumRules.Championship(facts.Titles[0]),_=>resolveTitles(facts.Titles)};
        bool boss=won&&facts.Opposition.Any(o=>o.Defeated&&o.FinalBoss);
        decimal ordinary=points+performance+title;
        bool ambiguous=(focus.Protect||focus.KeepStrong||focus.Domination||focus.Burial)&&(performance!=0m||title!=0m)||
            title!=0m&&finish.Type!=FinishType.Clean||
            boss&&(finish.Type!=FinishType.Clean||finish.Exact==ExactFinish.FlashPinfall||title!=0m||
                points<0m||performance<0m||focus.Protect||focus.Domination||focus.Burial);
        decimal extra=FinalBossBonus(ordinary,boss);
        var components=new MomentumComponents(points,performance,title,extra);
        decimal earned=ambiguous?resolveCombination(new(components,focus,finish,facts.Result,boss,facts.Titles)):ordinary+extra;
        if(focus.Burial&&earned>0m)throw new InvalidOperationException("A buried match cannot award positive Momentum.");
        bool meaningful=individual.Performance>=85m||facts.MeaningfulStoryline||facts.Titles.Any(t=>t.Result is MomentumTitleResult.Won or MomentumTitleResult.Defended)||
            won&&facts.Opposition.Any(o=>o.Defeated&&preShowPerception[o.WorkerUID] is WorldwidePerception.Star or WorldwidePerception.MajorStar);
        return new(new(MomentumActivityKind.Match,result.MatchUID),earned,meaningful);
    }
    public static decimal FinalBossBonus(decimal earned,bool defeatedHolder)=>defeatedHolder&&earned>0m?earned*.50m:0m;
    public static MomentumActivity? FromAngle(AngleRatingResult result,int workerUID,
        Func<IReadOnlyList<(AngleParticipant Participant,AngleIndividual? Rating)>,AngleProgressionEligibility,MomentumAngleSelection> consolidate,
        Func<MomentumAngleSelection,decimal> reducedPolicy,bool meaningfulStoryline=false)
    {
        var eligibility=result.Progression.SingleOrDefault(p=>p.WorkerUID==workerUID);
        if(eligibility is null||!eligibility.NormalPopularityMomentum&&!eligibility.ReducedPopularityMomentum)return null;
        var actual=result.Parts.SelectMany(part=>part.Part.Participants.Where(p=>p.Worker.UID==workerUID&&p.Role!=AngleRole.OffScreen)
            .Select(p=>(Participant:p,Rating:part.Individuals.SingleOrDefault(i=>i.WorkerUID==workerUID)))).ToArray();
        if(actual.Length==0)return null;
        var selection=actual.Length==1&&!(eligibility.NormalPopularityMomentum&&eligibility.ReducedPopularityMomentum)?
            new MomentumAngleSelection(actual[0].Participant.Outcome,actual[0].Rating?.Performance,!eligibility.NormalPopularityMomentum):
            consolidate(Array.AsReadOnly(actual),eligibility);
        if(!Enum.IsDefined(selection.Outcome)||selection.Performance is <0m or >100m||
            selection.Reduced&&!eligibility.ReducedPopularityMomentum||!selection.Reduced&&!eligibility.NormalPopularityMomentum)
            throw new InvalidOperationException("Invalid angle progression consolidation.");
        decimal basePoints=WorkerMomentumRules.Outcome(selection.Outcome)+WorkerMomentumRules.Performance(selection.Performance);
        decimal earned=selection.Reduced?reducedPolicy(selection):basePoints;
        if(selection.Reduced&&(Math.Abs(earned)>Math.Abs(basePoints)||earned!=0m&&Math.Sign(earned)!=Math.Sign(basePoints)))
            throw new InvalidOperationException("Reduced role cannot exceed or reverse normal points.");
        bool meaningful=meaningfulStoryline||!selection.Reduced&&(selection.Performance>=85m||
            selection.Outcome is BookingOutcome.VeryPositive or BookingOutcome.ExtremelyPositive);
        return new(new(MomentumActivityKind.Angle,result.AngleUID),earned,meaningful);
    }
    public static MomentumActivity Storyline(Storyline story,StorylineMomentumAward award,int workerUID,int companyUID)
    {
        if(story.CompanyUID!=companyUID||award.WorkerUID!=workerUID||award.StorylineUID!=story.UID||
            !story.Participants.Any(p=>p.WorkerUID==workerUID&&p.FinalMomentumProcessed&&p.FinalMomentumAdjustment==award.Adjustment))
            throw new ArgumentException("Use the existing once-only completed final award.");
        return new(new(MomentumActivityKind.StorylineConclusion,story.UID),award.Adjustment);
    }
    // Gimmick lifecycle stamps actual completed actions; a revived character cannot qualify for reboot.
    public static MomentumActivity? FromGimmickDebut(GimmickChange change,int actionUID,int workerUID,int companyUID,
        ScheduledShow show,bool successfulMeaningfulDevelopment)
    {
        if(!change.Applied||!change.NewCharacterDebut)return null;
        if(show.Status!=ScheduledShowStatus.Completed||show.CompanyUID!=companyUID||change.State.CompanyUID!=companyUID||
            change.State.WorkerUID!=workerUID||!change.State.ProcessedActions.Contains(actionUID)||change.State.Active?.Debuted!=show.ShowDate||
            change.State.Active is null)
            throw new ArgumentException("Use completed actual new character debut.");
        return new(new(MomentumActivityKind.GimmickDebut,actionUID),0m,successfulMeaningfulDevelopment,change.State.Active.Rating);
    }
    public static MomentumActivity? FromTurn(GimmickChange change,int actionUID,int workerUID,int companyUID,
        ScheduledShow show,bool successfulMeaningfulDevelopment)
    {
        if(!change.Applied)return null;
        if(show.Status!=ScheduledShowStatus.Completed||show.CompanyUID!=companyUID||change.State.CompanyUID!=companyUID||
            change.State.WorkerUID!=workerUID||!change.State.ProcessedActions.Contains(actionUID)||change.State.LastTurn!=show.ShowDate||
            !change.CompletedTurnReception.HasValue)
            throw new ArgumentException("Use actual post-frequency-penalty Turn Reception.");
        return new(new(MomentumActivityKind.Turn,actionUID),WorkerMomentumRules.Turn(change.CompletedTurnReception.Value),successfulMeaningfulDevelopment);
    }
    public static MomentumActivity? Commentary(int scheduleUID,int workerUID,IReadOnlyList<StaffMomentumSample> samples)
    {
        ValidateStaff(workerUID,samples);
        if(scheduleUID<=0)throw new ArgumentException("Schedule identity required.");
        return samples.Count==0?null:new(new(MomentumActivityKind.Commentary,scheduleUID),
            WorkerMomentumRules.ReducedStaffPerformance(samples.Select(x=>x.IndividualPerformance)));
    }
    public static IReadOnlyList<MomentumActivity> Manager(int workerUID,IReadOnlyList<StaffMomentumSample> samples,
        Func<IReadOnlyList<StaffMomentumSample>,IReadOnlyList<MomentumActivity>> aggregate)
    {
        ValidateStaff(workerUID,samples);
        if(samples.Count==0)return Array.Empty<MomentumActivity>();
        if(samples.Count==1)return new[]{new MomentumActivity(new(MomentumActivityKind.Manager,samples[0].SegmentUID),
            WorkerMomentumRules.Performance(samples[0].IndividualPerformance)*.25m)};
        var resolved=aggregate(samples);
        if(resolved.Any(a=>a.Origin.Kind!=MomentumActivityKind.Manager||!samples.Any(s=>s.SegmentUID==a.Origin.UID)||a.NewGimmick.HasValue)||
            resolved.Select(a=>a.Origin).Distinct().Count()!=resolved.Count)throw new InvalidOperationException("Invalid manager aggregation.");
        return resolved;
    }
    private static void ValidateStaff(int workerUID,IReadOnlyList<StaffMomentumSample> samples)
    {
        if(workerUID<=0||samples.Any(x=>x.WorkerUID!=workerUID||x.SegmentUID<=0||x.IndividualPerformance is <0m or >100m)||
            samples.Select(x=>x.SegmentUID).Distinct().Count()!=samples.Count)throw new ArgumentException("Use eligible individual staff ratings, not team ratings.");
    }
}
public static class FinalBossRules
{
    public const int AttributeUID=440;
    // TODO(PWR-WM-11): Actual qualifying finish/denominator and acquisition-company provenance; no review cadence invented.
    private static FinalBossSinglesResult[] Window(MomentumKey key,DateOnly date,IEnumerable<FinalBossSinglesResult> history,DateOnly from)
    {
        var rows=history.Where(h=>h.WorkerUID==key.WorkerUID&&h.CompanyUID==key.CompanyUID&&h.Singles&&h.Date>=from&&h.Date<=date).ToArray();
        if(rows.Any(x=>x.MatchUID<=0||!Enum.IsDefined(x.Result))||rows.Select(x=>x.MatchUID).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Use unique completed singles history.");
        return rows;
    }
    public static bool Eligible(WorkerMomentumState state,WorldwidePerception perception,DateOnly date,IEnumerable<FinalBossSinglesResult> history,
        Func<FinalBossSinglesResult,bool> qualifyingMatch,Func<IReadOnlyList<FinalBossSinglesResult>,int> denominator,bool momentumEnabled)
    {
        WorkerMomentumLifecycleRules.PreserveSaved(state);
        // Disabled acquisition policy remains unresolved. Do not silently use hidden momentum to award external effects.
        if(!momentumEnabled)throw new InvalidOperationException("Resolve disabled-mode Final Boss acquisition policy.");
        if(perception!=WorldwidePerception.MajorStar||state.Classification!=MomentumClass.WhiteHot)return false;
        var rows=Window(state.Key,date,history,date.AddMonths(-12));
        if(rows.Any(x=>x.Date>=date.AddMonths(-6)&&x.Result==MomentumMatchResult.Defeat&&x.Finish.Type==FinishType.Clean))return false;
        var eligible=rows.Where(qualifyingMatch).ToArray();
        if(eligible.Length<20)return false;
        int total=denominator(eligible),wins=eligible.Count(x=>x.Result==MomentumMatchResult.Victory);
        if(total<=0||total>eligible.Length||total<wins)throw new InvalidOperationException("Invalid singles win denominator.");
        return wins/(decimal)total>=.90m;
    }
    public static bool RemovalEligible(AttributeAssignment assignment,MomentumKey acquiringRelationship,DateOnly date,IEnumerable<FinalBossSinglesResult> history)
    {
        if(assignment.AttributeUID!=AttributeUID||assignment.WorkerUID!=acquiringRelationship.WorkerUID)throw new ArgumentException("Use existing Final Boss assignment and resolved source company.");
        return !assignment.Permanent&&Window(acquiringRelationship,date,history,date.AddDays(-90))
            .Count(x=>x.Result==MomentumMatchResult.Defeat&&x.Finish.Type==FinishType.Clean)>=3;
    }
    public static AssignmentChange Acquire(IReadOnlyList<AttributeAssignment> rows,AttributeAssignment added,IReadOnlySet<int> workers,bool eligible)
    {
        if(added.AttributeUID!=AttributeUID||added.Permanent)throw new ArgumentException("Natural Final Boss assignment required.");
        return AttributeAssignmentRules.Assign(rows,added,workers,false,_=>eligible);
    }
    public static AssignmentChange Remove(IReadOnlyList<AttributeAssignment> rows,AttributeAssignment assignment,MomentumKey source,DateOnly date,
        IEnumerable<FinalBossSinglesResult> history)=>
        RemovalEligible(assignment,source,date,history)?AttributeAssignmentRules.Remove(rows,assignment.UID,false):
            new(false,rows,Array.Empty<int>(),"Final Boss removal requirements not met.");
}
