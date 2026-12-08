using PWR.Gameplay.Podcasts;

namespace PWR.Booking;

public enum EventSupplementaryType : byte { CountdownShow=0,EventPostShow=1 }
public enum EventSupplementaryParticipantType : byte { PanelMember=0,Guest=1 }
public enum EventSupplementaryStatus { Completed }
public enum PreShowSection { SelectVenueOrLocation,ChooseBroadcasters,PreShowIncidents,CountdownShow,PreShowPodcast,
    BookingTeamMeeting,LockerRoomIncidents,AddressLockerRoom }
public enum PostShowSection { AddressLockerRoom,InjuryReview,FinancialReport,PopularityRecap,EventPostShow,PostShowPodcast,MediaScrum }
public sealed record EventProgrammeSettings(bool HasCountdownShow,bool HasPostShow);
public sealed record EventPanelSelection(int ScheduleUID,int CompanyUID,DateOnly Date,IReadOnlyList<int> PanelWorkerUIDs);
public sealed record EventSupplementaryProgramme(int UID,int ScheduleUID,int CompanyUID,EventSupplementaryType Type,
    DateOnly ProgrammeDate,string DiscussionSummary,ProgrammeReception Reception,decimal HypeModifier,EventSupplementaryStatus Status);
public sealed record EventSupplementaryParticipant(int UID,int ProgrammeUID,int WorkerUID,EventSupplementaryParticipantType Type,
    decimal PopularityIncrease,decimal AppearancePayment);
public sealed record EventSupplementaryResult(EventSupplementaryProgramme Programme,IReadOnlyList<EventSupplementaryParticipant> Participants,
    IReadOnlyList<ProgrammeExposure> Exposure,decimal FanLoyaltyChange,IReadOnlyList<int> ReinforcedStorylineUIDs,string ReceptionText);

public static class EventSupplementaryProgrammeRules
{
    // TODO(PWR-ES-01): Reconcile existing event definition flags, occurrence snapshot and two proposed history tables.
    // TODO(PWR-ES-02): Finalize day-of-event panel/guest eligibility, unavailable shared panel and appearance expenses.
    // TODO(PWR-ES-03): Finalize verified topics, reception, exposure, storyline/Fan Loyalty effects and AI selections.
    // TODO(PWR-ES-04): Finalize Hype calculation and crowd/segment/show application. Never carry to another occurrence.
    // TODO(PWR-ES-05): Integrate ordered Pre/Post Show sections and atomic programme histories/effects.

