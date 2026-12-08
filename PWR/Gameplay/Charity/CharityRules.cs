using PWR.Booking;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Charity;

// Proposed save lookup codes from 011H. Confirm during database reconciliation.
public enum CharityDonationType : byte { DirectDonation=1, CharityEvent=2 }
[Flags]
public enum CharityBenefit { None=0, LockerRoomAtmosphere=1, WorkerMorale=2, Prestige=4, FanLoyalty=8, Relationships=16 }
public sealed record CharityCauseDefinition(byte Code,string Name,CharityBenefit PotentialBenefits);
public readonly record struct CharityCompanyEffects(decimal PrestigeChange,decimal FanLoyaltyChange,decimal LockerRoomChange);
public sealed record CharityWorkerReaction(int WorkerUID,decimal MoraleChange,decimal RelationshipChange,bool Meaningful);
public sealed record CharityHistoryEntry(int UID,int CompanyUID,DateOnly DonationDate,decimal DonationAmount,
    byte CharityCause,CharityDonationType DonationType,int? ScheduleUID,decimal PrestigeChange,
    decimal FanLoyaltyChange,decimal LockerRoomChange);
public sealed record CharityEffectContext(int CompanyUID,CompanySize Size,decimal FundsBefore,
    decimal DonationAmount,CharityCauseDefinition Cause,CharityDonationType Type,DateOnly Date,
    IReadOnlyList<CharityHistoryEntry> PreviousContributions);
public sealed record CharityNews(string Headline,string Body);
public sealed record CharityWorkerEmail(int WorkerUID,string Subject,string Body);
public sealed record CharityResult(CharityHistoryEntry Entry,decimal FundsAfter,
    IReadOnlyList<CharityWorkerReaction> WorkerReactions);
public readonly record struct CharityEventFinance(decimal TicketRevenue,decimal OtherRevenue,decimal OrdinaryExpenses)
{
    public decimal DonationAmount=>TicketRevenue;
    public decimal NetCompanyResult=>TicketRevenue+OtherRevenue-OrdinaryExpenses-DonationAmount;
}

public static class CharityRules
{
    public const int DirectDonationIntervalDays=90;
    // TODO(PWR-CH-01): Reconcile proposed history/event fields, lookup codes and currency precision against Save MDB.
    // TODO(PWR-CH-02): Finalize contribution significance and cause-specific company benefits using size and finances.
    // TODO(PWR-CH-03): Finalize separate worker reactions, attribute/personal circumstances and relationship targets.
    // TODO(PWR-CH-04): Finalize diminishing returns from recent direct and event contributions without reducing donated money.
    // TODO(PWR-CH-05): Finalize news significance/public profile thresholds and meaningful private communication policy.
    // TODO(PWR-CH-06): Finalize AI direct/event decisions, stability and appropriate charitable budgets.
    // TODO(PWR-CH-07): Persist event occurrence designation, final actual ticket receipts, expenses, benefits and history
    // atomically. Reuse existing show/finance systems. No duplicate postings, UI or Default database changes.

    public static IReadOnlyList<CharityCauseDefinition> InitialCauses { get; }=Array.AsReadOnly(new CharityCauseDefinition[]
    {
        new(0,"General Good Causes",CharityBenefit.LockerRoomAtmosphere),
        new(1,"Animal Conservation",CharityBenefit.WorkerMorale),
        new(2,"Education",CharityBenefit.Prestige),
        new(3,"Fighting Racism",CharityBenefit.LockerRoomAtmosphere|CharityBenefit.Prestige),
        new(4,"Mental Health Awareness",CharityBenefit.WorkerMorale),
        new(5,"Cancer Research",CharityBenefit.Prestige|CharityBenefit.WorkerMorale),
        new(6,"Children's Welfare",CharityBenefit.Prestige|CharityBenefit.FanLoyalty),
        new(7,"Poverty and Homelessness",CharityBenefit.Prestige),
        new(8,"Disaster Relief",CharityBenefit.Prestige|CharityBenefit.FanLoyalty),
        new(9,"LGBTQ+ Support",CharityBenefit.WorkerMorale),
        new(10,"Disability Support",CharityBenefit.Prestige|CharityBenefit.WorkerMorale),
        new(11,"Domestic Violence Prevention",CharityBenefit.Prestige|CharityBenefit.WorkerMorale),
        new(12,"Veteran Support",CharityBenefit.WorkerMorale),
        new(13,"Wrestling Community Support",CharityBenefit.LockerRoomAtmosphere),
        new(14,"Retired Wrestler Assistance",CharityBenefit.Relationships|CharityBenefit.WorkerMorale)
    });

