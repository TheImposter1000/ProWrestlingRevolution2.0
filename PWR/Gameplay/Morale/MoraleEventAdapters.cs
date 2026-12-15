using PWR.Booking;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Storylines;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Incidents;

namespace PWR.Gameplay.Morale;

public sealed record DiscretionaryPayment(int TransactionUID,int CompanyUID,int WorkerUID,DateOnly Date,decimal Amount,bool Paid);
public static class MoraleEventAdapters
{
    // TODO(PWR-MO-07): Actual expected-performance reaction, multipart final performance and overlap identity.
    // TODO(PWR-MO-09): Actual Finance transaction and end-of-day bonus aggregation.
    // TODO(PWR-MO-11): Actual employee eligibility, completed decisions and canonical origin keys.
    // TODO(PWR-MO-12): Countdown mapping and processing before main-show snapshot.
    public static MoraleEvent Candidate(string origin,string circumstance,string description,MoralePotential potential,DateOnly date,
        bool completed,bool eligible,AttributeMoraleReason reason=AttributeMoraleReason.Ordinary,
        bool interpersonal=false,string? grievance=null,int? showUID=null,IReadOnlySet<AttributeMoraleReason>? additionalReasons=null)=>
        new(origin,circumstance,description,potential.Significance,potential.Influence,date,completed,eligible,reason,interpersonal,grievance,showUID,potential.Duration,additionalReasons);
    public static MoraleEvent MatchPerformance(MoraleKey key,ScheduledShow show,MatchRatingInput input,MatchRatingResult result,
        string description,bool actualReaction)
    {
        if(show.CompanyUID!=key.CompanyUID||input.CompanyUID!=key.CompanyUID||input.MatchUID!=result.MatchUID)
            throw new ArgumentException("Use actual match and employer.");
        decimal rating=result.Participants.Single(p=>p.WorkerUID==key.WorkerUID).Performance;
        var value=MoraleSourceRules.Performance(rating);
        return Candidate($"match:{result.MatchUID}:performance","Match performance",description,value,show.ShowDate,
            show.Status==ScheduledShowStatus.Completed,actualReaction,AttributeMoraleReason.PoorPerformance,showUID:show.ScheduleUID);
    }
    public static MoraleEvent? AnglePerformance(MoraleKey key,ScheduledShow show,AngleRatingResult result,
        string description,bool actualReaction,Func<IReadOnlyList<decimal>,decimal> consolidate)
    {
        if(show.CompanyUID!=key.CompanyUID||result.CompanyUID!=key.CompanyUID)throw new ArgumentException("Use actual angle and employer.");
        var ratings=result.Parts.SelectMany(p=>p.Individuals).Where(i=>i.WorkerUID==key.WorkerUID&&i.Performance.HasValue)
            .Select(i=>i.Performance!.Value).ToArray();
        if(ratings.Length==0)return null;
        var value=MoraleSourceRules.Performance(ratings.Length==1?ratings[0]:consolidate(ratings));
        return Candidate($"angle:{result.AngleUID}:performance","Angle performance",description,value,show.ShowDate,
            show.Status==ScheduledShowStatus.Completed,actualReaction,AttributeMoraleReason.PoorPerformance,showUID:show.ScheduleUID);
    }
    public static MoraleEvent Storyline(MoraleKey key,Storyline story,DateOnly date,string description,bool actualReaction)
    {
        if(story.CompanyUID!=key.CompanyUID)throw new ArgumentException("Use actual employer.");
        var p=story.Participants.Single(x=>x.WorkerUID==key.WorkerUID);
        if(p.Status!=ParticipantStatus.Departed||!p.LeaveDate.HasValue||p.LeaveDate.Value!=date)
            throw new InvalidOperationException("Use actual conclusion or permanent departure.");
        return Candidate($"storyline:{story.UID}:final","Storyline reception",description,
            MoraleSourceRules.StorylineFanSuccess(p.FanSuccessSamples>0?p.FanSuccess:null),date,true,actualReaction);
    }
    public static MoraleEvent? GimmickReception(MoraleKey key,ScheduledShow show,GimmickChange change,int actionUID,
        string description,bool actualReaction,Func<IReadOnlyList<MoralePotential>,MoralePotential> conflicting)
    {
        if(change.State.WorkerUID!=key.WorkerUID||change.State.CompanyUID!=key.CompanyUID||show.CompanyUID!=key.CompanyUID)
            throw new ArgumentException("Use actual employer.");
        if(!change.Applied||!change.State.ProcessedActions.Contains(actionUID))return null;
        var potentials=new List<MoralePotential>();
        if(change.NewCharacterDebut&&change.State.Active is not null&&change.State.Active.Debuted==show.ShowDate)
            potentials.Add(MoraleSourceRules.Reception(change.State.Active.Rating));
        if(change.CompletedTurnReception.HasValue&&change.State.LastTurn==show.ShowDate)
            potentials.Add(MoraleSourceRules.Reception(change.CompletedTurnReception.Value));
        if(potentials.Count==0)return null;
        return Candidate($"gimmick:{actionUID}:reception","Character reception",description,
            MoraleSourceRules.StrongestOverlap(potentials,conflicting),show.ShowDate,show.Status==ScheduledShowStatus.Completed,
            actualReaction,AttributeMoraleReason.PoorGimmickReception,showUID:show.ScheduleUID);
    }
    public static MoraleEvent CompanySize(MoraleKey key,CompanySizeChange change,string origin,DateOnly date,string description,bool eligibleActualEmployer)
    {
        if(change.State.CompanyUID!=key.CompanyUID)throw new ArgumentException("Use actual employer, not roster company.");
        return Candidate(origin,"Company size",description,MoraleSourceRules.CompanySize(change.Changed,change.Adjustments.WorkerMorale),
            date,change.Changed,eligibleActualEmployer);
    }
    // The actual Countdown source values are already computed by 020C. Do not use Post Show or recompute ratings.
    public static MoraleEvent? Countdown(MoraleKey key,ScheduledShow show,SupplementaryConsequences effects,string origin,
        string description,Func<decimal,IncidentSignificance> group)
    {
        if(key.CompanyUID!=show.CompanyUID||effects.CompanyUID!=key.CompanyUID||effects.Key.ScheduleUID!=show.ScheduleUID||effects.Key.Type!=EventSupplementaryType.CountdownShow)
            throw new ArgumentException("Use actual supplementary employer.");
        if(!effects.WorkerMorale.TryGetValue(key.WorkerUID,out decimal delta)||delta==0m)return null;
        return Candidate(origin,"Countdown programme",description,MoraleSourceRules.Countdown(delta,group),show.ShowDate,
            true,true,showUID:show.ScheduleUID);
    }
    // Only paid discretionary transactions, aggregated once per employer/worker/date after payment commitment.
    // No funds are debited by Morale. Finance must atomically commit debit, event and durable checkpoint.
    public static MoraleEvent Bonus(MoraleKey key,DateOnly date,IReadOnlyList<DiscretionaryPayment> payments,
        decimal expectedMonthlyEarnings,string description,bool eligibleActualEmployer)
    {
        if(payments.Count==0||payments.Any(p=>p.TransactionUID<=0||p.CompanyUID!=key.CompanyUID||p.WorkerUID!=key.WorkerUID||
            p.Date!=date||!p.Paid||p.Amount<=0m)||payments.Select(p=>p.TransactionUID).Distinct().Count()!=payments.Count)
            throw new ArgumentException("Use all unique actual paid discretionary transactions for this date.");
        return Candidate($"bonus:{date:yyyyMMdd}","Discretionary bonus",description,
            MoraleSourceRules.Bonus(payments.Sum(p=>p.Amount),expectedMonthlyEarnings),date,true,eligibleActualEmployer,AttributeMoraleReason.DiscretionaryBonus);
    }
}
