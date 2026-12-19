using PWR.Gameplay.Attributes;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Management;

// Logical projections, not proposed Access columns. Actual identity, contract and dates supplied by owner.
public sealed record MoraleOfficerAppointment(int CompanyUID,int? WorkerUID,DateOnly? Started);
public sealed record MoraleOfficerEffect(int CompanyUID,int WorkerUID,decimal Effectiveness,bool Present,bool Available);
public sealed record MoraleOfficerOffer(MoraleOfficerAppointment Appointment,bool Processed,bool Accepted,bool Changed);
public sealed record MoraleOfficerCoordination(string Origin,DateOnly Date,BackstageActivity Activity,MoraleOfficerEffect Officer,bool ActuallyCoordinated);
public enum OfficerActivityCircumstance { MinorDissatisfaction,DecliningUnity,MeaningfulAchievement,IntegrationOrCooperationDifficulty,MajorCompanyAchievement }

public static class MoraleOfficerRules
{
    // TODO(PWR-OFF-01): Verify tblCompanyPower.MoraleOfficer, vacancy, company worker/contract/primary mappings and starting data.
    // TODO(PWR-OFF-02): Actual acceptance, resignation (Control Freak), dates, atomic appointment/reaction and checkpoint identity.
    // TODO(PWR-OFF-03): Authoritative 016D coworker selection/hostile precedence, relevant scope, 026 Morale and invalidation.
    // TODO(PWR-OFF-04): Actual roster/show availability, derived presentation and authoritative role snapshot.
    // TODO(PWR-OFF-05): Activity authorization, costs, eligibility, repetition, actual completed coordination and transactional storage.
    // TODO(PWR-OFF-06): Meaningful recommendation trigger/identity, factual circumstance, unsuitable recommendation selection and approval.
    // TODO(PWR-OFF-12): Windows compilation/tests, WPF/AI/Email/News/MDB save/load, settings and parity.
    public static MoraleOfficerAppointment Validate(MoraleOfficerAppointment state)
    {
        if(state.CompanyUID<=0||state.WorkerUID is <=0||(!state.WorkerUID.HasValue&&state.Started.HasValue))
            throw new ArgumentException("Invalid Morale Officer appointment.");
        return state;
    }
    private static bool Basic(int company,LockerRoomWorker worker)
    {
        if(company<=0||worker.CompanyUID<=0||worker.WorkerUID<=0||worker.Age<0||
            !worker.Personality.HasValue||!Enum.IsDefined(worker.Personality.Value))
            throw new ArgumentException("Actual worker and unique valid primary personality required.");
        // Semantic primary projection is authoritative. If the supplied Attribute set includes primary
        // assignments, reject malformed or inconsistent projections rather than treating them as support.
        var primaries=worker.Attributes.Where(uid=>WorkerAttributeRegistry.Get(uid).Primary).ToArray();
        if(primaries.Length>1||primaries.Length==1&&!string.Equals(WorkerAttributeRegistry.Get(primaries[0]).Name.Replace(" ",""),worker.Personality.Value.ToString(),StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Conflicting primary personality projection.");
        return worker.CompanyUID==company&&worker.Contracted&&worker.Alive&&!worker.PermanentlyDeparted;
    }
    public static int SupportingCount(IReadOnlySet<int> attributes)=>new[]{34,48,138}.Count(attributes.Contains);
    public static decimal SupportingSuitability(IReadOnlySet<int> attributes)=>new[]{50m,70m,85m,100m}[SupportingCount(attributes)];
    private static bool QualifyingPrimary(PrimaryPersonality p)=>p is PrimaryPersonality.Professional or PrimaryPersonality.Relaxed or
        PrimaryPersonality.Lively or PrimaryPersonality.PartyAnimal or PrimaryPersonality.PeoplePerson or PrimaryPersonality.Irrepressible or
        PrimaryPersonality.Nurturing or PrimaryPersonality.Mediator;
    public static bool RetainsQualification(int company,LockerRoomWorker worker)=>Basic(company,worker)&&
        !LockerRoomAppointmentRules.Disqualifying(worker.Personality)&&
        (QualifyingPrimary(worker.Personality!.Value)||SupportingCount(worker.Attributes)>0);
    public static bool Eligible(int company,LockerRoomWorker worker,SeniorStaffAppointments seniorStaff)
    {
        bool compatible=SeniorStaffAppointmentRules.CanHoldConflictingRole(company,worker.WorkerUID,seniorStaff);
        return RetainsQualification(company,worker)&&worker.Age>=18&&compatible;
    }
    // Call only for a concluded actual offer; a pending offer does not commit a result or remove the incumbent.
    public static MoraleOfficerOffer Offer(MoraleOfficerAppointment state,LockerRoomWorker candidate,SeniorStaffAppointments seniorStaff,
        bool accepted,DateOnly date,string actualOrigin,IReadOnlySet<string> processedOrigins)
    {
        state=Validate(state);
        if(string.IsNullOrWhiteSpace(actualOrigin))throw new ArgumentException("Actual offer identity required.");
        if(processedOrigins.Contains(actualOrigin))return new(state,false,false,false);
        ValidateCompatibility(state,seniorStaff);
        if(!Eligible(state.CompanyUID,candidate,seniorStaff))throw new InvalidOperationException("Ineligible candidate.");
        if(state.WorkerUID==candidate.WorkerUID)return new(state,false,false,false);
        if(!accepted)return new(state,true,false,false);
        return new(new(state.CompanyUID,candidate.WorkerUID,date),true,true,true);
    }
    public static MoraleOfficerAppointment ValidateCompatibility(MoraleOfficerAppointment state,SeniorStaffAppointments seniorStaff)
    {
        state=Validate(state);seniorStaff=SeniorStaffAppointmentRules.Validate(seniorStaff);
        if(seniorStaff.CompanyUID!=state.CompanyUID)throw new ArgumentException("Company mismatch.");
        if(state.WorkerUID.HasValue&&!SeniorStaffAppointmentRules.CanHoldConflictingRole(state.CompanyUID,state.WorkerUID.Value,seniorStaff))
            throw new InvalidOperationException("Stooge and Morale Officer are incompatible.");
        return state;
    }
    // Removal concerns only this appointment, not employment, historic reactions or activity factors.
    public static MoraleOfficerAppointment Remove(MoraleOfficerAppointment state)=>new(Validate(state).CompanyUID,null,null);
    public static MoraleOfficerAppointment Maintain(MoraleOfficerAppointment state,LockerRoomWorker? actualWorker,SeniorStaffAppointments seniorStaff)
    {
        state=ValidateCompatibility(state,seniorStaff);
        if(!state.WorkerUID.HasValue)return state;
        if(actualWorker is null||actualWorker.WorkerUID!=state.WorkerUID||actualWorker.CompanyUID!=state.CompanyUID)
            throw new InvalidOperationException("Missing authoritative appointed worker.");
        return RetainsQualification(state.CompanyUID,actualWorker)?state:Remove(state);
    }
    public static decimal PersonalitySuitability(PrimaryPersonality p)=>p switch
    {
        PrimaryPersonality.PeoplePerson or PrimaryPersonality.Irrepressible or PrimaryPersonality.Nurturing=>100m,
        PrimaryPersonality.Lively or PrimaryPersonality.Mediator=>90m,
        PrimaryPersonality.Professional or PrimaryPersonality.Relaxed=>80m,
        PrimaryPersonality.Stalwart or PrimaryPersonality.PartyAnimal=>70m,
        PrimaryPersonality.Quiet or PrimaryPersonality.Driven or PrimaryPersonality.FreeSpirit=>60m,
        PrimaryPersonality.Intense or PrimaryPersonality.Loner or PrimaryPersonality.Insecure or PrimaryPersonality.Needy or PrimaryPersonality.Unpredictable=>40m,
        PrimaryPersonality.Prickly or PrimaryPersonality.Selfish or PrimaryPersonality.Grifter or PrimaryPersonality.Arrogant or
            PrimaryPersonality.Manipulative or PrimaryPersonality.Resentful or PrimaryPersonality.Pessimistic=>20m,
        _=>throw new ArgumentException("Invalid or disqualified primary personality.")
    };
    public static decimal Effectiveness(LockerRoomWorker worker,decimal resolvedRelationshipScore,MoraleSnapshot morale)
    {
        if(!RetainsQualification(worker.CompanyUID,worker)||morale.CompanyUID!=worker.CompanyUID)
            throw new ArgumentException("Eligible worker and actual company's Morale required.");
        return .40m*PersonalitySuitability(worker.Personality!.Value)+.20m*SupportingSuitability(worker.Attributes)+
            .30m*BackstageInfluenceRules.Score(resolvedRelationshipScore)+.10m*morale.For(worker.WorkerUID);
    }
    public static MoraleOfficerEffect? Effect(MoraleOfficerAppointment state,LockerRoomWorker? actualWorker,SeniorStaffAppointments seniorStaff,
        Func<LockerRoomWorker,decimal> resolvedRelationshipScore,MoraleSnapshot morale)
    {
        state=ValidateCompatibility(state,seniorStaff);
        if(morale.CompanyUID!=state.CompanyUID)throw new ArgumentException("Company Morale mismatch.");
        if(!state.WorkerUID.HasValue)return null;
        if(actualWorker is null||actualWorker.WorkerUID!=state.WorkerUID||actualWorker.CompanyUID!=state.CompanyUID)
            throw new ArgumentException("Actual appointed worker required.");
        return new(state.CompanyUID,actualWorker.WorkerUID,Effectiveness(actualWorker,resolvedRelationshipScore(actualWorker),morale),
            actualWorker.Present,actualWorker.Available);
    }
    internal static void CheckEffect(int company,MoraleOfficerEffect? officer)
    {
        if(company<=0||officer is not null&&(officer.CompanyUID!=company||officer.WorkerUID<=0||officer.Effectiveness is <0m or >100m))
            throw new ArgumentException("Use actual company's officer effect.");
    }
    public static decimal Contribution(decimal effectiveness)=>new[]{-5m,-3m,0m,1.5m,3m,4.5m,6m}[LockerRoomAppointmentRules.Band(effectiveness)];
    public static DirectAppointmentTerm? RawAtmosphere(int company,BackstageView view,IReadOnlySet<int> included,MoraleOfficerEffect? officer)
    {
        CheckEffect(company,officer);
        if(!Enum.IsDefined(view))throw new ArgumentOutOfRangeException(nameof(view));
        if(officer is null||!included.Contains(officer.WorkerUID)||view==BackstageView.TonightsAttendees&&(!officer.Present||!officer.Available))return null;
        decimal points=Contribution(officer.Effectiveness);
        return points==0m?null:new(company,officer.WorkerUID,DirectAtmosphereRole.MoraleOfficer,points,
            points>0m?"The Morale Officer is having a positive influence backstage.":"The Morale Officer is struggling to improve backstage morale.");
    }
    public static decimal ActivityModifier(decimal effectiveness)=>new[]{-.20m,-.10m,0m,.10m,.20m,.30m,.40m}[LockerRoomAppointmentRules.Band(effectiveness)];
    public static FactorTerms ActivityTerms(int company,string origin,DateOnly date,BackstageActivity activity,MoraleOfficerCoordination? coordination)
    {
        var terms=BackstageFactorRules.ActivityTerms(activity);
        if(company<=0||string.IsNullOrWhiteSpace(origin))throw new ArgumentException("Actual activity origin required.");
        if(coordination is null)return terms;
        CheckEffect(company,coordination.Officer);
        if(coordination.Origin!=origin||coordination.Date!=date||coordination.Activity!=activity)
            throw new ArgumentException("Coordination must refer to the actual completed activity.");
        return coordination.ActuallyCoordinated&&coordination.Officer.Available?
            terms with {Points=terms.Points*(1m+ActivityModifier(coordination.Officer.Effectiveness))}:terms;
    }
    public static BackstageActivity RecommendedActivity(OfficerActivityCircumstance circumstance)=>circumstance switch
    {
        OfficerActivityCircumstance.MinorDissatisfaction=>BackstageActivity.WorkerFood,
        OfficerActivityCircumstance.DecliningUnity=>BackstageActivity.WorkerGathering,
        OfficerActivityCircumstance.MeaningfulAchievement=>BackstageActivity.WorkerCelebration,
        OfficerActivityCircumstance.IntegrationOrCooperationDifficulty=>BackstageActivity.TeamBuilding,
        OfficerActivityCircumstance.MajorCompanyAchievement=>BackstageActivity.MajorCelebration,
        _=>throw new ArgumentOutOfRangeException(nameof(circumstance))
    };
    public static decimal RecommendationAccuracy(decimal effectiveness)=>BackstageInfluenceRules.Score(effectiveness) switch
    {<=20m=>.20m,<=40m=>.40m,<=60m=>.60m,<=80m=>.80m,<=90m=>.90m,_=>.95m};
}