    // A supplied catalogue may add new cause definitions without changing processing code.
    public static CharityCauseDefinition ResolveCause(byte code,IEnumerable<CharityCauseDefinition> catalogue)
    {
        var cause=catalogue.SingleOrDefault(c=>c.Code==code);
        return cause??throw new ArgumentException("Unknown charitable cause.",nameof(code));
    }

    public static DateOnly? LastDirectDonation(int companyUID,IEnumerable<CharityHistoryEntry> history)=>
        history.Where(h=>h.CompanyUID==companyUID&&h.DonationType==CharityDonationType.DirectDonation)
            .Select(h=>(DateOnly?)h.DonationDate).Max();

    public static DateOnly? NextDirectDonation(int companyUID,IEnumerable<CharityHistoryEntry> history)=>
        LastDirectDonation(companyUID,history)?.AddDays(DirectDonationIntervalDays);

    public static decimal LifetimeContributions(int companyUID,IEnumerable<CharityHistoryEntry> history)=>
        history.Where(h=>h.CompanyUID==companyUID).Sum(h=>h.DonationAmount);

    public static bool CanDonate(int companyUID,decimal amount,decimal funds,DateOnly date,
        IEnumerable<CharityHistoryEntry> history)
    {
        var next=NextDirectDonation(companyUID,history);
        return companyUID>0&&amount>0m&&funds>=amount&&(!next.HasValue||date>=next.Value);
    }

    // Existing occurrence is the authoritative schedule identity. No separate booking or event catalogue.
    public static ScheduledShow DesignateEvent(ScheduledShow show,DateOnly date,byte? cause,
        bool isEvent,IEnumerable<CharityCauseDefinition> catalogue)
    {
        if(!isEvent||!AdvanceBookingRules.CanPlan(show,date))
            throw new InvalidOperationException("Only an eligible scheduled event may change charity designation.");
        if(cause.HasValue) _=ResolveCause(cause.Value,catalogue);
        return show with {IsCharityEvent=cause.HasValue,CharityCause=cause};
    }

    public static CharityEventFinance EventFinance(decimal actualTicketRevenue,decimal otherRevenue,decimal ordinaryExpenses)
    {
        if(actualTicketRevenue<0m||otherRevenue<0m||ordinaryExpenses<0m)
            throw new ArgumentOutOfRangeException(nameof(actualTicketRevenue));
        return new(actualTicketRevenue,otherRevenue,ordinaryExpenses);
    }

    public static CharityResult Donate(int uid,int companyUID,CompanySize size,decimal amount,decimal funds,
        DateOnly date,byte cause,IEnumerable<CharityCauseDefinition> catalogue,IEnumerable<CharityHistoryEntry> history,
        IEnumerable<int> eligibleWorkerUIDs,Func<CharityEffectContext,CharityCompanyEffects> companyEvaluator,
        Func<CharityEffectContext,int,CharityWorkerReaction> workerEvaluator)
    {
        var rows=history.ToArray();
        if(!CanDonate(companyUID,amount,funds,date,rows))
            throw new InvalidOperationException("Direct donation is not eligible or affordable.");
        return Complete(uid,companyUID,size,amount,funds,date,ResolveCause(cause,catalogue),
            CharityDonationType.DirectDonation,null,rows,eligibleWorkerUIDs,companyEvaluator,workerEvaluator);
    }

    // Call after final actual ticket receipts are recorded in the completed occurrence. Funds include
    // all already-posted receipts and expenses. Deduct only the contribution, not ticket receipts again.
    // A charity event may yield zero tickets and still records completion with zero benefits.
    // No direct donation cooldown or affordability gate on obligatory event proceeds.
    public static CharityResult DonateEventProceeds(int uid,ScheduledShow show,CompanySize size,decimal funds,
        DateOnly date,IEnumerable<CharityCauseDefinition> catalogue,IEnumerable<CharityHistoryEntry> history,
        IEnumerable<int> eligibleWorkerUIDs,Func<CharityEffectContext,CharityCompanyEffects> companyEvaluator,
        Func<CharityEffectContext,int,CharityWorkerReaction> workerEvaluator)
    {
        var rows=history.ToArray();
        if(show.Status!=ScheduledShowStatus.Completed||!show.IsCharityEvent||!show.CharityCause.HasValue||
            show.ScheduleUID<=0||show.CompanyUID<=0||show.TicketRevenue<0m||date!=show.ShowDate||
            rows.Any(h=>h.DonationType==CharityDonationType.CharityEvent&&h.ScheduleUID==show.ScheduleUID))
            throw new InvalidOperationException("Charity event is not completed or its proceeds were already donated.");
        return Complete(uid,show.CompanyUID,size,show.TicketRevenue,funds,date,ResolveCause(show.CharityCause.Value,catalogue),
            CharityDonationType.CharityEvent,show.ScheduleUID,rows,eligibleWorkerUIDs,companyEvaluator,workerEvaluator);
    }

