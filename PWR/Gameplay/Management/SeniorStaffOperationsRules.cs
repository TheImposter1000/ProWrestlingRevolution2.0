using PWR.Gameplay.Backstage;

namespace PWR.Gameplay.Management;

// Scope and actual completed work are supplied by the owning show/travel services; not persisted schemas.
public sealed record StaffSupervision(int CompanyUID,IReadOnlyList<SeniorStaffRoleEffect> Roles);
public enum TravelExpenseKind { OrganizedTransportation,OrganizedAccommodation,FixedContractPayment,Unrelated }
public enum TravelDifficulty { PoorCoordination,AvoidableDelay,AccommodationBooking,MissedArrangedTransportation,SevereWeather,
    PersonalEmergency,InjuryOrIllness,VisaRestriction,DeliberateAbsence,SubstanceUnreliability,Other }
public sealed record TravelArrangementEvidence(int CompanyUID,int OrganiserUID,int? ScheduleUID,string Origin,TravelExpenseKind Kind,bool CompletedWhileAvailable);
public sealed record TravelExpenseAdjustment(decimal Existing,decimal Adjusted)
{
    public decimal Savings=>Existing-Adjusted;
}
public sealed record SeniorStaffAtmosphereTerm(int WorkerUID,SeniorStaffPosition Position,decimal Points,InfluenceNotice Notice);
public sealed record SeniorStaffAtmosphere(IReadOnlyList<SeniorStaffAtmosphereTerm> Terms)
{
    public decimal Total=>Terms.Sum(t=>t.Points);
}

