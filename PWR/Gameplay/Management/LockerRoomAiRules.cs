using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Management;

public sealed record LockerRoomCandidateAssessment(LockerRoomWorker Worker,decimal Effectiveness,bool Affordable);
public sealed record LockerRoomAiPreference(int Leaders,int Enforcers,decimal MonthlyProbability);
public enum LockerRoomCandidatePreference { NotNormallyConsidered,Emergency,Acceptable,Preferred,HighlyPreferred,Ideal }
public enum LockerRoomReviewPreference { StronglyConsiderRemoval,ConsiderRemoval,ConsiderReplacement,GenerallyRetain,PreferRetention,StronglyPreferRetention }

public static class LockerRoomAiRules
{
    // TODO(PWR-LR-12): AI need overrides, emergency triggers, affordability, tie tolerance, acceptance and management Attribute combination.
    // TODO(PWR-LR-02): Durable monthly/quarterly checkpoints and known appointment dates. No wall clock or UI refresh.
    public static LockerRoomAiPreference Preferred(CompanySize size)=>size switch
    {
        CompanySize.Local=>new(1,0,.15m),CompanySize.Territorial=>new(1,1,.25m),
        CompanySize.Regional=>new(2,1,.40m),CompanySize.National=>new(3,1,.55m),
        CompanySize.Continental=>new(3,2,.70m),CompanySize.International=>new(4,2,.85m),
        CompanySize.Global=>new(5,3,.95m),_=>throw new ArgumentOutOfRangeException(nameof(size))
    };
    public static decimal AtmosphereModifier(AtmosphereClassification atmosphere)=>atmosphere switch
    {
        AtmosphereClassification.Toxic=>1m,AtmosphereClassification.Terrible=>.80m,AtmosphereClassification.VeryPoor=>.60m,
        AtmosphereClassification.Poor=>.40m,AtmosphereClassification.BelowAverage=>.20m,
        AtmosphereClassification.Average or AtmosphereClassification.Good=>0m,
        AtmosphereClassification.VeryGood=>-.10m,AtmosphereClassification.Excellent=>-.20m,AtmosphereClassification.Exceptional=>-.30m,
        _=>throw new ArgumentOutOfRangeException(nameof(atmosphere))
    };
    public static IReadOnlyList<decimal> ManagementModifiers(IReadOnlySet<int> decisionMakerAttributes)
    {
        var terms=new (int UID,decimal Modifier)[]{(99,-.25m),(102,.50m),(103,-.15m),(104,.15m),(108,.25m)};
        return Array.AsReadOnly(terms.Where(t=>decisionMakerAttributes.Contains(t.UID)).Select(t=>t.Modifier).ToArray());
    }
    // The simulation provides the real monthly checkpoint and approved override need. Null = no
    // assessment; it is not a fabricated probability. Only one assessment/appointment per role/month.
    public static decimal? MonthlyAssessment(LockerRoomAppointments appointments,LockerRoomPosition position,CompanySize size,
        AtmosphereClassification entireRosterAtmosphere,bool processedThisMonth,bool additionalNeedApproved,
        IReadOnlySet<int> decisionMakerAttributes,Func<decimal,IReadOnlyList<decimal>,decimal>? combineManagement=null)
    {
        appointments=LockerRoomAppointmentRules.Validate(appointments);
        int capacity=LockerRoomAppointmentRules.Capacity(position),count=appointments.Slots.Count(s=>s.Position==position);
        var preferred=Preferred(size);
        if(processedThisMonth||count>=capacity||
            count>=(position==LockerRoomPosition.Leader?preferred.Leaders:preferred.Enforcers)&&!additionalNeedApproved)return null;
        decimal adjusted=preferred.MonthlyProbability*(1m+AtmosphereModifier(entireRosterAtmosphere));
        var modifiers=ManagementModifiers(decisionMakerAttributes);
        adjusted=modifiers.Count switch
        {
            0=>adjusted,1=>adjusted*(1m+modifiers[0]),
            _=>combineManagement is null?throw new InvalidOperationException("Shared management modifier combination is unresolved."):
                combineManagement(adjusted,modifiers)
        };
        return Math.Clamp(adjusted,0m,1m);
    }
    public static LockerRoomCandidatePreference CandidatePreference(decimal effectiveness)=>
        LockerRoomAppointmentRules.Band(effectiveness) switch
        {
            0 or 1=>LockerRoomCandidatePreference.NotNormallyConsidered,2=>LockerRoomCandidatePreference.Emergency,
            3=>LockerRoomCandidatePreference.Acceptable,4=>LockerRoomCandidatePreference.Preferred,
            5=>LockerRoomCandidatePreference.HighlyPreferred,_=>LockerRoomCandidatePreference.Ideal
        };
    public static LockerRoomReviewPreference ReviewPreference(decimal effectiveness)=>
        LockerRoomAppointmentRules.Band(effectiveness) switch
        {
            0=>LockerRoomReviewPreference.StronglyConsiderRemoval,1=>LockerRoomReviewPreference.ConsiderRemoval,
            2=>LockerRoomReviewPreference.ConsiderReplacement,3=>LockerRoomReviewPreference.GenerallyRetain,
            4=>LockerRoomReviewPreference.PreferRetention,_=>LockerRoomReviewPreference.StronglyPreferRetention
        };
    // Rank eligible affordable candidates by score; ties/near-ties, emergency preference and distributing
    // appointments are resolved by the shared AI selector, not by an invented UID or score tolerance.
    public static IReadOnlyList<LockerRoomCandidateAssessment> RankCandidates(LockerRoomAppointments state,LockerRoomPosition position,
        IEnumerable<LockerRoomCandidateAssessment> candidates,SeniorStaffAppointments? seniorStaff=null)
    {
        state=LockerRoomAppointmentRules.Validate(state);
        LockerRoomAppointmentRules.Capacity(position);
        var rows=candidates.ToArray();
        if(rows.Any(c=>c.Worker.CompanyUID!=state.CompanyUID)||rows.Select(c=>c.Worker.WorkerUID).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Use one candidate per actual company worker.");
        foreach(var row in rows)LockerRoomAppointmentRules.Band(row.Effectiveness);
        return Array.AsReadOnly(rows.Where(c=>c.Affordable&&LockerRoomAppointmentRules.Eligible(state.CompanyUID,position,c.Worker,seniorStaff)&&
            !state.Slots.Any(s=>s.Position==position&&s.WorkerUID==c.Worker.WorkerUID)).OrderByDescending(c=>c.Effectiveness).ToArray());
    }
    public static bool? ReviewDue(DateOnly? lastActualReview,DateOnly currentDate)
    {
        if(!lastActualReview.HasValue)return null; // Caller supplies the approved initial review anchor.
        if(lastActualReview.Value>currentDate)throw new ArgumentException("Review date is in the future.");
        return currentDate>=lastActualReview.Value.AddMonths(3);
    }
    // No guessed historic date, and no automatic dismissal or assignment merely because the score gap qualifies.
    public static bool? OrdinaryReplacement(LockerRoomAppointment incumbent,DateOnly gameDate,
        decimal incumbentEffectiveness,decimal candidateEffectiveness,bool candidateEligible,bool affordable,bool accepted)=>
        OrdinaryReplacement(incumbent.Started,gameDate,incumbentEffectiveness,candidateEffectiveness,candidateEligible,affordable,accepted);
    // Shared 016C/016E stability rule. Actual dates remain supplied by the owning service.
    public static bool? OrdinaryReplacement(DateOnly? started,DateOnly gameDate,decimal incumbentEffectiveness,
        decimal candidateEffectiveness,bool candidateEligible,bool affordable,bool accepted)
    {
        LockerRoomAppointmentRules.Band(incumbentEffectiveness);LockerRoomAppointmentRules.Band(candidateEffectiveness);
        if(!candidateEligible||!affordable||!accepted||candidateEffectiveness-incumbentEffectiveness<15m)return false;
        if(!started.HasValue)return null;
        if(gameDate<started.Value)throw new ArgumentException("Appointment date is in the future.");
        return gameDate.DayNumber-started.Value.DayNumber>=90;
    }
    // Qualification loss/permanent departure, resignation or serious misconduct are evaluated independently,
    // not subjected to an ordinary replacement date or candidate score gate.
}
