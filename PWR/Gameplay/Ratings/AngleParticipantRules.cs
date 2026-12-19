using PWR.Gameplay.Morale;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.Gimmicks;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Commentary;
using PWR.Gameplay.Storylines;

namespace PWR.Gameplay.Ratings;

// Semantic domain values only. Role/location/type/status/importance storage codes require verification.
public enum AngleRole { Attacker,BackgroundPlayer,BeingInterviewed,Bodyguard,CameoAppearance,CharacterDevelopment,ComicRelief,CuttingAPromo,DramaticActing,Fighting,Interviewer,Intimidation,MakingTheSave,NonSpeakingAppearance,OffScreen,SegmentHost,SellingAnInjury,SexAppeal,SubjectOfVideo,Victim,WorkingTheCrowd }
public enum AngleLocation { InRing,Backstage,ParkingLot,Studio,OutsideBroadcast }
public enum AngleType { Angle,Interview,Video }
public enum AngleStatus { Live,PreTaped }
public enum AngleDialogue { Scripted,Unscripted }
public enum AngleContent { Generic,Serious,Comedy,Hype,Tease,Surprise,CharacterDevelopment,StorylineDevelopment,Foreshadowing }
public enum AngleImportance { Important,Unimportant }
// Verified original ContractEditorLookups codes. Not worldwide perception.
public enum ContractPush : byte { Automatic=0,EnhancementTalent=1,Opener=2,LowerMidcard=3,Midcard=4,UpperMidcard=5,MainEventer=6,SpecialAttraction=7 }
// Semantic effects, not legacy Speak_* codes (original editor has six levels).
public enum AngleLanguage { Fluent,Passable,Basic,CannotSpeak }
public sealed record AngleWorker(int UID,string Name,decimal RegionalPopularity,decimal StarQuality,decimal Momentum,
    GimmickClass Gimmick,ContractPush? Push,decimal Charisma,decimal Microphone,decimal Acting,decimal Selling,
    decimal Menace,decimal SexAppeal,decimal Brawling,decimal Puroresu,decimal Hardcore,decimal Consistency,decimal Morale,GimmickStatus? Freshness=null);
public sealed record AngleParticipant(AngleWorker Worker,AngleRole Role,bool Speaks,bool AvailableForActualPerformance,AngleLanguage? Language=null,BookingOutcome Outcome=BookingOutcome.Neutral);
public sealed record AngleManagerLink(int ManagerUID,int ClientUID);
public sealed record AnglePart(string Name,decimal Minutes,AngleLocation Location,AngleType Type,AngleStatus Status,
    AngleContent Content,IReadOnlyList<AngleParticipant> Participants,IReadOnlyList<Storyline> Storylines,
    IReadOnlyList<AngleManagerLink> ManagerLinks);
public sealed record AngleInput(int AngleUID,int CompanyUID,string Name,AngleDialogue Dialogue,AngleImportance Importance,
    string? CustomOutput,IReadOnlyList<AnglePart> Parts,IReadOnlyDictionary<MatchProductFeature,int> ProductFeatures,
    ProducerStats Producer,bool IsBroadcast,IReadOnlyList<CommentatorSkills> Commentators,
    IReadOnlyList<CommentaryExperienceEntry> CommentaryHistory,decimal CrowdHeat,bool CrowdManagement,
    int PreviousSurpriseOccurrences,IReadOnlyDictionary<ChemistryKey,MatchChemistryLevel> EstablishedChemistry,
    IReadOnlySet<ChemistryKey> EvaluatedChemistry);
public sealed record AnglePolicies(Func<AngleWorker,ContractPush> ResolveAutomaticPush,
    Func<AngleWorker,decimal> TemporaryPushContribution,
    Func<AngleWorker,decimal,decimal> MoraleModifier,
    Func<decimal,decimal> VariationRoll,
    Func<decimal,decimal> CombinedScriptedPreTapedLimit,
    Func<bool,IReadOnlyList<(decimal Value,decimal Allowance)>,decimal> SupportingOnly,
    Func<AngleContent,decimal> ContentWithoutPrincipal,
    Func<decimal,decimal,bool> SuccessfulComedy,
    Func<int,int,int> SurpriseOccurrenceNumber,
    Func<decimal,decimal> FractionalDurationCeiling,
    Func<decimal> ChemistryRoll);
