using PWR.Gameplay.Backstage;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Management;

public enum LockerRoomPosition { Leader, ChiefEnforcer }
// Runtime projections only; nullable dates and vacant slots do not prescribe Access types or sentinel values.
public sealed record LockerRoomAppointment(LockerRoomPosition Position,int Slot,int WorkerUID,DateOnly? Started);
public sealed record LockerRoomAppointments(int CompanyUID,IReadOnlyList<LockerRoomAppointment> Slots);
public sealed record LockerRoomWorker(int CompanyUID,int WorkerUID,int Age,decimal Respect,decimal Toughness,decimal Reputation,
    PrimaryPersonality? Personality,IReadOnlySet<int> Attributes,bool Contracted,bool Alive,bool PermanentlyDeparted,
    bool Present,bool Available);
public sealed record LockerRoomRoleEffect(int CompanyUID,int WorkerUID,LockerRoomPosition Position,decimal Effectiveness,bool Present,bool Available);
public sealed record LockerRoomAtmosphere(decimal Leaders,decimal Enforcers,IReadOnlyList<InfluenceNotice> Notices)
{
    public decimal Total=>Leaders+Enforcers;
}

public static class LockerRoomAppointmentRules
{
    // TODO(PWR-LR-01): Verify existing slots, vacancy sentinel, authoritative contract/worker mappings and transactions.
    // TODO(PWR-LR-02): Persist actual appointment dates, legacy date handling and AI processing checkpoints.
    // TODO(PWR-LR-03): Bind acceptance, resignations, removal and actual appointment notifications.
    // TODO(PWR-LR-04): Use shared 016D relationship suitability resolver, authoritative coworker scope and invalidation.
    // TODO(PWR-LR-14): Windows build, rule tests, actual MDB save/load, UI and AI/player parity verification.
    // TODO(PWR-LR-05): Bind ongoing derived influences to actual roster/show snapshots and existing UI.
    public static int Capacity(LockerRoomPosition position)=>position switch
    {
        LockerRoomPosition.Leader=>5,LockerRoomPosition.ChiefEnforcer=>3,_=>throw new ArgumentOutOfRangeException(nameof(position))
    };
    public static LockerRoomAppointments Validate(LockerRoomAppointments state)
    {
        if(state.CompanyUID<=0||state.Slots.Any(s=>s.WorkerUID<=0||s.Slot<1||s.Slot>Capacity(s.Position))||
            state.Slots.Select(s=>(s.Position,s.Slot)).Distinct().Count()!=state.Slots.Count||
            state.Slots.Select(s=>(s.Position,s.WorkerUID)).Distinct().Count()!=state.Slots.Count)
            throw new ArgumentException("Invalid company appointment slots.");
        return state with {Slots=Array.AsReadOnly(state.Slots.ToArray())};
    }
    private static readonly int[] LeaderAttributes={1,3,7,24,25,34,36,61,138};
    private static readonly int[] EnforcerAttributes={25,34,61,72,79};
    public static int QualifyingCount(LockerRoomPosition position,IReadOnlySet<int> ids)=>
        (position switch {LockerRoomPosition.Leader=>LeaderAttributes,LockerRoomPosition.ChiefEnforcer=>EnforcerAttributes,
            _=>throw new ArgumentOutOfRangeException(nameof(position))}).Count(ids.Contains);
    public static bool Disqualifying(PrimaryPersonality? p)=>p is PrimaryPersonality.Troublemaker or PrimaryPersonality.Agitator
        or PrimaryPersonality.Bully or PrimaryPersonality.Wild or PrimaryPersonality.Scumbag;
    private static void CheckWorker(LockerRoomWorker worker)
    {
        if(worker.CompanyUID<=0||worker.WorkerUID<=0||worker.Age<0||
            worker.Personality.HasValue&&!Enum.IsDefined(worker.Personality.Value))throw new ArgumentException("Invalid worker projection.");
        BackstageInfluenceRules.Score(worker.Respect);BackstageInfluenceRules.Score(worker.Toughness);
        BackstageInfluenceRules.Score(worker.Reputation);
    }
    public static bool RetainsQualification(int companyUID,LockerRoomPosition position,LockerRoomWorker worker)
    {
        CheckWorker(worker);Capacity(position);
        return companyUID==worker.CompanyUID&&worker.Contracted&&worker.Alive&&!worker.PermanentlyDeparted&&
            !Disqualifying(worker.Personality)&&QualifyingCount(position,worker.Attributes)>0;
    }
    public static bool Eligible(int companyUID,LockerRoomPosition position,LockerRoomWorker worker,SeniorStaffAppointments? seniorStaff=null)=>
        RetainsQualification(companyUID,position,worker)&&(seniorStaff is null||SeniorStaffAppointmentRules.CanHoldConflictingRole(companyUID,worker.WorkerUID,seniorStaff))&&worker.Age>=25&&
        worker.Respect>=(position==LockerRoomPosition.Leader?65m:60m);
    // TODO(PWR-SO-02): Actual appointment operations supply complete company seniorStaff snapshot for reverse-direction Stooge exclusion.
    // Exact slot replacement is all-or-nothing; refusal/pending acceptance preserves the incumbent.
    public static LockerRoomAppointments Appoint(LockerRoomAppointments state,LockerRoomPosition position,int slot,
        LockerRoomWorker worker,bool accepted,DateOnly date,SeniorStaffAppointments? seniorStaff=null)
    {
        state=Validate(state);
        if(slot<1||slot>Capacity(position)||!Eligible(state.CompanyUID,position,worker,seniorStaff)||
            state.Slots.Any(s=>s.Position==position&&s.WorkerUID==worker.WorkerUID&&s.Slot!=slot))
            throw new InvalidOperationException("Worker is not eligible for this appointment.");
        if(!accepted||state.Slots.Any(s=>s.Position==position&&s.Slot==slot&&s.WorkerUID==worker.WorkerUID))return state;
        return Validate(state with {Slots=state.Slots.Where(s=>s.Position!=position||s.Slot!=slot)
            .Append(new(position,slot,worker.WorkerUID,date)).ToArray()});
    }
    public static LockerRoomAppointments Remove(LockerRoomAppointments state,LockerRoomPosition position,int slot)
    {
        state=Validate(state);
        if(slot<1||slot>Capacity(position))throw new ArgumentOutOfRangeException(nameof(slot));
        return Validate(state with {Slots=state.Slots.Where(s=>s.Position!=position||s.Slot!=slot).ToArray()});
    }
    public static LockerRoomAppointments Maintain(LockerRoomAppointments state,IReadOnlyDictionary<int,LockerRoomWorker> actualWorkers)
    {
        state=Validate(state);
        // Missing or cross-company projection is a mapping error, not permanent departure.
        return Validate(state with {Slots=state.Slots.Where(s=>RetainsQualification(state.CompanyUID,s.Position,
            ActualWorker(state.CompanyUID,s.WorkerUID,actualWorkers))).ToArray()});
    }
    private static LockerRoomWorker ActualWorker(int company,int uid,IReadOnlyDictionary<int,LockerRoomWorker> workers)=>
        workers.TryGetValue(uid,out var w)&&w.WorkerUID==uid&&w.CompanyUID==company?w:
        throw new InvalidOperationException("Missing authoritative appointed worker.");
    public static decimal Suitability(int count)=>count>0?50m+Math.Min(count,5)*10m:throw new InvalidOperationException("Ineligible worker.");
    public static decimal Effectiveness(LockerRoomPosition position,LockerRoomWorker worker,decimal relationshipScore)
    {
        if(!RetainsQualification(worker.CompanyUID,position,worker))throw new InvalidOperationException("Ineligible worker.");
        decimal a=Suitability(QualifyingCount(position,worker.Attributes)),r=BackstageInfluenceRules.Score(relationshipScore);
        return Math.Clamp(position==LockerRoomPosition.Leader?
            .40m*a+.40m*worker.Respect+.20m*r:
            .40m*a+.30m*worker.Respect+.20m*worker.Toughness+.10m*r,0m,100m);
    }
    public static IReadOnlyList<LockerRoomRoleEffect> Effects(LockerRoomAppointments state,
        IReadOnlyDictionary<int,LockerRoomWorker> actualWorkers,Func<LockerRoomWorker,decimal> relationshipScore)
    {
        state=Validate(state);
        var rows=state.Slots.Select(s=>(Slot:s,Worker:ActualWorker(state.CompanyUID,s.WorkerUID,actualWorkers))).ToArray();
        // A dual appointee uses one shared relationship evaluation.
        var relationships=rows.Select(x=>x.Worker).DistinctBy(w=>w.WorkerUID).ToDictionary(w=>w.WorkerUID,relationshipScore);
        return Array.AsReadOnly(rows.Select(x=>new LockerRoomRoleEffect(state.CompanyUID,x.Worker.WorkerUID,x.Slot.Position,
            Effectiveness(x.Slot.Position,x.Worker,relationships[x.Worker.WorkerUID]),x.Worker.Present,x.Worker.Available)).ToArray());
    }
    public static int Band(decimal effectiveness)=>BackstageInfluenceRules.Score(effectiveness) switch
    {<=40m=>0,<=50m=>1,<=60m=>2,<=70m=>3,<=80m=>4,<=90m=>5,_=>6};
    public static decimal Contribution(LockerRoomPosition position,decimal effectiveness)=>
        (position switch {LockerRoomPosition.Leader=>new[]{-3m,-2m,0m,1m,2m,3m,4m},
            LockerRoomPosition.ChiefEnforcer=>new[]{-2m,-1m,0m,.5m,1m,1.5m,2m},
            _=>throw new ArgumentOutOfRangeException(nameof(position))})[Band(effectiveness)];
    internal static LockerRoomRoleEffect[] CheckedEffects(int company,IEnumerable<LockerRoomRoleEffect> effects)
    {
        var rows=effects.ToArray();
        if(company<=0||rows.Any(r=>r.CompanyUID!=company||r.WorkerUID<=0||!Enum.IsDefined(r.Position)||
                r.Effectiveness is <0m or >100m)||
            rows.Select(r=>(r.WorkerUID,r.Position)).Distinct().Count()!=rows.Length||
            Enum.GetValues<LockerRoomPosition>().Any(p=>rows.Count(r=>r.Position==p)>Capacity(p)))
            throw new ArgumentException("Invalid company role effects.");
        return rows;
    }
    public static LockerRoomAtmosphere Atmosphere(int company,IEnumerable<LockerRoomRoleEffect> effects,IReadOnlySet<int> includedWorkers)
    {
        var selected=CheckedEffects(company,effects).Where(r=>includedWorkers.Contains(r.WorkerUID))
            .Select(r=>(Role:r,Points:Contribution(r.Position,r.Effectiveness)))
            .GroupBy(r=>r.Role.WorkerUID)
            .Select(g=>g.OrderByDescending(r=>Math.Abs(r.Points)).ThenBy(r=>r.Role.Position==LockerRoomPosition.Leader?0:1).First())
            .ToArray();
        var notices=new List<InfluenceNotice>();
        decimal Total(LockerRoomPosition p)
        {
            var weights=p==LockerRoomPosition.Leader?new[]{1m,.75m,.50m,.25m,.10m}:new[]{1m,.50m,.25m};
            var rows=selected.Where(x=>x.Role.Position==p).ToArray();
            decimal total=0m;
            foreach(int sign in new[]{1,-1})
            {
                var ranked=rows.Where(x=>Math.Sign(x.Points)==sign).OrderByDescending(x=>Math.Abs(x.Points)).ToArray();
                if(ranked.Length==0)continue;
                total+=ranked.Select((x,i)=>x.Points*weights[i]).Sum();
                string role=p==LockerRoomPosition.Leader?"Locker Room Leaders":"Chief Enforcers";
                notices.Add(new(sign>0,$"The company's {role} are having a {(sign>0?"positive":"negative")} influence backstage.",
                    Array.AsReadOnly(ranked.Select(x=>x.Role.WorkerUID).ToArray())));
            }
            return total;
        }
        decimal leaders=Total(LockerRoomPosition.Leader),enforcers=Total(LockerRoomPosition.ChiefEnforcer);
        return new(leaders,enforcers,notices.AsReadOnly());
    }
}

