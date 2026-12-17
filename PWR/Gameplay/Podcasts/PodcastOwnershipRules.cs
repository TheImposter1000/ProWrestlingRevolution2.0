using PWR.Validation;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.CommercialPartnerships;

namespace PWR.Gameplay.Podcasts;

public static class PodcastOwnershipRules
{
    // TODO(PWR-PC-01): Verify proposed database tables, lookup codes, starting records and owner/host identity mapping.
    // TODO(PWR-PC-02): Balance proposed establishment, production and upgrade costs; finalize independent creation/AI.
    // TODO(PWR-PC-03): Finalize distribution negotiations, expense responsibility, renewal and monthly payment policy.
    // TODO(PWR-PC-04): Finalize acquisition negotiation, existing distribution settlement and worker contract compatibility.
    // TODO(PWR-PC-05): Finalize multiple host revenue shares, existing contract integration and closure compensation.
    // TODO(PWR-PC-06): Integrate host assignments, contract departure, guest eligibility and scheduling.
    // TODO(PWR-PC-10): Connect existing Decisions Awaiting a Response, payroll, finance and save transactions.

    public static bool RegionalOrHigher(CompanySize size)=>size is CompanySize.Regional or CompanySize.National
        or CompanySize.Continental or CompanySize.International or CompanySize.Global;
    public static bool CanCreate(CompanySize size,PodcastFormat format)=>Enum.IsDefined(size)&&
        (format==PodcastFormat.AudioOnly||format==PodcastFormat.AudioAndVideo&&RegionalOrHigher(size));
    public static decimal EstablishmentCost(PodcastFormat format)=>format switch
    {
        PodcastFormat.AudioOnly=>5_000m,PodcastFormat.AudioAndVideo=>25_000m,_=>throw new ArgumentOutOfRangeException(nameof(format))
    };
    public static decimal ProductionCost(PodcastFormat format)=>format switch
    {
        PodcastFormat.AudioOnly=>250m,PodcastFormat.AudioAndVideo=>1_250m,_=>throw new ArgumentOutOfRangeException(nameof(format))
    };
    public const decimal FormatUpgradeCost=20_000m;
    public static bool Operational(Podcast p,DateOnly date)=>p.IsActive&&date>=p.EstablishmentDate&&
        (!p.ClosureDate.HasValue||date<p.ClosureDate.Value);
    public static bool Independent(Podcast p)=>p.OwnerWorkerUID.HasValue&&!p.OwnerCompanyUID.HasValue;
    public static bool HostActive(PodcastHost h,DateOnly date)=>h.AssignmentStartDate<=date&&
        (!h.AssignmentEndDate.HasValue||date<h.AssignmentEndDate.Value);
    public static IReadOnlyList<PodcastHost> CurrentHosts(Podcast p,DateOnly date,IEnumerable<PodcastHost> history)=>
        Array.AsReadOnly(history.Where(h=>h.PodcastUID==p.UID&&HostActive(h,date)).ToArray());

    private static void ValidateDefinition(Podcast p)
    {
        if(p.UID<=0||string.IsNullOrWhiteSpace(p.Name)||!Enum.IsDefined(p.Type)||!Enum.IsDefined(p.Format)||
            p.OwnerCompanyUID.HasValue==p.OwnerWorkerUID.HasValue||p.OwnerCompanyUID is <=0||p.OwnerWorkerUID is <=0||
            p.Type==PodcastType.Interviews&&(!p.Frequency.HasValue||!Enum.IsDefined(p.Frequency.Value)||
                p.AssociatedEventUID.HasValue||p.AssociatedTVShowUID.HasValue||
                p.Frequency!=PodcastFrequency.Manual&&!p.NextReleaseDate.HasValue)||
            p.Type==PodcastType.EventCoverage&&(p.Frequency.HasValue||p.NextReleaseDate.HasValue)||
            p.NextReleaseDate<p.EstablishmentDate)
            throw new ArgumentException("Invalid podcast definition.");
    }