public sealed record AngleIndividual(int WorkerUID,AngleRole Role,decimal? BasePerformance,decimal? Performance,
    decimal? BaseCrowd,decimal? Crowd,IReadOnlyList<RatingModifier> PerformanceModifiers,
    IReadOnlyList<RatingModifier> CrowdModifiers);
public sealed record AnglePartResult(AnglePart Part,IReadOnlyList<AngleIndividual> Individuals,decimal? Entertainment,
    decimal PreliminaryCrowd,decimal Crowd,decimal PreliminaryRating,decimal Rating,
    decimal ContentModifier,decimal StorylineModifier,decimal StartingHeatModifier,decimal HeatMovement);
public sealed record AngleProgressionEligibility(int WorkerUID,bool SkillDevelopment,bool ReducedPopularityMomentum,
    bool NormalPopularityMomentum,bool PhysicalContactReview,bool AppearancePaymentReview,bool StorylineEligible);
public sealed record AngleResultsView(decimal CrowdHeatAtEnd,int SegmentRating,string Output,IReadOnlyList<string> Feedback);
public sealed record AngleRatingResult(int AngleUID,int CompanyUID,decimal Minutes,IReadOnlyList<AnglePartResult> Parts,
    decimal PreliminaryRating,decimal FinalRating,decimal StartingHeat,decimal EndingHeat,decimal DurationCeiling,
    StaffEvaluation Producer,MatchCommentaryEvaluation Commentary,IReadOnlyList<RatingModifier> OverallModifiers,
    IReadOnlyList<ChemistryDiscovery> ChemistryDiscoveries,IReadOnlyDictionary<int,decimal?> IndividualHistoryRatings,
    IReadOnlyList<AngleProgressionEligibility> Progression,bool PreserveHistory,int SurpriseParts,
    string Output,IReadOnlyList<string> Feedback)
{
    public AngleResultsView NormalResults()=>new(EndingHeat,MatchRatingRules.Display(FinalRating),Output,Feedback);
}

