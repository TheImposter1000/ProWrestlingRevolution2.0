using PWR.Gameplay.Management;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Commentary;
namespace PWR.Gameplay.Ratings;

// Existing type codes. Neutral is not a new persisted chemistry record.
public enum MatchChemistryType : byte { FightingAgainst=1,TeamingWith=2,Managing=3,CommentatingWith=4,BookingWith=5 }
public enum MatchChemistryLevel : byte { Great=1,Good=2,Poor=4,Awful=5 }
public readonly record struct ChemistryKey(int Worker1,int Worker2,MatchChemistryType Type)
{
    public static ChemistryKey Create(int a,int b,MatchChemistryType type)
    {
        if(a<=0||b<=0||a==b||!Enum.IsDefined(type))throw new ArgumentException("Invalid chemistry relationship.");
        return type==MatchChemistryType.Managing?new(a,b,type):new(Math.Min(a,b),Math.Max(a,b),type);
    }
}
public sealed record ChemistryDiscovery(ChemistryKey Key,MatchChemistryLevel? Level,bool NewlyEvaluated);
public static class MatchChemistryRules
{
    // TODO(PWR-MR-04): Reconcile original tblChemistry, legacy Neutral code 3, persistent evaluated-pair identity,
    // Managing direction and Section 014. No duplicate random discovery or neutral chemistry row.
    public static decimal Points(MatchChemistryLevel? level)=>level switch
    {MatchChemistryLevel.Great=>10m,MatchChemistryLevel.Good=>5m,null=>0m,MatchChemistryLevel.Poor=>-5m,
        MatchChemistryLevel.Awful=>-10m,_=>throw new ArgumentOutOfRangeException(nameof(level))};
    public static MatchChemistryLevel? Generate(decimal roll)
    {
        if(roll<0m||roll>=100m)throw new ArgumentOutOfRangeException(nameof(roll));
        return roll<5m?MatchChemistryLevel.Great:roll<10m?MatchChemistryLevel.Good:
            roll<90m?null:roll<95m?MatchChemistryLevel.Poor:MatchChemistryLevel.Awful;
    }
    public static ChemistryDiscovery Discover(ChemistryKey key,IReadOnlyDictionary<ChemistryKey,MatchChemistryLevel> established,
        IReadOnlySet<ChemistryKey> evaluated,Func<decimal> roll)
    {
        if(key!=ChemistryKey.Create(key.Worker1,key.Worker2,key.Type))throw new ArgumentException("Noncanonical chemistry key.");
        if(established.TryGetValue(key,out var level)){_=Points(level);return new(key,level,false);}
        if(evaluated.Contains(key))return new(key,null,false);
        return new(key,Generate(roll()),true);
    }
    public static IReadOnlyList<ChemistryKey> WrestlingPairs(IReadOnlyList<MatchWorker> workers)
    {
        var pairs=new List<ChemistryKey>();
        for(int i=0;i<workers.Count;i++)for(int j=i+1;j<workers.Count;j++)
            pairs.Add(ChemistryKey.Create(workers[i].UID,workers[j].UID,workers[i].Side==workers[j].Side?
                MatchChemistryType.TeamingWith:MatchChemistryType.FightingAgainst));
        return pairs.AsReadOnly();
    }
}
public sealed record ProducerStats(int UID,decimal Experience,decimal Psychology,decimal Respect,decimal PreviousAssignedMinutes);
public sealed record RefereeStats(int UID,decimal Skill,bool RefereeRole,decimal Popularity,decimal PreviousWrestlingMinutes);
public sealed record StaffEvaluation(decimal BaseAbility,decimal Capacity,decimal AssignedMinutes,decimal EffectiveAbility,decimal Modifier)
{
    public bool Overworked=>AssignedMinutes>Capacity;
    // Actual effective ability restored before Morale, not a separate Segment Rating modifier.
    public decimal WorkloadRelief {get;init;}
}
public sealed record RefereeEvaluation(StaffEvaluation Original,StaffEvaluation? Replacement,decimal Modifier,decimal GuestCrowdBonus,
    decimal GuestOverusePenalty,bool GuestMatch);
