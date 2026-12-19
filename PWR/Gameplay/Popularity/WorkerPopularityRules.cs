using PWR.Gameplay.Incidents;
using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.Ratings;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Gimmicks;

namespace PWR.Gameplay.Popularity;

public sealed record WorkerShowTerms(decimal Multiplier,decimal GainCap,decimal LossCap);
public sealed record WorkerBroadcastExposure(int DistributionUID,RegionalBroadcastExposure Source,decimal ActualAudience,decimal ExpectedAudience);
public enum PassivePublicDuty { Manager,Commentator,Referee,Backstage }
public enum PublicityOutcome { Neutral,Positive,Negative }
public enum RegionalRecognition { Unknown,Obscure,RelativelyUnknown,SomewhatKnown,Recognized,Familiar,WellKnown,Popular,VeryPopular,Famous,Iconic }
public sealed record WorkerGimmickEffects(GimmickClass Rating,GimmickTraits Traits);
public sealed record WorkerTitleOutcome(decimal Prestige,bool WonTitle,bool Defended);
public sealed record PopularityOpponent(int WorkerUID,decimal WeightDifference,bool Defeated,bool FinalBoss);
public sealed record WorkerMatchOutcome(bool Won,FinishSelection Finish,IndividualFocus Focus,decimal Charisma,
    IReadOnlyList<PopularityOpponent> Opposition,WorkerTitleOutcome? Title=null);
