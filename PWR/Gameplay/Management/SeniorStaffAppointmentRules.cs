using PWR.Gameplay.Backstage;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Attributes;

namespace PWR.Gameplay.Management;

// Logical role identities, not Access lookup codes or proposed new tables.
public enum SeniorStaffPosition { SeniorProducer, SeniorReferee, TravelOrganiser, Stooge }
public sealed record SeniorStaffAppointment(SeniorStaffPosition Position,int WorkerUID,DateOnly? Started);
public sealed record SeniorStaffAppointments(int CompanyUID,IReadOnlyList<SeniorStaffAppointment> Slots);
public sealed record SeniorStaffConflictSnapshot(LockerRoomAppointments LockerRoom,int? HeadOfTalentRelationsUID,int? MoraleOfficerUID);
public sealed record SeniorStaffWorker(LockerRoomWorker Worker,decimal Psychology,decimal Experience,decimal Refereeing,
    bool ProducerRole,bool RefereeRole,decimal? OverallBehaviour);
public sealed record SeniorStaffRoleEffect(int CompanyUID,int WorkerUID,SeniorStaffPosition Position,decimal Effectiveness,bool Present,bool Available);
public sealed record SeniorStaffOffer(SeniorStaffAppointments Appointments,bool Processed,bool Accepted,bool Changed,MoraleEvent? RefusalMorale);

