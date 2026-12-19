using PWR.Gameplay.Ratings;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Management;
namespace PWR.Gameplay.Gimmicks;

public enum GimmickBasis : byte { None=0,Badass=1,Comedy=2,Dominant=3,Gimmicky=4,Legitimate=5,Mysterious=6,Offbeat=7,Realistic=8,Standard=9,Swagger=10,Weasely=11,Cartoonish=12,Occult=13,Unstable=14,Underdog=15 }
public enum GimmickStatus : byte { Random=0,BrandNew=1,Established=2,Stale=3,VeryStale=4 }
public enum GimmickSkill { Menace,Charisma,Acting,StarQuality,Technical,Microphone }
// Trait ordinals are domain-only, not approved database codes.
public enum GimmickAdvantage { HighlyMarketable,AudienceConnection,LongLasting,CrowdFavourite,EasyToPortray,CreativePotential,MainstreamAppeal,CultFollowing }
public enum GimmickDisadvantage { DifficultToMarket,LimitedAudienceAppeal,ShortShelfLife,DifficultToSustain,DifficultToPortray,CreativelyRestrictive,LimitedMainstreamAppeal,NicheAppeal }
public enum GimmickAdjustment { Minor,Moderate,Major }
public enum GimmickAlignment { Babyface,Heel,Neutral }
public enum GimmickTurnOption { Retain,Adjust,Change }
public enum DevelopmentalGimmickInstruction { NoPreference,DevelopCurrent,DevelopSpecific,Experiment }
public enum BookerDecisionQuality { VeryPoor,Poor,Average,Good,Excellent }
public sealed record GimmickDefinition(GimmickBasis Basis,GimmickSkill Primary,GimmickSkill Secondary,IReadOnlyList<MatchProductFeature> Favourable,IReadOnlyList<MatchProductFeature> Unfavourable,int? ProficiencyUID);
public sealed record GimmickPresentation(string Name,GimmickBasis Basis);
public sealed record GimmickTraits(GimmickAdvantage? Advantage,GimmickDisadvantage? Disadvantage);
public sealed record GimmickAdjustmentTerms(decimal SuccessPercent,decimal Recovery,decimal FailurePoints,decimal RemoveDisadvantagePercent,int CooldownMonths);
public sealed record GimmickTraitEffects(decimal Merchandise,decimal PositivePopularity,decimal Deterioration,decimal PositiveMomentum,
    decimal NegativeDevelopmentMagnitude,decimal PositiveDevelopment,decimal MainstreamPopularity,decimal Spillover);
