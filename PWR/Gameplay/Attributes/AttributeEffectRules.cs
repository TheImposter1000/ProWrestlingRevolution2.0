using PWR.Gameplay.Ratings;
using PWR.Gameplay.Workers;
using PWR.Gameplay.Backstage;
namespace PWR.Gameplay.Attributes;

public enum AttributeCalculation { MatchPerformance,AnglePerformance,CrowdContribution,ProducerPerformance,CommentaryPerformance,RefereePerformance,BookingTeam,InitialGimmick,StarQuality,SkillDevelopment,PositivePopularity,Spillover,GimmickDevelopment,Merchandise,ContractPreference,MoraleMagnitude,EventProbability }
public enum AttributeIncident { PositiveInteraction,NegativeInteraction,PhysicalAltercation,Unreliability }
public enum AttributeMoraleReason { Ordinary,Criticism,Warning,Praise,AcceptedSuggestion,RejectedSuggestion,InadequateAmenities,InadequateDiscipline,PoliticalExclusion,CelebrityParticipation,AccidentalInjury,PoorPerformance,PoorGimmickReception,DecliningStorylineHeat,UnconsultedIdentityChange,ChampionshipWin,ChampionshipLoss,UnfavourableBooking,CompetitiveResult,MajorShowOmission,TelevisionOmission,PerceptionDecline,DiscretionaryBonus,MistreatmentOfColleague,RomanticDevelopment,Infidelity,RejectedFatigueLeave,UnwantedAuthorityRemoval,BookingTeamExclusion }
public enum AttributeAlignment { Babyface,Heel }
public enum AttributeMatchFeature { Chain,Cage,Tables,Ladder,Weapons,Deathmatch,IronMan,Submission,LastManStanding,Hardcore,EyeCandy,Cinematic,Stipulation,Intergender }
public sealed record AttributeMatchFacts(AttributeAlignment? Alignment=null,bool SeasonFinale=false,bool UnimportantShow=false,bool HistoricEvent=false,
    bool Championship=false,bool MainEvent=false,bool Comeback=false,bool LowerPerceptionOpponent=false,bool NegativePersonalOpponent=false,
    bool OtherGenderOpponent=false,bool HomeRegion=false,IReadOnlySet<AttributeMatchFeature>? Features=null,
    IReadOnlyList<decimal>? OpponentWeightDifferences=null);
