using PWR.Gameplay.Backstage;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Management;

public enum StaffWorkloadNeed { None,Occasional,Recurring }
public enum TravelFinancialPreference { GenerallyAvoid,ConsiderOperationalBenefits,ConsiderAppointment,Prioritize }
public enum SeniorStaffCandidatePreference { Unsuitable,Emergency,Acceptable,Preferred,HighlyPreferred,Ideal }
public sealed record SeniorStaffNeed(bool OperationallyConsidered,int? ActualPersonnel=null,StaffWorkloadNeed? Workload=null,
    bool ApprovedOneWorkerException=false,bool OrganizedTravel=false,decimal? NetTravelBenefit=null,AtmosphereClassification? Atmosphere=null);

public static class SeniorStaffAiRules
{
    // TODO(PWR-SO-14): Actual operational need/lookback, financial affordability/substantial savings, candidate reputation/availability/
    // known reliability, emergency and tie-breaking, manager identity and shared multi-modifier composition. No hidden-report truth.
    public static decimal BaseProbability(CompanySize size,SeniorStaffPosition role)
    {
        decimal[] probabilities=size switch
        {
            CompanySize.Local=>new[]{.05m,.05m,.05m,.10m},CompanySize.Territorial=>new[]{.10m,.10m,.10m,.15m},
            CompanySize.Regional=>new[]{.25m,.20m,.25m,.20m},CompanySize.National=>new[]{.45m,.40m,.45m,.25m},
            CompanySize.Continental=>new[]{.65m,.60m,.65m,.30m},CompanySize.International=>new[]{.80m,.75m,.80m,.35m},
            CompanySize.Global=>new[]{.95m,.90m,.95m,.40m},_=>throw new ArgumentOutOfRangeException(nameof(size))
        };
        return Enum.IsDefined(role)?probabilities[(int)role]:throw new ArgumentOutOfRangeException(nameof(role));
    }
    public static decimal? PersonnelModifier(int actualCount,bool approvedOneWorkerException=false)=>actualCount switch
    {
        <0=>throw new ArgumentOutOfRangeException(nameof(actualCount)),0=>null,1 when !approvedOneWorkerException=>null,
        // One-worker exception has no approved modifier; use shared policy, not an assumed neutral.
        1=>throw new InvalidOperationException("One-worker exception probability modifier unresolved."),
        2=>-.50m,<=4=>0m,<=6=>.25m,_=>.50m
    };
    public static decimal WorkloadModifier(StaffWorkloadNeed workload)=>workload switch
    {StaffWorkloadNeed.None=>0m,StaffWorkloadNeed.Occasional=>.25m,StaffWorkloadNeed.Recurring=>.50m,_=>throw new ArgumentOutOfRangeException(nameof(workload))};
    public static TravelFinancialPreference TravelPreference(decimal netBenefit,bool substantialSavingsApproved)=>
        netBenefit<0m?TravelFinancialPreference.GenerallyAvoid:netBenefit==0m?TravelFinancialPreference.ConsiderOperationalBenefits:
        substantialSavingsApproved?TravelFinancialPreference.Prioritize:TravelFinancialPreference.ConsiderAppointment;
    public static decimal StoogeAtmosphereModifier(AtmosphereClassification atmosphere)=>atmosphere switch
    {
        AtmosphereClassification.Toxic=>1m,AtmosphereClassification.Terrible=>.80m,AtmosphereClassification.VeryPoor=>.60m,
        AtmosphereClassification.Poor=>.40m,AtmosphereClassification.BelowAverage=>.20m,AtmosphereClassification.Average=>0m,
        AtmosphereClassification.Good=>-.10m,AtmosphereClassification.VeryGood=>-.20m,AtmosphereClassification.Excellent=>-.30m,
        AtmosphereClassification.Exceptional=>-.50m,_=>throw new ArgumentOutOfRangeException(nameof(atmosphere))
    };
    public static IReadOnlyList<decimal> ManagementModifiers(SeniorStaffPosition role,IReadOnlySet<int> managementAttributes,bool profitableTravel)
    {
        if(!Enum.IsDefined(role))throw new ArgumentOutOfRangeException(nameof(role));
        var terms=role==SeniorStaffPosition.Stooge?
            new (int UID,decimal Modifier)[]{(99,.50m),(102,-.25m),(103,-.25m),(104,.25m),(27,.50m),(36,-.50m),(479,-.75m)}:
            new (int UID,decimal Modifier)[]{(99,-.25m),(102,.50m),(103,-.25m),(104,.25m),(108,.25m)};
        return Array.AsReadOnly(terms.Where(t=>managementAttributes.Contains(t.UID)&&
            !(role==SeniorStaffPosition.TravelOrganiser&&profitableTravel&&t.UID==103)).Select(t=>t.Modifier).ToArray());
    }
    // Null is no assessment, not an automatic appointment decision. Missing actual operational inputs
    // or the shared combination rule fail explicitly. Persist the monthly checkpoint in the owning simulator.
    public static decimal? MonthlyAssessment(SeniorStaffAppointments state,SeniorStaffPosition role,CompanySize size,
        bool alreadyProcessed,SeniorStaffNeed need,IReadOnlySet<int> managementAttributes,
        Func<decimal,IReadOnlyList<decimal>,decimal>? combine=null)
    {
        state=SeniorStaffAppointmentRules.Validate(state);
        decimal basis=BaseProbability(size,role);
        if(alreadyProcessed||state.Slots.Any(s=>s.Position==role)||!need.OperationallyConsidered)return null;
        var terms=new List<decimal>();
        bool profitable=false;
        switch(role)
        {
            case SeniorStaffPosition.SeniorRoadAgent:
            case SeniorStaffPosition.SeniorReferee:
                if(!need.ActualPersonnel.HasValue)throw new InvalidOperationException("Actual relevant personnel required.");
                decimal? personnel=PersonnelModifier(need.ActualPersonnel.Value,need.ApprovedOneWorkerException);
                if(!personnel.HasValue)return null;
                if(!need.Workload.HasValue)throw new InvalidOperationException("Actual classified workload required.");
                terms.Add(personnel.Value);terms.Add(WorkloadModifier(need.Workload.Value));break;
            case SeniorStaffPosition.TravelOrganiser:
                if(!need.OrganizedTravel)return null;
                if(!need.NetTravelBenefit.HasValue)throw new InvalidOperationException("Actual comparable financial projection required.");
                profitable=need.NetTravelBenefit.Value>0m;break;
            case SeniorStaffPosition.Stooge:
                if(!need.Atmosphere.HasValue)throw new InvalidOperationException("Actual company Atmosphere required.");
                terms.Add(StoogeAtmosphereModifier(need.Atmosphere.Value));break;
        }
        terms.AddRange(ManagementModifiers(role,managementAttributes,profitable));
        var active=terms.Where(t=>t!=0m).ToArray();
        decimal adjusted=active.Length switch
        {
            0=>basis,1=>basis*(1m+active[0]),
            _=>combine is null?throw new InvalidOperationException("Shared AI modifier composition unresolved."):combine(basis,Array.AsReadOnly(active))
        };
        return Math.Clamp(adjusted,0m,1m);
    }
    public static SeniorStaffCandidatePreference CandidatePreference(decimal effectiveness)=>LockerRoomAppointmentRules.Band(effectiveness) switch
    {0 or 1=>SeniorStaffCandidatePreference.Unsuitable,2=>SeniorStaffCandidatePreference.Emergency,3=>SeniorStaffCandidatePreference.Acceptable,
        4=>SeniorStaffCandidatePreference.Preferred,5=>SeniorStaffCandidatePreference.HighlyPreferred,_=>SeniorStaffCandidatePreference.Ideal};
    public static LockerRoomReviewPreference ReviewPreference(decimal effectiveness)=>LockerRoomAiRules.ReviewPreference(effectiveness);
    public static bool? ReviewDue(DateOnly? lastActualReview,DateOnly currentDate)=>LockerRoomAiRules.ReviewDue(lastActualReview,currentDate);
    public static bool? OrdinaryReplacement(SeniorStaffAppointment incumbent,DateOnly gameDate,decimal incumbentEffectiveness,
        decimal candidateEffectiveness,bool eligible,bool affordable,bool accepted)=>
        LockerRoomAiRules.OrdinaryReplacement(incumbent.Started,gameDate,incumbentEffectiveness,candidateEffectiveness,eligible,affordable,accepted);
    // Forced removals and roles no longer needed are separate from ordinary replacement. No automatic candidate ranking
    // weights, acceptance roll, or manager knowledge of actual hidden report truth is introduced.
}
