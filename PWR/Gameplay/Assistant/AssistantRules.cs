namespace PWR.Gameplay.Assistant;

// Category codes are resolved from the existing database; these are not stored ordinal values.
public enum AssistantCategory { Contracts,Finance,Roster,Backstage,Absences,Broadcasting,EventsAndTV,Titles,Promises,Alliances,Creative }
public enum AssistantKind
{
    ContractRenewal,ContractTomorrow,ContractToday,
    FinancialDifficulties,NegativeBalance,MonthlyLoss,BankruptcyWarning,
    InsufficientRoster,ExcessiveRoster,InsufficientDivision,MissingPersonnel,
    MinorMorale,SeriousMorale,UpcomingReturn,ReturningToday,UpcomingAbsence,
    BroadcastRenewal,BroadcastExpiring,BroadcasterWarning,AgreementRequirements,
    SeasonFinalePending,SeasonFinaleCompleted,SeasonFinaleScheduled,NoSeasonFinaleScheduled,
    VacantChampionship,ChampionshipInactivity,OutstandingPromise,ApproachingPromiseDeadline,
    AllianceInvitation,MembershipApplication,CreativeExpiringSoon,CreativeExpiringToday
}
public sealed record AssistantCandidate(AssistantCategory Category,AssistantKind Kind,int LinkUID,
    string NotificationText,bool Important);
public sealed record AssistantNotification(int UID,string NotificationText,int Category,string CategoryName,
    int LinkUID,bool Important,DateOnly NotificationDate);
// Transient identity only: storage remains the seven existing tblAssistantNotification fields.
public readonly record struct AssistantKey(AssistantCategory Category,int LinkUID,string Condition);
public sealed record ActiveAssistantNotification(AssistantKey Key,AssistantNotification Row);
public sealed record AssistantRefresh(IReadOnlyList<ActiveAssistantNotification> Current,IReadOnlyList<int> RemovedUIDs);

public static class AssistantRules
{
    // TODO(PWR-AS-01): Verify MDB category IDs and stable condition identity using existing fields only.
    // TODO(PWR-AS-02): Finalize finance/roster/morale/broadcasting/promise thresholds and importance policies.
    // TODO(PWR-AS-03): Finalize season reset, title inactivity baseline, absence timing and navigation mappings.
    // TODO(PWR-AS-04): Connect AM refresh, immediate condition refresh, existing Assistant tab and Call Up alerts.
    public static bool DefaultAssistantTab=>true;
    public static string DisplayColor(bool important)=>important?"Red":"White";

    public static AssistantCandidate? ContractExpiry(int contractUID,string worker,DateOnly expires,DateOnly date,
        bool important)
    {
        int days=expires.DayNumber-date.DayNumber;
        if(days<0||days>30) return null;
        return new(AssistantCategory.Contracts,days==0?AssistantKind.ContractToday:days==1?AssistantKind.ContractTomorrow:AssistantKind.ContractRenewal,
            contractUID,days==0?$"{worker}'s contract expires today.":days==1?$"{worker}'s contract expires tomorrow.":$"{worker}'s contract expires in {days} days.",important);
    }

    public static AssistantCandidate? CreativeExpiry(int ideaUID,string idea,DateOnly expires,DateOnly date,
        bool usedOrDeleted,bool important)
    {
        int days=expires.DayNumber-date.DayNumber;
        if(usedOrDeleted||days<0||days>30) return null;
        return new(AssistantCategory.Creative,days==0?AssistantKind.CreativeExpiringToday:AssistantKind.CreativeExpiringSoon,
            ideaUID,days==0?$"The Creative Idea '{idea}' expires today.":$"The Creative Idea '{idea}' expires soon, on {expires:dd MMMM}.",important);
    }

