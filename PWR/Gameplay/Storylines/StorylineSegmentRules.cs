using PWR.Validation;
namespace PWR.Gameplay.Storylines;

public static class StorylineSegmentRules
{
    // TODO(PWR-SL-03): Finalize qualifying segment recognition, progression/pacing and resolution eligibility.
    // TODO(PWR-SL-04): Finalize Heat changes, average sampling, starting Heat and rating/exposure integration.
    // TODO(PWR-SL-05): Finalize single match payoff modifier and pre-rating/after-completion transaction.
    // TODO(PWR-SL-06): Finalize Fan Success, individual performance weighting and worker reward deduplication.
    // TODO(PWR-SL-07): Finalize explained departures (including absent-worker write-offs), returns and role consequences.
    // TODO(PWR-SL-15): Persist unique storyline/segment associations and all derived effects once.
    public static FanSuccessClass ClassifyFanSuccess(int value)=>StorylineLifecycleRules.Rating(value) switch
    {
        <20=>FanSuccessClass.VeryPoor,<40=>FanSuccessClass.Poor,<60=>FanSuccessClass.Average,
        <80=>FanSuccessClass.Good,<90=>FanSuccessClass.Excellent,_=>FanSuccessClass.Exceptional
    };

    public static bool HasProcessed(Storyline story,SegmentReference segment)=>
        story.Developments.Any(d=>d.Segment==segment);

    public static bool CanReceiveRatingModifier(Storyline story,bool qualifying)=>
        qualifying&&story.Status==StorylineStatus.Active&&story.Heat is not null;

    // Allows the designated match to enter Climax and deliver the payoff in the same completed segment.
    // Merely booking or previewing the match does not consume the payoff.
    public static bool EligiblePayoff(Storyline story,StorylineAssociation association)=>
        story.Status==StorylineStatus.Active&&story.Payoff is null&&association.StorylineUID==story.UID&&
        association.Qualifying&&association.Meaningful&&association.Type==DevelopmentType.StorylinePayoff&&
        (story.Stage==StorylineStage.Climax&&(!association.TargetStage.HasValue||association.TargetStage==StorylineStage.Climax)||
         story.Stage==StorylineStage.Escalation&&association.TargetStage==StorylineStage.Climax);

    public static bool EligibleMatchPayoffBonus(Storyline story,StorylineAssociation association,SegmentKind kind)=>
        kind==SegmentKind.Match&&EligiblePayoff(story,association);

    public static decimal MatchPayoffBonus(Storyline story,StorylineAssociation association,SegmentKind kind,
        Func<Storyline,decimal> approvedBonusEvaluator)
    {
        if(!EligibleMatchPayoffBonus(story,association,kind))return 0m;
        var bonus=approvedBonusEvaluator(story);
        if(bonus<0m)throw new InvalidOperationException("A qualifying match payoff bonus cannot be negative.");
        return bonus;
    }

    public static IReadOnlyList<int> RecognizeAssociations(IEnumerable<Storyline> stories,int companyUID,
        IReadOnlySet<int> segmentWorkers,IReadOnlySet<int> manuallyIncluded,IReadOnlySet<int> manuallyExcluded,
        Func<Storyline,bool> appropriateAssociation)=>
        Array.AsReadOnly(stories.Where(s=>s.CompanyUID==companyUID&&
            s.Status is StorylineStatus.Draft or StorylineStatus.Active &&
            !manuallyExcluded.Contains(s.UID)&&
            (manuallyIncluded.Contains(s.UID)||(s.Participants.Any(p=>p.Status!=ParticipantStatus.Departed&&
                segmentWorkers.Contains(p.WorkerUID))&&appropriateAssociation(s))))
            .Select(s=>s.UID).Distinct().ToArray());

    // No automatic change to a stage without a completed qualifying meaningful development.
    private static StorylineStage ResultStage(Storyline story,StorylineAssociation a)
    {
        var next=a.TargetStage??story.Stage;
        if(!Enum.IsDefined(next)||next<story.Stage||(int)next>(int)story.Stage+1)
            throw new InvalidOperationException("Progression cannot skip or reverse stages.");
        if(next!=story.Stage&&(!a.Meaningful||a.Type is not (DevelopmentType.AdvanceProgression or DevelopmentType.StorylinePayoff)))
            throw new InvalidOperationException("Progression requires a meaningful completed development.");
        if(a.Type==DevelopmentType.AdvanceProgression&&next==story.Stage)
            throw new InvalidOperationException("Advance Progression must target the next stage.");
        return next;
    }