    private static CharityResult Complete(int uid,int companyUID,CompanySize size,decimal amount,decimal funds,
        DateOnly date,CharityCauseDefinition cause,CharityDonationType type,int? scheduleUID,
        IReadOnlyList<CharityHistoryEntry> history,IEnumerable<int> eligibleWorkerUIDs,
        Func<CharityEffectContext,CharityCompanyEffects> companyEvaluator,
        Func<CharityEffectContext,int,CharityWorkerReaction> workerEvaluator)
    {
        if(uid<=0||history.Any(h=>h.UID==uid)||!Enum.IsDefined(size)||
            history.Any(h=>h.CompanyUID==companyUID&&h.DonationDate>date))
            throw new InvalidOperationException("Invalid or duplicate contribution identity/date.");
        var context=new CharityEffectContext(companyUID,size,funds,amount,cause,type,date,
            Array.AsReadOnly(history.Where(h=>h.CompanyUID==companyUID).ToArray()));
        // Final evaluators receive complete previous contribution history, including charity events.
        // No invented diminishing-return, morale, relationship or reputation formula.
        var effects=amount==0m?default:companyEvaluator(context);
        ValidateBenefit(effects.PrestigeChange,cause,CharityBenefit.Prestige);
        ValidateBenefit(effects.FanLoyaltyChange,cause,CharityBenefit.FanLoyalty);
        ValidateBenefit(effects.LockerRoomChange,cause,CharityBenefit.LockerRoomAtmosphere);
        var reactions=new List<CharityWorkerReaction>();
        if(amount>0m&&(cause.PotentialBenefits&(CharityBenefit.WorkerMorale|CharityBenefit.Relationships))!=0)
        {
            foreach(int worker in eligibleWorkerUIDs.Distinct())
            {
                if(worker<=0)throw new ArgumentException("Invalid worker identity.");
                var reaction=workerEvaluator(context,worker);
                if(reaction.WorkerUID!=worker)throw new InvalidOperationException("Reaction worker mismatch.");
                ValidateBenefit(reaction.MoraleChange,cause,CharityBenefit.WorkerMorale);
                ValidateBenefit(reaction.RelationshipChange,cause,CharityBenefit.Relationships);
                if(reaction.MoraleChange>0m||reaction.RelationshipChange>0m) reactions.Add(reaction);
            }
        }
        var entry=new CharityHistoryEntry(uid,companyUID,date,amount,cause.Code,type,scheduleUID,
            effects.PrestigeChange,effects.FanLoyaltyChange,effects.LockerRoomChange);
        return new(entry,funds-amount,reactions.AsReadOnly());
    }

    private static void ValidateBenefit(decimal change,CharityCauseDefinition cause,CharityBenefit benefit)
    {
        if(change<0m||change>0m&&!cause.PotentialBenefits.HasFlag(benefit))
            throw new InvalidOperationException("Benefit is not applicable to the selected charitable cause.");
    }

    // The news system decides significance from actual donation and public profile; no automatic article.
    public static CharityNews? CreateNews(CharityHistoryEntry entry,CharityCauseDefinition cause,string companyName,
        bool significant)
    {
        if(!significant||entry.DonationAmount<=0m)return null;
        if(entry.CharityCause!=cause.Code)throw new ArgumentException("Cause mismatch.");
        string money=entry.DonationAmount.ToString("C",System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        string source=entry.DonationType==CharityDonationType.CharityEvent?" following its recently held charity wrestling event":"";
        return new($"{companyName} Donates {money} to {cause.Name}",
            $"{companyName} has made a charitable contribution of {money} towards {cause.Name.ToLowerInvariant()}{source}.");
    }

    public static IReadOnlyList<CharityWorkerEmail> CreateWorkerEmails(CharityResult result,CharityCauseDefinition cause,
        Func<int,string> workerName)
    {
        if(result.Entry.CharityCause!=cause.Code)throw new ArgumentException("Cause mismatch.");
        return Array.AsReadOnly(result.WorkerReactions.Where(r=>r.Meaningful&&(r.MoraleChange>0m||r.RelationshipChange>0m))
            .Select(r=>
            {
                string name=workerName(r.WorkerUID);
                string effect=r.MoraleChange>0m?" The contribution has had a positive effect on their morale.":"";
                return new CharityWorkerEmail(r.WorkerUID,$"{name} Appreciates Charitable Contribution",
                    $"{name} has expressed appreciation for the company's recent charitable donation towards {cause.Name.ToLowerInvariant()}.{effect}");
            }).ToArray());
    }
}
