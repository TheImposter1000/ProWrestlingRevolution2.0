using PWR.Gameplay.CompanyPopularity;
using PWR.Gameplay.CompanySizes;

namespace PWR.Gameplay.Events;

// Native tblEvent lookup codes, not independent storage fields.
public enum EventType : byte { StandaloneEvent=1,TelevisionSpecial=2,JointPromotion=3 }
public enum EventStatus : byte { Active=1,Dormant=2 }
public enum EventSchedule : byte { Annual=1,Monthly=2,Weekly=3,OneTime=4,Biweekly=5,Bimonthly=6,Quarterly=7,Semiannual=8 }
public enum EventHolidayCalendar : byte { None=0,American=1,Canadian=2,Mexican=3,British=4,European=5,Japanese=6,Australian=7,All=8 }
public enum EventNamePostfix : byte { None=0,WholeYear=1,ShortYear=2,Numbered=3,RomanNumerals=4 }
public enum EventAIInstruction : byte
{
    None=0,DefendAllValidTitles=1,MensDivisionOnly=2,WomensDivisionOnly=3,All1v1=4,All2v2=5,All3v3=6,
    All4v4=7,All5v5=8,AllThreeWaySingles=9,AllFourWaySingles=10,MainEventBattleRoyal=11,MainEvent1v1=12,
    MainEvent2v2=13,MainEvent3v3=14,MainEvent4v4=15,MainEvent5v5=16,MainEventThreeWaySingles=17,
    MainEventFourWaySingles=18,JuniorDivisionOnly=19,HeavyweightDivisionOnly=20,MainEventChampionshipMatch=21,
    MainEventTournamentFinal=22,AllChampionshipMatches=23
}
public sealed record EventDefinition(int UID,string Name,int Company,string Logo="",int? Brand=null,int? FixVenue=null,
    int? FixAreaRegion=null,EventHolidayCalendar AvoidHolidays=EventHolidayCalendar.None,
    EventType EventType=EventType.StandaloneEvent,int? AssociatedTVShow=null,EventStatus Status=EventStatus.Active,
    EventSchedule Schedule=EventSchedule.Annual,int PositioningShift=0,int BaseMonth=1,DateOnly? NextScheduled=null,
    DateOnly? MultiDayEvent=null,DateOnly? Revives=null,DateOnly? GoesDormant=null,int Length=120,
    EventClassification Intent=EventClassification.Regular,decimal Importance=0m,bool SeasonFinale=false,
    bool StartOfTour=false,bool EndOfTour=false,EventNamePostfix NamePostfix=EventNamePostfix.None,
    int? NextPostfixNumber=null,EventAIInstruction AIInstructions=EventAIInstruction.None,
    int? ImportanceGrowthYear=null,decimal ImportanceGrowthThisYear=0m);
public sealed record EventReferences(IReadOnlySet<int> Companies,IReadOnlyDictionary<int,int> TVShowCompanies,
    IReadOnlyDictionary<int,int> BrandCompanies,IReadOnlyDictionary<int,int> VenueRegions,IReadOnlySet<int> Regions);
public sealed record EventLocation(int Region,int? PreferredVenue);
public sealed record EventAllowance(int? Special,int? Major,int? Flagship);
public sealed record EventAnnualEdition(int EditionUID,int EventUID,int CompanyUID,int CalendarYear,EventClassification Intent,
    bool SeasonFinale,bool Announced,bool Occurred,bool EntirelyCancelled);
public sealed record EventAllowanceReview(int Special,int Major,int Flagship,int Finales,IReadOnlyList<string> Issues);

