namespace PWR.Gameplay.Storylines;

// Explicit codes supplied by the design. Other enums are domain concepts, not verified Access codes.
public enum StorylineType : byte { PersonalRivalry=1, ChampionshipPursuit, ChampionshipRivalry,
    TagTeamRivalry, FactionRivalry, FactionDevelopment, CharacterDevelopment, CareerDevelopment,
    Betrayal, Partnership, AuthorityConflict, Tournament, Other }
public enum StorylineStage : byte { Introduction=1, Development, Escalation, Climax, Resolution }
public enum ParticipantRole : byte { Central=1, Major, Supporting, Minor }
public enum StorylineStatus { Draft, Active, OnHold, Completed, Abandoned, Transitioned }
public enum StorylineImportance { Minor, Standard, Major }
public enum ParticipantStatus { Active, TemporarilyAbsent, Departed }
public enum DevelopmentType { ContinueStoryline, MajorDevelopment, AdvanceProgression, StorylinePayoff, StorylineWriteOff, StorylineReturn }
public enum SegmentKind { Match, Angle }
public enum FanSuccessClass { VeryPoor, Poor, Average, Good, Excellent, Exceptional }
public enum ContinuityType { DirectContinuation, RelatedStoryline, RenewedRivalry }
public enum PlanStatus { Planned, Completed, Cancelled }
public enum ParticipantChangeType { Added, RoleChanged, TemporaryDeparture, PermanentDeparture, Returned }
public enum StorylineWarningKind { ParticipantUnavailable, ContractExpiration, NarrativeStagnation, StorylineRequirements, UnexplainedDeparture }
public enum CreativeRequestKind { StartStoryline, WorkWithSomeone, ChangeCreativeDirection, IncreaseInvolvement, LeaveStoryline, PitchDevelopment, PitchCompleteStoryline }
public enum CreativeSuggestionResponse { Accept, Decline, Consider }

public readonly record struct SegmentReference(SegmentKind Kind,int HistoryUID);
public sealed record StorylineParticipant(int WorkerUID,ParticipantRole Role,ParticipantStatus Status,
    DateOnly JoinedOn,int? FanSuccess,long FanSuccessSamples,int Segments,
    DateOnly? TemporaryLeaveDate=null,DateOnly? ReturnDate=null,DateOnly? LeaveDate=null,
    bool DepartureExplained=false,bool FinalMomentumProcessed=false,decimal? FinalMomentumAdjustment=null);
public sealed record HeatSample(DateOnly Date,int Heat,SegmentReference? Segment,string Reason);
public sealed record StorylineHeat(int Starting,int Current,int Peak,decimal Average,IReadOnlyList<HeatSample> Samples);
public sealed record StorylineDevelopment(SegmentReference Segment,DateOnly Date,int Rating,DevelopmentType Type,
    string Description,StorylineStage PreviousStage,StorylineStage ResultingStage,int? HeatBefore,int HeatAfter,
    bool IsPayoff,bool IsResolution);
public sealed record ParticipantPerformance(int WorkerUID,int? Before,int After,decimal IndividualPerformance,ParticipantRole Role);
public sealed record ParticipantHistory(SegmentReference Segment,ParticipantPerformance Performance);
public sealed record ParticipantChange(int WorkerUID,DateOnly Date,ParticipantChangeType Type,
    ParticipantRole? PreviousRole,ParticipantRole? NewRole,bool Explained,SegmentReference? Segment);
public sealed record StorylinePayoff(SegmentReference Segment,DateOnly Date,int Rating);
public sealed record Storyline(int UID,int CompanyUID,string Name,string Description,StorylineType Type,
    DateOnly CreatedOn,StorylineStatus Status,StorylineStage Stage,StorylineImportance Importance,
    DateOnly? StartedOn,DateOnly? StageStartedOn,DateOnly? LastActiveOn,DateOnly? LastMajorOn,
    DateOnly? LastProgressionOn,DateOnly? OnHoldSince,DateOnly? EndedOn,
    DateOnly? PlannedConclusionDate,int? PlannedConclusionScheduleUID,
    StorylineHeat? Heat,StorylinePayoff? Payoff,bool ResolutionPresented,
    IReadOnlyList<StorylineParticipant> Participants,IReadOnlyList<StorylineDevelopment> Developments,
    IReadOnlyList<ParticipantHistory> ParticipantHistory,IReadOnlyList<ParticipantChange> Changes,
    int StagnationLevel,decimal? FanLoyaltyAdjustment);

public sealed record StorylinePlan(int UID,int StorylineUID,string Name,string Description,
    DateOnly? PlannedDate,int? ScheduleUID,IReadOnlyList<int> WorkerUIDs,PlanStatus Status,
    DateOnly? CompletedOn=null,SegmentReference? CompletedSegment=null);
public sealed record StorylineConnection(int PreviousStorylineUID,int NextStorylineUID,ContinuityType Type,
    int InheritedHeat,DateOnly Date);
public sealed record CompletedStorylineSegment(SegmentReference Reference,int CompanyUID,DateOnly Date,int Rating,
    bool Performed,IReadOnlyDictionary<int,decimal> IndividualPerformances);
public sealed record StorylineAssociation(int StorylineUID,DevelopmentType Type,StorylineStage? TargetStage,
    bool Qualifying,bool Meaningful,bool AppropriateResolution,string Description,
    int? PlanUID=null,IReadOnlyList<int>? AffectedWorkerUIDs=null);
public sealed record StorylineSegmentResult(Storyline Storyline,StorylineDevelopment? Development,bool Applied);
public sealed record StorylineMomentumAward(int StorylineUID,int WorkerUID,decimal Adjustment);
public sealed record StorylineDepartureResult(Storyline Storyline,StorylineMomentumAward? Award);
public sealed record StorylineConclusionResult(Storyline Storyline,IReadOnlyList<StorylineMomentumAward> Awards,
    decimal FanLoyaltyAdjustment);
public sealed record StorylineProductRequirements(int MinimumActiveStorylines,int MinimumHeat);
public sealed record StorylineProductAssessment(int QualifyingActiveStorylines,bool CountMet,bool PacingMet)
{
    public bool Met=>CountMet&&PacingMet;
}
public sealed record StorylineWarning(int StorylineUID,int? WorkerUID,StorylineWarningKind Kind,string Message);
public sealed record PublicStoryline(int UID,int CompanyUID,string Name,string Description,StorylineType Type,
    StorylineStatus Status,StorylineStage Stage,StorylineImportance Importance,StorylineHeat? Heat,
    IReadOnlyList<StorylineParticipant> Participants,IReadOnlyList<StorylineDevelopment> Developments);
public sealed record StorylineSuggestion(int WorkerUID,CreativeRequestKind Kind,int? StorylineUID,int? OtherWorkerUID,string Description);
