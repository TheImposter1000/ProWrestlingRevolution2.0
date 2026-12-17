using PWR.Gameplay.Attributes;
using PWR.Gameplay.Morale;

namespace PWR.Gameplay.Management;

// These are contextual rule projections, not additional incident catalogue/storage codes.
public enum StoogeDevelopmentKind { PersonalDispute,ProfessionalDispute,Dissatisfaction,Politics,UnreportedMisconduct,
    ManagementResentment,AppointmentConcern,HiddenStatistics,FutureEvent,Other }
public enum StoogeReportOutcome { Accurate,Incomplete,Exaggerated,Biased,Misleading }
public enum StoogeExposure { Unknown,MinorSuspicion,DiscoveredReporting,WidespreadResentment,ExposedManipulating }
public sealed record StoogeDevelopment(int CompanyUID,string RevisionOrigin,StoogeDevelopmentKind Kind,bool ActuallyOccurred,
    bool OrdinarilyReportedOrKnown,bool PlausibleOpportunity);
public sealed record StoogeReportContext(int CompanyUID,int HeadBookerUID,int StoogeUID,string SourceName);
public sealed record StoogePrivateReport(int CompanyUID,int RecipientUID,string Body);
// Internal simulation decision only. Do not send this to management UI/AI, News or other companies.
public sealed record StoogeDiscoveryDecision(int CompanyUID,int? StoogeUID,string RevisionOrigin,bool Processed,bool Discovered,bool? Accurate,StoogeReportOutcome? Outcome);
public enum SeniorStaffMoraleReaction { Neutral,ProducerAdvice,MatchPreparation,ProducerDevelopment,SeriousPreparationResolution,
    ProducerCriticism,ProducerPoorCoordination,ProducerUnfairTreatment,RefereeAdvice,RefereePreparation,RefereeDevelopment,RefereeSupport,
    RefereeCriticism,RefereePoorCoordination,RefereeUnfairTreatment,TravelAssistance,TravelProblemResolved,TravelPoorTransport,
    TravelAccommodation,TravelSeriousDifficulty,StoogeRecognition,ReportedConcernAddressed,StoogeApproachRefusal,
    ReportingUnhappiness,Betrayal,MisleadingReport,DeliberatelyTargeted,ExclusionDisappointed,ExclusionRequested,ExclusionRival,ExclusionDeliberate }