public static class EventDefinitionRules
{
    // TODO(PWR-EV-01): actual editor/authorized references, storage types and initial definitions.
    // TODO(PWR-EV-02): calendar-year classification reservation, announced lock and official size reconciliation.
    // TODO(PWR-EV-03): actual AI scheduling/booking and fulfillment of native instructions.
    public static EventDefinition Preserve(EventDefinition e)
    {
        if(e.UID<=0||e.Company<=0||string.IsNullOrWhiteSpace(e.Name)||
            e.Brand is <=0||e.FixVenue is <=0||e.FixAreaRegion is <=0||e.AssociatedTVShow is <=0||
            !Enum.IsDefined(e.EventType)||!Enum.IsDefined(e.Status)||!Enum.IsDefined(e.Schedule)||
            !Enum.IsDefined(e.AvoidHolidays)||!Enum.IsDefined(e.Intent)||!Enum.IsDefined(e.NamePostfix)||!Enum.IsDefined(e.AIInstructions)||
            e.PositioningShift is <-31 or >31||e.BaseMonth is <1 or >12||e.Length is <60 or >480||e.Length%30!=0||
            e.SeasonFinale&&e.Intent!=EventClassification.Flagship||
            e.EventType!=EventType.TelevisionSpecial&&e.AssociatedTVShow.HasValue||
            (e.NamePostfix is EventNamePostfix.Numbered or EventNamePostfix.RomanNumerals)&&e.NextPostfixNumber is not >0||
            e.Importance is <0m or >100m||e.ImportanceGrowthThisYear is <0m or >4m||
            e.ImportanceGrowthYear is <1 or >9999||!e.ImportanceGrowthYear.HasValue&&e.ImportanceGrowthThisYear!=0m)
            throw new ArgumentException("Invalid Event definition or approved lookup value.");
        if(e.MultiDayEvent.HasValue&&(!e.NextScheduled.HasValue||
            e.MultiDayEvent.Value.DayNumber-e.NextScheduled.Value.DayNumber is <1 or >2))
            throw new ArgumentException("Multi-day edition requires two or three nights.");
        return e;
    }
    public static EventDefinition Create(int uid,string name,int company,DateOnly? firstDate=null)=>
        Preserve(new(uid,name,company,NextScheduled:firstDate));
    public static EventDefinition ChangeType(EventDefinition e,EventType type,int? associatedTVShow)=>
        Preserve(e with {EventType=type,AssociatedTVShow=type==EventType.TelevisionSpecial?associatedTVShow:null});
    public static EventDefinition ValidateReferences(EventDefinition e,EventReferences refs)
    {
        Preserve(e);
        if(!refs.Companies.Contains(e.Company)||
            e.AssociatedTVShow is int tv&&(!refs.TVShowCompanies.TryGetValue(tv,out var tvCompany)||tvCompany!=e.Company)||
            e.Brand is int brand&&(!refs.BrandCompanies.TryGetValue(brand,out var brandCompany)||brandCompany!=e.Company)||
            e.FixAreaRegion is int region&&!refs.Regions.Contains(region)||
            e.FixVenue is int venue&&(!refs.VenueRegions.TryGetValue(venue,out var venueRegion)||!refs.Regions.Contains(venueRegion)||
                e.FixAreaRegion.HasValue&&e.FixAreaRegion!=venueRegion))
            throw new ArgumentException("Use existing company-owned references and consistent geographical location.");
        return e;
    }
    public static EventLocation Location(EventDefinition e,int homeRegion,EventReferences refs)
    {
        ValidateReferences(e,refs);
        if(!refs.Regions.Contains(homeRegion))throw new ArgumentException("Invalid home region.");
        return new(e.FixVenue is int venue?refs.VenueRegions[venue]:e.FixAreaRegion??homeRegion,e.FixVenue);
    }
    public static int Nights(EventDefinition e)
    {
        Preserve(e);return e.MultiDayEvent.HasValue?e.MultiDayEvent.Value.DayNumber-e.NextScheduled!.Value.DayNumber+1:1;
    }
    public static EventDefinition SetDates(EventDefinition e,DateOnly first,int nights)=>
        nights is >=1 and <=3?Preserve(e with {NextScheduled=first,MultiDayEvent=nights==1?null:first.AddDays(nights-1)}):
        throw new ArgumentOutOfRangeException(nameof(nights));
    public static EventDefinition ChangeStatus(EventDefinition e,EventStatus status)=>Preserve(e with {Status=status});
    public static EventDefinition ApplyStatusDates(EventDefinition e,DateOnly date)
    {
        Preserve(e);
        bool revive=e.Revives is DateOnly r&&r<=date,dormant=e.GoesDormant is DateOnly d&&d<=date;
        if(revive&&dormant&&e.Revives==e.GoesDormant)
            throw new InvalidOperationException("Reconcile simultaneous revival and dormancy.");
        if(revive&&(!dormant||e.Revives>e.GoesDormant))
            return e with {Status=EventStatus.Active,Revives=null,GoesDormant=dormant?null:e.GoesDormant};
        if(dormant)return e with {Status=EventStatus.Dormant,GoesDormant=null,Revives=revive?null:e.Revives};
        return e;
    }
    public static EventAllowance Allowances(CompanySizeState size)=>CompanySizeRules.Code(size.CurrentSize) switch
    {1=>new(2,0,0),2=>new(3,1,0),3=>new(4,2,1),4=>new(6,4,2),5=>new(8,6,3),6=>new(12,8,4),7=>new(24,12,4),
        _=>throw new ArgumentOutOfRangeException(nameof(size))};
    // One row per edition, not one per night. An existing announced or completed slot is protected
    // on decline. Review returns conflicts rather than automatically editing player events.
    public static EventAllowanceReview ReviewYear(CompanySizeState size,int year,IEnumerable<EventAnnualEdition> editions)
    {
        var all=editions.Where(e=>e.CompanyUID==size.CompanyUID&&e.CalendarYear==year).ToArray();
        if(year is <1 or >9999||all.Any(e=>e.EditionUID<=0||e.EventUID<=0||!Enum.IsDefined(e.Intent)||
            e.Occurred&&e.EntirelyCancelled)||all.Select(e=>e.EditionUID).Distinct().Count()!=all.Length)
            throw new ArgumentException("Supply unique annual edition identities.");
        var rows=all.Where(e=>!e.EntirelyCancelled).ToArray();
        var limits=Allowances(size);var issues=new List<string>();
        int Count(EventClassification intent)=>rows.Count(e=>e.Intent==intent);
        void Check(EventClassification intent,int limit)
        {
            int protectedCount=rows.Count(e=>e.Intent==intent&&(e.Announced||e.Occurred));
            int editable=rows.Count(e=>e.Intent==intent&&!e.Announced&&!e.Occurred);
            if(editable>Math.Max(0,limit-protectedCount))issues.Add($"Unannounced {intent} editions exceed available slots.");
        }
        Check(EventClassification.Special,limits.Special!.Value);Check(EventClassification.Major,limits.Major!.Value);
        Check(EventClassification.Flagship,limits.Flagship!.Value);
        int finales=rows.Count(e=>e.SeasonFinale&&e.Intent==EventClassification.Flagship);
        if(rows.Any(e=>e.SeasonFinale&&e.Intent!=EventClassification.Flagship)||Count(EventClassification.Flagship)>0&&finales!=1)
            issues.Add("Exactly one Flagship edition must be the Season Finale when Flagships are scheduled.");
        return new(Count(EventClassification.Special),Count(EventClassification.Major),Count(EventClassification.Flagship),finales,issues.AsReadOnly());
    }
    public static IReadOnlyList<EventDefinition> AIPriorityCandidates(IEnumerable<EventDefinition> definitions,int companyUID)=>
        Array.AsReadOnly(definitions.Where(e=>e.Company==companyUID&&e.Status==EventStatus.Active)
            .OrderByDescending(e=>e.Importance).ToArray());
}
