using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Attributes;
namespace PWR.Gameplay.Ratings;

public enum PrimarySkill { Brawling,Puroresu,Hardcore,Technical,Aerial,Flashiness }
public enum WrestlingStyle { Standard,Technical,StrongStyle,Hardcore,Deathmatch,HighFlying,LuchaLibre }
public enum GimmickClass : byte { Random=0,Awful=1,Poor=2,Average=3,VeryGood=4,Great=5,Legendary=6 }
public sealed record MatchWorker(int UID,int Side,IReadOnlyDictionary<PrimarySkill,decimal> Primary,
    decimal Basics,decimal Psychology,decimal Selling,decimal Stamina,decimal Athleticism,decimal Power,
    decimal Consistency,decimal Experience,decimal Fatigue,decimal RingRust,decimal Morale,
    decimal Head,decimal Body,decimal Arms,decimal Legs,decimal Popularity,decimal Charisma,decimal StarQuality,
    decimal Acting,decimal LongTermMomentum,GimmickClass Gimmick,bool Available,GimmickStatus? Freshness=null);
public sealed record IndividualFocus(bool Domination=false,bool KeepStrong=false,bool Protect=false,bool KeepItSimple=false,bool Burial=false);
public sealed record PerformanceResult(int WorkerUID,decimal Base,decimal Variation,decimal ComfortableMinutes,
    decimal StaminaPenalty,decimal FatiguePenalty,decimal RustPenalty,decimal HealthPenalty,decimal MoraleModifier,
    decimal InexperiencePenalty,decimal ExecutionPenalty,decimal Final);
public sealed record ProgressionFactors(decimal PopularityGain,decimal PopularityLoss,decimal MomentumGain,decimal MomentumLoss,
    decimal OwnBotchRisk,decimal OwnActionInjuryRisk,bool Burial);