public static class SeniorStaffIncidentRules
{
    // TODO(PWR-SO-11): Actual eligible backstage developments, opportunity, discovery/accuracy identities, conditional inaccurate outcome
    // distribution, real investigation and report content, confidential actor knowledge; no omniscience or automatic discipline.
    // TODO(PWR-SO-12): Actual exposure probability, awareness, affected workers, incident selection and stable progression/identity.
    // TODO(PWR-SO-13): Actual recipient-specific Morale, contextual reasons, relationship progression and Behaviour, duplicate-source handling.
    public static decimal DiscoveryProbability(decimal effectiveness)
    {
        PWR.Gameplay.Backstage.BackstageInfluenceRules.Score(effectiveness);
        return effectiveness switch {<=20m=>.05m,<=40m=>.10m,<=50m=>.20m,<=60m=>.30m,<=70m=>.45m,<=80m=>.60m,<=90m=>.75m,_=>.90m};
    }
    public static decimal AccuracyProbability(IReadOnlySet<int> ids,bool applicableFavouritism,bool manipulating)
    {
        decimal points=75m+(ids.Contains(1)?10m:0m)+(ids.Contains(27)?-25m:0m)+(ids.Contains(36)?10m:0m)+
            (ids.Contains(74)?-10m:0m)+(applicableFavouritism&&ids.Contains(105)?-15m:0m)+
            (ids.Contains(106)?20m:0m)+(manipulating&&ids.Contains(477)?-20m:0m);
        return Math.Clamp(points,10m,95m)/100m;
    }
    public static bool CanDiscover(SeniorStaffRoleEffect? stooge,StoogeDevelopment development,IReadOnlySet<string> processed)
    {
        if(development.CompanyUID<=0||string.IsNullOrWhiteSpace(development.RevisionOrigin)||!Enum.IsDefined(development.Kind))
            throw new ArgumentException("Actual development identity required.");
        if(stooge is not null&&(stooge.CompanyUID!=development.CompanyUID||stooge.Position!=SeniorStaffPosition.Stooge||stooge.WorkerUID<=0))
            throw new ArgumentException("Use the actual company's Stooge.");
        return stooge is {Available:true}&&development.ActuallyOccurred&&!development.OrdinarilyReportedOrKnown&&
            development.PlausibleOpportunity&&!processed.Contains(development.RevisionOrigin)&&
            development.Kind is (StoogeDevelopmentKind.PersonalDispute or StoogeDevelopmentKind.ProfessionalDispute or
                StoogeDevelopmentKind.Dissatisfaction or StoogeDevelopmentKind.Politics or StoogeDevelopmentKind.UnreportedMisconduct
                or StoogeDevelopmentKind.ManagementResentment or StoogeDevelopmentKind.AppointmentConcern);
    }
    private static decimal CheckedRoll(decimal roll)=>roll is >=0m and <1m?roll:throw new ArgumentOutOfRangeException(nameof(roll));
    // Caller supplies fixed actual draws for this source revision (not redraws on read/load). If the
    // inaccurate branch is unresolved, persist the draws and defer resolution; do not invent a distribution.
    // Even an unsuccessful eligible discovery is a processed attempt for this source revision.
    public static StoogeDiscoveryDecision Evaluate(SeniorStaffRoleEffect? stooge,StoogeDevelopment development,IReadOnlySet<string> processed,
        IReadOnlySet<int> actualAttributes,bool applicableFavouritism,bool manipulating,decimal discoveryRoll,decimal? accuracyRoll,
        Func<StoogeReportOutcome>? inaccurateOutcome=null)
    {
        string origin=development.RevisionOrigin;
        if(!CanDiscover(stooge,development,processed))return new(development.CompanyUID,stooge?.WorkerUID,origin,false,false,null,null);
        if(CheckedRoll(discoveryRoll)>=DiscoveryProbability(stooge!.Effectiveness))return new(development.CompanyUID,stooge!.WorkerUID,origin,true,false,null,null);
        if(!accuracyRoll.HasValue)throw new InvalidOperationException("Actual accuracy draw required only after discovery.");
        bool accurate=CheckedRoll(accuracyRoll.Value)<AccuracyProbability(actualAttributes,applicableFavouritism,manipulating);
        if(accurate)return new(development.CompanyUID,stooge!.WorkerUID,origin,true,true,true,StoogeReportOutcome.Accurate);
        var outcome=inaccurateOutcome is null?throw new InvalidOperationException("Inaccurate reporting outcome distribution unresolved."):inaccurateOutcome();
        if(outcome==StoogeReportOutcome.Accurate||!Enum.IsDefined(outcome))throw new InvalidOperationException("Select an approved inaccurate outcome.");
        return new(development.CompanyUID,stooge!.WorkerUID,origin,true,true,false,outcome);
    }
    // Project only the attributed allegation, not the underlying development truth, discovery/accuracy
    // rolls or exposure state. Owner must provide actual confidential report content and persist with decision.
    public static StoogePrivateReport PrivateReport(SeniorStaffAppointments state,StoogeReportContext context,
        StoogeDiscoveryDecision decision,string attributedAllegation)
    {
        state=SeniorStaffAppointmentRules.Validate(state);
        if(state.CompanyUID!=context.CompanyUID||decision.CompanyUID!=context.CompanyUID||decision.StoogeUID!=context.StoogeUID||context.HeadBookerUID<=0||
            !state.Slots.Any(s=>s.Position==SeniorStaffPosition.Stooge&&s.WorkerUID==context.StoogeUID)||
            !decision.Processed||!decision.Discovered||!decision.Outcome.HasValue||
            string.IsNullOrWhiteSpace(context.SourceName)||string.IsNullOrWhiteSpace(attributedAllegation))
            throw new ArgumentException("Actual confidential report and management recipient required.");
        return new(context.CompanyUID,context.HeadBookerUID,$"Your Stooge, {context.SourceName}, has reported the following: {attributedAllegation}");
    }
    // No report method mutates the underlying incident or applies discipline. Only the owning verified
    // investigation/discipline system can establish facts or choose punishment.
    public static MoralePotential Morale(SeniorStaffMoraleReaction reaction)=>MoraleSourceRules.Standard(reaction switch
    {
        SeniorStaffMoraleReaction.Neutral=>0m,
        SeniorStaffMoraleReaction.ProducerAdvice or SeniorStaffMoraleReaction.MatchPreparation or SeniorStaffMoraleReaction.RefereeAdvice
            or SeniorStaffMoraleReaction.RefereePreparation or SeniorStaffMoraleReaction.TravelAssistance or SeniorStaffMoraleReaction.StoogeRecognition=>2m,
        SeniorStaffMoraleReaction.ProducerDevelopment or SeniorStaffMoraleReaction.RefereeDevelopment or SeniorStaffMoraleReaction.RefereeSupport
            or SeniorStaffMoraleReaction.TravelProblemResolved or SeniorStaffMoraleReaction.ReportedConcernAddressed=>5m,
        SeniorStaffMoraleReaction.SeriousPreparationResolution=>10m,
        SeniorStaffMoraleReaction.ProducerCriticism or SeniorStaffMoraleReaction.RefereeCriticism or SeniorStaffMoraleReaction.TravelPoorTransport
            or SeniorStaffMoraleReaction.ExclusionDisappointed=>-2m,
        SeniorStaffMoraleReaction.ProducerPoorCoordination or SeniorStaffMoraleReaction.RefereePoorCoordination or SeniorStaffMoraleReaction.TravelAccommodation
            or SeniorStaffMoraleReaction.StoogeApproachRefusal or SeniorStaffMoraleReaction.ReportingUnhappiness or SeniorStaffMoraleReaction.ExclusionRequested=>-5m,
        SeniorStaffMoraleReaction.ProducerUnfairTreatment or SeniorStaffMoraleReaction.RefereeUnfairTreatment or SeniorStaffMoraleReaction.TravelSeriousDifficulty
            or SeniorStaffMoraleReaction.Betrayal or SeniorStaffMoraleReaction.MisleadingReport or SeniorStaffMoraleReaction.ExclusionRival=>-10m,
        SeniorStaffMoraleReaction.DeliberatelyTargeted or SeniorStaffMoraleReaction.ExclusionDeliberate=>-20m,
        _=>throw new ArgumentOutOfRangeException(nameof(reaction))
    });
    public static MoraleEvent? MoraleEvent(string origin,string circumstance,string description,SeniorStaffMoraleReaction actualReaction,
        DateOnly date,bool actualCompleted,bool recipientEligible,bool aware,bool interpersonal,AttributeMoraleReason reason=AttributeMoraleReason.Ordinary)
    {
        var value=Morale(actualReaction);
        if(!actualCompleted||!recipientEligible||!aware||value.Influence==0m)return null;
        if(string.IsNullOrWhiteSpace(origin)||string.IsNullOrWhiteSpace(circumstance)||string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Actual identified reaction required.");
        var reasons=new HashSet<AttributeMoraleReason>();
        if(actualReaction is SeniorStaffMoraleReaction.ProducerCriticism or SeniorStaffMoraleReaction.RefereeCriticism)
            reasons.Add(AttributeMoraleReason.Criticism);
        if(actualReaction is SeniorStaffMoraleReaction.ExclusionDisappointed or SeniorStaffMoraleReaction.ExclusionRequested or
            SeniorStaffMoraleReaction.ExclusionRival or SeniorStaffMoraleReaction.ExclusionDeliberate)reasons.Add(AttributeMoraleReason.PoliticalExclusion);
        return MoraleEventAdapters.Candidate(origin,circumstance,description,value,date,true,true,reason,interpersonal,additionalReasons:reasons);
    }
    // 016C shared appointment/removal context provides exact approved magnitudes/reasons.
    public static MoraleEvent? AppointmentReaction(string origin,string circumstance,string description,InformalMoraleReaction reaction,
        DateOnly date,bool completed,bool eligible,bool startingAppointment,bool interpersonal)
    {
        if(reaction is not (InformalMoraleReaction.AppointmentRoutine or InformalMoraleReaction.AppointmentAppreciated or
            InformalMoraleReaction.AppointmentRequested or InformalMoraleReaction.AppointmentStronglyDesired or InformalMoraleReaction.AppointmentRecognition
            or InformalMoraleReaction.VoluntaryResignation or InformalMoraleReaction.AgreedRemoval or InformalMoraleReaction.DisappointedRemoval
            or InformalMoraleReaction.UnwantedRemoval or InformalMoraleReaction.DeliberatelyUnfairRemoval))
            throw new ArgumentException("Use actual appointment context.");
        return LockerRoomInteractionRules.MoraleEvent(origin,circumstance,description,reaction,date,completed,eligible,startingAppointment,interpersonal);
    }
}