// Shared 016D/016C reference values for already-resolved coworker contributions.
// Uses existing personal/professional category codes; no new relationship classification or persistence.
public static class BackstageRelationshipSuitabilityRules
{
    private static readonly decimal[] Personal={50,75,80,90,100,100,30,20,10,0};
    private static readonly decimal[] Professional={50,75,90,95,100,65,50,30,15,0};
    public static decimal ClassificationScore(RelationshipCategory category,int code)
    {
        var scores=category switch {RelationshipCategory.Personal=>Personal,RelationshipCategory.Professional=>Professional,
            _=>throw new ArgumentException("Only a resolved personal or professional contribution is applicable.")};
        return code>=0&&code<scores.Length?scores[code]:throw new ArgumentOutOfRangeException(nameof(code));
    }
    // Caller provides one contribution per applicable colleague using the authoritative 016D selection
    // (serious hostile Personal/Professional relationships take precedence). Do not infer it from ordinary points.
    public static decimal Mean(IEnumerable<(int CoworkerUID,decimal Score)> resolved)
    {
        var rows=resolved.ToArray();
        if(rows.Any(r=>r.CoworkerUID<=0||r.Score is <0m or >100m)||rows.Select(r=>r.CoworkerUID).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Use one resolved contribution per applicable coworker.");
        return rows.Length==0?50m:rows.Average(r=>r.Score);
    }
}