public static class GimmickRules
{
    // TODO(PWR-GI-01): Verify Product normalization and None basis live handling. Do not invent a basis for None.
    // TODO(PWR-GI-02): Resolve random distribution, initialization values and new-class lifespan policy.
    // TODO(PWR-GI-03): Resolve trait selection weights and opposing-pair handling.
    // TODO(PWR-GI-04): Resolve fractional development comparison and mixed-direction modifier order.
    // TODO(PWR-GI-05): Resolve combined Signature/trait deterioration and partial months.
    // TODO(PWR-GI-06): Actual Turn Reception and alignment execution.
    // TODO(PWR-GI-07): AI weighting, custom names and approved monthly scheduling.
    // TODO(PWR-GI-08): Future Popularity, Momentum, Merchandise and Publicity integration.
    private static GimmickDefinition D(GimmickBasis b,GimmickSkill p,GimmickSkill s,int? uid,MatchProductFeature[] f,MatchProductFeature[] u)=>
        new(b,p,s,Array.AsReadOnly(f),Array.AsReadOnly(u),uid);
    private static readonly IReadOnlyDictionary<GimmickBasis,GimmickDefinition> definitions=
        new System.Collections.ObjectModel.ReadOnlyDictionary<GimmickBasis,GimmickDefinition>(new[]{
        D(GimmickBasis.Badass,GimmickSkill.Menace,GimmickSkill.Charisma,145,new[]{MatchProductFeature.Realism,MatchProductFeature.Hardcore},new[]{MatchProductFeature.Comedy}),
        D(GimmickBasis.Comedy,GimmickSkill.Acting,GimmickSkill.Charisma,146,new[]{MatchProductFeature.Comedy,MatchProductFeature.Mainstream},new[]{MatchProductFeature.Pure,MatchProductFeature.HyperRealism}),
        D(GimmickBasis.Dominant,GimmickSkill.Menace,GimmickSkill.StarQuality,147,new[]{MatchProductFeature.Mainstream,MatchProductFeature.Traditional},Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Gimmicky,GimmickSkill.Acting,GimmickSkill.Charisma,148,new[]{MatchProductFeature.Mainstream,MatchProductFeature.Cult},new[]{MatchProductFeature.Pure,MatchProductFeature.HyperRealism}),
        D(GimmickBasis.Legitimate,GimmickSkill.Technical,GimmickSkill.Charisma,149,new[]{MatchProductFeature.Realism,MatchProductFeature.HyperRealism,MatchProductFeature.Pure},Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Mysterious,GimmickSkill.Acting,GimmickSkill.Menace,150,new[]{MatchProductFeature.Cult,MatchProductFeature.Mainstream},new[]{MatchProductFeature.Pure,MatchProductFeature.HyperRealism}),
        D(GimmickBasis.Offbeat,GimmickSkill.Acting,GimmickSkill.Charisma,151,new[]{MatchProductFeature.Cult,MatchProductFeature.Modern},new[]{MatchProductFeature.Pure}),
        D(GimmickBasis.Realistic,GimmickSkill.Charisma,GimmickSkill.Acting,152,new[]{MatchProductFeature.Realism,MatchProductFeature.HyperRealism,MatchProductFeature.Pure},Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Standard,GimmickSkill.Charisma,GimmickSkill.Acting,null,Array.Empty<MatchProductFeature>(),Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Swagger,GimmickSkill.Charisma,GimmickSkill.StarQuality,153,new[]{MatchProductFeature.Mainstream,MatchProductFeature.Modern,MatchProductFeature.Risque},Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Weasely,GimmickSkill.Acting,GimmickSkill.Microphone,154,new[]{MatchProductFeature.Traditional,MatchProductFeature.Mainstream},Array.Empty<MatchProductFeature>()),
        D(GimmickBasis.Cartoonish,GimmickSkill.Acting,GimmickSkill.Charisma,148,new[]{MatchProductFeature.Comedy,MatchProductFeature.Mainstream},new[]{MatchProductFeature.Pure,MatchProductFeature.HyperRealism}),
        D(GimmickBasis.Occult,GimmickSkill.Acting,GimmickSkill.Menace,150,new[]{MatchProductFeature.Cult,MatchProductFeature.Mainstream},new[]{MatchProductFeature.Pure,MatchProductFeature.HyperRealism}),
        D(GimmickBasis.Unstable,GimmickSkill.Acting,GimmickSkill.Menace,151,new[]{MatchProductFeature.Cult,MatchProductFeature.Hardcore,MatchProductFeature.Risque},new[]{MatchProductFeature.Pure}),
        D(GimmickBasis.Underdog,GimmickSkill.Acting,GimmickSkill.Charisma,154,new[]{MatchProductFeature.Traditional,MatchProductFeature.Mainstream},Array.Empty<MatchProductFeature>())
    }.ToDictionary(x=>x.Basis));
    public static IReadOnlyDictionary<GimmickBasis,GimmickDefinition> Definitions=>definitions;
    public static GimmickDefinition Definition(GimmickBasis basis)=>definitions.TryGetValue(basis,out var d)?d:throw new InvalidOperationException("Resolve None or invalid basis before gameplay.");
    public static GimmickPresentation DefaultPresentation(GimmickAlignment alignment,GimmickPresentation face,GimmickPresentation heel)=>alignment switch
    {GimmickAlignment.Babyface=>face,GimmickAlignment.Heel=>heel,GimmickAlignment.Neutral=>string.IsNullOrWhiteSpace(face.Name)?heel:face,_=>throw new ArgumentOutOfRangeException(nameof(alignment))};
    public static GimmickClass Classify(decimal score)=>Math.Clamp(score,0m,100m) switch
    {<25m=>GimmickClass.Awful,<45m=>GimmickClass.Poor,<65m=>GimmickClass.Average,<80m=>GimmickClass.VeryGood,<95m=>GimmickClass.Great,_=>GimmickClass.Legendary};
    public static GimmickStatus Status(decimal consumed,decimal lifespan)
    {
        if(consumed<0m||lifespan<=0m)throw new ArgumentOutOfRangeException();
        return (consumed/lifespan) switch {<.10m=>GimmickStatus.BrandNew,<1m=>GimmickStatus.Established,<1.5m=>GimmickStatus.Stale,_=>GimmickStatus.VeryStale};
    }
    public static decimal RatingModifier(GimmickClass rating)=>rating switch
    {GimmickClass.Awful=>-.20m,GimmickClass.Poor=>-.10m,GimmickClass.Average=>0m,GimmickClass.VeryGood=>.05m,GimmickClass.Great=>.10m,GimmickClass.Legendary=>.20m,_=>throw new InvalidOperationException("Random is initialization only.")};
    public static decimal StatusModifier(GimmickStatus status)=>status switch
    {GimmickStatus.BrandNew=>.05m,GimmickStatus.Established=>0m,GimmickStatus.Stale=>-.10m,GimmickStatus.VeryStale=>-.20m,_=>throw new InvalidOperationException("Random is initialization only.")};
    public static decimal CrowdModifier(GimmickClass rating,GimmickStatus status)=>RatingModifier(rating)+StatusModifier(status);
    public static (int Min,int Max) LifespanRange(GimmickClass rating)=>rating switch
    {GimmickClass.Awful=>(3,6),GimmickClass.Poor=>(6,12),GimmickClass.Average=>(12,24),GimmickClass.VeryGood=>(24,36),GimmickClass.Great=>(36,60),GimmickClass.Legendary=>(60,120),_=>throw new ArgumentOutOfRangeException(nameof(rating))};
    public static decimal CheckLifespan(GimmickClass rating,decimal lifespan)
    {var (min,max)=LifespanRange(rating);return lifespan>=min&&lifespan<=max?lifespan:throw new InvalidOperationException("Lifespan outside approved class range.");}
    public static decimal Proficiency(GimmickBasis basis,IReadOnlySet<int> ids)
    {
        var uid=Definition(basis).ProficiencyUID;
        if(!uid.HasValue)return 0m;
        bool positive=ids.Contains(uid.Value),negative=ids.Contains(uid.Value+10);
        if(positive&&negative)throw new InvalidOperationException("Incompatible proficiency assignments.");
        return positive?.20m:negative?-.20m:0m;
    }
    public static decimal Base(GimmickBasis basis,IReadOnlyDictionary<GimmickSkill,decimal> skills)
    {var d=Definition(basis);return .60m*MatchWorkerRules.Score(skills[d.Primary])+.40m*MatchWorkerRules.Score(skills[d.Secondary]);}
    public static decimal Product(GimmickBasis basis,IReadOnlyDictionary<MatchProductFeature,int> features,Func<GimmickDefinition,IReadOnlyDictionary<MatchProductFeature,int>,decimal> normalize)
    {
        var d=Definition(basis);if(d.Favourable.Count==0&&d.Unfavourable.Count==0)return 0m;
        decimal p=normalize(d,features);return p is >=-15m and <=15m?p:throw new InvalidOperationException("Product modifier outside approved bounds.");
    }
    public static decimal Initial(GimmickBasis basis,IReadOnlyDictionary<GimmickSkill,decimal> skills,decimal product,IReadOnlySet<int> ids,
        bool substantiallyDifferentFromSignature,decimal ideaPoints,decimal frequencyPoints,decimal promotionPoints,decimal variation)
    {
        if(product is <-15m or >15m||variation is <-10m or >10m||ideaPoints is not (-10m or 0m or 10m)||
            frequencyPoints is not (-20m or -10m or -5m or 0m)||promotionPoints is not (-15m or -10m or 0m or 5m or 10m or 15m)||
            basis==GimmickBasis.Standard&&product!=0m)throw new ArgumentException("Invalid initial rating inputs.");
        decimal modifier=Proficiency(basis,ids)+(ids.Contains(496)&&basis is GimmickBasis.Legitimate or GimmickBasis.Realistic?.20m:0m)
            +(ids.Contains(462)&&substantiallyDifferentFromSignature?-.25m:0m);
        return Math.Clamp((Base(basis,skills)+product)*(1m+AttributeEffectRules.Cap(AttributeCalculation.InitialGimmick,modifier))+ideaPoints+frequencyPoints+promotionPoints+variation,0m,100m);
    }
    public static decimal DebutPenalty(DateOnly? previous,DateOnly date)
    {if(!previous.HasValue)return 0m;var p=previous.Value;if(date<p)throw new ArgumentException("Date precedes previous debut.");return date<p.AddMonths(3)?-20m:date<p.AddMonths(6)?-10m:date<p.AddMonths(12)?-5m:0m;}
    public static decimal TurnPenalty(DateOnly? previous,DateOnly date)=>DebutPenalty(previous,date) switch {-20m=>-.30m,-10m=>-.20m,-5m=>-.10m,_=>0m};
    public static decimal ReturnRecovery(DateOnly retired,DateOnly date)
    {if(date<retired)throw new ArgumentException("Date precedes retirement.");return date<retired.AddMonths(6)?0m:date<retired.AddMonths(12)?.15m:date<retired.AddMonths(24)?.30m:date<retired.AddMonths(36)?.50m:.75m;}
    public static decimal TurnRecovery(GimmickClass reception)=>reception switch
    {GimmickClass.Awful or GimmickClass.Poor=>0m,GimmickClass.Average=>.05m,GimmickClass.VeryGood=>.10m,GimmickClass.Great=>.20m,GimmickClass.Legendary=>.30m,_=>throw new ArgumentOutOfRangeException(nameof(reception))};
    public static decimal PromotionPoints(GimmickClass rating)=>rating switch
    {GimmickClass.Awful=>-15m,GimmickClass.Poor=>-10m,GimmickClass.Average=>0m,GimmickClass.VeryGood=>5m,GimmickClass.Great=>10m,GimmickClass.Legendary=>15m,_=>throw new ArgumentOutOfRangeException(nameof(rating))};
    public static decimal IdeaPoints(CreativeDeployment? d,int company,int action,int worker,DateOnly date)
    {
        if(d is null)return 0m;
        if(!d.Consumed||d.Outcome is null||d.Idea.Type!=CreativeIdeaType.GimmickIdea||d.Idea.CompanyUID!=company||
            d.Action.CompanyUID!=company||d.Action.ActionUID!=action||d.Action.Type!=CreativeIdeaType.GimmickIdea||
            !CreativeIdeaRules.Available(d.Idea,date)||d.Idea.Restriction!=0&&d.Idea.Restriction!=worker)
            throw new InvalidOperationException("Use the existing executed Gimmick Idea for this actual debut.");
        return d.Outcome==CreativeIdeaOutcome.Success?10m:-10m;
    }
    public static (decimal Advantage,decimal Disadvantage) TraitChances(GimmickClass rating)=>rating switch
    {GimmickClass.Awful=>(5m,90m),GimmickClass.Poor=>(15m,75m),GimmickClass.Average=>(25m,25m),GimmickClass.VeryGood=>(50m,15m),GimmickClass.Great=>(75m,10m),GimmickClass.Legendary=>(100m,5m),_=>throw new ArgumentOutOfRangeException(nameof(rating))};
    public static bool Roll(decimal percent,decimal sample)
    {if(percent is <0m or >100m||sample is <0m or >=100m)throw new ArgumentOutOfRangeException();return sample<percent;}
    public static void ValidateTraits(GimmickTraits traits)
    {if(traits.Advantage.HasValue&&!Enum.IsDefined(traits.Advantage.Value)||traits.Disadvantage.HasValue&&!Enum.IsDefined(traits.Disadvantage.Value)||
        traits.Advantage.HasValue&&traits.Disadvantage.HasValue&&(int)traits.Advantage.Value==(int)traits.Disadvantage.Value)throw new InvalidOperationException("Invalid or opposing traits.");}
    public static GimmickTraits GenerateTraits(GimmickClass rating,decimal advantageRoll,decimal disadvantageRoll,
        Func<bool,bool,GimmickTraits> select)
    {
        var (a,d)=TraitChances(rating);bool hasA=Roll(a,advantageRoll),hasD=Roll(d,disadvantageRoll);
        var traits=select(hasA,hasD);ValidateTraits(traits);
        if(!hasA&&traits.Advantage.HasValue||!hasD&&traits.Disadvantage.HasValue||hasA&&!hasD&&!traits.Advantage.HasValue||
            hasD&&!hasA&&!traits.Disadvantage.HasValue||hasA&&hasD&&traits.Advantage is null&&traits.Disadvantage is null)
            throw new InvalidOperationException("Trait selection contradicts independent rolls.");
        return traits;
    }
    public static GimmickTraitEffects TraitEffects(GimmickTraits t)
    {
        ValidateTraits(t);decimal E(GimmickAdvantage a,GimmickDisadvantage d,decimal positive)=>t.Advantage==a?positive:t.Disadvantage==d?-positive:0m;
        return new(E(GimmickAdvantage.HighlyMarketable,GimmickDisadvantage.DifficultToMarket,.25m),E(GimmickAdvantage.AudienceConnection,GimmickDisadvantage.LimitedAudienceAppeal,.15m),
            E(GimmickAdvantage.LongLasting,GimmickDisadvantage.ShortShelfLife,-.25m),E(GimmickAdvantage.CrowdFavourite,GimmickDisadvantage.DifficultToSustain,.15m),
            E(GimmickAdvantage.EasyToPortray,GimmickDisadvantage.DifficultToPortray,-.25m),E(GimmickAdvantage.CreativePotential,GimmickDisadvantage.CreativelyRestrictive,.25m),
            E(GimmickAdvantage.MainstreamAppeal,GimmickDisadvantage.LimitedMainstreamAppeal,.25m),E(GimmickAdvantage.CultFollowing,GimmickDisadvantage.NicheAppeal,.25m));
    }
    public static decimal Consumption(int count)=>count switch {<0=>throw new ArgumentOutOfRangeException(nameof(count)),0=>.10m,1=>.25m,<=3=>.50m,<=5=>1m,<=8=>1.25m,<=12=>1.50m,_=>2m};
    public static decimal Deterioration(int count,bool signature,GimmickTraits traits,Func<decimal,decimal,decimal,decimal> combine)
    {
        decimal basis=Consumption(count),s=signature?-.75m:0m,t=TraitEffects(traits).Deterioration;
        decimal result=s!=0m&&t!=0m?combine(basis,s,t):basis*(1m+s+t);
        return result>0m?result:throw new InvalidOperationException("Combined deterioration must remain positive; policy pending.");
    }
    public static decimal SegmentDevelopment(decimal difference,Func<decimal,decimal> fractionalPolicy)
    {
        decimal magnitude=Math.Abs(difference);
        if(magnitude%1m!=0m&&magnitude>10m&&magnitude<11m||magnitude>20m&&magnitude<21m||magnitude>40m&&magnitude<41m)
        {
            decimal resolved=fractionalPolicy(difference);
            if(resolved is not (-1m or -.50m or -.25m or 0m or .25m or .50m or 1m)||resolved!=0m&&Math.Sign(resolved)!=Math.Sign(difference))
                throw new InvalidOperationException("Invalid fractional band policy.");
            return resolved;
        }
        return Math.Sign(difference)*(magnitude<=10m?0m:magnitude<=20m?.25m:magnitude<=40m?.50m:1m);
    }
    public static decimal ModifyDevelopment(decimal delta,GimmickClass rating,GimmickBasis basis,IReadOnlySet<int> ids,GimmickTraits traits,Func<decimal,decimal,decimal,decimal>? combine=null)
    {
        decimal p=Proficiency(basis,ids),a=delta>0m?p+(ids.Contains(463)&&rating is GimmickClass.Awful or GimmickClass.Poor?.50m:0m):-p;
        var t=TraitEffects(traits);
        decimal attribute=AttributeEffectRules.Cap(AttributeCalculation.GimmickDevelopment,a),trait=delta>0m?t.PositiveDevelopment:t.NegativeDevelopmentMagnitude;
        if(delta==0m)return 0m;
        decimal result=attribute!=0m&&trait!=0m?(combine??throw new InvalidOperationException("Resolve Attribute and character-trait development stacking."))(delta,attribute,trait):delta*(1m+attribute+trait);
        if(result!=0m&&Math.Sign(result)!=Math.Sign(delta))throw new InvalidOperationException("Development modifier cannot reverse direction.");
        return result;
    }
    public static GimmickAdjustmentTerms Adjustment(GimmickAdjustment level)=>level switch
    {GimmickAdjustment.Minor=>new(85m,.15m,-2m,10m,3),GimmickAdjustment.Moderate=>new(65m,.30m,-5m,25m,6),GimmickAdjustment.Major=>new(45m,.50m,-10m,50m,12),_=>throw new ArgumentOutOfRangeException(nameof(level))};
    public static decimal AdjustmentChance(GimmickAdjustment level,decimal acting,decimal charisma,GimmickBasis basis,IReadOnlySet<int> ids)=>
        Math.Clamp((Adjustment(level).SuccessPercent+.5m*(.60m*MatchWorkerRules.Score(acting)+.40m*MatchWorkerRules.Score(charisma)-50m))*(1m+Proficiency(basis,ids)),5m,95m);
    public static decimal AiChance(GimmickClass rating,GimmickStatus status)
    {
        _=RatingModifier(rating);_=StatusModifier(status);
        decimal[,] table={{0,30,50,75},{0,15,35,60},{0,5,25,50},{0,0,20,40},{0,0,15,35},{0,0,10,30}};
        return table[(int)rating-1,(int)status-1];
    }
    public static decimal SignatureReplacementWillingness(decimal basis,bool signature,bool substantiallyDifferent)=>
        basis is <0m or >100m?throw new ArgumentOutOfRangeException(nameof(basis)):basis*(signature&&substantiallyDifferent?.10m:1m);
    public static BookerDecisionQuality DecisionQuality(decimal skill)=>(BookerDecisionQuality)Math.Max(0,(int)Math.Ceiling(MatchWorkerRules.Score(skill)/20m)-1);
    // 024 consumes these contributions, not a separate progression system.
    public static decimal PositivePopularityModifier(GimmickClass rating,GimmickTraits traits,bool mainstream=false)=>
        RatingModifier(rating)+TraitEffects(traits).PositivePopularity+(mainstream?TraitEffects(traits).MainstreamPopularity:0m);
}
