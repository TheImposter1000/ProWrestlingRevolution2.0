using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Workers;

namespace PWR.Gameplay.Backstage;

// Projection of global worldwide Perception, not company-relative recognition or contract Push. Domain only.
public enum BackstagePerception { Unknown,Recognisable,WellKnown,Star,MajorStar }
public enum BackstageView { EntireRoster,TonightsAttendees }
public enum RelationshipCategory { Family,Personal,Professional,Romantic,MentorProtege }
public sealed record BackstageWorker(int WorkerUID,string Name,bool InApplicableRoster,bool ActuallyAttending,
    PrimaryPersonality? Personality,decimal CompanyMorale,BackstagePerception? Perception);
public sealed record BackstageRelationship(int Worker1,int Worker2,byte Family,byte Personal,byte Professional,byte Romantic,bool MentorProtege);
public sealed record InfluenceNotice(bool Positive,string Description,IReadOnlyList<int> WorkerUIDs);
public sealed record PersonalityInfluence(int WorkerUID,decimal Base,decimal Weighted,InfluenceNotice? Notice);
public sealed record RelationshipInfluence(int Worker1,int Worker2,RelationshipCategory Category,decimal Points,InfluenceNotice Notice);
public enum BackstagePolicy { NoDrugs,NoAlcohol,NoSmoking,ThreeHourArrival,StayUntilFinalMatch,Catering,Masseuse,Chiropractor,
    TransportationOrganized,TransportationPaid,HotelsOrganized,HotelsPaid,DressCode,NoOutsiders,DirtyDoctor,MedicalStaff,Security }
public enum PolicyIncidentCategory { Drugs,Alcohol,Smoking,LatenessOrPreparation,UnauthorizedEarlyDeparture,DressCode,UnauthorizedOutsiders,Other }
public sealed record PolicyDefinition(BackstagePolicy Policy,string Field,string Label,decimal Atmosphere,PolicyIncidentCategory? Incident,decimal IncidentModifier);
public sealed record BackstagePolicies(int CompanyUID,IReadOnlySet<BackstagePolicy> Enabled);
public sealed record PolicySaveResult(BackstagePolicies Policies,bool Changed);