    // Snapshot at occurrence creation. Later edits to the definition must not rewrite existing history.
    public static ScheduledShow Snapshot(ScheduledShow show,EventProgrammeSettings settings,bool isEvent)
    {
        if(!isEvent||show.Status!=ScheduledShowStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled event can receive programme settings.");
        return show with {HasCountdownShow=settings.HasCountdownShow,HasPostShow=settings.HasPostShow};
    }
    public static IReadOnlyList<PreShowSection> PreShowSections(ScheduledShow show,bool eligiblePodcast)=>
        Array.AsReadOnly(Enum.GetValues<PreShowSection>().Where(s=>s switch
        {
            PreShowSection.CountdownShow=>show.HasCountdownShow,
            PreShowSection.PreShowPodcast=>eligiblePodcast,_=>true
        }).ToArray());
    public static IReadOnlyList<PostShowSection> PostShowSections(ScheduledShow show,bool eligiblePodcast,bool eligibleMediaScrum)=>
        Array.AsReadOnly(Enum.GetValues<PostShowSection>().Where(s=>s switch
        {
            PostShowSection.EventPostShow=>show.HasPostShow,
            PostShowSection.PostShowPodcast=>eligiblePodcast,
            PostShowSection.MediaScrum=>eligibleMediaScrum,_=>true
        }).ToArray());

    public static EventPanelSelection SelectPanel(ScheduledShow show,DateOnly date,IEnumerable<int> selected,
        Func<int,int,bool> contracted,Func<int,bool> available)
    {
        var ids=selected.ToArray();
        if(date!=show.ShowDate||!(show.HasCountdownShow||show.HasPostShow)||
            (show.HasCountdownShow?show.Status!=ScheduledShowStatus.Scheduled:show.Status!=ScheduledShowStatus.Completed)||
            ids.Length==0||ids.Distinct().Count()!=ids.Length||ids.Any(id=>id<=0||!contracted(show.CompanyUID,id)||!available(id)))
            throw new InvalidOperationException("Panel must be selected on the event day from eligible contracted workers.");
        return new(show.ScheduleUID,show.CompanyUID,date,Array.AsReadOnly(ids));
    }

    public static EventSupplementaryResult Process(int uid,ScheduledShow show,EventSupplementaryType type,DateOnly date,
        EventPanelSelection panel,IEnumerable<int> guests,IReadOnlyDictionary<int,ProgrammeWorker> workers,
        IReadOnlySet<int> world,IEnumerable<EventSupplementaryProgramme> history,
        IEnumerable<EventSupplementaryParticipant> participantHistory,IEnumerable<VerifiedDiscussionTopic> facts,
        Func<IReadOnlyList<VerifiedDiscussionTopic>,IEnumerable<int>> topics,
        Func<IReadOnlyList<ProgrammeWorker>,ProgrammeReception> receptionEvaluator,
        Func<ProgrammeWorker,ProgrammeReception,decimal> gainEvaluator,
        Func<IReadOnlyList<ProgrammeWorker>,ProgrammeReception,decimal> hypeEvaluator,
        Func<IReadOnlyList<ProgrammeWorker>,ProgrammeReception,(decimal Loyalty,IReadOnlyList<int> Storylines)> postEffects,
        Func<int> allocateParticipantUID)
    {
        var rows=history.ToArray();var historical=participantHistory.ToArray();var g=guests.ToArray();
        if(uid<=0||rows.Any(r=>r.UID==uid||r.ScheduleUID==show.ScheduleUID&&r.Type==type)||
            !Enum.IsDefined(type)||date!=show.ShowDate||panel.Date!=date||panel.ScheduleUID!=show.ScheduleUID||
            panel.CompanyUID!=show.CompanyUID||panel.PanelWorkerUIDs.Count==0||
            (type==EventSupplementaryType.CountdownShow? !show.HasCountdownShow||show.Status!=ScheduledShowStatus.Scheduled:
                !show.HasPostShow||show.Status!=ScheduledShowStatus.Completed))
            throw new InvalidOperationException("Programme unavailable or already completed.");
        if(type==EventSupplementaryType.EventPostShow&&show.HasCountdownShow)
        {
            var countdown=rows.SingleOrDefault(r=>r.ScheduleUID==show.ScheduleUID&&r.Type==EventSupplementaryType.CountdownShow);
            if(countdown is null||!panel.PanelWorkerUIDs.ToHashSet().SetEquals(historical.Where(p=>p.ProgrammeUID==countdown.UID&&
                p.Type==EventSupplementaryParticipantType.PanelMember).Select(p=>p.WorkerUID)))
                throw new InvalidOperationException("Post Show must retain the Countdown Show panel.");
        }
        var ids=panel.PanelWorkerUIDs.Concat(g).ToArray();
        if(ids.Any(id=>id<=0)||ids.Distinct().Count()!=ids.Length)throw new InvalidOperationException("Duplicate participant.");
        var people=ids.Select(id=>workers[id]).ToArray();
        if(people.Where((w,i)=>w.WorkerUID!=ids[i]).Any()||people.Any(w=>!w.Available||!w.ContractRestrictionsAllow||w.AppearancePayment<0m)||
            panel.PanelWorkerUIDs.Any(id=>!workers[id].Contracted))
            throw new InvalidOperationException("Ineligible panel member or guest.");
        var reception=receptionEvaluator(Array.AsReadOnly(people));
        var text=ProgrammeExposureRules.ReceptionText(reception);
        string summary=ProgrammeExposureRules.Discussion(facts,topics);
        var exposure=people.Select(w=>ProgrammeExposureRules.Apply(w,gainEvaluator(w,reception),world)).ToArray();
        decimal hype=type==EventSupplementaryType.CountdownShow?hypeEvaluator(Array.AsReadOnly(people),reception):0m;
        if(hype<0m)throw new InvalidOperationException("Hype cannot be negative.");
        var effects=type==EventSupplementaryType.EventPostShow?postEffects(Array.AsReadOnly(people),reception):
            (Loyalty:0m,Storylines:(IReadOnlyList<int>)Array.Empty<int>());
        if(effects.Loyalty<0m||effects.Storylines.Any(id=>id<=0))throw new InvalidOperationException("Invalid post show benefits.");
        var used=historical.Select(p=>p.UID).ToHashSet();
        var participants=people.Select((w,i)=>
        {
            int id=allocateParticipantUID();
            if(id<=0||!used.Add(id))throw new InvalidOperationException("Invalid participant UID.");
            return new EventSupplementaryParticipant(id,uid,w.WorkerUID,panel.PanelWorkerUIDs.Contains(w.WorkerUID)?
                EventSupplementaryParticipantType.PanelMember:EventSupplementaryParticipantType.Guest,exposure[i].NominalGain,w.AppearancePayment);
        }).ToArray();
        return new(new(uid,show.ScheduleUID,show.CompanyUID,type,date,summary,reception,hype,EventSupplementaryStatus.Completed),
            Array.AsReadOnly(participants),Array.AsReadOnly(exposure),effects.Loyalty,
            Array.AsReadOnly(effects.Storylines.Distinct().ToArray()),text);
    }

    // Main event simulation reads this immutable occurrence-specific modifier. Never store it
    // as a cumulative company stat or apply it after the main event is completed.
    public static decimal EventHype(ScheduledShow show,IEnumerable<EventSupplementaryProgramme> history)=>
        show.Status!=ScheduledShowStatus.Scheduled||!show.HasCountdownShow?0m:
        history.SingleOrDefault(r=>r.ScheduleUID==show.ScheduleUID&&r.CompanyUID==show.CompanyUID&&
            r.ProgrammeDate==show.ShowDate&&r.Type==EventSupplementaryType.CountdownShow)?.HypeModifier??0m;
}
