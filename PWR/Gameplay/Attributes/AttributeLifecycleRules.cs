namespace PWR.Gameplay.Attributes;

public sealed record TemporaryAttributeTerms(int MinimumMonths,int MaximumMonths,bool Renewable,bool OncePerCareer);
public sealed record AttributeLifetime(int AssignmentUID,int WorkerUID,int AttributeUID,DateOnly Acquired,DateOnly Expires,int? EmployerUID=null);
public sealed record AttributeLifecycleState(IReadOnlyList<AttributeAssignment> Assignments,IReadOnlyList<AttributeLifetime> Lifetimes,IReadOnlySet<(int WorkerUID,int AttributeUID)> CareerAchievements);
public sealed record AttributeMatchAchievement(int MatchUID,int WorkerUID,DateOnly Date,decimal MatchRating,decimal IndividualPerformance);
public static class AttributeLifecycleRules
{
    // TODO(PWR-AT-03): Persist original duration, renewals, employer/gimmick links and career history; exact renewal distribution pending.
    // TODO(PWR-AT-04): Authoritative acquisition eligibility, event/monthly/annual dispatch, acquisition probabilities and actual historical match records.
    public static TemporaryAttributeTerms? Terms(int uid)=>uid switch
    {
        413 or 414 or 417 or 418=>new(3,24,false,false),415=>new(1,3,false,false),416=>new(6,24,false,false),
        470=>new(6,18,true,false),478=>new(24,24,false,false),493=>new(3,12,true,false),495=>new(12,36,false,true),
        _=>null
    };
    public static AttributeLifecycleState Initialize(AttributeLifecycleState state,DateOnly date,Func<int,int,int> chooseMonths,Func<AttributeAssignment,int?> employer)
    {
        var lifetimes=state.Lifetimes.ToList();var history=state.CareerAchievements.ToHashSet();
        foreach(var a in state.Assignments)
        {
            var t=Terms(a.AttributeUID);
            if(t is null||lifetimes.Any(l=>l.AssignmentUID==a.UID))continue;
            if(t.OncePerCareer&&!history.Add((a.WorkerUID,a.AttributeUID)))throw new InvalidOperationException("Once-per-career attribute already used.");
            int months=t.MinimumMonths==t.MaximumMonths?t.MinimumMonths:chooseMonths(t.MinimumMonths,t.MaximumMonths);
            if(months<t.MinimumMonths||months>t.MaximumMonths)throw new InvalidOperationException("Duration outside approved range.");
            int? employerUID=a.AttributeUID==478?employer(a):null;
            if(a.AttributeUID==478&&employerUID is not >0)throw new InvalidOperationException("Second Chance requires associated employer.");
            lifetimes.Add(new(a.UID,a.WorkerUID,a.AttributeUID,date,date.AddMonths(months),employerUID));
        }
        return state with {Lifetimes=lifetimes.AsReadOnly(),CareerAchievements=history};
    }
    public static AttributeLifecycleState Reconcile(AttributeLifecycleState state,AssignmentChange change,DateOnly date,Func<int,int,int> chooseMonths,Func<AttributeAssignment,int?> employer)
    {
        if(!change.Accepted)return state;
        var ids=change.Assignments.Select(a=>a.UID).ToHashSet();
        return Initialize(state with {Assignments=change.Assignments,Lifetimes=Array.AsReadOnly(state.Lifetimes.Where(l=>ids.Contains(l.AssignmentUID)).ToArray())},date,chooseMonths,employer);
    }
    public static AttributeLifecycleState Expire(AttributeLifecycleState state,DateOnly date)
    {
        var remove=state.Lifetimes.Where(l=>date>=l.Expires&&state.Assignments.Any(a=>a.UID==l.AssignmentUID&&!a.Permanent)).Select(l=>l.AssignmentUID).ToHashSet();
        return state with {Assignments=Array.AsReadOnly(state.Assignments.Where(a=>!remove.Contains(a.UID)).ToArray()),
            Lifetimes=Array.AsReadOnly(state.Lifetimes.Where(l=>!remove.Contains(l.AssignmentUID)).ToArray())};
    }
    public static AttributeLifecycleState Renew(AttributeLifecycleState state,int assignmentUID,DateOnly date,bool circumstancesPersist,Func<AttributeLifetime,TemporaryAttributeTerms,DateOnly> extension)
    {
        var a=state.Assignments.Single(x=>x.UID==assignmentUID);var l=state.Lifetimes.Single(x=>x.AssignmentUID==assignmentUID);
        var terms=Terms(a.AttributeUID);
        if(terms is null||!terms.Renewable||!circumstancesPersist||a.Permanent||date<l.Acquired||date>l.Expires)throw new InvalidOperationException("Renewal not eligible.");
        var end=extension(l,terms);
        if(end<=l.Expires||end<date.AddMonths(terms.MinimumMonths)||end>date.AddMonths(terms.MaximumMonths))throw new InvalidOperationException("Renewal outside supplied approved range.");
        return state with {Lifetimes=Array.AsReadOnly(state.Lifetimes.Select(x=>x.AssignmentUID==assignmentUID?x with {Expires=end}:x).ToArray())};
    }
    public static bool BackyarderRemoval(decimal basics,decimal safety)=>basics>=60m&&safety>=60m;
    public static bool FiveStarEligible(int workerUID,DateOnly date,IEnumerable<AttributeMatchAchievement> history)=>
        history.Where(x=>x.WorkerUID==workerUID&&x.Date>=date.AddMonths(-36)&&x.Date<=date&&x.MatchRating>=85m&&x.IndividualPerformance>=90m)
            .Select(x=>x.MatchUID).Distinct().Count()>=10;
    public static bool SignatureEligible(int consecutiveMonths,int consecutiveLegendaryMonths)=>consecutiveMonths>=36&&consecutiveLegendaryMonths>=12;
    public static bool PreventsAddiction(IReadOnlySet<int> ids,int targetUID)=>
        targetUID is 275 or 276 or 278 or 279 or 281 or 282 or 284 or 285 or 287 or 288 or 290 or 291 &&
        (ids.Contains(292)||ids.Contains(293)&&targetUID is 278 or 279||ids.Contains(294)&&targetUID is 281 or 282 or 284 or 285||
            ids.Contains(295)&&targetUID is 287 or 288||ids.Contains(296)&&targetUID is 275 or 276);
}
