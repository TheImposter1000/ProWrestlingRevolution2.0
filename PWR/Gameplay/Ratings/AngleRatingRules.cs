using PWR.Gameplay.Preferences;
using PWR.Validation;
using PWR.Gameplay.Management;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Momentum;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Storylines;

namespace PWR.Gameplay.Ratings;

public static class AngleRatingRules
{
    // TODO(PWR-AR-04): Resolve supporting-only parts and skill-based content without principal performers.
    // TODO(PWR-AR-05): Resolve Comedy success, Surprise occurrence counting, fractional duration and content compatibility.
    // TODO(PWR-AR-06): Reconcile Angle History and individual history storage, including nullable Off Screen ratings.
    // TODO(PWR-AR-07): Integrate actual progression, physical consequences, contracts and completed-segment checkpoint.
    // TODO(PWR-AR-08): Connect booking analysis, reports, shared show state and normal results presentation.
    public static decimal EntertainmentHighestWeight(int n)=>n switch
    {1=>1m,2=>.60m,3=>.50m,4=>.40m,5=>.30m,6=>.20m,>=7=>1m/n,_=>throw new ArgumentOutOfRangeException(nameof(n))};
    public static decimal PrincipalWeighted(IReadOnlyList<decimal> scores,bool entertainment)
    {
        if(scores.Count==0)throw new ArgumentException("No principal participants.");
        if(scores.Count==1)return MatchWorkerRules.Score(scores[0]);
        foreach(var score in scores)MatchWorkerRules.Score(score);
        decimal highest=scores.Max(),weight=entertainment?EntertainmentHighestWeight(scores.Count):MatchRatingRules.HighestWeight(scores.Count,true);
        return highest*weight+(scores.Sum()-highest)/(scores.Count-1)*(1m-weight);
    }
    public static decimal SupportingAllowance(AngleRole role,bool entertainment)=>entertainment?
        role switch {AngleRole.Interviewer=>.25m,AngleRole.Bodyguard=>.15m,_=>0m}:
        role switch {AngleRole.BackgroundPlayer=>.10m,AngleRole.Bodyguard=>.15m,AngleRole.CameoAppearance=>.25m,AngleRole.Interviewer=>.10m,_=>0m};
    public static decimal? Aggregate(IReadOnlyList<AngleIndividual> individuals,bool entertainment,AnglePolicies policy)
    {
        var rated=individuals.Where(x=>(entertainment?x.Performance:x.Crowd).HasValue).ToArray();
        if(rated.Length==0)return null;
        decimal Value(AngleIndividual x)=>(entertainment?x.Performance:x.Crowd)!.Value;
        var principal=rated.Where(x=>SupportingAllowance(x.Role,entertainment)==0m).Select(Value).ToArray();
        var supporting=rated.Where(x=>SupportingAllowance(x.Role,entertainment)>0m).GroupBy(x=>x.Role)
            .Select(g=>(Value:g.Average(Value),Allowance:SupportingAllowance(g.Key,entertainment))).ToArray();
        if(principal.Length==0)
        {
            if(!entertainment&&rated.All(x=>x.Role==AngleRole.CameoAppearance))
                return PrincipalWeighted(rated.Select(Value).ToArray(),false);
            return MatchWorkerRules.Score(policy.SupportingOnly(entertainment,Array.AsReadOnly(supporting)));
        }
        return PrincipalWeighted(principal,entertainment)*(1m-supporting.Sum(s=>s.Allowance))+supporting.Sum(s=>s.Value*s.Allowance);
    }
    public static decimal ProductEntertainment(IReadOnlyDictionary<MatchProductFeature,int> features)
    {
        if(features.Any(x=>!Enum.IsDefined(x.Key)||x.Value is <0 or >5))throw new ArgumentException("Invalid product feature.");
        return features.Where(x=>x.Value==5).Select(x=>x.Key switch
        {
            MatchProductFeature.Mainstream or MatchProductFeature.Risque=>.60m,
            MatchProductFeature.Comedy=>.70m,
            MatchProductFeature.Realism or MatchProductFeature.LuchaLibre or MatchProductFeature.Daredevil=>.40m,
            MatchProductFeature.HyperRealism or MatchProductFeature.Pure=>.30m,_=>.50m
        }).DefaultIfEmpty(.50m).Average();
    }
    public static decimal ProductWeighted(decimal? entertainment,decimal crowd,decimal weight)=>
        entertainment.HasValue?entertainment.Value*weight+crowd*(1m-weight):crowd;
    public static decimal StartingHeatModifier(AnglePart part,decimal heat,bool enabled)=>
        part.Status==AngleStatus.PreTaped?0m:MatchRatingRules.HeatModifier(heat,enabled)*(part.Location==AngleLocation.InRing?1m:.50m);
    public static decimal ContentAbility(AngleContent content,AngleWorker w)=>content switch
    {
        AngleContent.Serious=>MatchWorkerRules.Score(w.Acting),
        AngleContent.Comedy=>.50m*MatchWorkerRules.Score(w.Charisma)+.30m*MatchWorkerRules.Score(w.Acting)+.20m*MatchWorkerRules.Score(w.Microphone),
        AngleContent.CharacterDevelopment=>.50m*MatchWorkerRules.Score(w.Acting)+.30m*MatchWorkerRules.Score(w.Charisma)+.20m*MatchWorkerRules.Score(w.Microphone),
        _=>throw new ArgumentOutOfRangeException(nameof(content))
    };
    public static decimal SkillContentModifier(AngleContent content,decimal ability)
    {
        MatchWorkerRules.Score(ability);
        if(content==AngleContent.Comedy)return ability switch
        {<=20m=>-.20m,<=40m=>-.15m,<=50m=>-.10m,<=60m=>-.05m,<=70m=>0m,<=80m=>.025m,<=90m=>.05m,_=>.10m};
        if(content is not (AngleContent.Serious or AngleContent.CharacterDevelopment))throw new ArgumentException("Not skill-based content.");
        return ability switch {<=20m=>-.15m,<=40m=>-.10m,<=50m=>-.05m,<=70m=>0m,<=80m=>.025m,<=90m=>.05m,_=>.075m};
    }
    public static decimal ContentModifier(AnglePart part,bool activeStory,AnglePolicies policy)
    {
        if(part.Content==AngleContent.StorylineDevelopment)return activeStory?0m:-.10m;
        if(part.Content is not (AngleContent.Serious or AngleContent.Comedy or AngleContent.CharacterDevelopment))return 0m;
        var workers=part.Participants.Where(x=>AngleParticipantRules.PrincipalPerformance(x.Role)).ToArray();
        return workers.Length==0?policy.ContentWithoutPrincipal(part.Content):
            SkillContentModifier(part.Content,workers.Average(p=>ContentAbility(part.Content,p.Worker)));
    }
    public static decimal HeatMovement(AngleContent content,decimal crowd,decimal partRating,int surpriseOccurrence,AnglePolicies policy)
    {
        decimal magnitude=MatchRatingRules.HeatMovement(crowd);
        decimal standard=crowd<40m?-magnitude:magnitude;
        if(content==AngleContent.Comedy)return -magnitude*(policy.SuccessfulComedy(crowd,partRating)?1m:2m);
        decimal factor=content switch
        {
            AngleContent.Hype=>crowd<40m?1.5m:crowd<60m?1m:crowd<80m?1.5m:2m,
            AngleContent.Tease=>crowd<60m?1m:crowd<80m?1.25m:1.5m,
            AngleContent.Surprise=>crowd<40m?1.5m:crowd<60m?1m:crowd<80m?2m:2.5m,
            AngleContent.StorylineDevelopment=>crowd<40m?1.5m:crowd<60m?1m:crowd<80m?1.25m:1.5m,
            _=>1m
        };
        if(content==AngleContent.Surprise)
        {
            if(surpriseOccurrence<1)throw new ArgumentOutOfRangeException(nameof(surpriseOccurrence));
            if(standard>0m)factor=1m+(factor-1m)*Math.Max(0m,1m-(surpriseOccurrence-1)*.25m);
        }
        return standard*factor;
    }
    public static decimal DurationCeiling(decimal minutes,Func<decimal,decimal> fractional)
    {
        if(minutes<=0m)throw new ArgumentOutOfRangeException(nameof(minutes));
        if(minutes>=10m)return 100m;
        return minutes==decimal.Truncate(minutes)?50m+5m*minutes:MatchWorkerRules.Score(fractional(minutes));
    }
    public static IReadOnlyList<string> BookingAnalysis(AnglePart part,int company)
    {
        var issues=new List<string>();
        var roles=part.Participants.Select(p=>p.Role).ToHashSet();
        if(roles.Contains(AngleRole.MakingTheSave)&&(!roles.Contains(AngleRole.Attacker)||!roles.Contains(AngleRole.Victim)))
            issues.Add("Making The Save requires an Attacker and a Victim in the same part.");
        if(roles.Contains(AngleRole.SubjectOfVideo)&&part.Type!=AngleType.Video)issues.Add("Subject Of Video requires Video type.");
        if(roles.All(r=>r is AngleRole.OffScreen or AngleRole.BackgroundPlayer))issues.Add("An angle part requires a rated participant other than Background Player.");
        if(part.Content==AngleContent.StorylineDevelopment&&!part.Storylines.Any(s=>s.CompanyUID==company&&StorylineSegmentRules.CanReceiveRatingModifier(s,true)))
            issues.Add("Storyline Development has no applicable active storyline.");
        return issues.AsReadOnly();
    }
    private static void Validate(AngleInput input)
    {
        if(input.AngleUID<=0||input.CompanyUID<=0||input.Parts.Count is <1 or >5||input.PreviousSurpriseOccurrences<0||
            !Enum.IsDefined(input.Dialogue)||!Enum.IsDefined(input.Importance))throw new ArgumentException("Invalid angle.");
        foreach(var part in input.Parts)
        {
            if(part.Minutes<=0m||!Enum.IsDefined(part.Location)||!Enum.IsDefined(part.Type)||!Enum.IsDefined(part.Status)||!Enum.IsDefined(part.Content)||
                part.Participants.Count==0||part.Participants.Select(p=>p.Worker.UID).Distinct().Count()!=part.Participants.Count||
                part.Participants.Any(p=>p.Worker.UID<=0||string.IsNullOrWhiteSpace(p.Worker.Name)||!Enum.IsDefined(p.Role)||!Enum.IsDefined(p.Outcome)||p.Role==AngleRole.OffScreen&&p.Outcome!=BookingOutcome.Neutral||
                    p.Role is not (AngleRole.OffScreen or AngleRole.SubjectOfVideo)&&!p.AvailableForActualPerformance||
                    p.Speaks&&!AngleParticipantRules.CanSpeak(p.Role)||!p.Speaks&&AngleParticipantRules.RequiresSpeech(p.Role))||
                part.Participants.All(p=>p.Role is AngleRole.OffScreen or AngleRole.BackgroundPlayer)||
                part.Participants.Any(p=>p.Role==AngleRole.SubjectOfVideo)&&part.Type!=AngleType.Video||
                part.Participants.Any(p=>p.Role==AngleRole.MakingTheSave)&&
                    (!part.Participants.Any(p=>p.Role==AngleRole.Attacker)||!part.Participants.Any(p=>p.Role==AngleRole.Victim))||
                part.ManagerLinks.Select(x=>x.ClientUID).Distinct().Count()!=part.ManagerLinks.Count||
                part.ManagerLinks.Any(l=>l.ManagerUID==l.ClientUID||
                    !part.Participants.Any(p=>p.Worker.UID==l.ManagerUID&&AngleParticipantRules.Performing(p.Role))||
                    !part.Participants.Any(p=>p.Worker.UID==l.ClientUID&&AngleParticipantRules.Performing(p.Role))))
                throw new InvalidOperationException("Invalid angle part or participant assignments.");
        }
    }