    // Average is supplied by the final sampling/weighting policy. The complete sample history is retained.
    public static Storyline RecordHeat(Storyline story,int heat,DateOnly date,SegmentReference? segment,string reason,
        Func<Storyline,IReadOnlyList<HeatSample>,decimal> averageEvaluator)
    {
        StorylineLifecycleRules.Rating(heat);
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold))
            throw new InvalidOperationException("Only introduced ongoing stories have Heat.");
        var old=story.Heat;
        if(old is not null&&old.Samples.Any(s=>s.Date>date))throw new InvalidOperationException("Heat history cannot be backdated.");
        var samples=Array.AsReadOnly((old?.Samples??Array.Empty<HeatSample>()).Append(new(date,heat,segment,reason)).ToArray());
        decimal average=old is null?heat:averageEvaluator(story,samples);
        if(average is <0m or >100m)throw new InvalidOperationException("Invalid Average Heat.");
        return story with {Heat=new(old?.Starting??heat,heat,Math.Max(old?.Peak??heat,heat),average,samples)};
    }

    public static StorylineSegmentResult ApplyCompletedSegment(Storyline story,StorylineAssociation association,
        CompletedStorylineSegment segment,
        Func<Storyline,CompletedStorylineSegment,StorylineAssociation,int> heatEvaluator,
        Func<Storyline,IReadOnlyList<HeatSample>,decimal> averageEvaluator,
        Func<StorylineParticipant,decimal,int> fanSuccessEvaluator,
        Func<Storyline,StorylineImportance> importanceEvaluator)
    {
        if(association.StorylineUID!=story.UID||segment.CompanyUID!=story.CompanyUID)
            throw new InvalidOperationException("Storyline/segment ownership mismatch.");
        if(!segment.Performed||!association.Qualifying||HasProcessed(story,segment.Reference))
            return new(story,null,false);
        if(story.Status is not (StorylineStatus.Draft or StorylineStatus.Active))
            throw new InvalidOperationException("Only draft introductions and active storylines may process segments.");
        if(!StorylineLifecycleRules.HasCentral(story.Participants)||segment.Reference.HistoryUID<=0||
            !Enum.IsDefined(segment.Reference.Kind)||!Enum.IsDefined(association.Type)||
            segment.Date<story.CreatedOn||segment.Date<story.LastActiveOn)
            throw new InvalidOperationException("Invalid completed storyline segment.");
        DescriptiveTextRules.Validate(association.Description,nameof(association.Description));
        StorylineLifecycleRules.Rating(segment.Rating);
        bool introduction=story.Status==StorylineStatus.Draft;
        if(introduction&&(!association.Meaningful||association.TargetStage.HasValue&&association.TargetStage!=StorylineStage.Introduction||
            association.Type is not (DevelopmentType.ContinueStoryline or DevelopmentType.MajorDevelopment)))
            throw new InvalidOperationException("Draft requires a qualifying introductory segment at Introduction.");
        var previous=story.Stage;
        var next=introduction?StorylineStage.Introduction:ResultStage(story,association);
        bool payoff=association.Type==DevelopmentType.StorylinePayoff;
        if(payoff&&!EligiblePayoff(story,association))throw new InvalidOperationException("Payoff must occur once at Climax.");
        if(next==StorylineStage.Resolution&&story.Payoff is null)
            throw new InvalidOperationException("Resolution requires the official payoff.");
        if(association.AppropriateResolution&&(next!=StorylineStage.Resolution||!association.Meaningful))
            throw new InvalidOperationException("Resolution must be presented through a meaningful Resolution segment.");
        var affected=association.AffectedWorkerUIDs?.Distinct().ToArray()??Array.Empty<int>();
        if(association.Type is DevelopmentType.StorylineWriteOff or DevelopmentType.StorylineReturn)
        {
            if(affected.Length==0||affected.Any(id=>!story.Participants.Any(p=>p.WorkerUID==id&&
                (association.Type==DevelopmentType.StorylineReturn?p.Status==ParticipantStatus.TemporarilyAbsent:p.Status!=ParticipantStatus.Departed))))
                throw new InvalidOperationException("Specify eligible affected participants.");
            if(association.Type==DevelopmentType.StorylineWriteOff&&segment.Reference.Kind!=SegmentKind.Angle)
                throw new InvalidOperationException("Write-off must be an angle.");
        }
        int heat=StorylineLifecycleRules.Rating(heatEvaluator(story,segment,association));
        var result=story with {Status=StorylineStatus.Active,Stage=next,StartedOn=story.StartedOn??segment.Date,
            StageStartedOn=introduction||next!=previous?segment.Date:story.StageStartedOn,LastActiveOn=segment.Date,
            LastMajorOn=association.Meaningful?segment.Date:story.LastMajorOn,
            LastProgressionOn=introduction||next!=previous?segment.Date:story.LastProgressionOn,
            Payoff=payoff?new(segment.Reference,segment.Date,segment.Rating):story.Payoff,
            ResolutionPresented=story.ResolutionPresented||association.AppropriateResolution};
        result=RecordHeat(result,heat,segment.Date,segment.Reference,introduction?"Introduction":association.Type.ToString(),averageEvaluator);
        var performanceHistory=new List<ParticipantHistory>();
        var participants=result.Participants.Select(p=>
        {
            bool eligible=p.Status==ParticipantStatus.Active||
                p.Status==ParticipantStatus.TemporarilyAbsent&&association.Type==DevelopmentType.StorylineReturn&&affected.Contains(p.WorkerUID);
            if(!eligible||!segment.IndividualPerformances.TryGetValue(p.WorkerUID,out decimal performance))return p;
            if(performance is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(segment));
            int fan=StorylineLifecycleRules.Rating(fanSuccessEvaluator(p,performance));
            performanceHistory.Add(new(segment.Reference,new(p.WorkerUID,p.FanSuccess,fan,performance,p.Role)));
            return p with {FanSuccess=fan,FanSuccessSamples=checked(p.FanSuccessSamples+1),Segments=checked(p.Segments+1)};
        }).ToArray();
        var history=new StorylineDevelopment(segment.Reference,segment.Date,segment.Rating,association.Type,association.Description,
            previous,next,story.Heat?.Current,heat,payoff,association.AppropriateResolution);
        result=result with {Participants=Array.AsReadOnly(participants),
            Developments=Array.AsReadOnly(result.Developments.Append(history).ToArray()),
            ParticipantHistory=Array.AsReadOnly(result.ParticipantHistory.Concat(performanceHistory).ToArray())};
        // Record the public explanation without forcing permanent departure or applying final Momentum.
        if(association.Type==DevelopmentType.StorylineWriteOff)
        {
            foreach(var id in affected)
            {
                var p=StorylineLifecycleRules.CurrentParticipant(result,id);
                result=StorylineLifecycleRules.ReplaceParticipant(result,p with {DepartureExplained=true},
                    new(id,segment.Date,ParticipantChangeType.TemporaryDeparture,p.Role,p.Role,true,segment.Reference));
            }
        }
        if(association.Type==DevelopmentType.StorylineReturn)
            foreach(var id in affected)result=StorylineLifecycleRules.Return(result,id,segment.Date,segment.Reference);
        var importance=importanceEvaluator(result);
        if(!Enum.IsDefined(importance))throw new InvalidOperationException("Invalid storyline importance.");
        return new(result with {Importance=importance},history,true);
    }

    // Underlying Match/Angle processing awards ordinary performance benefits once per original worker.
    // Multiple storylines may independently update their Fan Success, but cannot re-award those benefits.
    public static IReadOnlyList<int> OrdinarySegmentRewardWorkers(CompletedStorylineSegment segment,
        IReadOnlySet<int> alreadyRewardedWorkerUIDs)=>
        !segment.Performed?Array.Empty<int>():Array.AsReadOnly(segment.IndividualPerformances.Keys
            .Where(id=>!alreadyRewardedWorkerUIDs.Contains(id)).Distinct().ToArray());
}
