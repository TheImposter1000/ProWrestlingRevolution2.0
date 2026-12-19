using PWR.Validation;
namespace PWR.Gameplay.Storylines;

public static class StorylinePlanningRules
{
    // TODO(PWR-SL-08): Finalize stagnation/hold thresholds, meaningful developments, Heat decay and Fan Loyalty.
    // TODO(PWR-SL-10): Finalize continuity inheritance, rounding and multiple-parent start policy.
    // TODO(PWR-SL-11): Finalize Product requirements (never company size or programming frequency), attendance/viewership.
    // TODO(PWR-SL-12): Finalize private planner, creative suggestions, promises/control/chemistry integration.
    // TODO(PWR-SL-13): Finalize AI booking decisions, news/exposure and Storyline of the Year.
    // TODO(PWR-SL-14): Reconcile proposed storyline warnings with 005 Assistant catalogue excluding Storylines.
    // TODO(PWR-SL-15): Connect stable historical IDs, booking references, plans and connections in save transactions.

    public static bool SatisfiesActiveRequirement(Storyline story,int minimumHeat)=>
        story.Status==StorylineStatus.Active&&StorylineLifecycleRules.HasCentral(story.Participants)&&
        story.Heat is not null&&story.Heat.Current>=StorylineLifecycleRules.Rating(minimumHeat);