    // Called for completed actual parts only. Caller persists result, discovery identities, show
    // heat/workload, history and consequences atomically with the durable completion marker.
    public static AngleRatingResult Evaluate(AngleInput input,AnglePolicies policy,IReadOnlySet<int> processedAngleUIDs,AttributeRatingContext? attributes=null,MomentumSnapshot? momentum=null,MoraleSnapshot? morale=null,StaffSupervision? supervision=null,PlayerPreferenceContext? preferences=null)
    {
        bool Enabled(PlayerPreference preference,bool legacy=true)=>PlayerPreferenceRules.Enabled(preferences,input.CompanyUID,preference,legacy);
        morale=PlayerPreferenceRules.Morale(preferences,input.CompanyUID,morale);
        momentum=PlayerPreferenceRules.Momentum(preferences,input.CompanyUID,momentum);
        input=input with {CrowdManagement=Enabled(PlayerPreference.CrowdManagement,input.CrowdManagement)};
        if(processedAngleUIDs.Contains(input.AngleUID))throw new InvalidOperationException("Load the existing completed angle result.");
        if(morale is not null&&morale.CompanyUID!=input.CompanyUID)throw new ArgumentException("Morale snapshot company mismatch.");
        if(momentum is not null&&momentum.CompanyUID!=input.CompanyUID)throw new ArgumentException("Momentum snapshot company mismatch.");
        DescriptiveTextRules.Validate(input.CustomOutput,nameof(input.CustomOutput));
        Validate(input);
        decimal heat=input.CrowdManagement?MatchWorkerRules.Score(input.CrowdHeat):50m,weight=ProductEntertainment(input.ProductFeatures);
        var discoveries=new Dictionary<ChemistryKey,ChemistryDiscovery>();
        MatchChemistryLevel? Chemistry(ChemistryKey key)
        {
            if(!discoveries.TryGetValue(key,out var d))
            {d=MatchChemistryRules.Discover(key,input.EstablishedChemistry,input.EvaluatedChemistry,policy.ChemistryRoll);discoveries.Add(key,d);}
            return d.Level;
        }
        MatchChemistryLevel? ChemistryEffect(ChemistryKey key)
        {var actual=Chemistry(key);return Enabled(PlayerPreference.ChemistryEffects)?actual:null;}
        var results=new List<AnglePartResult>();var feedback=new List<string>();int surprises=0;
        foreach(var part in input.Parts)
        {
            decimal Manager(int worker)
            {
                var link=part.ManagerLinks.SingleOrDefault(l=>l.ClientUID==worker);
                return link is null?0m:MatchChemistryRules.Points(ChemistryEffect(ChemistryKey.Create(link.ManagerUID,worker,MatchChemistryType.Managing)))/100m;
            }
            var individuals=part.Participants.Select(p=>AngleParticipantRules.Evaluate(p,part,input.Dialogue,policy,Manager(p.Worker.UID),attributes,momentum,morale,Enabled(PlayerPreference.Momentum),Enabled(PlayerPreference.GimmickEffects))).ToArray();
            decimal? entertainment=Aggregate(individuals,true,policy);
            decimal crowd=Aggregate(individuals,false,policy)??throw new InvalidOperationException("No crowd contribution.");
            decimal starting=StartingHeatModifier(part,heat,input.CrowdManagement);
            decimal preliminaryCrowd=MatchWorkerRules.Clamp(crowd*(1m+starting));
            var stories=part.Storylines.Where(s=>s.CompanyUID==input.CompanyUID&&StorylineSegmentRules.CanReceiveRatingModifier(s,true))
                .GroupBy(s=>s.UID).Select(g=>g.First()).ToArray();
            decimal storyline=Enabled(PlayerPreference.StorylineHeatEffects)?stories.Select(s=>MatchRatingRules.StorylineModifier(s.Heat!.Current,preliminaryCrowd)).DefaultIfEmpty(0m).Average():0m;
            decimal finalCrowd=MatchWorkerRules.Clamp(crowd*(1m+starting+storyline));
            decimal preliminary=ProductWeighted(entertainment,preliminaryCrowd,weight);
            decimal content=ContentModifier(part,stories.Length>0,policy);
            decimal rating=MatchWorkerRules.Clamp(ProductWeighted(entertainment,finalCrowd,weight)*(1m+content));
            int occurrence=0;
            if(part.Content==AngleContent.Surprise)
            {
                surprises++;
                if(input.CrowdManagement)occurrence=policy.SurpriseOccurrenceNumber(input.PreviousSurpriseOccurrences,surprises);
            }
            decimal movement=input.CrowdManagement?HeatMovement(part.Content,finalCrowd,rating,occurrence,policy):0m;
            results.Add(new(part,Array.AsReadOnly(individuals),entertainment,preliminaryCrowd,finalCrowd,preliminary,rating,content,storyline,starting,movement));
            feedback.AddRange(BookingAnalysis(part,input.CompanyUID));
            foreach(var individual in individuals)
            {
                string name=part.Participants.Single(p=>p.Worker.UID==individual.WorkerUID).Worker.Name;
                if(individual.PerformanceModifiers.Any(m=>m.Name=="Language"&&m.Fraction<0m))feedback.Add($"{name} struggled with the language used.");
                if(individual.PerformanceModifiers.Any(m=>m.Name=="Unscripted dialogue"&&m.Fraction<0m))feedback.Add($"{name} struggled with unscripted dialogue.");
                if(individual.PerformanceModifiers.Any(m=>m.Name=="Manager Chemistry"&&m.Fraction>0m))feedback.Add($"{name} benefited from Manager Chemistry.");
            }
        }
        decimal minutes=results.Sum(r=>r.Part.Minutes),combined=results.Average(r=>r.Rating);
        var producer=MatchStaffRules.Producer(input.Producer,minutes,morale,SeniorStaffOperationsRules.Supervisor(supervision,input.CompanyUID,SeniorStaffPosition.SeniorProducer));
        var commentary=MatchStaffRules.Commentary(input.IsBroadcast,input.Commentators,input.CommentaryHistory,ChemistryEffect,combined,morale);
        var modifiers=new[]{new RatingModifier("Producer",producer.Modifier*.50m),new RatingModifier("Commentary",commentary.Modifier*.50m)};
        decimal ceiling=DurationCeiling(minutes,policy.FractionalDurationCeiling);
        decimal beforeCeiling=MatchRatingRules.FinalSegment(combined,modifiers),final=Math.Min(ceiling,beforeCeiling);
        if(producer.WorkloadRelief>0m)feedback.Add("The Senior Producer helped coordinate angle preparation and reduce workload strain.");
        if(producer.Overworked)feedback.Add("The Producer exceeded their shared workload capacity.");
        if(commentary.Modifier>0m)feedback.Add("The commentary team enhanced the angle.");
        if(commentary.Modifier<0m)feedback.Add("The commentary team detracted from the angle.");
        if(commentary.Missing)feedback.Add("This broadcast angle had no commentary.");
        if(beforeCeiling>ceiling)feedback.Add("The total angle duration limited the Segment Rating.");
        var history=results.SelectMany(r=>r.Individuals).GroupBy(x=>x.WorkerUID).ToDictionary(g=>g.Key,g=>
        {
            var scores=g.Where(x=>x.Crowd.HasValue).Select(x=>ProductWeighted(x.Performance,x.Crowd!.Value,weight)).ToArray();
            return scores.Length==0?(decimal?)null:scores.Average();
        });
        var progress=results.SelectMany(r=>r.Part.Participants.Select(p=>(Part:r.Part,Participant:p))).GroupBy(x=>x.Participant.Worker.UID)
            .Select(g=>new AngleProgressionEligibility(g.Key,
                g.Any(x=>AngleParticipantRules.Performing(x.Participant.Role)&&x.Participant.Role is not (AngleRole.Bodyguard or AngleRole.SexAppeal)),
                g.Any(x=>x.Participant.Role is AngleRole.BackgroundPlayer or AngleRole.Bodyguard or AngleRole.CameoAppearance),
                g.Any(x=>x.Participant.Role is not (AngleRole.BackgroundPlayer or AngleRole.Bodyguard or AngleRole.CameoAppearance or AngleRole.OffScreen)),
                g.Any(x=>AngleParticipantRules.Physical(x.Participant.Role)||x.Participant.Role==AngleRole.Victim&&x.Part.Participants.Any(p=>AngleParticipantRules.Physical(p.Role))),
                g.Any(x=>x.Participant.Role is not (AngleRole.OffScreen or AngleRole.SubjectOfVideo)&&x.Part.Status==AngleStatus.Live),
                true)).ToArray();
        decimal ending=input.CrowdManagement?MatchWorkerRules.Clamp(heat+results.Average(r=>r.HeatMovement)):50m;
        string output=string.IsNullOrEmpty(input.CustomOutput)?AngleOutputRules.Generate(results,MatchRatingRules.Display(final)):input.CustomOutput;
        return new(input.AngleUID,input.CompanyUID,minutes,results.AsReadOnly(),combined,final,heat,ending,ceiling,producer,commentary,
            Array.AsReadOnly(modifiers),Array.AsReadOnly(discoveries.Values.ToArray()),history,Array.AsReadOnly(progress),
            input.Importance==AngleImportance.Important,surprises,output,Array.AsReadOnly(feedback.Distinct().ToArray()));
    }
}

