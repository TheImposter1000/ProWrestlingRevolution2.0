using System.Globalization;
using PWR.Booking;
using PWR.Gameplay.CompanyPopularity;

namespace PWR.Gameplay.Events;

// Metadata for the existing ScheduledShow, not a second schedule or booking record.
// The durable classification/name snapshot and history linkage require schema verification.
public sealed record EventNight(ScheduledShow Show,int EventUID,int? TVShowUID,int EventEditionUID,int Number,string ShowName,
    string Logo,int? Brand,int Length,EventClassification Intent,bool SeasonFinale,decimal ImportanceAtBooking,int? PreferredVenue);
public sealed record EventEdition(int EditionUID,int EventUID,int CompanyUID,IReadOnlyList<EventNight> Nights,
    EventNamePostfix Postfix,int? EditionNumber);
public sealed record EventNightResult(int ScheduleUID,int FinalRating,int HostPopularity);
public sealed record EventEditionReceipt(int EditionUID,int EventUID,int CompanyUID,int CalendarYear,decimal ImportanceChange,bool Occurred);
public sealed record EventEditionCompletion(EventDefinition Event,EventEditionReceipt? Receipt,bool Applied);
public sealed record EventEditionBenchmark(int Year,int Rating,int HostPopularity);

public static class EventEditionRules
{
    // TODO(PWR-EV-05): preserve actual recurrence/date arithmetic, month-end/year boundaries and future postfix allocation.
    // TODO(PWR-EV-06): world holiday reference and tie policies, announcement/rescheduling and reservation consequences.
    // TODO(PWR-EV-07): actual single-sheet TV replacement, date mismatch/taping/multi-night TV treatment and shared completion.
    // TODO(PWR-EV-08): durable edition linkage, once-only completion, partial/multi-region/cross-year benchmark.
    public static string Roman(int number)
    {
        if(number<=0)throw new ArgumentOutOfRangeException(nameof(number));
        var pairs=new (int Value,string Symbol)[]{(1000,"M"),(900,"CM"),(500,"D"),(400,"CD"),(100,"C"),
            (90,"XC"),(50,"L"),(40,"XL"),(10,"X"),(9,"IX"),(5,"V"),(4,"IV"),(1,"I")};
        var result=new System.Text.StringBuilder();
        foreach(var (value,symbol) in pairs)while(number>=value){result.Append(symbol);number-=value;}
        return result.ToString();
    }
    public static string EditionName(EventDefinition e,DateOnly date,int? allocatedNumber=null)
    {
        EventDefinitionRules.Preserve(e);
        int Number()=>allocatedNumber is >0?allocatedNumber.Value:throw new ArgumentException("Use an allocated edition number.");
        return e.NamePostfix switch
        {
            EventNamePostfix.None=>e.Name,EventNamePostfix.WholeYear=>$"{e.Name} {date.Year}",
            EventNamePostfix.ShortYear=>$"{e.Name} '{(date.Year%100).ToString("D2",CultureInfo.InvariantCulture)}",
            EventNamePostfix.Numbered=>$"{e.Name} {Number()}",EventNamePostfix.RomanNumerals=>$"{e.Name} {Roman(Number())}",
            _=>throw new ArgumentOutOfRangeException(nameof(e))
        };
    }
    // Use an unshifted configured date; caller retains existing recurrence settings. Never feed
    // a moved occurrence back into recurrence. Month-end conventions remain explicit.
    public static DateOnly? NextNominalDate(EventDefinition e,DateOnly previousNominal,
        Func<EventDefinition,DateOnly,int,DateOnly>? approvedCalendarEdge=null)
    {
        EventDefinitionRules.Preserve(e);
        if(e.Schedule==EventSchedule.OneTime)return null;
        if(e.Schedule==EventSchedule.Weekly)return previousNominal.AddDays(7);
        if(e.Schedule==EventSchedule.Biweekly)return previousNominal.AddDays(14);
        int months=e.Schedule switch {EventSchedule.Annual=>12,EventSchedule.Monthly=>1,EventSchedule.Bimonthly=>2,
            EventSchedule.Quarterly=>3,EventSchedule.Semiannual=>6,_=>throw new ArgumentOutOfRangeException(nameof(e))};
        var next=previousNominal.AddMonths(months);
        if(next.Day!=previousNominal.Day||previousNominal.Day==DateTime.DaysInMonth(previousNominal.Year,previousNominal.Month)||
            e.Schedule==EventSchedule.Annual&&previousNominal.Month!=e.BaseMonth)
        {
            if(approvedCalendarEdge is null)throw new InvalidOperationException("Calendar recurrence edge requires approved convention.");
            next=approvedCalendarEdge(e,previousNominal,months);
        }
        if(next<=previousNominal)throw new InvalidOperationException("Recurrence must advance.");
        return next;
    }
    public static DateOnly PositionedDate(EventDefinition e,DateOnly nominal)=>nominal.AddDays(EventDefinitionRules.Preserve(e).PositioningShift);
    // Caller supplies actual calendar/availability candidates, not invented holiday data.
    public static DateOnly AvoidHoliday(EventDefinition e,DateOnly first,int nights,bool announced,
        Func<EventHolidayCalendar,DateOnly,bool> isHoliday,IEnumerable<DateOnly> candidateStarts,
        Func<IReadOnlyList<DateOnly>,DateOnly>? chooseTie=null)
    {
        EventDefinitionRules.Preserve(e);
        if(nights is <1 or >3)throw new ArgumentOutOfRangeException(nameof(nights));
        bool Suitable(DateOnly start)=>Enumerable.Range(0,nights).All(i=>!isHoliday(e.AvoidHolidays,start.AddDays(i)));
        if(e.AvoidHolidays==EventHolidayCalendar.None||Suitable(first))return first;
        if(announced)throw new InvalidOperationException("Use existing announced show rescheduling workflow.");
        var candidates=candidateStarts.Distinct().Where(Suitable).ToArray();
        if(candidates.Length==0)throw new InvalidOperationException("No supplied suitable date.");
        int distance=candidates.Min(d=>Math.Abs(d.DayNumber-first.DayNumber));
        var ties=candidates.Where(d=>Math.Abs(d.DayNumber-first.DayNumber)==distance).ToArray();
        if(ties.Length==1)return ties[0];
        if(chooseTie is null)throw new InvalidOperationException("Holiday nearest-date tie requires approved policy.");
        var chosen=chooseTie(Array.AsReadOnly(ties));
        return ties.Contains(chosen)?chosen:throw new InvalidOperationException("Choose one of the nearest dates.");
    }
    public static EventEdition Create(EventDefinition e,DateOnly first,EventLocation location,IReadOnlyList<int> allocatedScheduleUIDs,
        int? allocatedEditionNumber=null)
    {
        EventDefinitionRules.Preserve(e);
        if(e.Status!=EventStatus.Active||e.AssociatedTVShow.HasValue||location.Region<=0||
            allocatedScheduleUIDs.Count!=EventDefinitionRules.Nights(e)||allocatedScheduleUIDs.Any(id=>id<=0)||
            allocatedScheduleUIDs.Distinct().Count()!=allocatedScheduleUIDs.Count)
            throw new InvalidOperationException("Use active event and unique actual schedule allocations; associated TV uses replacement.");
        string name=EditionName(e,first,allocatedEditionNumber);
        var nights=allocatedScheduleUIDs.Select((uid,i)=>new EventNight(
            AdvanceBookingRules.CreateOccurrence(uid,e.Company,e.UID,first.AddDays(i),location.Region),e.UID,null,
            allocatedScheduleUIDs[0],i+1,allocatedScheduleUIDs.Count==1?name:$"{name} Night {i+1}",e.Logo,e.Brand,e.Length,
            e.Intent,e.SeasonFinale,e.Importance,location.PreferredVenue)).ToArray();
        return Preserve(new(allocatedScheduleUIDs[0],e.UID,e.Company,Array.AsReadOnly(nights),e.NamePostfix,allocatedEditionNumber));
    }
    // No new schedule UID, no copied booking sheet, no replacement of existing ticket state.
    // The actual TV calendar must identify the eligible episode, including its original UID.
    public static EventEdition ReplaceTVEpisode(EventDefinition e,ScheduledShow episode,int actualTVShowUID,DateOnly selectedDate,
        bool alreadyHasEvent,EventLocation location,int? allocatedEditionNumber=null)
    {
        EventDefinitionRules.Preserve(e);
        if(e.Status!=EventStatus.Active||e.EventType!=EventType.TelevisionSpecial||e.AssociatedTVShow!=actualTVShowUID||
            actualTVShowUID<=0||episode.ProgrammeUID!=actualTVShowUID||episode.CompanyUID!=e.Company||
            episode.Status!=ScheduledShowStatus.Scheduled||episode.ShowDate!=selectedDate||alreadyHasEvent||
            EventDefinitionRules.Nights(e)!=1||episode.Region!=location.Region)
            throw new InvalidOperationException("Reconcile actual associated episode/date/location before replacing it; never create a duplicate.");
        var night=new EventNight(episode,e.UID,actualTVShowUID,episode.ScheduleUID,1,EditionName(e,selectedDate,allocatedEditionNumber),
            e.Logo,e.Brand,e.Length,e.Intent,e.SeasonFinale,e.Importance,location.PreferredVenue);
        return Preserve(new(episode.ScheduleUID,e.UID,e.Company,Array.AsReadOnly(new[]{night}),e.NamePostfix,allocatedEditionNumber));
    }
    public static EventEdition Preserve(EventEdition edition)
    {
        var nights=edition.Nights.OrderBy(n=>n.Number).ToArray();
        if(edition.EditionUID<=0||edition.EventUID<=0||edition.CompanyUID<=0||nights.Length is <1 or >3||
            nights[0].Show.ScheduleUID!=edition.EditionUID||nights.Select(n=>n.Show.ScheduleUID).Distinct().Count()!=nights.Length||
            !nights.Select(n=>n.Number).SequenceEqual(Enumerable.Range(1,nights.Length))||
            nights.Any(n=>n.Show.ScheduleUID<=0||n.Show.CompanyUID!=edition.CompanyUID||n.EventUID!=edition.EventUID||
                n.EventEditionUID!=edition.EditionUID||n.Intent!=nights[0].Intent||n.SeasonFinale!=nights[0].SeasonFinale||
                n.Show.Region<=0||n.ShowName.Length==0||!Enum.IsDefined(n.Intent)||!Enum.IsDefined(n.Show.Status)||
                n.SeasonFinale&&n.Intent!=EventClassification.Flagship||n.Length is <60 or >480||n.Length%30!=0||
                n.ImportanceAtBooking is <0m or >100m||n.TVShowUID is <=0)||
            nights.Any(n=>n.TVShowUID.HasValue)&&nights.Length!=1||
            !Enum.IsDefined(edition.Postfix)||
            (edition.Postfix is EventNamePostfix.Numbered or EventNamePostfix.RomanNumerals)&&edition.EditionNumber is not >0)
            throw new ArgumentException("Invalid edition grouping or snapshot.");
        return edition with {Nights=Array.AsReadOnly(nights)};
    }
    public static EventAnnualEdition AnnualProjection(EventEdition edition,int applicableYear)
    {
        edition=Preserve(edition);
        if(applicableYear is <1 or >9999||!edition.Nights.Any(n=>n.Show.ShowDate.Year==applicableYear))
            throw new ArgumentException("Supply verified edition year.");
        var first=edition.Nights[0];
        return new(edition.EditionUID,edition.EventUID,edition.CompanyUID,applicableYear,first.Intent,first.SeasonFinale,
            edition.Nights.Any(n=>n.Show.Announced),edition.Nights.Any(n=>n.Show.Status==ScheduledShowStatus.Completed),
            edition.Nights.All(n=>n.Show.Status==ScheduledShowStatus.Cancelled));
    }
    public static EventEdition Reclassify(EventEdition edition,EventClassification intent,bool finale)
    {
        edition=Preserve(edition);
        if(edition.Nights.Any(n=>n.Show.Announced||n.Show.Status!=ScheduledShowStatus.Scheduled))
            throw new InvalidOperationException("Announced or completed edition classification is locked.");
        return Preserve(edition with {Nights=Array.AsReadOnly(edition.Nights.Select(n=>n with {Intent=intent,SeasonFinale=finale}).ToArray())});
    }
    // Existing Advance Booking workflow must authorize any announced/ticketed/reserved move.
    public static EventEdition RescheduleNight(EventEdition edition,int scheduleUID,DateOnly date,bool approvedBookingWorkflow)
    {
        edition=Preserve(edition);var night=edition.Nights.Single(n=>n.Show.ScheduleUID==scheduleUID);
        if(night.Show.Status!=ScheduledShowStatus.Scheduled||!approvedBookingWorkflow)
            throw new InvalidOperationException("Use authorized occurrence rescheduling; preserve booking identity.");
        return Preserve(edition with {Nights=Array.AsReadOnly(edition.Nights.Select(n=>n.Show.ScheduleUID==scheduleUID?
            n with {Show=n.Show with {ShowDate=date}}:n).ToArray())});
    }
    public static EventEdition Cancel(EventEdition edition,bool approvedBookingWorkflow)
    {
        edition=Preserve(edition);
        if(!approvedBookingWorkflow)throw new InvalidOperationException("Use existing Advance Booking cancellation workflow.");
        return Preserve(edition with {Nights=Array.AsReadOnly(edition.Nights.Select(n=>n.Show.Status==ScheduledShowStatus.Scheduled?
            n with {Show=n.Show with {Status=ScheduledShowStatus.Cancelled}}:n).ToArray())});
    }
    // Once only after all nights are terminal. Use already completed actual ratings, not projections.
    // Partial/cross-year/changed host benchmark and fractional average rounding require approved policy.
    public static EventEditionCompletion Complete(EventDefinition e,EventEdition edition,IReadOnlyList<EventNightResult> results,
        IReadOnlyDictionary<int,EventEditionReceipt> processed,Func<decimal,int>? approvedAverageRounding=null,
        Func<EventEdition,IReadOnlyList<EventNightResult>,EventEditionBenchmark>? approvedComplexBenchmark=null)
    {
        EventDefinitionRules.Preserve(e);edition=Preserve(edition);
        if(e.UID!=edition.EventUID||e.Company!=edition.CompanyUID)throw new ArgumentException("Edition owner mismatch.");
        if(processed.TryGetValue(edition.EditionUID,out var prior))
        {
            if(prior.EditionUID!=edition.EditionUID||prior.EventUID!=e.UID||prior.CompanyUID!=e.Company)
                throw new InvalidOperationException("Conflicting edition receipt.");
            return new(e,prior,false);
        }
        if(edition.Nights.Any(n=>n.Show.Status==ScheduledShowStatus.Scheduled))return new(e,null,false);
        var completed=edition.Nights.Where(n=>n.Show.Status==ScheduledShowStatus.Completed).ToArray();
        if(completed.Length==0)return new(e,null,false); // cancellation consumes no edition or progression
        if(results.Count!=completed.Length||!results.Select(r=>r.ScheduleUID).ToHashSet().SetEquals(completed.Select(n=>n.Show.ScheduleUID))||
            results.Any(r=>r.FinalRating is <0 or >100||r.HostPopularity is <0 or >100))
            throw new ArgumentException("Use completed night results and pre-adjustment host Popularity.");
        bool complex=completed.Length!=edition.Nights.Count||completed.Select(n=>n.Show.ShowDate.Year).Distinct().Count()!=1||
            completed.Select(n=>n.Show.Region).Distinct().Count()!=1||results.Select(r=>r.HostPopularity).Distinct().Count()!=1;
        EventEditionBenchmark benchmark;
        if(complex)
        {
            if(approvedComplexBenchmark is null)throw new InvalidOperationException("Complex edition benchmark remains unresolved.");
            benchmark=approvedComplexBenchmark(edition,results);
        }
        else
        {
            decimal average=results.Average(r=>(decimal)r.FinalRating);
            int rating=average==decimal.Truncate(average)?(int)average:approvedAverageRounding is not null?
                approvedAverageRounding(average):throw new InvalidOperationException("Approve fractional average rating convention.");
            benchmark=new(completed[0].Show.ShowDate.Year,rating,results[0].HostPopularity);
        }
        var change=EventImportanceRules.Apply(e,benchmark.Year,benchmark.Rating,benchmark.HostPopularity);
        var updated=change.Event;
        if(edition.Postfix is EventNamePostfix.Numbered or EventNamePostfix.RomanNumerals)
        {
            if(e.NamePostfix!=edition.Postfix||e.NextPostfixNumber!=edition.EditionNumber)
                throw new InvalidOperationException("Reconcile future edition number allocation before completion.");
            updated=updated with {NextPostfixNumber=checked(e.NextPostfixNumber!.Value+1)};
        }
        if(e.Schedule==EventSchedule.OneTime)updated=updated with {Status=EventStatus.Dormant};
        return new(updated,new(edition.EditionUID,e.UID,e.Company,benchmark.Year,change.Actual,true),true);
    }
}
