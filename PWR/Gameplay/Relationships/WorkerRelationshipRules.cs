using PWR.Gameplay.Backstage;
using PWR.Gameplay.Incidents;

namespace PWR.Gameplay.Relationships;

// Original category codes; do not use the internal contextual enums as physical database fields.
public enum FamilyRelationship : byte { None,ParentChild,Siblings,HalfSiblings,StepSiblings,GrandparentGrandchild,AuntUncleNieceNephew,Cousins,StepParentChild,AdoptiveParentChild,InLaws,OtherRelative }
public enum PersonalRelationship : byte { None,Respect,Friendship,StrongFriendship,BestFriends,Loyalty,Dislike,StrongDislike,Hatred,BitterRivals }
public enum ProfessionalRelationship : byte { None,ProfessionalRespect,StrongProfessionalRespect,TrustedColleagues,ProfessionalLoyalty,FriendlyCompetition,ProfessionalRivalry,ProfessionalDistrust,ProfessionalResentment,RefusesToWorkTogether }
public enum RomanticRelationship : byte { None,Married,Engaged,Dating,Divorced,BrokenUp,PermanentSplit }
public readonly record struct WorkerPair(int First,int Second)
{
    public static WorkerPair Of(int first,int second)
    {
        if(first<=0||second<=0||first==second)throw new ArgumentException("Two distinct permanent worker identities required.");
        return new(Math.Min(first,second),Math.Max(first,second));
    }
    public bool Contains(int worker)=>First==worker||Second==worker;
    public int Other(int worker)=>worker==First?Second:worker==Second?First:throw new ArgumentException("Worker not in pair.");
}
// FamilyRoleWorkerUID identifies the parent, grandparent, aunt/uncle etc. where the actual source establishes that direction.
public sealed record WorkerRelationship(WorkerPair Pair,FamilyRelationship Family,PersonalRelationship Personal,
    ProfessionalRelationship Professional,RomanticRelationship Romantic,int? FamilyRoleWorkerUID,int? MentorUID,
    int PersonalProgress,int ProfessionalProgress,int RomanticProgress)
{
    public BackstageRelationship Projection=>new(Pair.First,Pair.Second,(byte)Family,(byte)Personal,(byte)Professional,(byte)Romantic,MentorUID.HasValue);
}
public sealed record RelationshipSeed(int Worker1,int Worker2,FamilyRelationship Family=FamilyRelationship.None,
    PersonalRelationship Personal=PersonalRelationship.None,ProfessionalRelationship Professional=ProfessionalRelationship.None,
    RomanticRelationship Romantic=RomanticRelationship.None,int? FamilyRoleWorkerUID=null,int? MentorUID=null);
public sealed record RelationshipOutcome(string Origin,RelationshipCategory Category,WorkerRelationship Before,WorkerRelationship After);
public sealed record RelationshipState(WorkerRelationship Relationship,IReadOnlyList<RelationshipOutcome> Outcomes);
public sealed record RelationshipChange(RelationshipState State,RelationshipOutcome? Outcome,bool Applied);
public enum RelationshipDirection { Positive,Negative }
public enum ContextualRelationship { Preserve,Ordinary,Loyalty,FriendlyCompetition,ProfessionalRivalry }
public sealed record RomanticEligibility(int FirstAge,int SecondAge,bool CompatibleSexuality,bool ProhibitedFamily,
    bool ActualAvailabilityContextAllows,bool MutualAcceptance);
public sealed record MentorEligibility(int MentorAge,int ProtegeAge,decimal MentorRespect,decimal ProtegeRespect,
    decimal MentorExperience,decimal ProtegeExperience,bool GreaterRelevantSkills,bool GenuineOpportunity,bool MutualAcceptance,
    bool SeriousHostility);

