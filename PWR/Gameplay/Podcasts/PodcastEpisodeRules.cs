using PWR.Booking;

namespace PWR.Gameplay.Podcasts;

public static class PodcastEpisodeRules
{
    // TODO(PWR-PC-06): Finalize schedule anchors, manual plans, guest restrictions and departed host handling.
    // TODO(PWR-PC-07): Finalize internal reception, advertising, minimal exposure and production/appearance accounting.
    // TODO(PWR-PC-08): Finalize host feedback, relationships and factual topic sourcing.
    // TODO(PWR-PC-09): Finalize monthly revenue attribution, distribution compensation and base payroll.
    // TODO(PWR-PC-10): Connect persistent episode plans, atomic release/communications and existing show interfaces.
    public static bool Associated(Podcast p,ScheduledShow show,bool isEvent)=>
        p.Type==PodcastType.EventCoverage&&(isEvent?p.AssociatedEventUID==show.ProgrammeUID:p.AssociatedTVShowUID==show.ProgrammeUID);

    public static IReadOnlyList<Podcast> EligibleEventPodcasts(IEnumerable<Podcast> podcasts,ScheduledShow show,
        bool isEvent,DateOnly date,PodcastEpisodeContext context,IEnumerable<PodcastHost> hosts,
        Func<int,int,bool> contracted,Func<int,bool> available)
    {
        var assignments=hosts.ToArray();
        if(date!=show.ShowDate||!(context==PodcastEpisodeContext.PreShow&&show.Status==ScheduledShowStatus.Scheduled||
            context==PodcastEpisodeContext.PostShow&&show.Status==ScheduledShowStatus.Completed))return Array.Empty<Podcast>();
        return Array.AsReadOnly(podcasts.Where(p=>p.OwnerCompanyUID==show.CompanyUID&&PodcastOwnershipRules.Operational(p,date)&&
            Associated(p,show,isEvent)&&PodcastOwnershipRules.CurrentHosts(p,date,assignments).Any(h=>
                contracted(show.CompanyUID,h.WorkerUID)&&available(h.WorkerUID))).ToArray());
    }
    public static Podcast SetInterviewSchedule(Podcast p,int company,PodcastFrequency frequency,DateOnly? next,DateOnly date)
    {
        if(p.OwnerCompanyUID!=company||!PodcastOwnershipRules.Operational(p,date)||p.Type!=PodcastType.Interviews||
            !Enum.IsDefined(frequency)||frequency!=PodcastFrequency.Manual&&!next.HasValue||next<date)
            throw new InvalidOperationException("Invalid release schedule.");
        return p with {Frequency=frequency,NextReleaseDate=next};
    }
    public static bool Due(Podcast p,DateOnly date)=>PodcastOwnershipRules.Operational(p,date)&&p.Type==PodcastType.Interviews&&
        p.NextReleaseDate.HasValue&&p.NextReleaseDate.Value<=date;
    public static DateOnly? NextRelease(PodcastFrequency frequency,DateOnly released)=>frequency switch
    {
        PodcastFrequency.Weekly=>released.AddDays(7),PodcastFrequency.EveryTwoWeeks=>released.AddDays(14),
        PodcastFrequency.Monthly=>released.AddMonths(1),PodcastFrequency.Manual=>null,
        _=>throw new ArgumentOutOfRangeException(nameof(frequency))
    };

    public static PodcastEpisodePlan Plan(int uid,Podcast p,DateOnly date,PodcastEpisodeContext context,
        ScheduledShow? show,bool isEvent,IEnumerable<int> hosts,IEnumerable<int> guests,
        IEnumerable<PodcastHost> assignments,Func<int,int,bool> contracted,Func<int,bool> available,
        Func<int,bool> guestAllowed,IEnumerable<PodcastEpisodePlan> plans)
    {
        var h=hosts.ToArray();var g=guests.ToArray();var rows=plans.ToArray();
        if(uid<=0||rows.Any(x=>x.UID==uid)||!PodcastOwnershipRules.Operational(p,date)||!Enum.IsDefined(context)||
            h.Length==0||h.Concat(g).Any(id=>id<=0)||h.Concat(g).Distinct().Count()!=h.Length+g.Length||
            h.Any(id=>!PodcastOwnershipRules.CurrentHosts(p,date,assignments).Any(a=>a.WorkerUID==id)||
                p.OwnerCompanyUID is int company&&!contracted(company,id)||!available(id))||
            g.Any(id=>!available(id)||!guestAllowed(id)))
            throw new InvalidOperationException("Invalid episode participants.");
        if(context==PodcastEpisodeContext.StandardEpisode)
        {
            if(p.Type!=PodcastType.Interviews||show is not null||g.Length==0||
                p.Frequency!=PodcastFrequency.Manual&&p.NextReleaseDate!=date||
                rows.Any(x=>x.PodcastUID==p.UID&&x.EpisodeDate==date&&x.Context==context&&x.Status!=PodcastEpisodeStatus.Cancelled))
                throw new InvalidOperationException("Invalid interview schedule.");
        }
        else if(show is null||show.ShowDate!=date||!Associated(p,show,isEvent)||
            p.OwnerCompanyUID.HasValue&&p.OwnerCompanyUID!=show.CompanyUID||
            (context==PodcastEpisodeContext.PreShow?show.Status!=ScheduledShowStatus.Scheduled:show.Status!=ScheduledShowStatus.Completed)||
            rows.Any(x=>x.PodcastUID==p.UID&&x.ScheduleUID==show.ScheduleUID&&x.Context==context&&x.Status!=PodcastEpisodeStatus.Cancelled))
            throw new InvalidOperationException("Invalid event episode.");
        return new(uid,p.UID,date,context,show?.ScheduleUID,Array.AsReadOnly(h),Array.AsReadOnly(g),PodcastEpisodeStatus.Planned);
    }