public static class SeniorStaffAppointmentRules
{
    // TODO(PWR-TERM-01): Bind Producer/SeniorProducer to the inspected legacy role and appointment references; no new role codes.
    // TODO(PWR-SO-01): Verify slots/roles/contracts/primary personality/UID mappings and atomic replacement.
    // TODO(PWR-SO-02): Bind actual cross-section compatibility snapshots, including future 016D and independent Morale Officer.
    // TODO(PWR-SO-03): Actual approach consent/resignation, mandatory refusal event identity, hidden-safe feedback and starting data.
    // TODO(PWR-SO-04): Shared relationship suitability (including actual Head Booker) and verified 0–100 Overall Behaviour projection.
    // TODO(PWR-SO-05): Actual appointment dates, legacy tenure, monthly/quarterly checkpoints and lifecycle.
    // TODO(PWR-SO-15): Compile, run tests, actual UI/MDB/AI-player/save-load verification.
    public static SeniorStaffAppointments Validate(SeniorStaffAppointments state)
    {
        if(state.CompanyUID<=0||state.Slots.Any(s=>s.WorkerUID<=0||!Enum.IsDefined(s.Position))||
            state.Slots.Select(s=>s.Position).Distinct().Count()!=state.Slots.Count)
            throw new ArgumentException("Invalid company appointment slots.");
        return state with {Slots=Array.AsReadOnly(state.Slots.ToArray())};
    }
    // Reverse-direction guard for 016C and future 016D/016G appointment actions.
    public static bool CanHoldConflictingRole(int company,int workerUID,SeniorStaffAppointments senior)
    {
        senior=Validate(senior);
        if(company!=senior.CompanyUID||workerUID<=0)throw new ArgumentException("Use actual company appointment snapshot.");
        return !senior.Slots.Any(s=>s.Position==SeniorStaffPosition.Stooge&&s.WorkerUID==workerUID);
    }
    public static bool StoogeCompatible(int company,int workerUID,SeniorStaffConflictSnapshot conflicts)
    {
        var locker=LockerRoomAppointmentRules.Validate(conflicts.LockerRoom);
        if(company!=locker.CompanyUID||workerUID<=0||conflicts.HeadOfTalentRelationsUID is <=0||conflicts.MoraleOfficerUID is <=0)
            throw new ArgumentException("Use actual company appointment snapshot.");
        return !locker.Slots.Any(s=>s.WorkerUID==workerUID)&&conflicts.HeadOfTalentRelationsUID!=workerUID&&conflicts.MoraleOfficerUID!=workerUID;
    }
    public static SeniorStaffAppointments ValidateCompatibility(SeniorStaffAppointments state,SeniorStaffConflictSnapshot conflicts)
    {
        state=Validate(state);
        // Validate scope even if vacant. No guessed resolution of conflicting imported appointments.
        if(LockerRoomAppointmentRules.Validate(conflicts.LockerRoom).CompanyUID!=state.CompanyUID||
            conflicts.HeadOfTalentRelationsUID is <=0||conflicts.MoraleOfficerUID is <=0)throw new ArgumentException("Company mismatch or invalid appointment reference.");
        var stooge=state.Slots.SingleOrDefault(s=>s.Position==SeniorStaffPosition.Stooge);
        if(stooge is not null&&!StoogeCompatible(state.CompanyUID,stooge.WorkerUID,conflicts))
            throw new InvalidOperationException("Incompatible company appointments.");
        return state;
    }
    private static readonly int[] Producer={1,3,24,25,48,58,138,240,241,242,243,244,245,246,247,248,249,250,251,252,253};
    private static readonly int[] Referee={1,3,24,25,48,58,138,254,255,256,257,258,259,260,261,262,263,499,500};
    private static readonly int[] Travel={1,3,7,10,24,48,138};
    public static int QualifyingCount(SeniorStaffPosition position,IReadOnlySet<int> ids)=>
        (position switch {SeniorStaffPosition.SeniorProducer=>Producer,SeniorStaffPosition.SeniorReferee=>Referee,
            SeniorStaffPosition.TravelOrganiser=>Travel,_=>throw new ArgumentException("No qualifying-count suitability for this position.")}).Count(ids.Contains);
    private static bool Basic(int company,SeniorStaffWorker candidate)
    {
        var w=candidate.Worker;
        if(company<=0||w.CompanyUID<=0||w.WorkerUID<=0||w.Age<0||
            w.Personality.HasValue&&!Enum.IsDefined(w.Personality.Value))
            throw new ArgumentException("Invalid employee projection.");
        return w.CompanyUID==company&&w.Contracted&&w.Alive&&!w.PermanentlyDeparted;
    }
    private static bool CountQualification(SeniorStaffPosition position,SeniorStaffWorker candidate)=>
        !LockerRoomAppointmentRules.Disqualifying(candidate.Worker.Personality)&&QualifyingCount(position,candidate.Worker.Attributes)>0&&
        (position!=SeniorStaffPosition.SeniorProducer||candidate.ProducerRole)&&
        (position!=SeniorStaffPosition.SeniorReferee||candidate.RefereeRole);
    public static bool CanApproach(int company,SeniorStaffPosition position,SeniorStaffWorker candidate,SeniorStaffConflictSnapshot conflicts)
    {
        if(!Enum.IsDefined(position)||conflicts.LockerRoom.CompanyUID!=company)throw new ArgumentException("Invalid position or company.");
        if(!Basic(company,candidate))return false;
        var w=candidate.Worker;
        // Hidden Not A Snitch is intentionally not an approach filter. It forces refusal at the actual offer.
        if(position==SeniorStaffPosition.Stooge)return w.Age>=18&&StoogeCompatible(company,w.WorkerUID,conflicts);
        if(!CountQualification(position,candidate))return false;
        return position switch
        {
            SeniorStaffPosition.SeniorProducer=>w.Age>=30&&BackstageInfluenceRules.Score(candidate.Psychology)>=70m&&
                BackstageInfluenceRules.Score(candidate.Experience)>=70m&&BackstageInfluenceRules.Score(w.Respect)>=60m,
            SeniorStaffPosition.SeniorReferee=>w.Age>=25&&BackstageInfluenceRules.Score(candidate.Refereeing)>=75m&&BackstageInfluenceRules.Score(w.Respect)>=50m,
            SeniorStaffPosition.TravelOrganiser=>w.Age>=21,
            _=>false
        };
    }
    public static bool RetainsQualification(int company,SeniorStaffPosition position,SeniorStaffWorker candidate)
    {
        if(!Enum.IsDefined(position))throw new ArgumentOutOfRangeException(nameof(position));
        return Basic(company,candidate)&&(position==SeniorStaffPosition.Stooge?
            !candidate.Worker.Attributes.Contains(131):CountQualification(position,candidate));
    }
    // The owning appointment service supplies an actual, unique approach identity plus ordinary acceptance.
    // Persist returned state and refusal incident/checkpoint atomically. No action on UI highlight or reload.
    public static SeniorStaffOffer Offer(SeniorStaffAppointments state,SeniorStaffConflictSnapshot conflicts,SeniorStaffPosition position,
        SeniorStaffWorker candidate,bool accepted,DateOnly date,string actualApproachOrigin,IReadOnlySet<string> processedOrigins)
    {
        state=ValidateCompatibility(state,conflicts);
        if(string.IsNullOrWhiteSpace(actualApproachOrigin))throw new ArgumentException("Actual offer identity required.");
        if(processedOrigins.Contains(actualApproachOrigin))return new(state,false,false,false,null);
        if(!CanApproach(state.CompanyUID,position,candidate,conflicts))throw new InvalidOperationException("Worker cannot be appointed to this position.");
        int uid=candidate.Worker.WorkerUID;
        if(state.Slots.Any(s=>s.Position==position&&s.WorkerUID==uid))return new(state,false,false,false,null);
        if(position==SeniorStaffPosition.Stooge&&candidate.Worker.Attributes.Contains(131))
        {
            var reaction=MoraleEventAdapters.Candidate(actualApproachOrigin,"Stooge approach","Unhappy with being approached to become a Stooge",
                MoraleSourceRules.Standard(-5m),date,true,true);
            return new(state,true,false,false,reaction);
        }
        if(!accepted)return new(state,true,false,false,null);
        var next=ValidateCompatibility(state with {Slots=state.Slots.Where(s=>s.Position!=position)
            .Append(new(position,uid,date)).ToArray()},conflicts);
        return new(next,true,true,true,null);
    }
    public static SeniorStaffAppointments Remove(SeniorStaffAppointments state,SeniorStaffPosition position)
    {
        state=Validate(state);
        if(!Enum.IsDefined(position))throw new ArgumentOutOfRangeException(nameof(position));
        return Validate(state with {Slots=state.Slots.Where(s=>s.Position!=position).ToArray()});
    }
    public static SeniorStaffAppointments Maintain(SeniorStaffAppointments state,SeniorStaffConflictSnapshot conflicts,
        IReadOnlyDictionary<int,SeniorStaffWorker> actualWorkers)
    {
        state=ValidateCompatibility(state,conflicts);
        return Validate(state with {Slots=state.Slots.Where(s=>RetainsQualification(state.CompanyUID,s.Position,
            Actual(state.CompanyUID,s.WorkerUID,actualWorkers))).ToArray()});
    }
    private static SeniorStaffWorker Actual(int company,int uid,IReadOnlyDictionary<int,SeniorStaffWorker> workers)=>
        workers.TryGetValue(uid,out var w)&&w.Worker.WorkerUID==uid&&w.Worker.CompanyUID==company?w:
        throw new InvalidOperationException("Missing authoritative appointed worker.");
    public static decimal StoogeSuitability(IReadOnlySet<int> ids)
    {
        var terms=new (int UID,decimal Points)[]{(7,15m),(43,-15m),(48,10m),(74,15m),(130,25m),(449,-20m),(479,-15m)};
        return Math.Clamp(50m+terms.Where(t=>ids.Contains(t.UID)).Sum(t=>t.Points),0m,100m);
    }
    public static decimal Effectiveness(SeniorStaffPosition position,SeniorStaffWorker candidate,decimal relationshipScore,decimal? bookerRelationship=null)
    {
        var w=candidate.Worker;
        if(!RetainsQualification(w.CompanyUID,position,candidate))throw new InvalidOperationException("Ineligible worker.");
        return CalculateEffectiveness(position,candidate,relationshipScore,bookerRelationship);
    }
    // Candidate assessment does not use hidden Not A Snitch to block a valid approach.
    // Keep authoritative hidden calculation separate from AI-observable preferences and visible feedback.
    public static decimal CandidateEffectiveness(int company,SeniorStaffPosition position,SeniorStaffWorker candidate,
        SeniorStaffConflictSnapshot conflicts,decimal relationshipScore,decimal? bookerRelationship=null)
    {
        if(!CanApproach(company,position,candidate,conflicts))throw new InvalidOperationException("Worker cannot be considered for this position.");
        return CalculateEffectiveness(position,candidate,relationshipScore,bookerRelationship);
    }
    private static decimal CalculateEffectiveness(SeniorStaffPosition position,SeniorStaffWorker candidate,
        decimal relationshipScore,decimal? bookerRelationship)
    {
        var w=candidate.Worker;
        decimal r=BackstageInfluenceRules.Score(relationshipScore);
        decimal s=position==SeniorStaffPosition.Stooge?StoogeSuitability(w.Attributes):
            LockerRoomAppointmentRules.Suitability(QualifyingCount(position,w.Attributes));
        decimal Score(decimal value)=>BackstageInfluenceRules.Score(value);
        decimal Required(decimal? value,string missing)=>value.HasValue?Score(value.Value):throw new InvalidOperationException(missing);
        return Math.Clamp(position switch
        {
            SeniorStaffPosition.SeniorProducer=>.25m*Score(candidate.Psychology)+.25m*Score(candidate.Experience)+.15m*Score(w.Respect)+.25m*s+.10m*r,
            SeniorStaffPosition.SeniorReferee=>.50m*Score(candidate.Refereeing)+.15m*Score(w.Respect)+.25m*s+.10m*r,
            SeniorStaffPosition.TravelOrganiser=>.60m*s+.25m*Required(candidate.OverallBehaviour,"Authoritative Overall Behaviour required.")+.15m*r,
            SeniorStaffPosition.Stooge=>.40m*s+.40m*r+.20m*Required(bookerRelationship,"Actual Head Booker relationship required."),
            _=>throw new ArgumentOutOfRangeException(nameof(position))
        },0m,100m);
    }
    public static IReadOnlyList<SeniorStaffRoleEffect> Effects(SeniorStaffAppointments state,SeniorStaffConflictSnapshot conflicts,
        IReadOnlyDictionary<int,SeniorStaffWorker> workers,Func<SeniorStaffWorker,decimal> coworkerScore,Func<SeniorStaffWorker,decimal> bookerScore)
    {
        state=ValidateCompatibility(state,conflicts);
        var rows=state.Slots.Select(s=>(Slot:s,Worker:Actual(state.CompanyUID,s.WorkerUID,workers))).ToArray();
        var scores=rows.Select(x=>x.Worker).DistinctBy(x=>x.Worker.WorkerUID).ToDictionary(x=>x.Worker.WorkerUID,coworkerScore);
        return Array.AsReadOnly(rows.Select(x=>new SeniorStaffRoleEffect(state.CompanyUID,x.Slot.WorkerUID,x.Slot.Position,
            Effectiveness(x.Slot.Position,x.Worker,scores[x.Slot.WorkerUID],x.Slot.Position==SeniorStaffPosition.Stooge?bookerScore(x.Worker):null),
            x.Worker.Worker.Present,x.Worker.Worker.Available)).ToArray());
    }
    internal static SeniorStaffRoleEffect[] CheckedEffects(int company,IEnumerable<SeniorStaffRoleEffect> effects)
    {
        var rows=effects.ToArray();
        if(company<=0||rows.Any(r=>r.CompanyUID!=company||r.WorkerUID<=0||!Enum.IsDefined(r.Position)||r.Effectiveness is <0m or >100m)||
            rows.Select(r=>r.Position).Distinct().Count()!=rows.Length)throw new ArgumentException("Invalid company role effects.");
        return rows;
    }
}