public static class WorkerRelationshipRules
{
    // TODO(PWR-WR-01): Physical identities/orientation, exact import/editor mapping and durable sparse state.
    // TODO(PWR-WR-02): Actual eligible interactions and contextual/exceptional outcome criteria, probability baselines and refusal edge cases.
    // TODO(PWR-WR-03): Actual romantic availability, compatibility and mutual event evaluation; no automatic transition.
    // TODO(PWR-WR-04): Directional mentor eligibility, skill context, actual opportunity and shared probability combination.
    public static int Starting(PersonalRelationship c)=>c switch
    {
        PersonalRelationship.None=>0,PersonalRelationship.Respect=>20,PersonalRelationship.Friendship=>40,
        PersonalRelationship.StrongFriendship=>63,PersonalRelationship.BestFriends or PersonalRelationship.Loyalty=>90,
        PersonalRelationship.Dislike=>-20,PersonalRelationship.StrongDislike=>-40,PersonalRelationship.Hatred=>-63,
        PersonalRelationship.BitterRivals=>-90,_=>throw new ArgumentOutOfRangeException(nameof(c))
    };
    public static int Starting(ProfessionalRelationship c)=>c switch
    {
        ProfessionalRelationship.None or ProfessionalRelationship.ProfessionalRivalry=>0,
        ProfessionalRelationship.ProfessionalRespect=>20,ProfessionalRelationship.StrongProfessionalRespect or ProfessionalRelationship.FriendlyCompetition=>40,
        ProfessionalRelationship.TrustedColleagues=>63,ProfessionalRelationship.ProfessionalLoyalty=>90,
        ProfessionalRelationship.ProfessionalDistrust=>-25,ProfessionalRelationship.ProfessionalResentment=>-55,
        ProfessionalRelationship.RefusesToWorkTogether=>-85,_=>throw new ArgumentOutOfRangeException(nameof(c))
    };
    private static int Score(int score)=>score is >=-100 and <=100?score:throw new ArgumentOutOfRangeException(nameof(score));
    public static PersonalRelationship PersonalBand(int value,bool loyalty=false)=>Score(value) switch
    {<=-76=>PersonalRelationship.BitterRivals,<=-51=>PersonalRelationship.Hatred,<=-31=>PersonalRelationship.StrongDislike,
        <=-11=>PersonalRelationship.Dislike,<=10=>PersonalRelationship.None,<=30=>PersonalRelationship.Respect,
        <=50=>PersonalRelationship.Friendship,<=75=>PersonalRelationship.StrongFriendship,_=>loyalty?PersonalRelationship.Loyalty:PersonalRelationship.BestFriends};
    public static ProfessionalRelationship ProfessionalBand(int value,bool competition=false,bool rivalry=false)=>Score(value) switch
    {<=-71=>ProfessionalRelationship.RefusesToWorkTogether,<=-41=>ProfessionalRelationship.ProfessionalResentment,
        <=-11=>ProfessionalRelationship.ProfessionalDistrust,<=10=>rivalry?ProfessionalRelationship.ProfessionalRivalry:ProfessionalRelationship.None,
        <=30=>ProfessionalRelationship.ProfessionalRespect,<=50=>competition?ProfessionalRelationship.FriendlyCompetition:ProfessionalRelationship.StrongProfessionalRespect,
        <=75=>ProfessionalRelationship.TrustedColleagues,_=>ProfessionalRelationship.ProfessionalLoyalty};
    public static WorkerRelationship Validate(WorkerRelationship r)
    {
        if(r.Pair!=WorkerPair.Of(r.Pair.First,r.Pair.Second)||!Enum.IsDefined(r.Family)||!Enum.IsDefined(r.Romantic)||
            r.Personal!=PersonalBand(r.PersonalProgress,r.Personal==PersonalRelationship.Loyalty)||
            r.Professional!=ProfessionalBand(r.ProfessionalProgress,r.Professional==ProfessionalRelationship.FriendlyCompetition,
                r.Professional==ProfessionalRelationship.ProfessionalRivalry)||
            r.FamilyRoleWorkerUID.HasValue&&(!r.Pair.Contains(r.FamilyRoleWorkerUID.Value)||r.Family==FamilyRelationship.None)||
            r.MentorUID.HasValue&&!r.Pair.Contains(r.MentorUID.Value))throw new ArgumentException("Invalid relationship state.");
        Score(r.RomanticProgress);
        return r;
    }
    public static WorkerRelationship Initialize(RelationshipSeed s)=>Validate(new(WorkerPair.Of(s.Worker1,s.Worker2),s.Family,s.Personal,
        s.Professional,s.Romantic,s.FamilyRoleWorkerUID,s.MentorUID,Starting(s.Personal),Starting(s.Professional),0));
    public static WorkerRelationship Neutral(int first,int second)=>Initialize(new(first,second));
    public static bool HasState(WorkerRelationship r)
    {
        var p=Validate(r).Projection;
        return p.Family!=0||p.Personal!=0||p.Professional!=0||p.Romantic!=0||p.MentorProtege||
            r.PersonalProgress!=0||r.ProfessionalProgress!=0||r.RomanticProgress!=0;
    }
    // Starting rows only, never reinitialize saved counters. Zero classifications merge as absent.
    public static IReadOnlyList<WorkerRelationship> InitializeRows(IEnumerable<RelationshipSeed> seeds,IReadOnlySet<int> actualWorkers)
    {
        T Merge<T>(IEnumerable<T> values,T absent)
        {
            var distinct=values.Where(x=>!EqualityComparer<T>.Default.Equals(x,absent)).Distinct().ToArray();
            if(distinct.Length>1)throw new InvalidOperationException("Conflicting nonzero classifications or directional roles.");
            return distinct.Length==0?absent:distinct[0];
        }
        var rows=seeds.Select(Initialize).ToArray();
        if(rows.Any(r=>!actualWorkers.Contains(r.Pair.First)||!actualWorkers.Contains(r.Pair.Second)))throw new ArgumentException("Unknown worker.");
        return rows.GroupBy(r=>r.Pair).Select(g=>Initialize(new(g.Key.First,g.Key.Second,Merge(g.Select(r=>r.Family),FamilyRelationship.None),
            Merge(g.Select(r=>r.Personal),PersonalRelationship.None),Merge(g.Select(r=>r.Professional),ProfessionalRelationship.None),
            Merge(g.Select(r=>r.Romantic),RomanticRelationship.None),Merge(g.Select(r=>r.FamilyRoleWorkerUID),(int?)null),
            Merge(g.Select(r=>r.MentorUID),(int?)null)))).Where(HasState).ToArray();
    }
    public static int Significance(IncidentSignificance significance)=>significance switch
    {IncidentSignificance.Insignificant=>0,IncidentSignificance.Minor=>2,IncidentSignificance.Moderate=>5,
        IncidentSignificance.Significant=>10,IncidentSignificance.Major=>20,IncidentSignificance.Exceptional=>35,
        IncidentSignificance.Phenomenal=>50,_=>throw new ArgumentOutOfRangeException(nameof(significance))};
    public static RelationshipState Begin(WorkerRelationship r)=>new(Validate(r),Array.Empty<RelationshipOutcome>());
    // A canonical origin and category can change this pair only once; retry returns the original outcome.
    // TODO(PWR-WR-05): Atomic durable origin/participant/category checkpoints, scoped downstream event dedup, history retention.
    private static RelationshipChange Apply(RelationshipState state,string origin,RelationshipCategory category,bool completedQualified,
        Func<WorkerRelationship,WorkerRelationship> transform)
    {
        Validate(state.Relationship);
        if(state.Outcomes.Any(o=>string.IsNullOrWhiteSpace(o.Origin)||!Enum.IsDefined(o.Category)||
            Validate(o.Before).Pair!=state.Relationship.Pair||Validate(o.After).Pair!=state.Relationship.Pair)||
            state.Outcomes.Select(o=>(o.Origin,o.Category)).Distinct().Count()!=state.Outcomes.Count||
            state.Outcomes.Count>0&&state.Outcomes[^1].After!=state.Relationship||
            state.Outcomes.Zip(state.Outcomes.Skip(1),(a,b)=>a.After!=b.Before).Any(x=>x))
            throw new ArgumentException("Invalid saved relationship outcome chain.");
        if(string.IsNullOrWhiteSpace(origin)||!Enum.IsDefined(category))throw new ArgumentException("Canonical source required.");
        var previous=state.Outcomes.SingleOrDefault(x=>x.Origin==origin&&x.Category==category);
        if(previous is not null)return new(state,previous,false);
        if(!completedQualified)return new(state,null,false);
        var outcome=new RelationshipOutcome(origin,category,state.Relationship,Validate(transform(state.Relationship)));
        return new(new(outcome.After,Array.AsReadOnly(state.Outcomes.Append(outcome).ToArray())),outcome,true);
    }
    public static RelationshipChange Progress(RelationshipState s,string origin,RelationshipCategory category,IncidentSignificance significance,
        RelationshipDirection direction,bool completedQualified,ContextualRelationship context=ContextualRelationship.Preserve,bool actualRefusal=false)
    {
        if(category is not (RelationshipCategory.Personal or RelationshipCategory.Professional or RelationshipCategory.Romantic)||
            !Enum.IsDefined(direction)||!Enum.IsDefined(context))throw new ArgumentException("Progression category and direction required.");
        if(category==RelationshipCategory.Personal&&context is not (ContextualRelationship.Preserve or ContextualRelationship.Ordinary or ContextualRelationship.Loyalty)||
            category==RelationshipCategory.Professional&&context==ContextualRelationship.Loyalty||
            category==RelationshipCategory.Romantic&&context!=ContextualRelationship.Preserve)
            throw new ArgumentException("Contextual classification belongs to another category.");
        int delta=Significance(significance)*(direction==RelationshipDirection.Positive?1:-1);
        int Add(int x)=>Math.Clamp(x+delta,-100,100);
        return Apply(s,origin,category,completedQualified,r=>
        {
            if(category==RelationshipCategory.Romantic)return r with {RomanticProgress=Add(r.RomanticProgress)};
            if(category==RelationshipCategory.Personal)
            {
                int value=Add(r.PersonalProgress);
                bool loyalty=context==ContextualRelationship.Loyalty||context==ContextualRelationship.Preserve&&r.Personal==PersonalRelationship.Loyalty;
                return r with {Personal=PersonalBand(value,loyalty),PersonalProgress=value};
            }
            int professional=Add(r.ProfessionalProgress);
            var band=ProfessionalBand(professional,context==ContextualRelationship.FriendlyCompetition||context==ContextualRelationship.Preserve&&r.Professional==ProfessionalRelationship.FriendlyCompetition,
                context==ContextualRelationship.ProfessionalRivalry||context==ContextualRelationship.Preserve&&r.Professional==ProfessionalRelationship.ProfessionalRivalry);
            // A routine booking cannot fabricate actual refusal. Do not invent an alternate counter/classification when the source is missing.
            if(band==ProfessionalRelationship.RefusesToWorkTogether&&r.Professional!=band&&!actualRefusal)
                throw new InvalidOperationException("Refusal requires authoritative actual unwillingness; resolve qualifying circumstance.");
            return r with {Professional=band,ProfessionalProgress=professional};
        });
    }
    public static RelationshipChange ExceptionalPersonal(RelationshipState s,string origin,PersonalRelationship destination,bool actualExceptional)=>
        Apply(s,origin,RelationshipCategory.Personal,actualExceptional,r=>
        {
            bool repair=(r.Personal,destination) is (PersonalRelationship.BitterRivals,PersonalRelationship.StrongDislike)
                or (PersonalRelationship.Hatred,PersonalRelationship.Dislike) or (PersonalRelationship.StrongDislike,PersonalRelationship.None);
            if(!repair&&destination is not (PersonalRelationship.Hatred or PersonalRelationship.BitterRivals))
                throw new ArgumentException("Unapproved direct Personal transition.");
            return r with {Personal=destination,PersonalProgress=Starting(destination)};
        });
    public static RelationshipChange ExceptionalProfessional(RelationshipState s,string origin,ProfessionalRelationship destination,bool actualExceptional,bool actualRefusal=false)=>
        Apply(s,origin,RelationshipCategory.Professional,actualExceptional,r=>
        {
            bool repair=(r.Professional,destination) is (ProfessionalRelationship.RefusesToWorkTogether,ProfessionalRelationship.ProfessionalDistrust)
                or (ProfessionalRelationship.ProfessionalResentment,ProfessionalRelationship.None) or (ProfessionalRelationship.ProfessionalDistrust,ProfessionalRelationship.ProfessionalRespect);
            if(!repair&&destination is not (ProfessionalRelationship.ProfessionalResentment or ProfessionalRelationship.RefusesToWorkTogether)||
                destination==ProfessionalRelationship.RefusesToWorkTogether&&!actualRefusal)
                throw new ArgumentException("Unapproved direct Professional transition or missing refusal.");
            return r with {Professional=destination,ProfessionalProgress=Starting(destination)};
        });
    public static bool CanWorkTogether(WorkerRelationship r)=>Validate(r).Professional!=ProfessionalRelationship.RefusesToWorkTogether;
    public static bool RomanticProgressEligible(WorkerRelationship r,RelationshipDirection direction)=>Validate(r).Romantic!=RomanticRelationship.PermanentSplit&&
        (direction switch {RelationshipDirection.Positive=>r.RomanticProgress>=50,RelationshipDirection.Negative=>r.RomanticProgress<=-50,_=>throw new ArgumentOutOfRangeException(nameof(direction))});
    public static bool CanFormRomance(WorkerRelationship r,RomanticEligibility facts)=>Validate(r).Romantic!=RomanticRelationship.PermanentSplit&&
        facts.FirstAge>=18&&facts.SecondAge>=18&&facts.CompatibleSexuality&&!facts.ProhibitedFamily&&facts.ActualAvailabilityContextAllows&&facts.MutualAcceptance;
    public static RelationshipChange RomanticChange(RelationshipState s,string origin,RomanticRelationship destination,bool actualDevelopment,RomanticEligibility? eligibility)=>
        Apply(s,origin,RelationshipCategory.Romantic,actualDevelopment,r=>
        {
            if(!Enum.IsDefined(destination)||r.Romantic==RomanticRelationship.PermanentSplit||destination==r.Romantic)
                throw new ArgumentException("No eligible romantic change.");
            bool positive=(r.Romantic,destination) is (RomanticRelationship.None or RomanticRelationship.Divorced or RomanticRelationship.BrokenUp,RomanticRelationship.Dating)
                or (RomanticRelationship.Dating,RomanticRelationship.Engaged) or (RomanticRelationship.Dating or RomanticRelationship.Engaged,RomanticRelationship.Married);
            bool separation=(r.Romantic,destination) is (RomanticRelationship.Married,RomanticRelationship.Divorced)
                or (RomanticRelationship.Dating or RomanticRelationship.Engaged,RomanticRelationship.BrokenUp)
                or (RomanticRelationship.Married or RomanticRelationship.Engaged or RomanticRelationship.Dating or RomanticRelationship.Divorced or RomanticRelationship.BrokenUp,RomanticRelationship.PermanentSplit);
            if(!separation&&(!positive||eligibility is null||!CanFormRomance(r,eligibility)))throw new InvalidOperationException("Actual eligible development required.");
            return r with {Romantic=destination,RomanticProgress=0};
        });
    public static bool CanMentor(WorkerRelationship r,int mentor,MentorEligibility facts)=>Validate(r).Pair.Contains(mentor)&&!r.MentorUID.HasValue&&CanWorkTogether(r)&&
        facts.MentorAge>facts.ProtegeAge&&facts.MentorRespect>facts.ProtegeRespect&&facts.MentorExperience>facts.ProtegeExperience&&facts.GreaterRelevantSkills&&
        facts.GenuineOpportunity&&facts.MutualAcceptance&&!facts.SeriousHostility;
    public static int MentorCount(IEnumerable<WorkerRelationship> rows,int protege)=>rows.Select(Validate).Where(r=>r.MentorUID.HasValue&&r.Pair.Other(r.MentorUID.Value)==protege)
        .Select(r=>r.MentorUID!.Value).Distinct().Count();
    public static decimal AdditionalMentorProbability(decimal eligibleBasis,int priorMentors)
    {
        if(eligibleBasis is <0m or >1m||priorMentors<0)throw new ArgumentOutOfRangeException();
        return eligibleBasis*(priorMentors==0?1m:priorMentors==1?.10m:.05m);
    }
    public static RelationshipChange EstablishMentor(RelationshipState s,string origin,int mentor,MentorEligibility facts,bool actualEstablishment)=>
        Apply(s,origin,RelationshipCategory.MentorProtege,actualEstablishment,r=>CanMentor(r,mentor,facts)?r with {MentorUID=mentor}:
            throw new InvalidOperationException("Actual eligible directional mentorship required."));
    public static RelationshipChange EndMentor(RelationshipState s,string origin,bool actualTermination)=>
        Apply(s,origin,RelationshipCategory.MentorProtege,actualTermination,r=>r.MentorUID.HasValue?r with {MentorUID=null}:
            throw new InvalidOperationException("No mentorship to terminate."));
    public static RelationshipChange FamilyChange(RelationshipState s,string origin,FamilyRelationship classification,int? directionalWorker,bool actualFamilyChange)=>
        Apply(s,origin,RelationshipCategory.Family,actualFamilyChange,r=>r with {Family=classification,FamilyRoleWorkerUID=directionalWorker});
}