    public static PodcastEpisodeResult Release(Podcast p,PodcastEpisodePlan plan,DateOnly date,
        IEnumerable<PodcastEpisode> history,IEnumerable<PodcastHost> assignments,
        IReadOnlyDictionary<int,ProgrammeWorker> workers,IReadOnlySet<int> world,
        IEnumerable<PodcastAgreement> agreements,IEnumerable<VerifiedDiscussionTopic> facts,
        Func<IReadOnlyList<VerifiedDiscussionTopic>,IEnumerable<int>> topics,
        Func<IReadOnlyList<ProgrammeWorker>,ProgrammeReception> receptionEvaluator,
        Func<Podcast,ProgrammeReception,IReadOnlyList<ProgrammeWorker>,decimal> advertisingEvaluator,
        Func<ProgrammeWorker,ProgrammeReception,decimal> gainEvaluator,
        Func<ProgrammeWorker,ProgrammeWorker,HostFeedbackClass> feedbackEvaluator,
        Func<int> allocateParticipantUID,Func<int> allocateFeedbackUID)
    {
        var rows=history.ToArray();
        if(plan.PodcastUID!=p.UID||plan.Status!=PodcastEpisodeStatus.Planned||date!=plan.EpisodeDate||
            !PodcastOwnershipRules.Operational(p,date)||rows.Any(e=>e.UID==plan.UID||
                e.PodcastUID==p.UID&&e.Status==PodcastEpisodeStatus.Released&&
                (plan.ScheduleUID.HasValue?e.ScheduleUID==plan.ScheduleUID&&e.Context==plan.Context:
                 e.ScheduleUID is null&&e.EpisodeDate==date&&e.Context==plan.Context)))
            throw new InvalidOperationException("Episode is not due or already released.");
        var people=plan.Hosts.Concat(plan.Guests).Select(id=>workers[id]).ToArray();
        var current=PodcastOwnershipRules.CurrentHosts(p,date,assignments);
        if(plan.Hosts.Count==0||people.Select(w=>w.WorkerUID).Distinct().Count()!=people.Length||
            people.Any(w=>!w.Available||!w.ContractRestrictionsAllow||w.AppearancePayment<0m)||
            plan.Hosts.Any(id=>!current.Any(h=>h.WorkerUID==id)||p.OwnerCompanyUID.HasValue&&!workers[id].Contracted))
            throw new InvalidOperationException("Participants no longer eligible.");
        var reception=receptionEvaluator(Array.AsReadOnly(people));
        string description=ProgrammeExposureRules.ReceptionText(reception);
        var summary=ProgrammeExposureRules.Discussion(facts,topics);
        var revenue=advertisingEvaluator(p,reception,Array.AsReadOnly(people));
        if(revenue<0m)throw new InvalidOperationException("Invalid advertising revenue.");
        var exposure=people.Select(w=>
        {
            var gain=gainEvaluator(w,reception);
            // TODO(PWR-PC-07): Provisional strict upper bound below the smallest endorsement (+1).
            if(gain<0m||gain>=1m)throw new InvalidOperationException("Podcast exposure must be minimal.");
            return ProgrammeExposureRules.Apply(w,gain,world);
        }).ToArray();
        var participantIDs=new HashSet<int>();
        var participants=people.Select((w,i)=>
        {
            int uid=allocateParticipantUID();
            if(uid<=0||!participantIDs.Add(uid))throw new InvalidOperationException("Invalid participant UID.");
            return new PodcastEpisodeParticipant(uid,plan.UID,w.WorkerUID,
                plan.Hosts.Contains(w.WorkerUID)?PodcastParticipantType.Host:PodcastParticipantType.Guest,
                exposure[i].NominalGain,w.AppearancePayment);
        }).ToArray();
        var feedbackIDs=new HashSet<int>();
        var feedback=(from h in plan.Hosts from g in plan.Guests select (h,g)).Select(pair=>
        {
            var classification=feedbackEvaluator(workers[pair.h],workers[pair.g]);
            int uid=allocateFeedbackUID();
            if(uid<=0||!feedbackIDs.Add(uid))throw new InvalidOperationException("Invalid feedback UID.");
            return new PodcastHostFeedback(uid,p.UID,plan.UID,pair.h,pair.g,classification,
                FeedbackText(workers[pair.h].Name,workers[pair.g].Name,classification),date);
        }).ToArray();
        var episode=new PodcastEpisode(plan.UID,p.UID,plan.ScheduleUID,date,plan.Context,summary,reception,
            PodcastOwnershipRules.ProductionCost(p.Format),revenue,
            participants.Where(x=>x.Type==PodcastParticipantType.Guest).Sum(x=>x.AppearancePayment),PodcastEpisodeStatus.Released);
        var next=p.Type==PodcastType.Interviews?p with {NextReleaseDate=NextRelease(p.Frequency!.Value,date)}:p;
        string names=string.Join(", ",people.Select(w=>w.Name));
        string headline=plan.Guests.Count==1&&plan.Context==PodcastEpisodeContext.StandardEpisode?
            $"{workers[plan.Guests[0]].Name} Appears on {p.Name}":$"{p.Name} Releases {(plan.Context==PodcastEpisodeContext.PreShow?"Event Preview":plan.Context==PodcastEpisodeContext.PostShow?"Event Recap":"New Episode")}";
        string body=$"{names} appeared on {p.Name}. "+(string.IsNullOrWhiteSpace(summary)?"":summary+" ")+
            $"Feedback from listeners has been {description}.";
        string email=body+string.Concat(exposure.Select(e=>ProgrammeExposureRules.ExposureText(e,workers[e.WorkerUID].Name)));
        return new(next,episode,Array.AsReadOnly(participants),Array.AsReadOnly(exposure),Array.AsReadOnly(feedback),
            PodcastOwnershipRules.RevenueCompany(p,date,agreements),headline,body,email);
    }

