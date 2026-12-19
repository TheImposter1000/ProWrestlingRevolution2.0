using PWR.Validation;
using PWR.Gameplay.Momentum;
namespace PWR.Gameplay.Storylines;

public static class StorylineLifecycleRules
{
    // TODO(PWR-SL-01): Verify Default/Save schema, lookup codes, legacy Points/Alignment migration and starting data.
    // TODO(PWR-SL-02): Finalize initial Heat and Fan Success, including imported ongoing stories and past payoff evidence.
    // TODO(PWR-SL-06): Finalize individual Fan Success; 025 implements final Momentum award, no repeated segment rewards.
    // TODO(PWR-SL-07): Finalize explained/unexplained departure consequences by role, importance and audience investment.
    // TODO(PWR-SL-08): Finalize hold/stagnation decay and recovery, product pacing and elapsed-time accounting.
    // TODO(PWR-SL-09): Finalize overall reception and Fan Loyalty, including abandonment and expectations.
    // TODO(PWR-SL-15): Persist transitions, histories, participant changes and once-only rewards atomically.
    internal static int Rating(int value)
    {
        if(value is <0 or >100) throw new ArgumentOutOfRangeException(nameof(value));
        return value;
    }

    public static bool IsConcluded(StorylineStatus status)=>status is StorylineStatus.Completed or StorylineStatus.Abandoned or StorylineStatus.Transitioned;
    public static bool HasCentral(IEnumerable<StorylineParticipant> participants)=>
        participants.Any(p=>p.Role==ParticipantRole.Central&&p.Status!=ParticipantStatus.Departed);

    internal static void ValidateParticipants(IReadOnlyList<StorylineParticipant> participants)
    {
        if(participants.Count==0||!HasCentral(participants)||participants.Select(p=>p.WorkerUID).Distinct().Count()!=participants.Count||
            participants.Any(p=>p.WorkerUID<=0||!Enum.IsDefined(p.Role)||!Enum.IsDefined(p.Status)||
                p.FanSuccess is <0 or >100||p.FanSuccessSamples<0||p.Segments<0))
            throw new ArgumentException("Storyline requires unique workers and at least one Central participant.");
    }

    public static Storyline CreateDraft(int uid,int companyUID,string name,string description,StorylineType type,
        DateOnly date,IEnumerable<(int WorkerUID,ParticipantRole Role)> participants,
        DateOnly? plannedConclusion=null,int? plannedScheduleUID=null)
    {
        if(uid<=0||companyUID<=0||string.IsNullOrWhiteSpace(name)||!Enum.IsDefined(type))
            throw new ArgumentException("Invalid storyline.");
        DescriptiveTextRules.Validate(description,nameof(description));
        var rows=participants.Select(p=>new StorylineParticipant(p.WorkerUID,p.Role,ParticipantStatus.Active,date,null,0,0)).ToArray();
        ValidateParticipants(rows);
        return new(uid,companyUID,name,description,type,date,StorylineStatus.Draft,StorylineStage.Introduction,
            StorylineImportance.Minor,null,null,null,null,null,null,null,plannedConclusion,plannedScheduleUID,
            null,null,false,Array.AsReadOnly(rows),Array.Empty<StorylineDevelopment>(),Array.Empty<ParticipantHistory>(),
            Array.Empty<ParticipantChange>(),0,null);
    }

    // Predefined ongoing narratives are supplied with established stage, heat and fan success.
    // Do not restart or overwrite those values. Prior payoff/resolution evidence must be supplied when known.
    public static Storyline PreserveStartingStoryline(Storyline starting)
    {
        ValidateParticipants(starting.Participants);
        if(!Enum.IsDefined(starting.Stage)||!Enum.IsDefined(starting.Status)||!Enum.IsDefined(starting.Type))
            throw new ArgumentException("Invalid starting storyline.");
        if(starting.Status==StorylineStatus.Draft && starting.Heat is not null)
            throw new ArgumentException("Draft cannot have active Heat.");
        if(starting.Status is StorylineStatus.Active or StorylineStatus.OnHold)
        {
            if(starting.Heat is null||starting.StartedOn is null||starting.StageStartedOn is null)
                throw new ArgumentException("Ongoing starting storyline requires established Heat and dates.");
            var heat=starting.Heat;
            Rating(heat.Starting);Rating(heat.Current);Rating(heat.Peak);
            if(heat.Peak<Math.Max(heat.Starting,heat.Current)||heat.Average is <0m or >100m)
                throw new ArgumentException("Invalid starting Heat history.");
        }
        return starting with {Participants=Array.AsReadOnly(starting.Participants.ToArray()),
            Developments=Array.AsReadOnly(starting.Developments.ToArray()),
            ParticipantHistory=Array.AsReadOnly(starting.ParticipantHistory.ToArray()),
            Changes=Array.AsReadOnly(starting.Changes.ToArray()),
            Heat=starting.Heat is null?null:starting.Heat with {Samples=Array.AsReadOnly(starting.Heat.Samples.ToArray())}};
    }