public static class AngleParticipantRules
{
    // TODO(PWR-AR-01): Verify existing stored angle classifications, Push/Automatic and six legacy language levels.
    // TODO(PWR-AR-02): Resolve temporary/no-contract Push, actual worker/region/contract and attendance mapping.
    // TODO(PWR-AR-03): Approve combined scripted/pre-taped limit and role speech, morale, multiple manager eligibility.
    public static bool PopularityOnly(AngleRole role)=>role is AngleRole.BackgroundPlayer or AngleRole.CameoAppearance or
        AngleRole.NonSpeakingAppearance or AngleRole.SubjectOfVideo;
    public static bool Performing(AngleRole role)=>!PopularityOnly(role)&&role!=AngleRole.OffScreen;
    public static bool PrincipalPerformance(AngleRole role)=>Performing(role)&&role is not (AngleRole.Bodyguard or AngleRole.Interviewer);
    public static bool Physical(AngleRole role)=>role is AngleRole.Attacker or AngleRole.Fighting or AngleRole.MakingTheSave;
    public static bool CanSpeak(AngleRole role)=>role is AngleRole.BeingInterviewed or AngleRole.CharacterDevelopment or AngleRole.ComicRelief
        or AngleRole.CuttingAPromo or AngleRole.DramaticActing or AngleRole.Interviewer or AngleRole.Intimidation or AngleRole.SegmentHost
        or AngleRole.SellingAnInjury or AngleRole.Victim or AngleRole.WorkingTheCrowd;
    public static bool RequiresSpeech(AngleRole role)=>role is AngleRole.BeingInterviewed or AngleRole.CuttingAPromo or AngleRole.Interviewer or AngleRole.SegmentHost;
    public static decimal? BasePerformance(AngleWorker w,AngleRole role)
    {
        decimal S(decimal v)=>MatchWorkerRules.Score(v);
        decimal PhysicalAbility()
        {
            var skills=new[]{S(w.Brawling),S(w.Puroresu),S(w.Hardcore)}.OrderByDescending(x=>x).ToArray();
            return skills[0]*.75m+skills[1]*.25m;
        }
        return role switch
        {
            AngleRole.Attacker or AngleRole.Fighting or AngleRole.MakingTheSave=>PhysicalAbility(),
            AngleRole.BeingInterviewed=>.80m*S(w.Microphone)+.20m*S(w.Charisma),
            AngleRole.Bodyguard=>S(w.Menace),
            AngleRole.CharacterDevelopment=>.50m*S(w.Charisma)+.30m*S(w.Microphone)+.20m*S(w.Acting),
            AngleRole.ComicRelief=>.40m*S(w.Charisma)+.35m*S(w.Acting)+.25m*S(w.Microphone),
            AngleRole.CuttingAPromo=>.60m*S(w.Microphone)+.30m*S(w.Charisma)+.10m*S(w.Acting),
            AngleRole.DramaticActing=>.80m*S(w.Acting)+.20m*S(w.Charisma),
            AngleRole.Interviewer=>.90m*S(w.Microphone)+.10m*S(w.Charisma),
            AngleRole.Intimidation=>.70m*S(w.Menace)+.30m*S(w.Acting),
            AngleRole.SegmentHost=>.50m*S(w.Charisma)+.50m*S(w.Microphone),
            AngleRole.SellingAnInjury=>.80m*S(w.Selling)+.20m*S(w.Acting),
            AngleRole.SexAppeal=>S(w.SexAppeal),
            AngleRole.Victim=>.70m*S(w.Selling)+.30m*S(w.Acting),
            AngleRole.WorkingTheCrowd=>Math.Max(S(w.Charisma),S(w.Microphone)),
            AngleRole.BackgroundPlayer or AngleRole.CameoAppearance or AngleRole.NonSpeakingAppearance or AngleRole.SubjectOfVideo or AngleRole.OffScreen=>null,
            _=>throw new ArgumentOutOfRangeException(nameof(role))
        };
    }
    public static decimal PushValue(ContractPush push)=>push switch
    {
        ContractPush.EnhancementTalent=>10m,ContractPush.Opener=>25m,ContractPush.LowerMidcard=>40m,ContractPush.Midcard=>55m,
        ContractPush.UpperMidcard=>70m,ContractPush.MainEventer=>90m,ContractPush.SpecialAttraction=>85m,
        _=>throw new InvalidOperationException("Resolve Automatic from the existing contract Push system.")
    };
    public static decimal? CrowdBase(AngleParticipant p,AnglePolicies policy)
    {
        if(p.Role==AngleRole.OffScreen)return null;
        var w=p.Worker;decimal popularity=MatchWorkerRules.Score(w.RegionalPopularity);
        if(PopularityOnly(p.Role))return popularity;
        decimal push=w.Push switch
        {
            null=>MatchWorkerRules.Score(policy.TemporaryPushContribution(w)),
            ContractPush.Automatic=>PushValue(policy.ResolveAutomaticPush(w)),
            _=>PushValue(w.Push.Value)
        };
        return popularity*.50m+MatchWorkerRules.Score(w.StarQuality)*.25m+push*.25m;
    }
    public static decimal RoleDurationPenalty(AngleRole role,decimal minutes)
    {
        if(minutes<=0m)throw new ArgumentOutOfRangeException(nameof(minutes));
        return role switch
        {
            AngleRole.CameoAppearance=>minutes<=2m?0m:minutes<=3m?.10m:minutes<=5m?.25m:minutes<=7m?.50m:.75m,
            AngleRole.NonSpeakingAppearance=>minutes<=3m?0m:minutes<=5m?.05m:minutes<=7m?.15m:minutes<=10m?.30m:.50m,
            _=>0m
        };
    }
    public static decimal UnscriptedModifier(decimal microphone)=>new decimal[]{-.25m,-.20m,-.15m,-.10m,-.05m,0m,.025m,.05m,.075m,.10m}[MatchWorkerRules.Band(microphone)];
    public static decimal LanguageModifier(AngleLanguage language)=>language switch
    {AngleLanguage.Fluent=>0m,AngleLanguage.Passable=>-.10m,AngleLanguage.Basic=>-.25m,AngleLanguage.CannotSpeak=>-.50m,_=>throw new ArgumentOutOfRangeException(nameof(language))};
    public static decimal StarQualityBonus(decimal starQuality)=>Math.Max(0,MatchWorkerRules.Band(starQuality)-5)*.02m;
    public static decimal VariationLimit(AngleParticipant p,AngleDialogue dialogue,AngleStatus status,AnglePolicies policy)
    {
        decimal basis=MatchWorkerRules.VariationLimit(p.Worker.Consistency,false,false);
        bool scripted=p.Speaks&&dialogue==AngleDialogue.Scripted, taped=status==AngleStatus.PreTaped;
        decimal limit=scripted&&taped?policy.CombinedScriptedPreTapedLimit(basis):basis*(scripted?.75m:taped?.50m:1m);
        if(limit<0m||limit>basis)throw new InvalidOperationException("Invalid variation reduction.");
        return limit;
    }
    public static decimal Apply(decimal basis,IEnumerable<RatingModifier> modifiers)=>MatchWorkerRules.Clamp(basis*(1m+modifiers.Sum(m=>m.Fraction)));
    public static AngleIndividual Evaluate(AngleParticipant p,AnglePart part,AngleDialogue dialogue,AnglePolicies policy,decimal managerChemistry,AttributeRatingContext? attributes=null,MomentumSnapshot? momentum=null,MoraleSnapshot? morale=null,bool momentumEffects=true,bool gimmickEffects=true)
    {
        var w=p.Worker;var facts=attributes?.Angle(w.UID);
        if(attributes is not null)w=w with {StarQuality=AttributeEffectRules.StarQuality(attributes.Of(w.UID),w.StarQuality,facts!.SeasonFinale,facts.HistoricEvent)};
        decimal? basis=BasePerformance(w,p.Role),crowdBase=CrowdBase(p with {Worker=w},policy);
        var performance=new List<RatingModifier>();var crowd=new List<RatingModifier>();
        void Add(List<RatingModifier> list,string name,decimal value){if(value!=0m)list.Add(new(name,value));}
        if(basis.HasValue)
        {
            decimal limit=VariationLimit(p,dialogue,part.Status,policy),roll=policy.VariationRoll(limit);
            if(Math.Abs(roll)>limit)throw new InvalidOperationException("Variation outside permitted range.");
            Add(performance,"Consistency",roll/100m);
            Add(performance,"Morale",morale is null?policy.MoraleModifier(w,MatchWorkerRules.MoraleModifier(w.Morale)):MatchWorkerRules.MoraleModifier(morale.For(w.UID)));
            if(p.Speaks)
            {
                if(!p.Language.HasValue)throw new InvalidOperationException("Spoken role requires resolved language proficiency.");
                Add(performance,"Language",LanguageModifier(p.Language.Value));
                if(dialogue==AngleDialogue.Unscripted)Add(performance,"Unscripted dialogue",UnscriptedModifier(w.Microphone));
            }
            if(p.Role==AngleRole.WorkingTheCrowd)Add(performance,"Star Quality",StarQualityBonus(w.StarQuality));
            Add(performance,"Manager Chemistry",managerChemistry);
        }
        if(crowdBase.HasValue)
        {
            if(momentumEffects)Add(crowd,"Momentum",momentum?.Crowd(w.UID)??MatchRatingRules.MomentumModifier(w.Momentum));
            if(gimmickEffects&&PrincipalPerformance(p.Role))Add(crowd,"Gimmick",MatchRatingRules.GimmickModifier(w.Gimmick,w.Freshness));
            Add(crowd,"Role duration",-RoleDurationPenalty(p.Role,part.Minutes));
        }
        decimal? finalPerformance=basis.HasValue?Apply(basis.Value,performance):null;
        decimal? finalCrowd=crowdBase.HasValue?Apply(crowdBase.Value,crowd):null;
        if(attributes is not null)
        {
            var ids=attributes.Of(w.UID);
            if(finalPerformance.HasValue)
            {
                decimal fraction=AttributeEffectRules.Angle(ids,facts!,p.Role,p.Speaks,dialogue,part.Status);
                Add(performance,"Attribute performance",fraction);
                finalPerformance=AttributeEffectRules.Rating(finalPerformance.Value,AttributeCalculation.AnglePerformance,fraction);
            }
            if(finalCrowd.HasValue)
            {
                decimal fraction=AttributeEffectRules.Crowd(ids,facts!.HomeRegion);
                Add(crowd,"Attribute crowd contribution",fraction);
                finalCrowd=AttributeEffectRules.Rating(finalCrowd.Value,AttributeCalculation.CrowdContribution,fraction);
            }
        }
        return new(w.UID,p.Role,basis,finalPerformance,crowdBase,finalCrowd,performance.AsReadOnly(),crowd.AsReadOnly());
    }
}