public sealed record MatchCommentaryEvaluation(bool Missing,decimal? PlayByPlay,decimal? Colour,decimal SkillAdjustment,decimal Modifier);
public sealed record ManagerStats(int UID,int ClientUID,decimal Acting,decimal Charisma,decimal Popularity,MatchChemistryLevel? Chemistry);
public static class MatchStaffRules
{
    // TODO(PWR-SO-06): Actual show supervision snapshot and authoritative chronological workload;
    // 016E reduction applies only to the existing loss, before the ordinary Morale and Attribute stages.
    // TODO(PWR-MR-05): Integrate chronological staff workloads, absence policy, guest replacement/overuse treatment.
    // TODO(PWR-MR-06): Integrate actual commentary assignment, chemistry discovery and missing broadcast penalty.
    public static decimal ProducerAbility(ProducerStats producer)=>MatchWorkerRules.Score(producer.Experience)*.60m+
        MatchWorkerRules.Score(producer.Psychology)*.30m+MatchWorkerRules.Score(producer.Respect)*.10m;
    public static decimal ProducerModifier(decimal ability)=>new decimal[]{-.20m,-.18m,-.15m,-.12m,-.08m,-.04m,0m,.05m,.10m,.15m}[MatchWorkerRules.Band(ability)];
    public static decimal RefereeModifier(decimal skill)=>new decimal[]{-.20m,-.15m,-.10m,-.05m,0m,0m,0m,.02m,.04m,.06m}[MatchWorkerRules.Band(skill)];
    public static decimal PsychologyModifier(decimal skill)=>new decimal[]{-.20m,-.15m,-.10m,-.05m,-.02m,0m,.02m,.04m,.06m,.08m}[MatchWorkerRules.Band(skill)];
    public static decimal WorkloadEffective(decimal ability,decimal capacity,decimal minutes,decimal reduction=0m)
    {
        MatchWorkerRules.Score(ability);
        if(capacity<0m||minutes<0m||reduction is <0m or >.25m)throw new ArgumentOutOfRangeException(nameof(minutes));
        decimal existingPenalty=Math.Min(30m,5m*Math.Ceiling(Math.Max(0m,minutes-capacity)/15m));
        return Math.Max(0m,ability-existingPenalty*(1m-reduction));
    }
    public static StaffEvaluation Producer(ProducerStats producer,decimal segmentMinutes,MoraleSnapshot? morale=null,SeniorStaffRoleEffect? supervisor=null)
    {
        if(producer.UID<=0||producer.PreviousAssignedMinutes<0m||segmentMinutes<0m)throw new ArgumentException("Invalid producer workload.");
        decimal ability=ProducerAbility(producer),capacity=30m+15m*MatchWorkerRules.Band(ability),total=producer.PreviousAssignedMinutes+segmentMinutes;
        decimal baseline=WorkloadEffective(ability,capacity,total);
        decimal effective=WorkloadEffective(ability,capacity,total,SeniorStaffOperationsRules.WorkloadReduction(supervisor,SeniorStaffPosition.SeniorProducer));
        decimal relief=effective-baseline;
        if(morale is not null)effective=morale.Contribution(producer.UID,effective);
        return new(ability,capacity,total,effective,ProducerModifier(effective)){WorkloadRelief=relief};
    }
    public static decimal AssistedPsychology(decimal wrestler,decimal producer)=>MatchWorkerRules.Score(wrestler)+
        Math.Max(0m,MatchWorkerRules.Score(producer)-wrestler)*.50m;
    public static StaffEvaluation Referee(RefereeStats referee,decimal wrestlingMinutes,MoraleSnapshot? morale=null,SeniorStaffRoleEffect? supervisor=null)
    {
        if(referee.UID<=0||referee.PreviousWrestlingMinutes<0m||wrestlingMinutes<0m)throw new ArgumentException("Invalid referee workload.");
        decimal capacity=60m+15m*MatchWorkerRules.Band(referee.Skill),total=referee.PreviousWrestlingMinutes+wrestlingMinutes;
        decimal baseline=WorkloadEffective(referee.Skill,capacity,total);
        decimal effective=WorkloadEffective(referee.Skill,capacity,total,SeniorStaffOperationsRules.WorkloadReduction(supervisor,
            SeniorStaffPosition.SeniorReferee,referee.RefereeRole));
        decimal relief=effective-baseline;
        if(morale is not null)effective=morale.Contribution(referee.UID,effective);
        decimal modifier=RefereeModifier(effective);
        return new(referee.Skill,capacity,total,effective,referee.RefereeRole?modifier:Math.Max(0m,modifier)){WorkloadRelief=relief};
    }
    public static decimal GuestCrowd(decimal popularity)=>new decimal[]{0m,0m,.01m,.02m,.03m,.04m,.05m,.06m,.08m,.10m}[MatchWorkerRules.Band(popularity)];
    public static decimal GuestOveruse(int matchNumber)=>matchNumber<1?throw new ArgumentOutOfRangeException(nameof(matchNumber)):
        Math.Min(.25m,(matchNumber-1)*.05m);
    public static RefereeEvaluation EvaluateReferees(RefereeStats original,RefereeStats? replacement,decimal wrestlingMinutes,
        decimal? originalMinutes,int previousGuestMatches,AttributeRatingContext? attributes=null,MoraleSnapshot? morale=null,SeniorStaffRoleEffect? supervisor=null)
    {
        if(previousGuestMatches<0||wrestlingMinutes<=0m||replacement?.UID==original.UID||replacement is null&&originalMinutes.HasValue)
            throw new ArgumentException("Invalid referee assignments.");
        decimal first=replacement is null?wrestlingMinutes:originalMinutes??wrestlingMinutes*.75m;
        if(first<0m||first>wrestlingMinutes)throw new ArgumentOutOfRangeException(nameof(originalMinutes));
        var a=Referee(original,first,morale,supervisor);
        var b=replacement is null?null:Referee(replacement,wrestlingMinutes-first,morale,supervisor);
        if(attributes is not null)
        {
            a=a with {Modifier=AttributeEffectRules.RefereeContribution(attributes.Of(original.UID),a.Modifier)};
            if(b is not null&&replacement is not null)b=b with {Modifier=AttributeEffectRules.RefereeContribution(attributes.Of(replacement.UID),b.Modifier)};
        }
        decimal f=first/wrestlingMinutes;
        bool guest=(!original.RefereeRole&&first>0m)||(replacement is {RefereeRole:false}&&first<wrestlingMinutes);
        decimal bonus=(original.RefereeRole?0m:GuestCrowd(original.Popularity))*f+
            (replacement is {RefereeRole:false}?GuestCrowd(replacement.Popularity)*(1m-f):0m);
        return new(a,b,a.Modifier*f+(b?.Modifier??0m)*(1m-f),bonus,guest?GuestOveruse(previousGuestMatches+1):0m,guest);
    }
    public static decimal CommentarySkillModifier(decimal skill,decimal preliminary)
    {
        decimal difference=MatchWorkerRules.Score(skill)-MatchWorkerRules.Score(preliminary),m=Math.Abs(difference);
        return Math.Sign(difference)*(m<20m?0m:m<30m?.02m:m<40m?.04m:m<50m?.06m:.08m);
    }
    public static MatchCommentaryEvaluation Commentary(bool broadcast,IReadOnlyList<CommentatorSkills> team,
        IReadOnlyList<CommentaryExperienceEntry> history,Func<ChemistryKey,MatchChemistryLevel?> chemistry,decimal preliminary,MoraleSnapshot? morale=null)
    {
        var evaluation=CommentaryExperienceRules.Evaluate(broadcast,morale is null||!broadcast?team:team.Select(w=>w with {PlayByPlay=morale.Contribution(w.WorkerUID,w.PlayByPlay),Colour=morale.Contribution(w.WorkerUID,w.Colour)}).ToArray(),history);
        if(!broadcast||team.Count==0)return new(evaluation.MissingCommentaryPenalty,null,null,0m,0m);
        var pairs=CommentaryExperienceRules.Pairs(team.Select(w=>w.WorkerUID).ToArray());
        decimal adjustment=pairs.Count==0?0m:pairs.Average(p=>MatchChemistryRules.Points(
            chemistry(ChemistryKey.Create(p.First,p.Second,MatchChemistryType.CommentatingWith))))+
            CommentaryExperienceRules.SkillBonus(evaluation.HighestExperience);
        decimal pbp=MatchWorkerRules.Clamp(evaluation.PlayByPlay!.Value+adjustment),colour=MatchWorkerRules.Clamp(evaluation.Colour!.Value+adjustment);
        return new(false,pbp,colour,adjustment,CommentarySkillModifier(pbp,preliminary)+CommentarySkillModifier(colour,preliminary));
    }
    public static decimal ManagerAbility(ManagerStats m)=>MatchWorkerRules.Clamp(MatchWorkerRules.Score(m.Acting)*.60m+
        MatchWorkerRules.Score(m.Charisma)*.30m+MatchWorkerRules.Score(m.Popularity)*.10m+MatchChemistryRules.Points(m.Chemistry));
    public static decimal ManagerModifier(ManagerStats m,MoraleSnapshot? morale=null)=>new decimal[]{-.10m,-.08m,-.06m,-.04m,-.02m,0m,.03m,.06m,.09m,.12m}[MatchWorkerRules.Band(morale?.Contribution(m.UID,ManagerAbility(m))??ManagerAbility(m))];
}
