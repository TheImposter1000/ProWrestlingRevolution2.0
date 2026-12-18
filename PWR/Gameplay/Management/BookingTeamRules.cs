using PWR.Gameplay.Preferences;
using PWR.Gameplay.Morale;
using PWR.Booking;
using PWR.Gameplay.History;

namespace PWR.Gameplay.Management;

public sealed record BookingTeam(int CompanyUID,int? HeadBookerUID,IReadOnlyList<int> Members);
public sealed record BookingTeamChange(BookingTeam Team,IReadOnlyList<BusinessHistoryEntry> History);
public sealed record BookingMemberContribution(int WorkerUID,decimal BookingSkill,decimal AdjustedContribution);
public sealed record CreativeEnergyState(int CompanyUID,decimal Balance,DateOnly? LastMeeting);
public sealed record CreativeEnergyMeeting(IReadOnlyList<BookingMemberContribution> Contributions,decimal EfficiencyBonus,
    decimal AfterEfficiency,decimal Generated);
public sealed record ShowCreativeEnergyResult(CreativeEnergyState State,int ScheduleUID,bool Applied,
    CreativeEnergyMeeting? Meeting,decimal Required,decimal Spent,decimal Shortfall,decimal PenaltyFraction);
public sealed record BookingTeamRequest(int DecisionUID,int CompanyUID,int WorkerUID);
public static class BookingTeamRules
{
    public const int MaximumMembers=5;
    public const decimal EnergyPerHour=20m;
    public const decimal MaximumShortfallPenalty=.15m;
    // TODO(PWR-BT-01): Verify tblCompanyPower slots, Head Booker fields and Save CE/checkpoint fields.
    // TODO(PWR-BT-02): Finalize individual and collective modifiers, Booking Chemistry, relationships and skill gains.
    // TODO(PWR-BT-03): Finalize meeting attendance, vacancy behavior, exemption classification and rounding.
    // TODO(PWR-BT-04): Finalize politics, appointment/rejection/removal/resignation effects, AI compatibility and reserves.
    // TODO(PWR-BT-05): Integrate meeting/show deduction, rating notes, management decisions/history and atomic save checkpoints.

    public static bool ValidTeam(BookingTeam team,Func<int,bool> contracted)=>
        team.CompanyUID>0&&team.HeadBookerUID is not <=0&&team.Members.Count<=MaximumMembers&&
        team.Members.All(w=>w>0&&w!=team.HeadBookerUID&&contracted(w))&&team.Members.Distinct().Count()==team.Members.Count;
    public static IReadOnlyList<int> Participants(BookingTeam team)=>
        Array.AsReadOnly((team.HeadBookerUID.HasValue?new[]{team.HeadBookerUID.Value}:Array.Empty<int>()).Concat(team.Members).ToArray());