public static class SeniorStaffOperationsRules
{
    // TODO(PWR-SO-06): Actual ordinary workload/assignment chronology, availability and genuine show membership; no generic rating bonus.
    // TODO(PWR-SO-07): Owning organized expense policy, contract exclusions, completed-arrangement identity, actual settlement and rounding.
    // TODO(PWR-SO-08): Actual travel incident eligibility, unavoidable/intentional distinction, individual immunity and pipeline.
    // TODO(PWR-SO-09): Professional mentorship eligibility, existing probabilities, distinct effects and shared progression.
    // TODO(PWR-SO-10): Actual roster/show data and completed-arrangement evidence; 016G resolves overlap.
    public static SeniorStaffRoleEffect? Supervisor(StaffSupervision? context,int company,SeniorStaffPosition position)
    {
        if(position is not (SeniorStaffPosition.SeniorRoadAgent or SeniorStaffPosition.SeniorReferee))throw new ArgumentException("Professional supervisor required.");
        if(context is null)return null;
        if(context.CompanyUID!=company)throw new ArgumentException("Supervisor snapshot company mismatch.");
        return SeniorStaffAppointmentRules.CheckedEffects(company,context.Roles).SingleOrDefault(r=>r.Position==position);
    }
    public static decimal WorkloadReduction(SeniorStaffRoleEffect? supervisor,SeniorStaffPosition position,bool ordinaryAssignment=true)
    {
        if(position is not (SeniorStaffPosition.SeniorRoadAgent or SeniorStaffPosition.SeniorReferee))throw new ArgumentException("Professional supervisor required.");
        if(supervisor is null)return 0m;
        if(supervisor.Position!=position||supervisor.WorkerUID<=0||supervisor.CompanyUID<=0)throw new ArgumentException("Wrong supervisor.");
        int band=LockerRoomAppointmentRules.Band(supervisor.Effectiveness);
        if(!ordinaryAssignment||!supervisor.Present||!supervisor.Available)return 0m;
        return new[]{0m,0m,.05m,.10m,.15m,.20m,.25m}[band];
    }
    public static decimal MentorshipModifier(SeniorStaffRoleEffect? supervisor,SeniorStaffPosition profession,bool actualEligibleOpportunity)
    {
        if(profession is not (SeniorStaffPosition.SeniorRoadAgent or SeniorStaffPosition.SeniorReferee))throw new ArgumentException("Professional supervisor required.");
        if(supervisor is null)return 0m;
        if(supervisor.Position!=profession)throw new ArgumentException("Use the appropriate actual profession.");
        int band=LockerRoomAppointmentRules.Band(supervisor.Effectiveness);
        if(!actualEligibleOpportunity||!supervisor.Present||!supervisor.Available)return 0m;
        return new[]{0m,0m,0m,.10m,.25m,.50m,.75m}[band];
    }
    public static bool OrganizedTravel(BackstagePolicies policies)=>policies.Enabled.Contains(BackstagePolicy.TransportationOrganized)||
        policies.Enabled.Contains(BackstagePolicy.HotelsOrganized);
    private static bool Organized(BackstagePolicies policies,TravelExpenseKind kind)=>kind switch
    {
        TravelExpenseKind.OrganizedTransportation=>policies.Enabled.Contains(BackstagePolicy.TransportationOrganized),
        TravelExpenseKind.OrganizedAccommodation=>policies.Enabled.Contains(BackstagePolicy.HotelsOrganized),
        _=>false
    };
    private static bool Completed(BackstagePolicies policies,SeniorStaffRoleEffect? role,TravelArrangementEvidence? evidence,int? schedule=null)
    {
        if(role is not null&&(role.Position!=SeniorStaffPosition.TravelOrganiser||role.CompanyUID!=policies.CompanyUID||role.WorkerUID<=0))
            throw new ArgumentException("Use current company Travel Organiser.");
        if(evidence is not null&&(evidence.CompanyUID!=policies.CompanyUID||evidence.OrganiserUID<=0||string.IsNullOrWhiteSpace(evidence.Origin)))
            throw new ArgumentException("Use actual completed company arrangement.");
        return role is not null&&evidence is not null&&role.WorkerUID==evidence.OrganiserUID&&evidence.CompletedWhileAvailable&&
            Organized(policies,evidence.Kind)&&(!schedule.HasValue||evidence.ScheduleUID==schedule);
    }
    public static decimal ExpenseModifier(decimal effectiveness)=>new[]{.10m,.05m,0m,-.05m,-.10m,-.15m,-.20m}[LockerRoomAppointmentRules.Band(effectiveness)];
    public static TravelExpenseAdjustment Expense(BackstagePolicies policies,SeniorStaffRoleEffect? role,TravelArrangementEvidence? evidence,
        TravelExpenseKind costKind,decimal existingCost)
    {
        if(existingCost<0m||!Enum.IsDefined(costKind))throw new ArgumentException("Invalid expense.");
        bool applies=Completed(policies,role,evidence)&&evidence!.Kind==costKind;
        return new(existingCost,applies?existingCost*(1m+ExpenseModifier(role!.Effectiveness)):existingCost);
    }
    public static decimal TravelIncidentModifier(decimal effectiveness)=>new[]{.20m,.10m,0m,-.10m,-.20m,-.30m,-.40m}[LockerRoomAppointmentRules.Band(effectiveness)];
    public static decimal TravelIncident(BackstagePolicies policies,SeniorStaffRoleEffect? role,TravelArrangementEvidence? evidence,
        TravelDifficulty difficulty,bool actualEligible,bool avoidableCoordination,decimal adjustedProbability,int? schedule=null)
    {
        if(adjustedProbability is <0m or >1m||!Enum.IsDefined(difficulty))throw new ArgumentException("Invalid probability or incident.");
        bool category=difficulty is TravelDifficulty.PoorCoordination or TravelDifficulty.AvoidableDelay or TravelDifficulty.AccommodationBooking||
            difficulty==TravelDifficulty.MissedArrangedTransportation&&avoidableCoordination;
        // A skipped/ineligible incident remains skipped. The owner retains all other probability stages/immunities.
        if(!actualEligible)return 0m;
        if(!category||!Completed(policies,role,evidence,schedule))return adjustedProbability;
        if(difficulty==TravelDifficulty.AccommodationBooking&&evidence!.Kind!=TravelExpenseKind.OrganizedAccommodation||
           difficulty!=TravelDifficulty.AccommodationBooking&&evidence!.Kind!=TravelExpenseKind.OrganizedTransportation)return adjustedProbability;
        return Math.Clamp(adjustedProbability*(1m+TravelIncidentModifier(role!.Effectiveness)),0m,1m);
    }
    // Incremental future compensation only; use comparable periods and baseline normal demand, not current wages.
    public static decimal TravelNetBenefit(decimal eligibleExpense,decimal effectiveness,decimal comparableNormalDemand)
    {
        if(eligibleExpense<0m||comparableNormalDemand<0m)throw new ArgumentOutOfRangeException();
        return -eligibleExpense*ExpenseModifier(effectiveness)-.10m*comparableNormalDemand;
    }
    public static decimal Contribution(SeniorStaffPosition position,decimal effectiveness)
    {
        int band=LockerRoomAppointmentRules.Band(effectiveness);
        return position switch
        {
            SeniorStaffPosition.SeniorRoadAgent or SeniorStaffPosition.SeniorReferee=>new[]{-3m,-2m,0m,.5m,1m,1.5m,2m}[band],
            SeniorStaffPosition.TravelOrganiser=>new[]{-2m,-1m,0m,.5m,1m,1.5m,2m}[band],
            SeniorStaffPosition.Stooge=>0m,_=>throw new ArgumentOutOfRangeException(nameof(position))
        };
    }
    public static IReadOnlyList<DirectAppointmentTerm> RawAtmosphere(int company,BackstageView view,int? schedule,BackstagePolicies policies,
        IReadOnlySet<int> includedWorkers,IEnumerable<SeniorStaffRoleEffect> effects,IEnumerable<TravelArrangementEvidence> arrangements)
    {
        if(company!=policies.CompanyUID||!Enum.IsDefined(view)||view==BackstageView.TonightsAttendees&&schedule is not >0)
            throw new ArgumentException("Use actual company and show.");
        var rows=SeniorStaffAppointmentRules.CheckedEffects(company,effects);
        var terms=new List<DirectAppointmentTerm>();
        foreach(var r in rows)
        {
            if(r.Position==SeniorStaffPosition.Stooge)continue;
            bool include=r.Position==SeniorStaffPosition.TravelOrganiser?
                view==BackstageView.EntireRoster?includedWorkers.Contains(r.WorkerUID)&&r.Available&&OrganizedTravel(policies):
                    arrangements.Any(e=>Completed(policies,r,e,schedule)):
                includedWorkers.Contains(r.WorkerUID)&&(view==BackstageView.EntireRoster||r.Present&&r.Available);
            if(!include)continue;
            decimal points=Contribution(r.Position,r.Effectiveness);
            if(points==0m)continue;
            string role=r.Position switch {SeniorStaffPosition.SeniorRoadAgent=>"Senior Road Agent",SeniorStaffPosition.SeniorReferee=>"Senior Referee",_=>"Travel Organiser"};
            string description=r.Position==SeniorStaffPosition.TravelOrganiser?
                (points>0m?"Workers are pleased with the company's travel arrangements.":"Poorly organized travel arrangements are causing frustration backstage."):
                $"The {role} is having a {(points>0m?"positive":"negative")} influence backstage.";
            var directRole=r.Position switch {SeniorStaffPosition.SeniorRoadAgent=>DirectAtmosphereRole.SeniorRoadAgent,
                SeniorStaffPosition.SeniorReferee=>DirectAtmosphereRole.SeniorReferee,_=>DirectAtmosphereRole.TravelOrganiser};
            terms.Add(new(company,r.WorkerUID,directRole,points,description));
        }
        return terms.AsReadOnly();
    }
    public static SeniorStaffAtmosphere Atmosphere(int company,BackstageView view,int? schedule,BackstagePolicies policies,
        IReadOnlySet<int> includedWorkers,IEnumerable<SeniorStaffRoleEffect> effects,IEnumerable<TravelArrangementEvidence> arrangements)
    {
        var applied=AppointmentAtmosphereRules.Resolve(company,RawAtmosphere(company,view,schedule,policies,includedWorkers,effects,arrangements));
        return new(Array.AsReadOnly(applied.Select(t=>new SeniorStaffAtmosphereTerm(t.WorkerUID,t.Role switch
        {
            DirectAtmosphereRole.SeniorRoadAgent=>SeniorStaffPosition.SeniorRoadAgent,
            DirectAtmosphereRole.SeniorReferee=>SeniorStaffPosition.SeniorReferee,
            DirectAtmosphereRole.TravelOrganiser=>SeniorStaffPosition.TravelOrganiser,
            _=>throw new InvalidOperationException()
        },t.Points,t.Notice)).ToArray()));
    }
}