    public static PodcastCreation Create(Podcast proposed,CompanySize? companySize,decimal funds,
        IEnumerable<PodcastHost> hosts,IReadOnlySet<int> existingPodcastUIDs,Func<int,int,bool> contracted)
    {
        DescriptiveTextRules.Validate(proposed.Description,nameof(proposed.Description));
        ValidateDefinition(proposed);
        var rows=hosts.ToArray();
        if(existingPodcastUIDs.Contains(proposed.UID)||!proposed.IsActive||proposed.ClosureDate.HasValue||rows.Length==0||
            rows.Select(h=>h.UID).Distinct().Count()!=rows.Length||rows.Select(h=>h.WorkerUID).Distinct().Count()!=rows.Length||
            rows.Any(h=>h.UID<=0||h.WorkerUID<=0||h.PodcastUID!=proposed.UID||
                h.AssignmentStartDate!=proposed.EstablishmentDate||h.AssignmentEndDate.HasValue))
            throw new InvalidOperationException("Invalid new podcast or host assignments.");
        decimal expense=0m;
        if(proposed.OwnerCompanyUID is int company)
        {
            if(!companySize.HasValue||!CanCreate(companySize.Value,proposed.Format)||
                rows.Any(h=>!contracted(company,h.WorkerUID)))
                throw new InvalidOperationException("Company podcast requires eligible contracted hosts.");
            expense=EstablishmentCost(proposed.Format);
            if(funds<expense)throw new InvalidOperationException("Insufficient funds.");
        }
        // Independently created shows have no company establishment expenditure.
        return new(proposed,Array.AsReadOnly(rows),expense,funds-expense);
    }

    public static PodcastUpgrade Upgrade(Podcast p,int companyUID,CompanySize size,DateOnly date,decimal funds)
    {
        if(!Operational(p,date)||p.OwnerCompanyUID!=companyUID||p.Format!=PodcastFormat.AudioOnly||
            !RegionalOrHigher(size)||funds<FormatUpgradeCost)throw new InvalidOperationException("Format upgrade unavailable.");
        return new(p with {Format=PodcastFormat.AudioAndVideo},FormatUpgradeCost,funds-FormatUpgradeCost);
    }