    public static AssistantCandidate? Absence(int uid,string worker,DateOnly relevantDate,DateOnly date,
        bool scheduled,string reason,bool important)
    {
        int days=relevantDate.DayNumber-date.DayNumber;
        if(days<0||days>7) return null;
        var kind=scheduled?AssistantKind.UpcomingAbsence:days==0?AssistantKind.ReturningToday:AssistantKind.UpcomingReturn;
        string timing=days==0?"today":days==1?"in one day":$"in {days} days";
        return new(AssistantCategory.Absences,kind,uid,scheduled?$"{worker} is scheduled to begin an absence {timing}.":
            days==0?$"{worker} is expected to return today.":$"{worker} is expected to return from {reason} {timing}.",important);
    }

    public static IReadOnlyList<AssistantCandidate> Titles(int titleUID,string name,bool active,bool vacant,
        DateOnly? lastDefenceOrApprovedBaseline,DateOnly date,bool important)
    {
        if(!active) return Array.Empty<AssistantCandidate>();
        var result=new List<AssistantCandidate>();
        if(vacant) result.Add(new(AssistantCategory.Titles,AssistantKind.VacantChampionship,titleUID,$"The {name} is currently vacant.",important));
        if(lastDefenceOrApprovedBaseline.HasValue)
        {
            int days=date.DayNumber-lastDefenceOrApprovedBaseline.Value.DayNumber;
            if(days>30) result.Add(new(AssistantCategory.Titles,AssistantKind.ChampionshipInactivity,titleUID,
                $"The {name} has not been defended in {days} days.",important));
        }
        return result.AsReadOnly();
    }

    public static IReadOnlyList<AssistantCandidate> SeasonFinale(int companyUID,bool completed,int? eventUID,
        string? eventName,DateOnly? scheduledDate)
    {
        return Array.AsReadOnly(new[]{
            new AssistantCandidate(AssistantCategory.EventsAndTV,completed?AssistantKind.SeasonFinaleCompleted:AssistantKind.SeasonFinalePending,companyUID,
                completed?"You have held your season finale event.":"You have not yet had a season finale event.",false),
            eventUID.HasValue&&scheduledDate.HasValue
                ?new AssistantCandidate(AssistantCategory.EventsAndTV,AssistantKind.SeasonFinaleScheduled,eventUID.Value,
                    $"{eventName} is a season finale and is next scheduled for {scheduledDate.Value:dddd dd MMMM yyyy}.",false)
                :new AssistantCandidate(AssistantCategory.EventsAndTV,AssistantKind.NoSeasonFinaleScheduled,companyUID,
                    "You do not currently have a season finale event scheduled.",false)
        });
    }

    public static AssistantCandidate? Morale(int workerUID,string worker,bool minor,bool serious)=>
        serious?new(AssistantCategory.Backstage,AssistantKind.SeriousMorale,workerUID,$"{worker} has some serious morale issues.",true):
        minor?new(AssistantCategory.Backstage,AssistantKind.MinorMorale,workerUID,$"{worker} has some minor morale issues.",false):null;

    // For deferred categories, real condition and actual text come from their own gameplay system.
    // Never generate a placeholder or make up an underlying threshold.
    public static AssistantCandidate? FromCondition(AssistantCategory category,AssistantKind kind,int linkUID,
        bool conditionActive,string actualText,bool important)
    {
        if(!conditionActive) return null;
        if(!Enum.IsDefined(category)||!Enum.IsDefined(kind)||string.IsNullOrWhiteSpace(actualText)||
            CategoryFor(kind)!=category) throw new ArgumentException("Invalid notification condition.");
        return new(category,kind,linkUID,actualText,kind==AssistantKind.SeriousMorale||important);
    }