public static class MatchWorkerRules
{
    // TODO(PWR-MR-01): Map authoritative skills, styles, availability, health, morale and Gimmick codes.
    // TODO(PWR-MR-02): Approve fractional band boundaries, variation sampling, duration modifiers and individual modifier combination.
    // TODO(PWR-MR-03): Connect injury/botch effects, health wear, progression and worker objections.
    public static decimal Score(decimal value)=>value is >=0m and <=100m?value:throw new ArgumentOutOfRangeException(nameof(value));
    public static decimal Clamp(decimal value)=>Math.Clamp(value,0m,100m);
    internal static int Band(decimal value)=>Math.Max(0,(int)Math.Ceiling(Score(value)/10m)-1);
    public static decimal WrestlingAbility(MatchWorker w,IReadOnlySet<PrimarySkill> applicable)
    {
        if(applicable.Count==0||applicable.Any(k=>!Enum.IsDefined(k)||!w.Primary.ContainsKey(k)))
            throw new ArgumentException("Supply actual Match Type applicable skills.");
        var a=applicable.Select(k=>Score(w.Primary[k])).OrderByDescending(x=>x).ToArray();
        return a.Length==1?a[0]:a[0]*.75m+a[1]*.25m;
    }
    public static decimal Fundamental(MatchWorker w)=>Score(w.Basics)*.40m+Score(w.Psychology)*.35m+Score(w.Selling)*.25m;
    public static decimal Physical(MatchWorker w,WrestlingStyle style)
    {
        var (s,a,p)=style switch {WrestlingStyle.Standard=>(.50m,.30m,.20m),WrestlingStyle.Technical=>(.60m,.30m,.10m),
            WrestlingStyle.StrongStyle or WrestlingStyle.Hardcore=>(.40m,.20m,.40m),WrestlingStyle.Deathmatch=>(.60m,.10m,.30m),
            WrestlingStyle.HighFlying=>(.30m,.60m,.10m),WrestlingStyle.LuchaLibre=>(.40m,.50m,.10m),
            _=>throw new ArgumentOutOfRangeException(nameof(style))};
        return Score(w.Stamina)*s+Score(w.Athleticism)*a+Score(w.Power)*p;
    }
    public static decimal Base(MatchWorker w,IReadOnlySet<PrimarySkill> applicable,WrestlingStyle style)=>
        WrestlingAbility(w,applicable)*.50m+Fundamental(w)*.35m+Physical(w,style)*.15m;
    public static decimal VariationLimit(decimal consistency,bool script,bool stealShow)=>
        (20m-2m*Band(consistency))*(script?.75m:1m)*(stealShow?1.5m:1m);
    public static decimal ComfortableMinutes(decimal stamina)=>new decimal[]{5,10,15,20,25,30,35,40,50,60}[Band(stamina)];
    public static decimal StaminaPenalty(decimal actualMinutes,decimal comfortableMinutes,bool battleRoyal)
    {
        if(actualMinutes<0m||comfortableMinutes<0m)throw new ArgumentOutOfRangeException(nameof(actualMinutes));
        return battleRoyal||actualMinutes<=comfortableMinutes?0m:Math.Min(.35m,.05m*Math.Ceiling((actualMinutes-comfortableMinutes)/5m));
    }
    public static decimal FatigueOrRust(decimal score)=>Band(score)*.02m;
    public static decimal MoraleModifier(decimal score)=>(Band(score)-5)*.02m;
    public static decimal BodyPenalty(decimal health)
    {
        Score(health);
        if(health==0m)throw new InvalidOperationException("Zero body area health requires wrestling retirement.");
        return Math.Max(0,8-Band(health))*.02m;
    }
    public static decimal HealthPenalty(MatchWorker w)=>BodyPenalty(w.Head)+BodyPenalty(w.Body)+BodyPenalty(w.Arms)+BodyPenalty(w.Legs);
    public static decimal Inexperience(decimal score)=>Band(score) switch {0=>.10m,1=>.05m,_=>0m};
    public static decimal Mitigation(decimal experience)=>Math.Max(0,Band(experience)-4)*.10m;
    public static decimal ProtectBonus(decimal performance)=>Score(performance) switch
    {<20m=>.30m,<40m=>.25m,<55m=>.20m,<65m=>.15m,<75m=>.10m,<85m=>.05m,_=>.025m};
    public static decimal? DominationPopularityEffectiveness(decimal charisma)=>Score(charisma) switch
    {<20m=>null,<40m=>0m,<60m=>.50m,<80m=>1m,<90m=>1.25m,_=>1.50m};
    public static ProgressionFactors Progression(IndividualFocus f)=>new(f.Protect?.25m:1m,
        f.Protect||f.KeepStrong?.25m:1m,f.Protect?.50m:1m,f.Protect||f.KeepStrong?.50m:1m,
        f.KeepItSimple?.25m:1m,f.KeepItSimple?.25m:1m,f.Burial);
    public static void ValidateFocus(IndividualFocus f,bool winner,bool draw)
    {
        if(f.KeepStrong&&(winner||draw)||f.Burial&&(f.Domination||f.KeepStrong||f.Protect))
            throw new InvalidOperationException("Incompatible Individual Focus.");
    }
    // Explicit policy for unresolved combined individual modifiers; no implicit additive/multiplicative rule.
    // Current 60-minute upper-band starting point and sequential variation/all-out/Protect stage
    // are provisional technical conventions. Fatigue duration and incident penalty supplied.
    public static PerformanceResult Evaluate(MatchWorker worker,IReadOnlySet<PrimarySkill> applicable,WrestlingStyle style,
        IndividualFocus focus,decimal actualMinutes,bool tag,bool battleRoyal,bool allOut,bool slowBuild,bool script,bool stealShow,
        Func<decimal,decimal> drawVariation,Func<MatchWorker,decimal,decimal> durationPolicy,decimal eligibleExecutionPenalty,
        Func<MatchWorker,decimal,decimal> moralePolicy,Func<decimal,IReadOnlyList<decimal>,decimal> combine,
        IReadOnlySet<int>? attributes=null,decimal attributePerformance=0m,bool fatigueEffects=true,bool ringRustEffects=true)
    {
        if(!worker.Available||worker.UID<=0||actualMinutes<0m||allOut&&slowBuild||eligibleExecutionPenalty<0m)
            throw new InvalidOperationException("Invalid wrestler execution.");
        decimal baseValue=Base(worker,applicable,style),limit=VariationLimit(worker.Consistency,script,stealShow);
        decimal variation=drawVariation(limit);
        if(Math.Abs(variation)>limit)throw new InvalidOperationException("Variation exceeds consistency range.");
        decimal original=Clamp(baseValue+variation);
        decimal before=original*(allOut?1.10m:1m);
        decimal comfortable=durationPolicy(worker,ComfortableMinutes(worker.Stamina)*(tag?1.50m:1m)*(allOut?.50m:slowBuild?1.25m:1m));
        decimal mitigation=1m-Mitigation(worker.Experience);
        decimal stamina=StaminaPenalty(actualMinutes,comfortable,battleRoyal)*(focus.Protect?.50m:1m)*mitigation;
        decimal fatigue=fatigueEffects?FatigueOrRust(worker.Fatigue):0m,rust=ringRustEffects?FatigueOrRust(worker.RingRust)*mitigation:0m;
        decimal health=HealthPenalty(worker),morale=moralePolicy(worker,MoraleModifier(worker.Morale)),inexperience=Inexperience(worker.Experience);
        decimal execution=eligibleExecutionPenalty*mitigation;
        if(attributes is not null)
        {
            fatigue=AttributeEffectRules.Penalty(fatigue,attributes.Contains(215)?new[]{.50m}:Array.Empty<decimal>(),amplification:attributes.Contains(216)?.50m:0m);
            // Physical-condition health penalties are not an attributable current-injury penalty.
        }
        var mods=new[]{-stamina,-fatigue,-rust,-health,morale,-inexperience,-execution,
            focus.KeepStrong?-.05m:0m,focus.Protect?ProtectBonus(original):0m,focus.KeepItSimple?-.10m:0m,focus.Burial?-.40m:0m};
        decimal final=AttributeEffectRules.Rating(combine(before,Array.AsReadOnly(mods)),AttributeCalculation.MatchPerformance,attributePerformance);
        return new(worker.UID,baseValue,variation,comfortable,stamina,fatigue,rust,health,morale,inexperience,execution,final);
    }
}