    public static Podcast EditDetails(Podcast p,int companyUID,DateOnly date,string name,string? description,string? logo)
    {
        if(!Operational(p,date)||p.OwnerCompanyUID!=companyUID||string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Cannot edit podcast.");
        DescriptiveTextRules.Validate(description,nameof(description));
        return p with {Name=name,Description=description,Logo=logo};
    }

    public static IReadOnlyList<PodcastHost> ChangeHosts(Podcast p,int companyUID,DateOnly date,
        IEnumerable<PodcastHost> history,IReadOnlySet<int> selected,Func<int,int,bool> contracted,Func<int> allocateUID)
    {
        var rows=history.ToArray();
        if(!Operational(p,date)||p.OwnerCompanyUID!=companyUID||selected.Count==0||
            selected.Any(id=>id<=0||!contracted(companyUID,id)))throw new InvalidOperationException("Invalid host selection.");
        var active=CurrentHosts(p,date,rows);
        if(active.Select(h=>h.WorkerUID).Distinct().Count()!=active.Count)throw new InvalidOperationException("Duplicate active host.");
        var used=rows.Select(h=>h.UID).ToHashSet();
        var result=rows.Select(h=>h.PodcastUID==p.UID&&HostActive(h,date)&&!selected.Contains(h.WorkerUID)
            ?h with {AssignmentEndDate=date}:h).ToList();
        foreach(var worker in selected.Where(id=>!active.Any(h=>h.WorkerUID==id)))
        {
            int uid=allocateUID();
            if(uid<=0||!used.Add(uid))throw new InvalidOperationException("Invalid host assignment UID.");
            result.Add(new(uid,p.UID,worker,date,null));
        }
        return result.AsReadOnly();
    }

    public static IReadOnlyList<int> DistributionDurations { get; }=Array.AsReadOnly(new[]{6,12,24,36,48,60});
    public static bool ActiveDistribution(PodcastAgreement a,DateOnly date)=>
        a.Type==PodcastAgreementType.Distribution&&a.Status is PodcastAgreementStatus.Active or PodcastAgreementStatus.Scheduled&&
        a.StartDate<=date&&a.ExpiryDate.HasValue&&date<a.ExpiryDate.Value&&
        (!a.TerminationDate.HasValue||date<a.TerminationDate.Value);

    public static bool RenewalWindow(PodcastAgreement a,DateOnly date)=>ActiveDistribution(a,date)&&
        a.ExpiryDate!.Value.DayNumber-date.DayNumber<=30;

    public static PodcastAgreement SignDistribution(int uid,Podcast p,int companyUID,CompanySize size,
        DateOnly date,DateOnly start,int months,decimal compensation,bool agreementApproved,
        IEnumerable<PodcastAgreement> history,int? renewAgreementUID=null)
    {
        var rows=history.ToArray();
        var old=renewAgreementUID.HasValue?rows.SingleOrDefault(a=>a.UID==renewAgreementUID):null;
        if(uid<=0||rows.Any(a=>a.UID==uid)||companyUID<=0||!Operational(p,date)||!Independent(p)||
            !RegionalOrHigher(size)||!agreementApproved||!DistributionDurations.Contains(months)||compensation<0m||
            (renewAgreementUID.HasValue?(old is null||old.PodcastUID!=p.UID||old.CompanyUID!=companyUID||
                !RenewalWindow(old,date)||start!=old.ExpiryDate):start!=date))
            throw new InvalidOperationException("Invalid distribution agreement.");
        var end=start.AddMonths(months);
        if(rows.Any(a=>a.PodcastUID==p.UID&&a.Type==PodcastAgreementType.Distribution&&
            a.Status is PodcastAgreementStatus.Active or PodcastAgreementStatus.Scheduled&&
            a.StartDate<end&&a.ExpiryDate>start&&(!a.TerminationDate.HasValue||a.TerminationDate>start)))
            throw new InvalidOperationException("Distribution rights already reserved.");
        return new(uid,p.UID,companyUID,PodcastAgreementType.Distribution,start,end,compensation,0m,
            start>date?PodcastAgreementStatus.Scheduled:PodcastAgreementStatus.Active);
    }
    public static PodcastAgreement ProcessDate(PodcastAgreement a,DateOnly date)
    {
        if(a.Type!=PodcastAgreementType.Distribution||a.Status is PodcastAgreementStatus.Completed or
            PodcastAgreementStatus.Expired or PodcastAgreementStatus.Terminated)return a;
        if(date>=a.ExpiryDate)return a with {Status=PodcastAgreementStatus.Expired};
        return date>=a.StartDate?a with {Status=PodcastAgreementStatus.Active}:a;
    }

    public static int? RevenueCompany(Podcast p,DateOnly date,IEnumerable<PodcastAgreement> history)
    {
        if(!Operational(p,date))return null;
        if(p.OwnerCompanyUID.HasValue)return p.OwnerCompanyUID;
        return history.Where(a=>a.PodcastUID==p.UID&&ActiveDistribution(a,date)).SingleOrDefault()?.CompanyUID;
    }

    public static decimal BaseAcquisitionValue(decimal average)
    {
        if(average is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(average));
        return average switch {<20m=>10_000m,<40m=>50_000m,<60m=>250_000m,<80m=>1_000_000m,
            <90m=>5_000_000m,_=>10_000_000m};
    }
    public static decimal AgeMultiplier(DateOnly established,DateOnly date)
    {
        if(date<established)throw new ArgumentOutOfRangeException(nameof(date));
        return date<established.AddYears(1)? .50m:date<established.AddYears(2)?1m:
            date<established.AddYears(3)?1.25m:date<established.AddYears(5)?1.50m:
            date<established.AddYears(10)?2m:3m;
    }
    public static decimal AcquisitionValue(Podcast p,DateOnly date,IEnumerable<PodcastHost> hosts,
        Func<int,IReadOnlyDictionary<int,decimal>> worldwidePopularity)
    {
        var active=CurrentHosts(p,date,hosts);
        if(active.Count==0||active.Select(h=>h.WorkerUID).Distinct().Count()!=active.Count)
            throw new InvalidOperationException("Valuation requires current permanent hosts.");
        decimal average=active.Average(h=>
        {
            var popularity=worldwidePopularity(h.WorkerUID);
            _=WorkerEndorsementRules.Perception(popularity);
            return popularity.Values.Average();
        });
        return BaseAcquisitionValue(average)*AgeMultiplier(p.EstablishmentDate,date);
    }
    public static bool ValidRevenueShare(int percentage)=>percentage is >=5 and <=50&&percentage%5==0;
    public static decimal RevenueBasedPay(decimal grossMonthlyAdvertisingRevenue,int percentage)
    {
        if(grossMonthlyAdvertisingRevenue<0m||!ValidRevenueShare(percentage))
            throw new ArgumentOutOfRangeException(nameof(percentage));
        return grossMonthlyAdvertisingRevenue*percentage/100m;
    }

    // Existing Contracts validates all offers (including existing contract IDs/terms and worker
    // willingness) and resolves distribution obligations before committing this result.
    // No ownership change can be committed separately from accepted worker employment instructions.
    public static PodcastAcquisition Acquire(int uid,Podcast p,int buyer,CompanySize size,DateOnly date,
        decimal price,decimal funds,bool approved,IEnumerable<PodcastHost> hosts,
        IEnumerable<PodcastAgreement> agreements,IEnumerable<PodcastHostContractOffer> offers,
        Func<PodcastHostContractOffer,bool> contractValidated,Func<int> allocateCompensationUID)
    {
        var rows=agreements.ToArray();var terms=offers.ToArray();
        var active=CurrentHosts(p,date,hosts);
        if(uid<=0||rows.Any(a=>a.UID==uid)||buyer<=0||!Operational(p,date)||!Independent(p)||
            !ChildCompanyRules.MeetsParentSize(size)||!approved||price<0m||funds<price||
            rows.Any(a=>a.PodcastUID==p.UID&&a.Type==PodcastAgreementType.Distribution&&
                a.Status is PodcastAgreementStatus.Active or PodcastAgreementStatus.Scheduled&&
                a.ExpiryDate>date&&(!a.TerminationDate.HasValue||a.TerminationDate>date))||
            active.Count==0||terms.Length!=active.Count||terms.Select(t=>t.WorkerUID).Distinct().Count()!=terms.Length||
            terms.Select(t=>t.ContractUID).Distinct().Count()!=terms.Length||
            !terms.Select(t=>t.WorkerUID).ToHashSet().SetEquals(active.Select(h=>h.WorkerUID))||
            terms.Any(t=>!t.Agreed||t.ContractUID<=0||t.ExpiryDate<=date||!ValidRevenueShare(t.GrossRevenuePercentage)||!contractValidated(t)))
            throw new InvalidOperationException("Acquisition and host employment must be agreed together.");
        var used=new HashSet<int>();
        var employment=terms.Select(t=>
        {
            int compensationUID=allocateCompensationUID();
            if(compensationUID<=0||!used.Add(compensationUID))throw new InvalidOperationException("Invalid compensation UID.");
            return new PodcastEmploymentInstruction(t,!t.ExistingContract,
                new(compensationUID,t.ContractUID,p.UID,t.GrossRevenuePercentage,date,t.ExpiryDate));
        }).ToArray();
        return new(p with {OwnerCompanyUID=buyer,OwnerWorkerUID=null},
            new(uid,p.UID,buyer,PodcastAgreementType.Acquisition,date,null,0m,price,PodcastAgreementStatus.Completed),
            Array.AsReadOnly(employment),funds-price);
    }

    public static Podcast Close(Podcast p,DateOnly date,bool ownerAuthorized)
    {
        if(!Operational(p,date)||!ownerAuthorized)throw new InvalidOperationException("Podcast cannot be closed.");
        return p with {IsActive=false,ClosureDate=date,NextReleaseDate=null};
    }
}