public sealed record AttributeAngleFacts(AttributeAlignment? Alignment=null,bool SeasonFinale=false,bool HistoricEvent=false,bool HomeRegion=false);
public sealed record AttributeRatingContext(IReadOnlyDictionary<int,IReadOnlySet<int>> Assignments,
    IReadOnlyDictionary<int,AttributeMatchFacts>? MatchFacts=null,IReadOnlyDictionary<int,AttributeAngleFacts>? AngleFacts=null)
{
    private static readonly IReadOnlySet<int> Empty=new HashSet<int>();
    public IReadOnlySet<int> Of(int worker)=>Assignments.TryGetValue(worker,out var ids)?ids:Empty;
    public AttributeMatchFacts Match(int worker)=>MatchFacts?.GetValueOrDefault(worker)??new();
    public AttributeAngleFacts Angle(int worker)=>AngleFacts?.GetValueOrDefault(worker)??new();
}
public static class AttributeEffectRules
{
    // TODO(PWR-AT-05): Resolve upstream combination stages and unexposed context/penalty sources.
    // TODO(PWR-AT-06): Attribute 461 two-stage evaluation without reroll; authoritative achievement history.
    // TODO(PWR-AT-07): Actual morale event service and incident evaluation/checkpoint, no base rates.
    // TODO(PWR-AT-08): Future Worker Popularity, Momentum, Gimmick, skill, injury and other integrations.
    // TODO(PWR-AT-09): Staff specialty contexts, product compatibility, remaining restrictions and unsupported sources.
    public static decimal Cap(AttributeCalculation type,decimal fraction)
    {
        var (lo,hi)=type switch
        {
            AttributeCalculation.MatchPerformance or AttributeCalculation.AnglePerformance or AttributeCalculation.CrowdContribution or AttributeCalculation.InitialGimmick=>(-.50m,.50m),
            AttributeCalculation.ProducerPerformance or AttributeCalculation.CommentaryPerformance or AttributeCalculation.RefereePerformance or AttributeCalculation.BookingTeam or AttributeCalculation.StarQuality=>(-.30m,.30m),
            AttributeCalculation.SkillDevelopment=>(-.75m,2m),AttributeCalculation.MoraleMagnitude=>(-1m,2m),
            AttributeCalculation.EventProbability=>(-.90m,2m),
            AttributeCalculation.PositivePopularity or AttributeCalculation.Spillover or AttributeCalculation.GimmickDevelopment or AttributeCalculation.Merchandise or AttributeCalculation.ContractPreference=>(-.75m,1m),
            _=>throw new ArgumentOutOfRangeException(nameof(type))
        };
        return Math.Clamp(fraction,lo,hi);
    }
    public static decimal Rating(decimal basis,AttributeCalculation type,decimal fraction)=>MatchWorkerRules.Clamp(basis*(1m+Cap(type,fraction)));
    public static decimal Probability(decimal basis,decimal fraction,bool prevented=false)
    {
        if(basis is <0m or >1m)throw new ArgumentOutOfRangeException(nameof(basis));
        return prevented?0m:Math.Clamp(basis*(1m+Cap(AttributeCalculation.EventProbability,fraction)),0m,1m);
    }
    public static decimal Penalty(decimal magnitude,IEnumerable<decimal> reductions,bool immunity=false,decimal amplification=0m)
    {
        if(magnitude<0m||amplification<0m||reductions.Any(r=>r<0m))throw new ArgumentOutOfRangeException();
        return immunity?0m:magnitude*(1m-Math.Min(.75m,reductions.Sum())+amplification);
    }
    private static decimal Has(IReadOnlySet<int> ids,int id,decimal fraction)=>ids.Contains(id)?fraction:0m;
    public static decimal Alignment(IReadOnlySet<int> ids,AttributeAlignment? alignment)=>alignment switch
    {
        AttributeAlignment.Babyface=>Has(ids,139,.10m)+Has(ids,140,.05m)+Has(ids,141,-.10m)+Has(ids,142,-.20m)+Has(ids,143,.10m),
        AttributeAlignment.Heel=>Has(ids,139,-.20m)+Has(ids,140,-.10m)+Has(ids,141,.05m)+Has(ids,142,.10m)+Has(ids,144,.10m),_=>0m
    };
    public static bool Major(MatchAim aim)=>aim is MatchAim.Spectacle or MatchAim.Epic or MatchAim.OnceInALifetime;
    public static decimal Match(IReadOnlySet<int> ids,AttributeMatchFacts facts,MatchAim aim,MatchRule rule,MatchNotes notes,IndividualFocus focus,decimal minutes,bool royal)
    {
        bool F(AttributeMatchFeature f)=>facts.Features?.Contains(f)==true;
        decimal major=(facts.SeasonFinale?Has(ids,165,.10m):0m)+(Major(aim)?Has(ids,166,.10m):0m)+(facts.Championship?Has(ids,170,.05m):0m)+(facts.MainEvent?Has(ids,171,.05m):0m);
        decimal result=Alignment(ids,facts.Alignment)+Math.Min(.20m,major)+(Major(aim)?Has(ids,169,-.10m):0m);
        if(facts.UnimportantShow&&!ids.Contains(168))result+=Has(ids,167,-.05m);
        bool specialist=ids.Any(id=>id switch {172=>F(AttributeMatchFeature.Chain),173=>F(AttributeMatchFeature.Cage),174=>F(AttributeMatchFeature.Tables),
            175=>F(AttributeMatchFeature.Ladder),176=>F(AttributeMatchFeature.Weapons),177=>F(AttributeMatchFeature.Deathmatch),178=>royal,
            179=>F(AttributeMatchFeature.IronMan),180=>F(AttributeMatchFeature.Submission),181=>F(AttributeMatchFeature.LastManStanding),
            182=>rule is MatchRule.TwoOfThreeFalls or MatchRule.MostFalls,_=>false});
        if(specialist)result+=.10m;
        if(aim==MatchAim.Comedy)result+=Has(ids,183,-.20m)+Has(ids,184,-.10m)+Has(ids,185,.10m)+Has(ids,186,.20m);
        if(ids.Contains(220)){if(focus.Domination)result+=.10m;if(notes.SlowBuild||minutes>10m||aim is MatchAim.WorkCrowd or MatchAim.CalmCrowd)result-=.10m;}
        if(ids.Contains(221))result+=minutes<5m?-.20m:minutes<10m?-.15m:minutes<15m?-.10m:minutes>=20m&&notes.SlowBuild?.10m:0m;
        if(focus.Domination)result+=Has(ids,222,.10m);
        if(notes.Script)result+=Has(ids,223,-.20m)+Has(ids,228,.10m);else result+=Has(ids,229,.10m);
        if(minutes>=30m)result+=Has(ids,226,.10m);
        if(facts.Comeback)result+=Has(ids,227,.10m);
        if(facts.LowerPerceptionOpponent)result+=Has(ids,218,-.10m)+Has(ids,219,.10m);
        result+=Has(ids,284,-.10m)+Has(ids,285,-.20m)+Has(ids,413,.05m)+Has(ids,417,.10m)+Has(ids,418,-.10m);
        if(F(AttributeMatchFeature.Cinematic))result+=Has(ids,430,.10m);
        if(facts.OpponentWeightDifferences?.Any(x=>x>=100m)==true)result+=Has(ids,450,.10m);
        if(facts.OpponentWeightDifferences?.Any(x=>x<=-100m)==true)result+=Has(ids,451,.10m);
        if(aim==MatchAim.StealShow)result+=Has(ids,452,.10m);
        if(aim is MatchAim.HighSpots or MatchAim.CarCrash)result+=Has(ids,453,.10m);
        if(aim==MatchAim.TechnicalMasterclass)result+=Has(ids,454,.10m);
        if(aim==MatchAim.WildBrawl)result+=Has(ids,455,.10m);
        if(facts.NegativePersonalOpponent)result+=Has(ids,456,.10m)+Has(ids,457,-.10m);
        if(facts.OtherGenderOpponent&&F(AttributeMatchFeature.Intergender))result+=Has(ids,458,.10m);
        // 461 requires a frozen preliminary Match Rating; do not apply here or rerun randomness.
        return Cap(AttributeCalculation.MatchPerformance,result);
    }
    public static decimal Angle(IReadOnlySet<int> ids,AttributeAngleFacts facts,AngleRole role,bool speaks,AngleDialogue dialogue,AngleStatus status)
    {
        decimal result=Alignment(ids,facts.Alignment);
        if(role==AngleRole.ComicRelief)result+=Has(ids,187,-.20m)+Has(ids,188,-.10m)+Has(ids,189,.10m)+Has(ids,190,.20m);
        if(speaks)result+=dialogue==AngleDialogue.Scripted?Has(ids,194,-.10m)+Has(ids,196,.10m):Has(ids,193,-.10m)+Has(ids,195,.10m);
        if(role==AngleRole.WorkingTheCrowd&&status==AngleStatus.Live)result+=Has(ids,197,.10m);
        if(role==AngleRole.DramaticActing)result+=Has(ids,198,.10m);
        if(speaks)result+=Has(ids,414,.05m);
        if(role==AngleRole.CuttingAPromo)result+=Has(ids,497,.10m);
        if(role is AngleRole.Attacker or AngleRole.Fighting)result+=Has(ids,498,.10m);
        return Cap(AttributeCalculation.AnglePerformance,result);
    }
    public static decimal Crowd(IReadOnlySet<int> ids,bool home,bool finale=false,MatchAim? aim=null)=>
        Cap(AttributeCalculation.CrowdContribution,Has(ids,415,.05m)+Has(ids,416,.10m)+Has(ids,493,-.10m)+(home?Has(ids,492,.15m):0m)
            +(aim.HasValue?Has(ids,424,finale?.10m:Major(aim.Value)?.05m:0m):0m));
    public static decimal StarQuality(IReadOnlySet<int> ids,decimal basis,bool finale,bool historic)=>
        Rating(basis,AttributeCalculation.StarQuality,Has(ids,298,-.20m)+Has(ids,299,-.10m)+Has(ids,300,.10m)+Has(ids,301,.20m)+Has(ids,425,finale?.10m:historic?.05m:0m));
    public static decimal PositivePopularityFraction(IReadOnlySet<int> ids,bool mainstream=false,decimal additionalAttribute=0m)=>
        Cap(AttributeCalculation.PositivePopularity,Has(ids,298,-.20m)+Has(ids,299,-.10m)+Has(ids,300,.10m)+Has(ids,301,.20m)+Has(ids,493,-.25m)+(mainstream?Has(ids,496,.25m):0m)+additionalAttribute);
    public static decimal PositivePopularity(IReadOnlySet<int> ids,decimal delta,bool mainstream=false)=>
        delta<=0m?delta:delta*(1m+PositivePopularityFraction(ids,mainstream));
    public static decimal SpilloverFraction(IReadOnlySet<int> ids)=>Cap(AttributeCalculation.Spillover,Has(ids,494,.50m));
    public static decimal Spillover(IReadOnlySet<int> ids,decimal delta)=>delta*(1m+SpilloverFraction(ids));
    public static decimal Merchandise(IReadOnlySet<int> ids,decimal basis)=>basis*(1m+Cap(AttributeCalculation.Merchandise,Has(ids,298,-.50m)+Has(ids,299,-.25m)+Has(ids,300,.25m)+Has(ids,301,.50m)+Has(ids,414,.15m)+Has(ids,415,.15m)+Has(ids,416,.30m)));
    public static bool TagSpecialist(IReadOnlySet<int> first,IReadOnlySet<int> second,decimal experience,MatchChemistryLevel? chemistry)=>
        experience>=15m&&MatchChemistryRules.Points(chemistry)>=0m&&(first.Contains(217)||second.Contains(217));
    public static bool HostSupport(IReadOnlySet<int> ids,AngleRole role)=>ids.Contains(191)&&role is AngleRole.Interviewer or AngleRole.SegmentHost;
    public static decimal RefereeContribution(IReadOnlySet<int> ids,decimal ordinary)=>ids.Contains(499)?0m:ordinary*(ids.Contains(254)||ordinary<0m&&ids.Contains(264)?1.5m:1m);
    public static decimal FiveStarBonus(IReadOnlySet<int> ids,decimal preliminary)=>ids.Contains(461)&&preliminary>=85m?.10m:0m;
    public static bool UnderdogRestriction(IReadOnlySet<int> ids,IndividualFocus focus)=>ids.Contains(429)&&(focus.Domination||focus.KeepStrong);
    public static decimal UnderdogLoss(IReadOnlySet<int> ids,decimal loss,IReadOnlyList<decimal> opponentWeightDifferences)=>
        ids.Contains(429)&&loss<0m&&opponentWeightDifferences.Any(x=>x>=100m)?loss*.50m:loss;
    // Approved matrix: positive/negative morale, positive/negative interaction, altercation, unreliability.
    private static readonly int[][] matrix={
        new[]{0,-50,0,-90,-90,-90},new[]{-75,-75,-75,-75,-90,0},new[]{-25,-75,0,-90,-75,-75},
        new[]{25,-25,25,-50,-50,0},new[]{50,-50,75,-25,-25,0},new[]{75,-75,100,0,0,75},
        new[]{75,-75,100,-75,-75,0},new[]{75,-100,75,-75,-75,0},new[]{-100,-100,25,-25,-50,50},
        new[]{0,-100,-50,-50,-50,-90},new[]{75,75,0,25,50,0},new[]{-50,25,-75,-50,-50,0},
        new[]{0,75,0,75,100,0},new[]{0,0,-50,50,0,0},new[]{50,50,0,25,0,0},
        new[]{75,75,0,25,0,0},new[]{0,0,-25,100,50,0},new[]{0,50,-25,50,25,0},
        new[]{0,0,0,0,0,0},new[]{0,25,0,25,0,0},new[]{0,75,-75,100,100,0},
        new[]{0,0,0,50,50,100},new[]{0,0,-75,100,100,50},new[]{50,-25,100,-75,-75,0},
        new[]{25,-50,75,-75,-90,0},new[]{-25,50,-25,50,25,0},new[]{0,0,0,75,-50,0},
        new[]{-50,75,-50,50,25,0},new[]{-50,50,-50,25,0,0}};
    private static int Primary(IReadOnlySet<int> ids)=>ids.Where(x=>x is >=1 and <=29).SingleOrDefault();
    public static decimal MoraleChange(IReadOnlySet<int> ids,decimal delta,AttributeMoraleReason reason,IReadOnlySet<AttributeMoraleReason>? additionalReasons=null)
    {
        var reasons=(additionalReasons??new HashSet<AttributeMoraleReason>()).Append(reason).ToHashSet();
        bool R(params AttributeMoraleReason[] values)=>values.Any(reasons.Contains);
        bool negative=delta<0m;
        int p=Primary(ids);decimal primary=p==0?0m:matrix[p-1][negative?1:0]/100m;
        if(primary==-1m||negative&&(R(AttributeMoraleReason.PoliticalExclusion,AttributeMoraleReason.BookingTeamExclusion)&&ids.Contains(479)||
            R(AttributeMoraleReason.MajorShowOmission,AttributeMoraleReason.TelevisionOmission)&&ids.Contains(121)))return 0m;
        decimal secondary=Has(ids,63,.50m)+Has(ids,64,negative?-.50m:.50m)+Has(ids,65,negative?.50m:-.50m)+Has(ids,67,-.50m);
        if(negative&&R(AttributeMoraleReason.Criticism,AttributeMoraleReason.Warning))secondary+=Has(ids,66,-.50m);
        if(R(AttributeMoraleReason.Praise,AttributeMoraleReason.Criticism))secondary+=Has(ids,69,.50m);
        if(!negative&&R(AttributeMoraleReason.AcceptedSuggestion)||negative&&R(AttributeMoraleReason.RejectedSuggestion))secondary+=Has(ids,467,.50m);
        if(R(AttributeMoraleReason.ChampionshipWin,AttributeMoraleReason.ChampionshipLoss))secondary+=Has(ids,98,.50m);
        if(R(AttributeMoraleReason.CompetitiveResult))secondary+=Has(ids,117,.50m);
        if(R(AttributeMoraleReason.RomanticDevelopment,AttributeMoraleReason.Infidelity))secondary+=Has(ids,40,.50m);
        if(!negative&&R(AttributeMoraleReason.DiscretionaryBonus))secondary+=Has(ids,91,.50m);
        if(negative)
        {
            if(R(AttributeMoraleReason.PoorPerformance,AttributeMoraleReason.PoorGimmickReception,AttributeMoraleReason.DecliningStorylineHeat))secondary+=Has(ids,49,.50m);
            if(R(AttributeMoraleReason.UnconsultedIdentityChange))secondary+=Has(ids,51,.50m);
            if(R(AttributeMoraleReason.UnfavourableBooking))secondary+=Has(ids,116,-.50m);
            if(R(AttributeMoraleReason.MajorShowOmission))secondary+=Has(ids,122,.50m)+Has(ids,127,.50m);
            if(R(AttributeMoraleReason.TelevisionOmission))secondary+=Has(ids,127,-.50m);
            if(R(AttributeMoraleReason.PerceptionDecline))secondary+=Has(ids,124,.50m);
            if(R(AttributeMoraleReason.MistreatmentOfColleague))secondary+=Has(ids,34,.50m);
            if(R(AttributeMoraleReason.Infidelity))secondary+=Has(ids,42,.50m);
            if(R(AttributeMoraleReason.RejectedFatigueLeave))secondary+=Has(ids,128,.50m);
            if(R(AttributeMoraleReason.UnwantedAuthorityRemoval))secondary+=Has(ids,99,.50m);
            if(R(AttributeMoraleReason.InadequateAmenities))secondary+=Has(ids,475,1m);
            if(R(AttributeMoraleReason.InadequateDiscipline))secondary+=Has(ids,476,.50m);
            if(R(AttributeMoraleReason.CelebrityParticipation))secondary+=Has(ids,482,.50m);
            if(R(AttributeMoraleReason.AccidentalInjury))secondary+=Has(ids,489,-.75m);
        }
        return delta*(1m+Cap(AttributeCalculation.MoraleMagnitude,(1m+primary)*Math.Max(0m,1m+secondary)-1m));
    }
    public static IReadOnlyDictionary<AttributeIncident,decimal> IncidentModifiers(IReadOnlySet<int> ids,decimal morale,Func<int> sampleUniformIndex)
    {
        int p=Primary(ids),band=BackstageInfluenceRules.MoraleBand(morale);
        var result=new Dictionary<AttributeIncident,decimal>();
        foreach(var kind in Enum.GetValues<AttributeIncident>())
        {
            decimal value=p==0?0m:p==19?new decimal[]{-.50m,-.25m,0m,.25m,.50m,.75m,1m}[sampleUniformIndex()]:matrix[p-1][2+(int)kind]/100m;
            if(kind==AttributeIncident.NegativeInteraction&&band<2)
            {
                if(p is 11 or 13 or 15 or 16 or 20)value+=band==0?.50m:.25m;
                if(p is 18 or 28)value+=band==0?1m:.50m;
            }
            result.Add(kind,value);
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<AttributeIncident,decimal>(result);
    }
}