    public static Storyline SetHold(Storyline story,DateOnly date)
    {
        if(story.Status!=StorylineStatus.Active||date<story.StartedOn)
            throw new InvalidOperationException("Only an active storyline may be placed on hold.");
        return story with {Status=StorylineStatus.OnHold,OnHoldSince=date};
    }

    public static Storyline Resume(Storyline story,DateOnly date)
    {
        if(story.Status!=StorylineStatus.OnHold||date<story.OnHoldSince)
            throw new InvalidOperationException("Storyline is not on hold.");
        return story with {Status=StorylineStatus.Active,OnHoldSince=null};
    }

    internal static Storyline ReplaceParticipant(Storyline story,StorylineParticipant replacement,ParticipantChange? change=null)=>
        story with {Participants=Array.AsReadOnly(story.Participants.Select(p=>p.WorkerUID==replacement.WorkerUID?replacement:p).ToArray()),
            Changes=change is null?story.Changes:Array.AsReadOnly(story.Changes.Append(change).ToArray())};

    internal static StorylineParticipant CurrentParticipant(Storyline story,int worker)=>
        story.Participants.Single(p=>p.WorkerUID==worker&&p.Status!=ParticipantStatus.Departed);

    public static Storyline AddParticipant(Storyline story,int worker,ParticipantRole role,DateOnly date,int? initialFanSuccess)
    {
        if(IsConcluded(story.Status)||worker<=0||!Enum.IsDefined(role)||story.Participants.Any(p=>p.WorkerUID==worker))
            throw new InvalidOperationException("Invalid or duplicate participant.");
        if(initialFanSuccess.HasValue) Rating(initialFanSuccess.Value);
        var participant=new StorylineParticipant(worker,role,ParticipantStatus.Active,date,
            story.Status==StorylineStatus.Draft?null:initialFanSuccess,0,0);
        return story with {Participants=Array.AsReadOnly(story.Participants.Append(participant).ToArray()),
            Changes=Array.AsReadOnly(story.Changes.Append(new ParticipantChange(worker,date,ParticipantChangeType.Added,null,role,false,null)).ToArray())};
    }

    public static Storyline ChangeRole(Storyline story,int worker,ParticipantRole role,DateOnly date)
    {
        if(IsConcluded(story.Status)||!Enum.IsDefined(role)) throw new InvalidOperationException("Invalid role change.");
        var participant=CurrentParticipant(story,worker);
        if(participant.Role==role)return story;
        var result=ReplaceParticipant(story,participant with {Role=role},new(worker,date,ParticipantChangeType.RoleChanged,participant.Role,role,false,null));
        ValidateParticipants(result.Participants);
        return result;
    }

    // An audience explanation is accepted only through a recorded qualifying write-off segment.
    internal static bool ValidWriteOff(Storyline story,int worker,SegmentReference? explanation)=>
        explanation.HasValue&&story.Changes.Any(c=>c.WorkerUID==worker&&c.Segment==explanation&&c.Explained);