    public static AssistantCategory CategoryFor(AssistantKind kind)=>kind switch
    {
        AssistantKind.ContractRenewal or AssistantKind.ContractTomorrow or AssistantKind.ContractToday=>AssistantCategory.Contracts,
        AssistantKind.FinancialDifficulties or AssistantKind.NegativeBalance or AssistantKind.MonthlyLoss or AssistantKind.BankruptcyWarning=>AssistantCategory.Finance,
        AssistantKind.InsufficientRoster or AssistantKind.ExcessiveRoster or AssistantKind.InsufficientDivision or AssistantKind.MissingPersonnel=>AssistantCategory.Roster,
        AssistantKind.MinorMorale or AssistantKind.SeriousMorale=>AssistantCategory.Backstage,
        AssistantKind.UpcomingReturn or AssistantKind.ReturningToday or AssistantKind.UpcomingAbsence=>AssistantCategory.Absences,
        AssistantKind.BroadcastRenewal or AssistantKind.BroadcastExpiring or AssistantKind.BroadcasterWarning or AssistantKind.AgreementRequirements=>AssistantCategory.Broadcasting,
        AssistantKind.SeasonFinalePending or AssistantKind.SeasonFinaleCompleted or AssistantKind.SeasonFinaleScheduled or AssistantKind.NoSeasonFinaleScheduled=>AssistantCategory.EventsAndTV,
        AssistantKind.VacantChampionship or AssistantKind.ChampionshipInactivity=>AssistantCategory.Titles,
        AssistantKind.OutstandingPromise or AssistantKind.ApproachingPromiseDeadline=>AssistantCategory.Promises,
        AssistantKind.AllianceInvitation or AssistantKind.MembershipApplication=>AssistantCategory.Alliances,
        AssistantKind.CreativeExpiringSoon or AssistantKind.CreativeExpiringToday=>AssistantCategory.Creative,
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static AssistantKey Key(AssistantCandidate c)=>new(c.Category,c.LinkUID,c.Kind switch
    {
        AssistantKind.ContractRenewal or AssistantKind.ContractTomorrow or AssistantKind.ContractToday=>"ContractExpiry",
        AssistantKind.CreativeExpiringSoon or AssistantKind.CreativeExpiringToday=>"CreativeExpiry",
        AssistantKind.MinorMorale or AssistantKind.SeriousMorale=>"Morale",
        AssistantKind.UpcomingReturn or AssistantKind.ReturningToday=>"AbsenceReturn",
        AssistantKind.SeasonFinalePending or AssistantKind.SeasonFinaleCompleted=>"SeasonStatus",
        _=>c.Kind.ToString()
    });

    private static int Priority(AssistantKind kind)=>kind switch
    {
        AssistantKind.ContractToday or AssistantKind.CreativeExpiringToday or AssistantKind.ReturningToday or AssistantKind.SeriousMorale=>3,
        AssistantKind.ContractTomorrow=>2,_=>1
    };

    // Supply all current conditions from actual records on refresh; omitted conditions are removed.
    // Existing UIDs/date of generation are retained for a changing message in the same condition family.
    // Caller supplies verified category mapping and stable UID allocator. Persist full diff atomically.
    public static AssistantRefresh Refresh(IEnumerable<ActiveAssistantNotification> existing,
        IEnumerable<AssistantCandidate> candidates,DateOnly date,Func<AssistantCategory,(int Code,string Name)> categoryMapping,
        Func<int> allocateUID)
    {
        var old=existing.ToDictionary(n=>n.Key);
        var current=new List<ActiveAssistantNotification>();
        var used=old.Values.Select(n=>n.Row.UID).ToHashSet();
        foreach(var group in candidates.GroupBy(Key))
        {
            var candidate=group.OrderByDescending(c=>Priority(c.Kind)).First();
            if(CategoryFor(candidate.Kind)!=candidate.Category||string.IsNullOrWhiteSpace(candidate.NotificationText))
                throw new ArgumentException("Invalid notification candidate.");
            var category=categoryMapping(candidate.Category);
            bool found=old.TryGetValue(group.Key,out var prior);
            int uid=found?prior!.Row.UID:allocateUID();
            if(!found&&(uid<=0||!used.Add(uid))) throw new InvalidOperationException("Duplicate or invalid notification UID.");
            current.Add(new(group.Key,new(uid,candidate.NotificationText,category.Code,category.Name,candidate.LinkUID,
                candidate.Kind==AssistantKind.SeriousMorale||candidate.Important,found?prior!.Row.NotificationDate:date)));
        }
        var retained=current.Select(n=>n.Key).ToHashSet();
        return new(current.AsReadOnly(),Array.AsReadOnly(old.Values.Where(n=>!retained.Contains(n.Key)).Select(n=>n.Row.UID).ToArray()));
    }
}