public static class BackstageInfluenceRules
{
    // TODO(PWR-BS-01): Resolve shared 022 Attribute UIDs, hidden/permanent semantics and additional traits.
    // TODO(PWR-BS-02): Map worldwide Perception and company-specific Morale and actual roster/attendance, including nonwrestling personnel.
    // TODO(PWR-BS-03): Reconcile worker relationship identity and direction; existing five categories independent.
    // TODO(PWR-BS-04): Approve fractional classification boundaries; currently use upper-inclusive decimal ranges.
    public static decimal Score(decimal value)=>value is >=0m and <=100m?value:throw new ArgumentOutOfRangeException(nameof(value));
    public static int MoraleBand(decimal morale)=>Math.Max(0,(int)Math.Ceiling(Score(morale)/20m)-1);
    public static decimal PersonalityBase(PrimaryPersonality? personality,decimal morale,BackstagePerception? perception)
    {
        int band=MoraleBand(morale);
        if(perception.HasValue&&!Enum.IsDefined(perception.Value))throw new ArgumentOutOfRangeException(nameof(perception));
        return personality switch
        {
            null or PrimaryPersonality.Quiet or PrimaryPersonality.Driven or PrimaryPersonality.Unpredictable=>0m,
            PrimaryPersonality.Professional or PrimaryPersonality.Stalwart or PrimaryPersonality.FreeSpirit or PrimaryPersonality.Mediator=>1m,
            PrimaryPersonality.Lively or PrimaryPersonality.PartyAnimal or PrimaryPersonality.PeoplePerson or PrimaryPersonality.Irrepressible or PrimaryPersonality.Nurturing=>3m,
            PrimaryPersonality.Loner or PrimaryPersonality.Selfish or PrimaryPersonality.Wild or PrimaryPersonality.Arrogant or PrimaryPersonality.Pessimistic=>-1m,
            PrimaryPersonality.Troublemaker or PrimaryPersonality.Bully or PrimaryPersonality.Scumbag=>-3m,
            PrimaryPersonality.Relaxed=>band<2?0m:1m,
            PrimaryPersonality.Intense=>new decimal[]{-3,-1,0,1,3}[band],
            PrimaryPersonality.Prickly=>new decimal[]{-3,-3,0,1,1}[band],
            PrimaryPersonality.Insecure=>band>=2&&(perception is BackstagePerception.Star or BackstagePerception.MajorStar)?1m:-1m,
            PrimaryPersonality.Needy=>new decimal[]{-3,-1,-1,0,0}[band],
            PrimaryPersonality.Agitator=>new decimal[]{-3,-3,-1,-1,-1}[band],
            PrimaryPersonality.Grifter or PrimaryPersonality.Manipulative=>new decimal[]{-3,-1,0,0,0}[band],
            PrimaryPersonality.Resentful=>new decimal[]{-3,-3,-1,0,0}[band],
            _=>throw new ArgumentOutOfRangeException(nameof(personality))
        };
    }
    // 024 preserves the original five tiers and weighting, with the approved Unknown label.
    public static BackstagePerception FromWorldwidePerception(WorldwidePerception perception)=>perception switch
    {
        WorldwidePerception.Unknown=>BackstagePerception.Unknown,WorldwidePerception.Recognisable=>BackstagePerception.Recognisable,
        WorldwidePerception.WellKnown=>BackstagePerception.WellKnown,WorldwidePerception.Star=>BackstagePerception.Star,
        WorldwidePerception.MajorStar=>BackstagePerception.MajorStar,_=>throw new ArgumentOutOfRangeException(nameof(perception))
    };
    public static decimal PerceptionMultiplier(BackstagePerception? perception)=>perception switch
    {
        BackstagePerception.Unknown=>.50m,BackstagePerception.Recognisable=>.75m,
        null or BackstagePerception.WellKnown=>1m,BackstagePerception.Star=>1.25m,BackstagePerception.MajorStar=>1.50m,
        _=>throw new ArgumentOutOfRangeException(nameof(perception))
    };
    public static PersonalityInfluence Personality(BackstageWorker worker)
    {
        decimal basis=PersonalityBase(worker.Personality,worker.CompanyMorale,worker.Perception);
        decimal weighted=basis*PerceptionMultiplier(worker.Perception);
        // Describes influence only, never reveals the Attribute name or hidden flag.
        var notice=basis==0m?null:new InfluenceNotice(basis>0m,
            $"{worker.Name} has a {(Math.Abs(basis)==3m?"strongly":"mildly")} {(basis>0m?"positive":"negative")} influence backstage.",
            new[]{worker.WorkerUID});
        return new(worker.WorkerUID,basis,weighted,notice);
    }
    private static readonly decimal[] Family={0,1,1,1,.5m,1,.5m,.5m,1,1,.5m,.5m};
    private static readonly decimal[] Personal={0,.5m,1,2,3,3,-1,-2,-3,-4};
    private static readonly decimal[] Professional={0,.5m,1,2,3,1,0,-1,-2,-4};
    private static readonly decimal[] Romantic={0,2,2,1,-1,-1,-2};
    private static readonly string[] FamilyNames={"None","Parent & Child","Siblings","Half Siblings","Step Siblings","Grandparent & Grandchild","Uncle/Aunt & Nephew/Niece","Cousins","Step Parent & Step Child","Adoptive Parent & Child","In Laws","Other Relative"};
    private static readonly string[] PersonalNames={"None","Respect","Friendship","Strong Friendship","Best Friends","Loyalty","Dislike","Strong Dislike","Hatred","Bitter Rivals"};
    private static readonly string[] ProfessionalNames={"None","Professional Respect","Strong Professional Respect","Trusted Colleagues","Professional Loyalty","Friendly Competition","Professional Rivalry","Professional Distrust","Professional Resentment","Refuses to Work Together"};
    private static readonly string[] RomanticNames={"None","Married","Engaged","Dating","Divorced","Broken Up","Permanent Split"};
    public static decimal RelationshipPoints(RelationshipCategory category,int code)
    {
        var values=category switch
        {
            RelationshipCategory.Family=>Family,RelationshipCategory.Personal=>Personal,
            RelationshipCategory.Professional=>Professional,RelationshipCategory.Romantic=>Romantic,
            RelationshipCategory.MentorProtege=>new decimal[]{0,2},_=>throw new ArgumentOutOfRangeException(nameof(category))
        };
        return code>=0&&code<values.Length?values[code]:throw new ArgumentOutOfRangeException(nameof(code));
    }
    public static string RelationshipLabel(RelationshipCategory category,int code)
    {
        RelationshipPoints(category,code);
        return category switch
        {
            RelationshipCategory.Family=>FamilyNames[code],RelationshipCategory.Personal=>PersonalNames[code],
            RelationshipCategory.Professional=>ProfessionalNames[code],RelationshipCategory.Romantic=>RomanticNames[code],
            RelationshipCategory.MentorProtege=>code==0?"No":"Yes",_=>throw new ArgumentOutOfRangeException(nameof(category))
        };
    }
    public static IReadOnlyList<RelationshipInfluence> Relationships(IReadOnlyDictionary<int,BackstageWorker> included,
        IEnumerable<BackstageRelationship> relationships)
    {
        var result=new List<RelationshipInfluence>();
        // One category per unordered pair, tolerate exact duplicates, reject conflicting nonzero codes.
        var seen=new Dictionary<(int,int,RelationshipCategory),int>();
        foreach(var row in relationships)
        {
            if(row.Worker1<=0||row.Worker2<=0||row.Worker1==row.Worker2)throw new ArgumentException("Invalid relationship identity.");
            if(!included.TryGetValue(row.Worker1,out var a)||!included.TryGetValue(row.Worker2,out var b))continue;
            void Add(RelationshipCategory category,int code,string[] names)
            {
                decimal points=RelationshipPoints(category,code);
                if(code==0)return;
                var key=(Math.Min(a.WorkerUID,b.WorkerUID),Math.Max(a.WorkerUID,b.WorkerUID),category);
                if(seen.TryGetValue(key,out int previous))
                {
                    if(previous!=code)throw new InvalidOperationException("Conflicting relationship categories for worker pair.");
                    return;
                }
                seen.Add(key,code);
                if(points==0m)return;
                string description=category==RelationshipCategory.MentorProtege?
                    $"{a.Name} and {b.Name} have a mentor and protégé relationship.":
                    $"{a.Name} and {b.Name} have the {category.ToString().ToLowerInvariant()} relationship: {names[code]}.";
                result.Add(new(a.WorkerUID,b.WorkerUID,category,points,new(points>0m,description,new[]{a.WorkerUID,b.WorkerUID})));
            }
            Add(RelationshipCategory.Family,row.Family,FamilyNames);
            Add(RelationshipCategory.Personal,row.Personal,PersonalNames);
            Add(RelationshipCategory.Professional,row.Professional,ProfessionalNames);
            Add(RelationshipCategory.Romantic,row.Romantic,RomanticNames);
            Add(RelationshipCategory.MentorProtege,row.MentorProtege?1:0,new[]{"No","Yes"});
        }
        return result.AsReadOnly();
    }
    public static decimal RelationshipTotal(IEnumerable<RelationshipInfluence> rows)=>Math.Clamp(rows.Sum(r=>r.Points),-25m,25m);
}