    public static string FeedbackText(string host,string guest,HostFeedbackClass classification)=>classification switch
    {
        HostFeedbackClass.Excellent=>$"{host} really enjoyed having {guest} as a guest and would love to have them return for future episodes.",
        HostFeedbackClass.Positive=>$"{host} felt {guest} was a good guest and would be happy to work with them again.",
        HostFeedbackClass.Neutral=>$"{host} felt the appearance by {guest} went reasonably well.",
        HostFeedbackClass.Negative=>$"{host} felt {guest} was not a particularly good guest and would prefer someone else for future episodes.",
        HostFeedbackClass.VeryNegative=>$"{host} did not enjoy working with {guest} and would prefer not to have them return.",
        _=>throw new ArgumentOutOfRangeException(nameof(classification))
    };
    public static decimal GrossMonthlyRevenue(int podcastUID,DateOnly month,IEnumerable<PodcastEpisode> history)
    {
        if(month.Day!=1)throw new ArgumentException("Supply the first day of the month.");
        var rows=history.Where(e=>e.PodcastUID==podcastUID&&e.Status==PodcastEpisodeStatus.Released&&
            e.EpisodeDate>=month&&e.EpisodeDate<month.AddMonths(1)).ToArray();
        if(rows.Any(e=>e.AdvertisingRevenue<0m)||rows.Select(e=>e.UID).Distinct().Count()!=rows.Length)
            throw new InvalidOperationException("Invalid episode revenue history.");
        return rows.Sum(e=>e.AdvertisingRevenue);
    }
    public static PodcastDistributionPayment? DistributionPayment(PodcastAgreement a,DateOnly month,
        IEnumerable<PodcastDistributionPayment> existing,Func<PodcastAgreement,DateOnly,decimal> earnedFraction)
    {
        if(month.Day!=1)throw new ArgumentException("Supply the first day of the month.");
        if(a.Type!=PodcastAgreementType.Distribution||a.StartDate>=month.AddMonths(1)||a.ExpiryDate<=month||
            a.TerminationDate<=month||existing.Any(p=>p.AgreementUID==a.UID&&p.Month==month))return null;
        var fraction=earnedFraction(a,month);
        if(fraction is <0m or >1m)throw new InvalidOperationException("Invalid earned compensation.");
        return new(a.UID,a.CompanyUID,month,a.MonthlyCompensation*fraction);
    }
    // Return replacement base-pay amount, never an additional bonus. Caller supplies revenue
    // attributable to this contract and period under final contract/partial-month policy.
    public static PodcastPayrollAmount? Payroll(PodcastContractCompensation compensation,DateOnly month,
        bool employmentActive,decimal eligibleGrossRevenue,IEnumerable<PodcastPayrollAmount> processed)
    {
        if(month.Day!=1)throw new ArgumentException("Supply the first day of the month.");
        if(!employmentActive||compensation.EffectiveDate>=month.AddMonths(1)||compensation.EndDate<=month||
            processed.Any(p=>p.ContractUID==compensation.ContractUID&&p.PodcastUID==compensation.PodcastUID&&p.Month==month))return null;
        return new(compensation.ContractUID,compensation.PodcastUID,month,
            PodcastOwnershipRules.RevenueBasedPay(eligibleGrossRevenue,compensation.GrossRevenuePercentage));
    }
}