public static class AngleOutputRules
{
    public static string Generate(IEnumerable<AnglePartResult> parts,int displayedRating)=>string.Join(" ",parts.Select(r=>
    {
        var p=r.Part;
        string actions=string.Join("; ",p.Participants.Where(x=>x.Role!=AngleRole.OffScreen).Select(x=>x.Worker.Name+" "+Action(x.Role)));
        string location=p.Location switch {AngleLocation.InRing=>"in the ring area",AngleLocation.Backstage=>"backstage",
            AngleLocation.ParkingLot=>"in the parking lot",AngleLocation.Studio=>"in the studio",_=>"at an outside location"};
        return $"In a {MatchRatingRules.Description(displayedRating).ToLowerInvariant()} {p.Minutes.ToString(System.Globalization.CultureInfo.InvariantCulture)} minute {p.Type.ToString().ToLowerInvariant()} that took place {location}, we saw {actions}.";
    }));
    private static string Action(AngleRole role)=>role switch
    {
        AngleRole.Attacker=>"perform an attack",AngleRole.BackgroundPlayer=>"appear in the background",AngleRole.BeingInterviewed=>"be interviewed",
        AngleRole.Bodyguard=>"appear as a bodyguard",AngleRole.CameoAppearance=>"make a cameo appearance",
        AngleRole.CharacterDevelopment=>"present character development",AngleRole.ComicRelief=>"provide comic relief",
        AngleRole.CuttingAPromo=>"cut a promo",AngleRole.DramaticActing=>"perform a dramatic role",AngleRole.Fighting=>"fight",
        AngleRole.Interviewer=>"conduct an interview",AngleRole.Intimidation=>"perform an intimidation role",AngleRole.MakingTheSave=>"make the save",
        AngleRole.NonSpeakingAppearance=>"make a non-speaking appearance",AngleRole.SegmentHost=>"host the segment",
        AngleRole.SellingAnInjury=>"sell an injury",AngleRole.SexAppeal=>"perform a sex appeal role",
        AngleRole.SubjectOfVideo=>"feature as the subject of the video",AngleRole.Victim=>"appear as the victim",
        AngleRole.WorkingTheCrowd=>"work the crowd",_=>throw new ArgumentOutOfRangeException(nameof(role))
    };
}