public static class BackstagePolicyRules
{
    // TODO(PWR-BS-05): Verify original fields/defaults/identity; resolve imported No Drugs + Dirty Doctor conflicts.
    // TODO(PWR-BS-06): Integrate deferred expenses, health, travel/security, Addiction and Dirty Doctor effects.
    // TODO(PWR-BS-07): Integrate category-only policy probability factors with future incident combination/AI.
    public static IReadOnlyList<PolicyDefinition> Definitions {get;}=Array.AsReadOnly(new PolicyDefinition[]
    {
        new(BackstagePolicy.NoDrugs,"BackstageDrugs","No Drugs",0m,PolicyIncidentCategory.Drugs,-.50m),
        new(BackstagePolicy.NoAlcohol,"BackstageAlcohol","No Alcohol",0m,PolicyIncidentCategory.Alcohol,-.50m),
        new(BackstagePolicy.NoSmoking,"BackstageSmoking","No Smoking",0m,PolicyIncidentCategory.Smoking,-.50m),
        new(BackstagePolicy.ThreeHourArrival,"BackstagArrive","Three Hour Pre Show Arrival",-2m,PolicyIncidentCategory.LatenessOrPreparation,-.50m),
        new(BackstagePolicy.StayUntilFinalMatch,"BackstageLeave","Nobody Leaves Until Final Match",-2m,PolicyIncidentCategory.UnauthorizedEarlyDeparture,-.75m),
        new(BackstagePolicy.Catering,"BackstageCatering","Catering Provided",2m,null,0m),
        new(BackstagePolicy.Masseuse,"BackstageMassage","Masseuse Provided",1m,null,0m),
        new(BackstagePolicy.Chiropractor,"BackstageChiro","Chiropractor Provided",1m,null,0m),
        new(BackstagePolicy.TransportationOrganized,"BackstageTransport1","Transportation Organized",1m,null,0m),
        new(BackstagePolicy.TransportationPaid,"BackstageTransport2","Transportation Paid For",3m,null,0m),
        new(BackstagePolicy.HotelsOrganized,"BackstageHotel1","Hotels Organized",1m,null,0m),
        new(BackstagePolicy.HotelsPaid,"BackstageHotel2","Hotels Paid For",3m,null,0m),
        new(BackstagePolicy.DressCode,"BackstageDressCode","Dress Code Enforced",-1m,PolicyIncidentCategory.DressCode,-.25m),
        new(BackstagePolicy.NoOutsiders,"BackstageOutsiders","No Outsiders Allowed",-1m,PolicyIncidentCategory.UnauthorizedOutsiders,-.75m),
        new(BackstagePolicy.DirtyDoctor,"BackstageDirtyDoctors","Dirty Doctor Provided",0m,null,0m),
        new(BackstagePolicy.MedicalStaff,"MedicalStaffProvided","Medical Staff Provided",2m,null,0m),
        new(BackstagePolicy.Security,"BackstageSecurityProvided","Backstage Security Provided",1m,null,0m)
    });
    public static bool HasConflict(BackstagePolicies policies)=>policies.Enabled.Contains(BackstagePolicy.NoDrugs)&&policies.Enabled.Contains(BackstagePolicy.DirtyDoctor);
    public static void Validate(BackstagePolicies policies)
    {
        if(policies.CompanyUID<=0||policies.Enabled.Any(p=>!Enum.IsDefined(p))||HasConflict(policies))
            throw new InvalidOperationException("Invalid or conflicting Backstage Rules; reconcile imported records explicitly.");
    }
    public static BackstagePolicies Draft(BackstagePolicies current,BackstagePolicy policy,bool enabled)
    {
        if(current.CompanyUID<=0||current.Enabled.Any(p=>!Enum.IsDefined(p))||!Enum.IsDefined(policy))throw new ArgumentException("Invalid policy.");
        var next=current.Enabled.ToHashSet();
        if(enabled)
        {
            next.Add(policy);
            if(policy==BackstagePolicy.NoDrugs)next.Remove(BackstagePolicy.DirtyDoctor);
            if(policy==BackstagePolicy.DirtyDoctor)next.Remove(BackstagePolicy.NoDrugs);
        }
        else next.Remove(policy);
        return new(current.CompanyUID,next);
    }
    public static PolicySaveResult Save(BackstagePolicies current,BackstagePolicies draft)
    {
        Validate(draft);
        if(current.CompanyUID!=draft.CompanyUID)throw new InvalidOperationException("Company identity mismatch.");
        return new(new(draft.CompanyUID,draft.Enabled.ToHashSet()),!current.Enabled.SetEquals(draft.Enabled));
    }
    public static decimal Atmosphere(BackstagePolicies policies)
    {
        Validate(policies);return Definitions.Where(d=>policies.Enabled.Contains(d.Policy)).Sum(d=>d.Atmosphere);
    }
    public static decimal IncidentModifier(BackstagePolicies policies,PolicyIncidentCategory category)
    {
        Validate(policies);
        if(!Enum.IsDefined(category))throw new ArgumentOutOfRangeException(nameof(category));
        return Definitions.Where(d=>d.Incident==category&&policies.Enabled.Contains(d.Policy)).Sum(d=>d.IncidentModifier);
    }
}