    public static StorylineProductAssessment AssessProduct(int companyUID,IEnumerable<Storyline> stories,
        StorylineProductRequirements requirements,Func<IReadOnlyList<Storyline>,bool> pacingEvaluator)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(requirements.MinimumActiveStorylines);
        StorylineLifecycleRules.Rating(requirements.MinimumHeat);
        var active=stories.Where(s=>s.CompanyUID==companyUID&&SatisfiesActiveRequirement(s,requirements.MinimumHeat)).ToArray();
        return new(active.Length,active.Length>=requirements.MinimumActiveStorylines,pacingEvaluator(Array.AsReadOnly(active)));
    }

    // A policy evaluates meaningful narrative inactivity, not storyline age or repeated match/angle penalties.
    public static Storyline AssessInactivity(Storyline story,DateOnly date,
        Func<Storyline,DateOnly,(int StagnationLevel,int CurrentHeat)> evaluator,
        Func<Storyline,IReadOnlyList<HeatSample>,decimal> averageEvaluator)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold)||story.Heat is null)return story;
        var result=evaluator(story,date);
        if(result.StagnationLevel<0||result.CurrentHeat>story.Heat.Current)
            throw new InvalidOperationException("Inactivity policy cannot raise Heat or produce negative stagnation.");
        var updated=story with {StagnationLevel=result.StagnationLevel};
        return result.CurrentHeat==story.Heat.Current?updated:
            StorylineSegmentRules.RecordHeat(updated,result.CurrentHeat,date,null,"Narrative inactivity",averageEvaluator);
    }

    public static decimal InheritanceFraction(ContinuityType type)=>type switch
    {
        ContinuityType.DirectContinuation=>.75m,ContinuityType.RelatedStoryline=>.50m,
        ContinuityType.RenewedRivalry=>.25m,_=>throw new ArgumentOutOfRangeException(nameof(type))
    };

    // Values provisional. Inherited Heat is private input to introduction, never active draft Heat.
    public static StorylineConnection Connect(Storyline previous,Storyline next,ContinuityType type,
        DateOnly date,IEnumerable<StorylineConnection> existing)
    {
        if(previous.UID==next.UID||previous.CompanyUID!=next.CompanyUID||
            !StorylineLifecycleRules.IsConcluded(previous.Status)||previous.Heat is null||next.Status!=StorylineStatus.Draft||
            date<previous.EndedOn||existing.Any(c=>c.PreviousStorylineUID==previous.UID&&c.NextStorylineUID==next.UID))
            throw new InvalidOperationException("Invalid storyline connection.");
        int heat=(int)decimal.Round(previous.Heat.Current*InheritanceFraction(type),0,MidpointRounding.AwayFromZero);
        return new(previous.UID,next.UID,type,heat,date);
    }

    public static IReadOnlyList<StorylineConnection> IntroductionConnections(Storyline draft,
        IEnumerable<StorylineConnection> connections)
    {
        if(draft.Status!=StorylineStatus.Draft)return Array.Empty<StorylineConnection>();
        return Array.AsReadOnly(connections.Where(c=>c.NextStorylineUID==draft.UID).ToArray());
    }

    public static StorylinePlan CreatePlan(int uid,Storyline story,string name,string description,
        DateOnly? date,int? scheduleUID,IEnumerable<int> workers)
    {
        if(uid<=0||StorylineLifecycleRules.IsConcluded(story.Status)||string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Invalid private plan.");
        DescriptiveTextRules.Validate(description,nameof(description));
        return new(uid,story.UID,name,description,date,scheduleUID,Array.AsReadOnly(workers.Distinct().ToArray()),PlanStatus.Planned);
    }

    public static StorylinePlan EditPlan(StorylinePlan plan,string name,string description,DateOnly? date,
        int? scheduleUID,IEnumerable<int> workers)
    {
        if(plan.Status!=PlanStatus.Planned||string.IsNullOrWhiteSpace(name))throw new InvalidOperationException("Only unexecuted plans can be edited.");
        DescriptiveTextRules.Validate(description,nameof(description));
        return plan with {Name=name,Description=description,PlannedDate=date,ScheduleUID=scheduleUID,
            WorkerUIDs=Array.AsReadOnly(workers.Distinct().ToArray())};
    }

    public static StorylinePlan CancelPlan(StorylinePlan plan)=>
        plan.Status==PlanStatus.Planned?plan with {Status=PlanStatus.Cancelled}:
        throw new InvalidOperationException("Only unexecuted plans can be cancelled.");
    public static bool CanDeletePlan(StorylinePlan plan)=>plan.Status!=PlanStatus.Completed;

    public static StorylinePlan CompletePlan(StorylinePlan plan,StorylineSegmentResult result,StorylineAssociation association)
    {
        if(plan.Status!=PlanStatus.Planned||!result.Applied||result.Development is null||
            plan.StorylineUID!=result.Storyline.UID||association.StorylineUID!=plan.StorylineUID||association.PlanUID!=plan.UID)
            throw new InvalidOperationException("Plan requires actual qualifying completed segment.");
        return plan with {Status=PlanStatus.Completed,CompletedOn=result.Development.Date,CompletedSegment=result.Development.Segment};
    }

    public static bool CanSuggestHold(Storyline story,IReadOnlySet<int> unavailableWorkerUIDs)=>
        story.Status==StorylineStatus.Active&&story.Participants.Any(p=>p.Role==ParticipantRole.Central&&
            p.Status==ParticipantStatus.Active&&unavailableWorkerUIDs.Contains(p.WorkerUID));

    // Proposed warning candidates only; no new Assistant category or storage code is assumed.
    public static IReadOnlyList<StorylineWarning> Warnings(Storyline story,
        IReadOnlySet<int> unavailableWorkers,IReadOnlySet<int> contractsThreateningPlans,bool stagnating)
    {
        if(story.Status is not (StorylineStatus.Active or StorylineStatus.OnHold))return Array.Empty<StorylineWarning>();
        var rows=new List<StorylineWarning>();
        foreach(var p in story.Participants.Where(p=>p.Role is ParticipantRole.Central or ParticipantRole.Major))
        {
            if(p.Status!=ParticipantStatus.Departed&&unavailableWorkers.Contains(p.WorkerUID))
                rows.Add(new(story.UID,p.WorkerUID,StorylineWarningKind.ParticipantUnavailable,"An important participant is unavailable."));
            if(p.Status!=ParticipantStatus.Departed&&contractsThreateningPlans.Contains(p.WorkerUID))
                rows.Add(new(story.UID,p.WorkerUID,StorylineWarningKind.ContractExpiration,"A contract may expire before a planned development."));
            if(p.Status!=ParticipantStatus.Active&&!p.DepartureExplained)
                rows.Add(new(story.UID,p.WorkerUID,StorylineWarningKind.UnexplainedDeparture,"An important participant's departure has not been explained."));
        }
        if(stagnating&&story.Status==StorylineStatus.Active)
            rows.Add(new(story.UID,null,StorylineWarningKind.NarrativeStagnation,"The storyline needs meaningful development."));
        return rows.AsReadOnly();
    }

    public static bool MayPublishNews(Storyline story,SegmentReference segment,
        Func<Storyline,StorylineDevelopment,bool> newsworthiness)
    {
        var development=story.Developments.SingleOrDefault(d=>d.Segment==segment);
        return development is not null&&story.Status!=StorylineStatus.Draft&&newsworthiness(story,development);
    }

    // No plan, promise, intended outcome or private narrative description is exposed.
    public static PublicStoryline? PublicView(Storyline story,string publicDescription)=>
        story.Status==StorylineStatus.Draft?null:
        new(story.UID,story.CompanyUID,story.Name,publicDescription,story.Type,story.Status,story.Stage,story.Importance,
            story.Heat,story.Participants,story.Developments);

    public static bool CanAccessPrivate(Storyline story,int responsibleCompanyUID)=>story.CompanyUID==responsibleCompanyUID;

    // Suggestions and promises use their existing systems; this is only the storyline-specific intent.
    public static bool ValidSuggestion(StorylineSuggestion suggestion)=>suggestion.WorkerUID>0&&
        Enum.IsDefined(suggestion.Kind)&&!string.IsNullOrWhiteSpace(suggestion.Description);
    public static bool ValidSuggestionResponse(CreativeSuggestionResponse response)=>Enum.IsDefined(response);
}