public static class WorkerPopularityRules
{
    // TODO(PWR-WP-02): Midpoint display convention, multipart and reduced-role aggregation.
    // TODO(PWR-WP-03): Mixed segments, title/Final Boss and scoped focus weighting.
    // TODO(PWR-WP-04): Actual audience units, allocation, zero expectation, delayed airing and rights.
    // TODO(PWR-WP-06): Short Term Momentum direct modifier reserved to 025.
    // TODO(PWR-WP-07): Multiple title/retention cases and Prestige progression.
    // TODO(PWR-WP-08): Final Boss qualification, multiple holders and exact reward scope.
    // TODO(PWR-WP-10): Actual publicity opportunity/outcome and contract context.
    // TODO(PWR-WP-11): Super/Ultra Spillover deferred to Eras.
    // TODO(PWR-WP-15): Multiple passive roles and actual eligibility.
    // TODO(PWR-WP-16): Balance tests for performance, caps, inactivity and 95+ neutral band.
    public static decimal BaseChange(int averageCrowd,int popularity)
    {
        if(averageCrowd is <0 or >100||popularity is <0 or >100)throw new ArgumentOutOfRangeException();
        int d=averageCrowd-popularity,m=Math.Abs(d);
        return Math.Sign(d)*(m<=5?0m:m<=10?.10m:m<=20?.20m:m<=30?.30m:m<=40?.40m:.50m);
    }
    public static int AverageCrowd(IEnumerable<decimal> values)
    {
        var rows=values.ToArray();
        if(rows.Length==0||rows.Any(x=>x is <0m or >100m))throw new ArgumentException("Eligible individual Crowd Ratings required.");
        return MatchRatingRules.Display(rows.Average());
    }
    public static decimal PerformanceFactor(decimal? rating)
    {
        if(!rating.HasValue)return 1m;
        return MatchWorkerRules.Score(rating.Value) switch {<20m=>.50m,<40m=>.75m,<60m=>1m,<70m=>1.05m,<80m=>1.10m,<90m=>1.20m,<95m=>1.30m,_=>1.50m};
    }
    public static WorkerShowTerms ShowTerms(PopularityShowType type)=>type switch
    {
        PopularityShowType.House=>new(0m,.05m,0m),
        PopularityShowType.Throwaway=>new(.25m,.25m,.15m),PopularityShowType.Touring=>new(.50m,.50m,.25m),
        PopularityShowType.BTelevision=>new(.50m,1m,.50m),PopularityShowType.ATelevision=>new(1m,2m,1m),
        PopularityShowType.RegularEvent=>new(1.25m,2.50m,1.25m),PopularityShowType.SpecialEvent=>new(1.50m,3m,1.50m),
        PopularityShowType.MajorEvent=>new(1.75m,4m,2m),PopularityShowType.FlagshipEvent=>new(2m,5m,2.50m),
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    public static decimal AttendanceFactor(int attendance)=>attendance switch
    {<0=>throw new ArgumentOutOfRangeException(nameof(attendance)),0=>0m,<=100=>.25m,<=500=>.50m,<=1000=>.75m,<=5000=>1m,
        <=10000=>1.25m,<=20000=>1.50m,<=40000=>1.75m,_=>2m};
    public static decimal CoverageFactor(CoverageLevel coverage)=>Enum.IsDefined(coverage)?(int)coverage*.25m:throw new ArgumentOutOfRangeException(nameof(coverage));
    public static decimal ViewershipFactor(decimal actual,decimal expected,Func<decimal,decimal> zeroExpectedPolicy)
    {
        if(actual<0m||expected<0m)throw new ArgumentOutOfRangeException();
        if(actual==0m)return 0m;
        if(expected==0m)
        {
            decimal resolved=zeroExpectedPolicy(actual);
            return resolved is >=0m and <=2m?resolved:throw new InvalidOperationException("Invalid zero-expected audience policy.");
        }
        decimal ratio=actual>=2m*expected?2m:actual/expected;
        return ratio switch {<.25m=>.25m,<.50m=>.50m,<.75m=>.75m,<.90m=>.90m,<1.10m=>1m,<1.25m=>1.10m,<1.50m=>1.25m,<2m=>1.50m,_=>2m};
    }
    public static IReadOnlyDictionary<int,decimal> BroadcastFactors(DateOnly recording,PopularityShowType type,
        IReadOnlyDictionary<int,string> geography,IEnumerable<WorkerBroadcastExposure> broadcasts,
        Func<decimal,decimal> zeroExpectedPolicy,Func<RegionalBroadcastExposure,decimal> delayedPolicy)
    {
        StandardSpillover.ValidateGeography(geography);
        var rows=broadcasts.ToArray();
        if(rows.Any(b=>b.DistributionUID<=0||b.Source.BroadcasterUID<=0||!geography.ContainsKey(b.Source.RegionUID)||!Enum.IsDefined(b.Source.Coverage))||
            rows.Select(b=>(b.DistributionUID,b.Source.RegionUID)).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Distinct authoritative distribution/region identities required; no repeat airing credit.");
        var result=geography.Keys.ToDictionary(x=>x,_=>0m);
        if(type==PopularityShowType.House)return result;
        foreach(var b in rows.Where(x=>x.Source.RightsAuthorized&&x.Source.Coverage!=CoverageLevel.None))
            result[b.Source.RegionUID]+=CoverageFactor(b.Source.Coverage)*ViewershipFactor(b.ActualAudience,b.ExpectedAudience,zeroExpectedPolicy)*
                CompanyPopularityRules.ExposureMultiplier(recording,type,b.Source,delayedPolicy);
        return result;
    }
    public static decimal Diminishing(int popularity)=>popularity switch
    {<0 or >100=>throw new ArgumentOutOfRangeException(nameof(popularity)),<50=>1m,<60=>.90m,<70=>.80m,<80=>.65m,<85=>.50m,<90=>.35m,<95=>.20m,<100=>.10m,_=>0m};
    public static decimal Diminish(decimal change,int popularity)=>change>0m?change*Diminishing(popularity):change;
    public static decimal CapShow(decimal change,PopularityShowType type,int popularity)
    {var t=ShowTerms(type);return Diminish(Math.Clamp(change,-t.LossCap,t.GainCap),popularity);}
    public static decimal HouseGain(int popularity,bool participating,bool host)=>participating&&host?Diminish(.05m,popularity):0m;
    public static decimal PassiveBase(PassivePublicDuty duty)=>duty switch
    {PassivePublicDuty.Manager=>.050m,PassivePublicDuty.Commentator=>.025m,PassivePublicDuty.Referee=>.010m,PassivePublicDuty.Backstage=>0m,_=>throw new ArgumentOutOfRangeException(nameof(duty))};
    public static decimal VictoryBonus(decimal opponentAdvantage)=>opponentAdvantage switch
    {<=10m=>.15m,<=20m=>.25m,<=30m=>.35m,<=40m=>.45m,_=>.50m};
    public static decimal ChampionshipBonus(WorkerTitleOutcome title)
    {
        if(title.WonTitle&&title.Defended)throw new ArgumentException("One actual title outcome required.");
        decimal bonus=MatchWorkerRules.Score(title.Prestige) switch {<20m=>0m,<40m=>.05m,<60m=>.10m,<80m=>.20m,<90m=>.30m,_=>.50m};
        return title.WonTitle?bonus:title.Defended?bonus*.50m:0m;
    }
    public static decimal EffectiveVictoryBonus(WorkerMatchOutcome match,int ownPopularity,Func<int,int> opponentPopularity)
    {
        if(!match.Won)return 0m;
        if(!match.Finish.WinningSide.HasValue)throw new InvalidOperationException("Victory requires actual winning side.");
        var defeated=match.Opposition.Where(o=>o.Defeated).ToArray();
        if(defeated.Length==0)throw new InvalidOperationException("Use actual defeated opposition.");
        decimal bonus=VictoryBonus(defeated.Average(o=>(decimal)opponentPopularity(o.WorkerUID))-ownPopularity);
        decimal domination=match.Focus.Domination?MatchWorkerRules.DominationPopularityEffectiveness(match.Charisma)??throw new InvalidOperationException("Domination unavailable."):1m;
        return bonus*MatchBookingRules.ResultProgressionFactor(match.Finish)*domination;
    }
    public static decimal ApplyFocus(decimal change,WorkerMatchOutcome match,IReadOnlySet<int> ids)
    {
        if(AttributeEffectRules.UnderdogRestriction(ids,match.Focus))throw new InvalidOperationException("Underdog focus unavailable.");
        var factors=MatchWorkerRules.Progression(match.Focus);
        if(change>0m)return match.Focus.Burial?0m:change*factors.PopularityGain;
        if(change<0m)
        {
            if(ids.Contains(429)&&match.Opposition.Any(o=>o.WeightDifference>=100m)&&(match.Focus.Protect||match.Focus.Burial))
                throw new InvalidOperationException("Resolve overlapping Underdog and focus loss policy.");
            return AttributeEffectRules.UnderdogLoss(ids,change*factors.PopularityLoss*(match.Focus.Burial?1.50m:1m),
                match.Opposition.Select(o=>o.WeightDifference).ToArray());
        }
        return 0m;
    }
    // Use existing Attribute fraction on the same earned base; cap Attribute layer before adding character effects.
    public static decimal PositiveModifier(IReadOnlySet<int> ids,WorkerGimmickEffects? gimmick,bool mainstream=false,decimal additionalAttribute=0m)
    {
        decimal a=AttributeEffectRules.PositivePopularityFraction(ids,mainstream,additionalAttribute);
        return a+(gimmick is null?0m:GimmickRules.PositivePopularityModifier(gimmick.Rating,gimmick.Traits,mainstream));
    }
    public static decimal SpilloverModifier(IReadOnlySet<int> ids,WorkerGimmickEffects? gimmick)=>
        AttributeEffectRules.SpilloverFraction(ids)+(gimmick is null?0m:GimmickRules.TraitEffects(gimmick.Traits).Spillover);
    public static decimal PublicityBase(IncidentSignificance significance)=>significance switch
    {IncidentSignificance.Insignificant=>0m,IncidentSignificance.Minor=>.25m,IncidentSignificance.Moderate=>.50m,
        IncidentSignificance.Significant=>1m,IncidentSignificance.Major=>2.50m,IncidentSignificance.Exceptional=>5m,
        IncidentSignificance.Phenomenal=>10m,_=>throw new ArgumentOutOfRangeException(nameof(significance))};
    public static decimal PublicityChange(IncidentSignificance significance,PublicityOutcome outcome,int popularity,IReadOnlySet<int> ids,
        WorkerGimmickEffects? gimmick,bool mainstream)
    {
        decimal basis=PublicityBase(significance),magnet=ids.Contains(412)?.25m:0m;
        // Publicity-specific character trait only. Ordinary earned-show rating/Audience Connection scope not assumed for publicity.
        decimal trait=mainstream&&gimmick is not null?GimmickRules.TraitEffects(gimmick.Traits).MainstreamPopularity:0m;
        return outcome switch
        {
            PublicityOutcome.Neutral=>0m,
            PublicityOutcome.Positive=>Diminish(basis*(1m+AttributeEffectRules.PositivePopularityFraction(ids,mainstream,magnet)+trait),popularity),
            PublicityOutcome.Negative=>-basis*(1m+magnet),
            _=>throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }
    public static decimal InactivityLoss(int completedInactiveMonths)=>completedInactiveMonths switch
    {<0=>throw new ArgumentOutOfRangeException(nameof(completedInactiveMonths)),<6=>0m,<12=>.10m,<24=>.25m,<36=>.50m,_=>.75m};
    public static RegionalRecognition Recognition(int popularity)=>popularity switch
    {<0 or >100=>throw new ArgumentOutOfRangeException(nameof(popularity)),0=>RegionalRecognition.Unknown,<=10=>RegionalRecognition.Obscure,<=20=>RegionalRecognition.RelativelyUnknown,
        <=30=>RegionalRecognition.SomewhatKnown,<=40=>RegionalRecognition.Recognized,<=50=>RegionalRecognition.Familiar,<=60=>RegionalRecognition.WellKnown,
        <=70=>RegionalRecognition.Popular,<=80=>RegionalRecognition.VeryPopular,<=90=>RegionalRecognition.Famous,_=>RegionalRecognition.Iconic};
}
