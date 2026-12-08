# 012 Storylines proposed database architecture

Transcribed from sections 32–42 of the supplied design. This is a preservation/reconciliation document, not a migration or authorization to add more fields. The supplied specification reports earlier inspection of PWRSave.mdb; current physical MDBs are not verified here. PWRDefault.mdb was not inspected in that review. Both databases are to be updated collectively after gameplay development. Use existing five storyline tables as foundation.

## Existing tables and proposed extensions

| Table | Existing fields (type as reported) |
|---|---|
| tblStoryline | UID Long, CompanyUID Long, StorylineName Text(50), Description Long Text, StartDate Date/Time, Heat Integer, EndDate Date/Time, ShowsSinceActive Byte, ShowsSinceMajorChange Byte, Furthered Yes/No, FurtheredStakes Yes/No, ToDelete Yes/No, LastActive Text(75), LastMajor Text(75), Analysis Yes/No |
| tblStorylineParticipants | UID Long, StorylineUID Long, CompanyUID Long, WorkerUID Long, MajorRole Yes/No, Alignment Byte, JoinDate Date/Time, Points Integer, Segments Byte, TemporaryRole Byte, LeaveDate Date/Time |
| tblStorylineHistory | UID Long, StorylineUID Long, MatchHistoryUID Long, AngleHistoryUID Long |
| tblStorylinePast | UID Long, CompanyUID Long, StorylineName Text(50), Description Long Text, StartDate Date/Time, EndDate Date/Time, FinalHeat Long |
| tblStorylinePastParticipants | UID Long, StorylineUID Long, CompanyUID Long, WorkerUID Long, MajorRole Yes/No, Alignment Byte, JoinDate Date/Time |

| Table | Proposed additions |
|---|---|
| tblStoryline | StorylineType Byte, StorylineStatus Byte, ProgressionStage Byte, Importance Byte, CreatedDate Date/Time, PlannedConclusionDate Date/Time, PlannedConclusionScheduleUID Long, StartingHeat Integer, PeakHeat Integer, AverageHeat Double, StageStartDate Date/Time, LastActiveDate Date/Time, LastMajorDevelopmentDate Date/Time, LastProgressionDate Date/Time, OnHoldDate Date/Time, StagnationLevel Byte |
| tblStorylineParticipants | ParticipantRole Byte, ParticipantStatus Byte, FanSuccess Integer, FanSuccessSamples Long, TemporaryLeaveDate Date/Time, ReturnDate Date/Time, DepartureType Byte, DepartureExplained Yes/No, FinalMomentumProcessed Yes/No |
| tblStorylineHistory | SegmentDate Date/Time, SegmentRating Double, DevelopmentType Byte, DevelopmentDescription Long Text, PreviousProgression Byte, ResultingProgression Byte, HeatBefore Integer, HeatAfter Integer, IsPayoff Yes/No |
| tblStorylinePast | OriginalStorylineUID Long, StorylineType Byte, ConclusionType Byte, FinalProgressionStage Byte, FinalImportance Byte, StartingHeat Integer, PeakHeat Integer, AverageHeat Double, PayoffHistoryUID Long, FanLoyaltyAdjustment Double |
| tblStorylinePastParticipants | ParticipantRole Byte, LeaveDate Date/Time, FinalFanSuccess Integer, TotalSegments Long, DepartureType Byte, DepartureExplained Yes/No, FinalMomentumAdjustment Double |

Heat remains Current Heat. Review existing temporary flags/counters before removal; one authoritative value per mechanic. Replace functionality of MajorRole and Points, discontinue Alignment, do not reinterpret existing Points as Fan Success. Proposed Segments expansion Byte to Long. Preserve historical IDs and links; each history row references exactly one match/angle and the pair of storyline and segment is unique.

## Seven proposed new tables

| Table | Fields |
|---|---|
| tblStorylinePlan | UID Long, StorylineUID Long, DevelopmentName Text(255), Description Long Text, PlannedDate Date/Time, ScheduleUID Long, PlanStatus Byte, CompletedDate Date/Time, StorylineHistoryUID Long |
| tblStorylinePlanParticipants | UID Long, PlanUID Long, WorkerUID Long |
| tblStorylineConnection | UID Long, PreviousStorylineUID Long, NextStorylineUID Long, ContinuityType Byte, InheritedHeat Integer, ConnectionDate Date/Time |
| tblStorylineParticipantHistory | UID Long, StorylineHistoryUID Long, WorkerUID Long, ParticipantRole Byte, FanSuccessBefore Integer, FanSuccessAfter Integer, IndividualPerformance Double |
| tblStorylineParticipantChange | UID Long, StorylineUID Long, WorkerUID Long, ChangeDate Date/Time, ChangeType Byte, PreviousRole Byte, NewRole Byte, DepartureExplained Yes/No, StorylineHistoryUID Long |
| tblStorylineHeatHistory | UID Long, StorylineUID Long, RecordDate Date/Time, Heat Integer, ChangeReason Byte, StorylineHistoryUID Long |
| tblBookingStoryline | UID Long, BookingSegmentUID Long, StorylineUID Long, DevelopmentType Byte, TargetProgression Byte, PlanUID Long, IsPayoff Yes/No |

Exact booking segment reference, keys/relations, nullable values, status codes and migration/backfill to verify. Runtime record members are not proposed columns. In particular, resolution evidence, payoff identity, once-only effects and departure histories must reconcile against approved storage, not silently add fields.

## Database responsibilities

PWRDefault.mdb supports starting definitions and predefined participants: Company, Storyline Name, Description, Storyline Type, Starting Date, Starting Heat, Current Progression Stage, Storyline Status, Participants, Participant Roles, Starting Fan Success. PWRSave.mdb preserves starting values and all ongoing gameplay, private plans, associations, historical developments, final Momentum and Fan Loyalty. Preserve existing active starting storylines at their current stage and Heat. No gameplay writes to Default.
