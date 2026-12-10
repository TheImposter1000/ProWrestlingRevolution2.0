namespace PWR.Booking;

public sealed record CompetitiveBroadcast(DateTime StartsAt,DateTime EndsAt,IReadOnlySet<int> CoverageRegions,bool PayPerView);
public sealed record CompetitiveShow(ScheduledShow Show,IReadOnlyList<CompetitiveBroadcast> Broadcasts);
public sealed record ShowCompetition(int FirstScheduleUID,int SecondScheduleUID,bool TicketCompetition,bool ViewershipCompetition,bool PayPerViewCompetition);
public sealed record CounterprogrammingCommitment(int ScheduleUID,int CompanyUID,int TargetCompanyUID,int TargetShowUID,DateOnly Date);

public static class CounterprogrammingRules
{
    // TODO(PWR-CR-16): Finalize competitive scheduling, audience/financial effects and deliberate frequency/Fan Loyalty.
    // TODO(PWR-CR-17): Integrate schedule/history flags, actual geographic coverage and AI decision inputs.
    public static ScheduledShow Target(ScheduledShow show,ScheduledShow competitor,DateOnly date,bool ordinarySchedulingApproved)
    {
        if(!ordinarySchedulingApproved||!AdvanceBookingRules.CanPlan(show,date)||
            competitor.Status!=ScheduledShowStatus.Scheduled||competitor.ShowDate<date||
            competitor.ShowDate!=show.ShowDate||show.CompanyUID==competitor.CompanyUID||
            show.ScheduleUID<=0||competitor.ScheduleUID<=0||show.ScheduleUID==competitor.ScheduleUID)
            throw new InvalidOperationException("Counterprogramming must meet ordinary scheduling requirements.");
        return show with {IsCounterprogramming=true,TargetCompanyUID=competitor.CompanyUID,TargetShowUID=competitor.ScheduleUID};
    }
    public static ScheduledShow ClearTarget(ScheduledShow show,DateOnly date)
    {
        if(!AdvanceBookingRules.CanPlan(show,date))throw new InvalidOperationException("Only future scheduled shows can change their target.");
        return show with {IsCounterprogramming=false,TargetCompanyUID=null,TargetShowUID=null};
    }
    private static bool Overlap(CompetitiveBroadcast a,CompetitiveBroadcast b)=>
        a.StartsAt<b.EndsAt&&b.StartsAt<a.EndsAt&&a.CoverageRegions.Overlaps(b.CoverageRegions);
    public static ShowCompetition Evaluate(CompetitiveShow first,CompetitiveShow second)
    {
        var a=first.Show;var b=second.Show;
        if(a.ScheduleUID<=0||b.ScheduleUID<=0||a.ScheduleUID==b.ScheduleUID||a.CompanyUID==b.CompanyUID)
            throw new ArgumentException("Competition requires two different companies and shows.");
        if(first.Broadcasts.Concat(second.Broadcasts).Any(x=>x.EndsAt<=x.StartsAt))
            throw new ArgumentException("Invalid broadcast interval.");
        if(a.Status==ScheduledShowStatus.Cancelled||b.Status==ScheduledShowStatus.Cancelled)
            return new(a.ScheduleUID,b.ScheduleUID,false,false,false);
        bool tickets=a.ShowDate==b.ShowDate&&a.Region==b.Region;
        bool television=first.Broadcasts.Any(x=>second.Broadcasts.Any(y=>Overlap(x,y)));
        bool ppv=first.Broadcasts.Any(x=>x.PayPerView&&second.Broadcasts.Any(y=>y.PayPerView&&Overlap(x,y)));
        return new(a.ScheduleUID,b.ScheduleUID,tickets,television,ppv);
    }
    public static decimal FanLoyaltyChange(int companyUID,ScheduledShow completed,
        IEnumerable<CounterprogrammingCommitment> past,Func<IReadOnlyList<CounterprogrammingCommitment>,decimal> excessiveFrequencyEvaluator)
    {
        if(completed.CompanyUID!=companyUID||completed.Status!=ScheduledShowStatus.Completed)
            throw new InvalidOperationException("Use the actual completed show.");
        if(!completed.IsCounterprogramming)return 0m;
        if(!completed.TargetCompanyUID.HasValue||!completed.TargetShowUID.HasValue)
            throw new InvalidOperationException("Deliberate scheduling requires the original target.");
        var rows=past.Where(p=>p.CompanyUID==companyUID&&p.Date<=completed.ShowDate).ToArray();
        if(rows.Select(p=>p.ScheduleUID).Distinct().Count()!=rows.Length||rows.Any(p=>p.ScheduleUID==completed.ScheduleUID))
            throw new InvalidOperationException("Counterprogramming already processed or duplicated.");
        var context=rows.Append(new(completed.ScheduleUID,companyUID,completed.TargetCompanyUID.Value,completed.TargetShowUID.Value,completed.ShowDate)).ToArray();
        decimal change=excessiveFrequencyEvaluator(Array.AsReadOnly(context));
        if(change>0m)throw new InvalidOperationException("Excessive counterprogramming cannot create a loyalty bonus.");
        return change;
    }
}