    // Complete role set supplied by actual management records; removing creative duties never ends employment.
    public static BookingTeamChange ChangeMembers(BookingTeam team,IEnumerable<int> newMembers,
        Func<int,bool> contracted,DateOnly date,Func<int,IEnumerable<BusinessEmploymentType>> otherPositions,
        IEnumerable<BusinessHistoryEntry> history,Func<int> allocateUID)
    {
        var updated=team with {Members=Array.AsReadOnly(newMembers.ToArray())};
        if(!ValidTeam(updated,contracted))throw new InvalidOperationException("Invalid booking team.");
        IReadOnlyList<BusinessHistoryEntry> rows=BusinessHistoryRules.PreserveStartingHistory(history);
        foreach(int worker in team.Members.Union(updated.Members).Where(w=>team.Members.Contains(w)!=updated.Members.Contains(w)))
        {
            var roles=otherPositions(worker).Where(r=>r!=BusinessEmploymentType.CreativeTeamMember);
            if(updated.Members.Contains(worker))roles=roles.Append(BusinessEmploymentType.CreativeTeamMember);
            rows=BusinessHistoryRules.ReconcilePositions(worker,team.CompanyUID,date,roles,rows,allocateUID).History;
        }
        return new(updated,rows);
    }
    public static BookingTeamRequest RequestMembership(int decisionUID,BookingTeam team,int worker,bool contracted,bool appropriateAttributes)
    {
        if(decisionUID<=0||team.CompanyUID<=0||worker<=0||!contracted||!appropriateAttributes||
            team.HeadBookerUID==worker||team.Members.Contains(worker))
            throw new InvalidOperationException("Membership request unavailable.");
        return new(decisionUID,team.CompanyUID,worker);
    }
    public static IReadOnlyList<int> AcceptRequest(BookingTeam team,BookingTeamRequest request,int? replaced,bool approved)
    {
        if(!approved||request.CompanyUID!=team.CompanyUID||request.WorkerUID<=0||team.HeadBookerUID==request.WorkerUID||
            team.Members.Contains(request.WorkerUID)||replaced.HasValue&&!team.Members.Contains(replaced.Value)||
            team.Members.Count>=MaximumMembers&&!replaced.HasValue)
            throw new InvalidOperationException("A full team requires an eligible replacement.");
        return Array.AsReadOnly(team.Members.Where(w=>w!=replaced).Append(request.WorkerUID).ToArray());
    }
    public static decimal EfficiencyBonus(int participants)=>participants switch
    {
        1=>.25m,2=>.15m,3=>.10m,4=>.05m,5 or 6=>0m,
        _=>throw new ArgumentOutOfRangeException(nameof(participants))
    };
    public static CreativeEnergyMeeting CalculateMeeting(BookingTeam team,IReadOnlyDictionary<int,decimal> skills,
        Func<int,decimal,decimal> individualContribution,
        Func<IReadOnlyList<int>,decimal,decimal> collectiveContribution,MoraleSnapshot? morale=null)
    {
        if(morale is not null&&morale.CompanyUID!=team.CompanyUID)throw new ArgumentException("Morale snapshot company mismatch.");
        var workers=Participants(team);
        if(workers.Count>6||workers.Distinct().Count()!=workers.Count||workers.Any(w=>w<=0))
            throw new ArgumentException("Invalid meeting participants.");
        if(workers.Count==0)return new(Array.Empty<BookingMemberContribution>(),0m,0m,0m);
        var contributions=workers.Select(w=>
        {
            decimal skill=skills[w];
            if(skill is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(skills));
            decimal adjusted=individualContribution(w,morale?.Contribution(w,skill)??skill);
            if(adjusted<0m)throw new InvalidOperationException("Negative individual CE.");
            return new BookingMemberContribution(w,skill,adjusted);
        }).ToArray();
        decimal bonus=EfficiencyBonus(workers.Count),subtotal=contributions.Sum(c=>c.AdjustedContribution)*(1m+bonus);
        decimal generated=collectiveContribution(workers,subtotal);
        if(generated<0m)throw new InvalidOperationException("Negative collective CE.");
        return new(Array.AsReadOnly(contributions),bonus,subtotal,generated);
    }
    public static bool Qualifies(bool throwaway,bool tour,bool bTelevision)=>!throwaway&&!tour&&!bTelevision;
    public static decimal Requirement(decimal scheduledMinutes,bool qualifies)
    {
        if(scheduledMinutes<0m)throw new ArgumentOutOfRangeException(nameof(scheduledMinutes));
        return qualifies?scheduledMinutes*EnergyPerHour/60m:0m;
    }
    public static decimal ShortfallPenalty(decimal required,decimal unfulfilled)
    {
        if(required<0m||unfulfilled<0m||unfulfilled>required)throw new ArgumentOutOfRangeException(nameof(unfulfilled));
        return required==0m?0m:MaximumShortfallPenalty*unfulfilled/required;
    }
    public static decimal ApplyShowPenalty(decimal finalRating,decimal penaltyFraction)
    {
        if(finalRating is <0m or >100m||penaltyFraction is <0m or >MaximumShortfallPenalty)
            throw new ArgumentOutOfRangeException(nameof(finalRating));
        return finalRating*(1m-penaltyFraction);
    }
    // Caller supplies the existing durable show expenditure marker, and persists it with the state/result.
    // Once per date generation, but every qualifying occurrence pays its own requirement.
    public static ShowCreativeEnergyResult ProcessPreShow(CreativeEnergyState state,ScheduledShow show,
        DateOnly date,decimal scheduledMinutes,bool qualifies,IReadOnlySet<int> processedScheduleUIDs,
        Func<CreativeEnergyMeeting> calculateMeeting,PlayerPreferenceContext? preferences=null)
    {
        if(state.CompanyUID<=0||state.CompanyUID!=show.CompanyUID||show.ScheduleUID<=0||show.ShowDate!=date||
            show.Status!=ScheduledShowStatus.Scheduled||state.Balance<0m||state.LastMeeting>date)
            throw new InvalidOperationException("Invalid meeting occurrence.");
        decimal required=Requirement(scheduledMinutes,qualifies&&PlayerPreferenceRules.Enabled(preferences,show.CompanyUID,PlayerPreference.CreativeEnergyRequirements));
        if(!qualifies||processedScheduleUIDs.Contains(show.ScheduleUID))
            return new(state,show.ScheduleUID,false,null,required,0m,0m,0m);
        CreativeEnergyMeeting? meeting=null;
        if(state.LastMeeting!=date)
        {
            meeting=calculateMeeting();
            if(meeting.Generated<0m)throw new InvalidOperationException("Invalid meeting generation.");
            state=state with {Balance=state.Balance+meeting.Generated,LastMeeting=date};
        }
        decimal spent=Math.Min(state.Balance,required),shortfall=required-spent;
        return new(state with {Balance=state.Balance-spent},show.ScheduleUID,true,meeting,required,spent,shortfall,
            ShortfallPenalty(required,shortfall));
    }
}