    public static Storyline TemporarilyDepart(Storyline story,int worker,DateOnly date,SegmentReference? explanation=null)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold))
            throw new InvalidOperationException("Storyline is not ongoing.");
        var p=CurrentParticipant(story,worker);
        if(p.Status!=ParticipantStatus.Active||date<p.JoinedOn) throw new InvalidOperationException("Invalid temporary departure.");
        bool explained=ValidWriteOff(story,worker,explanation);
        return ReplaceParticipant(story,p with {Status=ParticipantStatus.TemporarilyAbsent,TemporaryLeaveDate=date,DepartureExplained=explained},
            new(worker,date,ParticipantChangeType.TemporaryDeparture,p.Role,p.Role,explained,explanation));
    }

    public static Storyline Return(Storyline story,int worker,DateOnly date,SegmentReference? publicReturn=null)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold))
            throw new InvalidOperationException("Storyline is not ongoing.");
        var p=CurrentParticipant(story,worker);
        if(p.Status!=ParticipantStatus.TemporarilyAbsent||date<p.TemporaryLeaveDate)
            throw new InvalidOperationException("Participant is not temporarily absent.");
        if(publicReturn.HasValue&&!story.Developments.Any(d=>d.Segment==publicReturn&&d.Type==DevelopmentType.StorylineReturn))
            throw new InvalidOperationException("Return has no completed qualifying segment.");
        return ReplaceParticipant(story,p with {Status=ParticipantStatus.Active,ReturnDate=date,DepartureExplained=false},
            new(worker,date,ParticipantChangeType.Returned,p.Role,p.Role,publicReturn.HasValue,publicReturn));
    }

    // Final adjustment is evaluated once for the departing participant; no temporary departure adjustment.
    // Absence/contract expiry alone is not an audience explanation.
    public static StorylineDepartureResult PermanentlyDepart(Storyline story,int worker,DateOnly date,
        SegmentReference? explanation,Func<StorylineParticipant,decimal> momentumEvaluator,
        Func<Storyline,StorylineParticipant,int> unexplainedHeatEvaluator,Func<Storyline, IReadOnlyList<HeatSample>,decimal> averageEvaluator)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold)) throw new InvalidOperationException("Storyline is not ongoing.");
        var p=story.Participants.Single(x=>x.WorkerUID==worker);
        if(p.Status==ParticipantStatus.Departed)return new(story,null);
        if(date<p.JoinedOn)throw new InvalidOperationException("Invalid departure date.");
        bool explained=ValidWriteOff(story,worker,explanation)||p.Status==ParticipantStatus.TemporarilyAbsent&&p.DepartureExplained;
        var adjustment=p.FinalMomentumProcessed?p.FinalMomentumAdjustment.GetValueOrDefault():momentumEvaluator(p);
        var result=ReplaceParticipant(story,p with {Status=ParticipantStatus.Departed,LeaveDate=date,DepartureExplained=explained,
            FinalMomentumProcessed=true,FinalMomentumAdjustment=adjustment},
            new(worker,date,ParticipantChangeType.PermanentDeparture,p.Role,null,explained,explanation));
        if(!explained&&result.Heat is not null)
        {
            int next=Rating(unexplainedHeatEvaluator(story,p));
            if(next>result.Heat.Current)throw new InvalidOperationException("Unexplained departure cannot increase Heat.");
            result=StorylineSegmentRules.RecordHeat(result,next,date,null,"Unexplained departure",averageEvaluator);
        }
        // Loss of the last Central participant must be representable. No subsequent progression/product credit
        // without a Central replacement; the player can resolve the issue or abandon the narrative.
        return new(result,p.FinalMomentumProcessed?null:new(story.UID,worker,adjustment));
    }

    public static bool CanConclude(Storyline story,StorylineStatus conclusion,bool hasConnectedSuccessor=false)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold))return false;
        if(conclusion==StorylineStatus.Abandoned)return true;
        return (conclusion==StorylineStatus.Completed||conclusion==StorylineStatus.Transitioned&&hasConnectedSuccessor)&&
            story.Stage==StorylineStage.Resolution&&story.Payoff is not null&&story.ResolutionPresented;
    }

    public static StorylineConclusionResult Conclude(Storyline story,StorylineStatus conclusion,DateOnly date,
        bool hasConnectedSuccessor,Func<Storyline,StorylineStatus,decimal> loyaltyEvaluator,
        Func<StorylineParticipant,decimal> momentumEvaluator)
    {
        if(!CanConclude(story,conclusion,hasConnectedSuccessor)||date<story.StartedOn)
            throw new InvalidOperationException("Narrative requirements for conclusion are not met.");
        var loyalty=loyaltyEvaluator(story,conclusion);
        if(conclusion==StorylineStatus.Abandoned&&loyalty>=0m)
            throw new InvalidOperationException("Abandonment requires a negative Fan Loyalty adjustment.");
        var awards=new List<StorylineMomentumAward>();
        var rows=story.Participants.Select(p=>
        {
            if(p.FinalMomentumProcessed)return p;
            var amount=momentumEvaluator(p);
            awards.Add(new(story.UID,p.WorkerUID,amount));
            return p with {Status=ParticipantStatus.Departed,LeaveDate=p.LeaveDate??date,
                FinalMomentumProcessed=true,FinalMomentumAdjustment=amount};
        }).ToArray();
        var final=story with {Status=conclusion,EndedOn=date,OnHoldSince=null,FanLoyaltyAdjustment=loyalty,
            Participants=Array.AsReadOnly(rows)};
        return new(final,awards.AsReadOnly(),loyalty);
    }

    // 025: approved Fan Success/role calculation, existing departure/conclusion once-only state unchanged.
    public static StorylineDepartureResult PermanentlyDepartWithMomentum(Storyline story,int worker,DateOnly date,
        SegmentReference? explanation,Func<StorylineParticipant,decimal> missingFanSuccess,
        Func<Storyline,StorylineParticipant,int> unexplainedHeatEvaluator,Func<Storyline,IReadOnlyList<HeatSample>,decimal> averageEvaluator)=>
        PermanentlyDepart(story,worker,date,explanation,p=>WorkerMomentumRules.StorylineAward(p,missingFanSuccess),
            unexplainedHeatEvaluator,averageEvaluator);
    public static StorylineConclusionResult ConcludeWithMomentum(Storyline story,StorylineStatus conclusion,DateOnly date,
        bool hasConnectedSuccessor,Func<Storyline,StorylineStatus,decimal> loyaltyEvaluator,Func<StorylineParticipant,decimal> missingFanSuccess)=>
        Conclude(story,conclusion,date,hasConnectedSuccessor,loyaltyEvaluator,p=>WorkerMomentumRules.StorylineAward(p,missingFanSuccess));
}
