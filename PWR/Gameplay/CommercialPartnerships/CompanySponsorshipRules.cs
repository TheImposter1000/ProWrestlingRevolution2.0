using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Venues;

namespace PWR.Gameplay.CommercialPartnerships;

// Separate company agreement system. Only the CommercialBrand definition/significance is shared
// with Worker Endorsements. No worker endorsement records participate in any restrictions.
public enum SponsorshipType : byte { CorporatePartner=0, VenueNamingRights=1 }
public enum SponsorshipStatus : byte { Active=0, Expired=1, Terminated=2, Scheduled=3 }
public enum SponsorshipTerminationReason : byte { None=0, VoluntaryCompanyTermination=1,
    CommercialBrandTermination=2, CompanyBankruptcy=3, VenueSale=4 }
public sealed record CompanySponsorship(int UID,int CompanyUID,int BrandUID,EndorsementSignificance Significance,
    SponsorshipType Type,decimal AnnualValue,DateOnly StartDate,DateOnly ExpiryDate,int? VenueUID,
    string? OriginalVenueName,string? SponsoredVenueName,SponsorshipStatus Status,
    DateOnly? TerminationDate=null,SponsorshipTerminationReason? TerminationReason=null,
    decimal TerminationPenalty=0m,int? PreviousAgreementUID=null);
public sealed record SponsorshipProposal(int CompanyUID,int BrandUID,SponsorshipType Type,int DurationMonths,
    decimal AnnualValue,DateOnly StartDate,int? VenueUID=null,string? SponsoredVenueName=null,
    int? PreviousAgreementUID=null);
public sealed record SponsorshipDecisionRequest(int DecisionUID,SponsorshipProposal Proposal,bool BrandInitiated);
public sealed record SponsorshipAnnouncement(string Headline,string PublicBody,string PrivateBody);
public sealed record SponsorshipSigning(CompanySponsorship Agreement,SponsorshipAnnouncement Announcement);
public sealed record SponsorshipExpiryNotice(int AgreementUID,int CompanyUID,string Message);
public sealed record SponsorshipPayment(int AgreementUID,int CompanyUID,DateOnly ProcessingMonth,decimal Amount);
public sealed record SponsorshipTermination(CompanySponsorship Agreement,decimal FundsAfter);
public sealed record VenueSaleSponsorshipResult(IReadOnlyList<CompanySponsorship> Agreements,decimal FundsAfter);
public sealed record SponsorshipValuationContext(CommercialBrand Brand,SponsorshipProposal Proposal,CompanySize Size,
    decimal Popularity,decimal Prestige,decimal Funds,bool FinanciallyStable,int? VenueCapacity,int? VenueUseFrequency);

public static class CompanySponsorshipRules
{
    // TODO(PWR-SP-01): Reconcile proposed company sponsorship schema and brand history references in both MDBs.
    // TODO(PWR-SP-02): Finalize commercial willingness, valuation multipliers, negotiations and AI decisions.
    // TODO(PWR-SP-03): Finalize partial months, rounding, billing order and durable payment checkpoints.
    // TODO(PWR-SP-04): Finalize remaining-value proration, venue sale penalties and future renewal cancellation.
    // TODO(PWR-SP-05): Integrate venue name projection, original-name edits, historical show snapshots and sale.
    // TODO(PWR-SP-06): Integrate existing Decisions Awaiting a Response, Assistant, News and Mail;
    // Business Management Sponsorships button, not Investments. Confirm Assistant category/type mapping.
    // TODO(PWR-SP-07): Wire starting agreements, status transitions and atomic financial/history persistence.

    public static bool FeatureAvailable(CompanySize size)=>size is CompanySize.Regional or CompanySize.National
        or CompanySize.Continental or CompanySize.International or CompanySize.Global;
    public static IReadOnlyList<int> Durations(SponsorshipType type)=>type switch
    {
        SponsorshipType.CorporatePartner=>Array.AsReadOnly(new[]{6,12,24,36,48,60}),
        SponsorshipType.VenueNamingRights=>Array.AsReadOnly(new[]{12,24,36,60,120,240}),
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    public static decimal BaseAnnualValue(EndorsementSignificance significance)=>significance switch
    {
        EndorsementSignificance.Minor=>25_000m,EndorsementSignificance.Moderate=>100_000m,
        EndorsementSignificance.Significant=>500_000m,EndorsementSignificance.Major=>2_500_000m,
        EndorsementSignificance.Landmark=>10_000_000m,_=>throw new ArgumentOutOfRangeException(nameof(significance))
    };
    public static decimal MonthlyPayment(decimal annualValue)
    {
        if(annualValue<0m)throw new ArgumentOutOfRangeException(nameof(annualValue));
        return annualValue/12m;
    }
    public static decimal TotalValue(decimal annualValue,int months)
    {
        if(annualValue<0m||months<=0)throw new ArgumentOutOfRangeException(nameof(months));
        return annualValue*months/12m;
    }
    public static int ContractMonths(CompanySponsorship a)=>
        Durations(a.Type).Single(m=>a.StartDate.AddMonths(m)==a.ExpiryDate);
    public static decimal TotalValue(CompanySponsorship a)=>TotalValue(a.AnnualValue,ContractMonths(a));

    public static bool HighSignificance(EndorsementSignificance s)=>
        s is EndorsementSignificance.Major or EndorsementSignificance.Landmark;
    public static DateOnly EffectiveEnd(CompanySponsorship a)=>
        a.TerminationDate.HasValue&&a.TerminationDate.Value<a.ExpiryDate?a.TerminationDate.Value:a.ExpiryDate;
    private static bool ReservesRights(CompanySponsorship a)=>
        a.Status is SponsorshipStatus.Active or SponsorshipStatus.Scheduled;
    public static bool Active(CompanySponsorship a,DateOnly date)=>
        ReservesRights(a)&&date>=a.StartDate&&date<EffectiveEnd(a);
    public static bool Overlaps(CompanySponsorship a,DateOnly start,DateOnly end)=>
        ReservesRights(a)&&a.StartDate<end&&start<EffectiveEnd(a);
    public static bool InRenewalWindow(CompanySponsorship a,DateOnly date)=>
        Active(a,date)&&a.ExpiryDate.DayNumber-date.DayNumber<=30;

    // Check all overlapping intervals, including signed future renewals. Count simultaneous high
    // significance agreements at interval boundaries rather than counting nonoverlapping deals twice.
    public static bool RightsAvailable(CompanySponsorship proposed,IEnumerable<CompanySponsorship> history)
    {
        var rows=history.Where(a=>a.UID!=proposed.UID&&Overlaps(a,proposed.StartDate,proposed.ExpiryDate)).ToArray();
        if(rows.Any(a=>a.BrandUID==proposed.BrandUID&&a.CompanyUID!=proposed.CompanyUID))return false;
        // Same company may hold more than one agreement with a brand, subject to the other limits.
        if(proposed.Type==SponsorshipType.VenueNamingRights&&rows.Any(a=>
            a.Type==SponsorshipType.VenueNamingRights&&a.VenueUID==proposed.VenueUID))return false;
        if(!HighSignificance(proposed.Significance))return true;
        var high=rows.Where(a=>a.CompanyUID==proposed.CompanyUID&&HighSignificance(a.Significance)).ToArray();
        return high.Select(a=>a.StartDate>proposed.StartDate?a.StartDate:proposed.StartDate)
            .Append(proposed.StartDate).Distinct()
            .All(d=>high.Count(a=>a.StartDate<=d&&EffectiveEnd(a)>d)<2);
    }

    public static bool HasReplacement(CompanySponsorship a,IEnumerable<CompanySponsorship> history)=>
        history.Any(h=>h.PreviousAgreementUID==a.UID&&ReservesRights(h)&&h.StartDate==a.ExpiryDate);

    public static bool CanNegotiate(CompanySize size,bool brandWilling,CompanySponsorship? previous,
        DateOnly date,IEnumerable<CompanySponsorship> history)=>
        brandWilling&&(previous is null?FeatureAvailable(size):
            InRenewalWindow(previous,date)&&!HasReplacement(previous,history));

    // Valuation is supplied by the future negotiated commercial policy, not a fixed cap or floor.
    public static decimal EvaluateAnnualOffer(SponsorshipValuationContext context,
        Func<SponsorshipValuationContext,decimal> evaluator)
    {
        if(context.Brand.UID!=context.Proposal.BrandUID||!WorkerEndorsementRules.ValidBrand(context.Brand)||
            context.Popularity is <0m or >100m||context.Prestige is <0m or >100m||
            context.Proposal.Type==SponsorshipType.VenueNamingRights&&
                (!context.VenueCapacity.HasValue||context.VenueCapacity<=0||!context.VenueUseFrequency.HasValue||context.VenueUseFrequency<0))
            throw new ArgumentException("Invalid sponsorship valuation context.");
        var value=evaluator(context);
        if(value<=0m)throw new InvalidOperationException("Negotiated annual value must be positive.");
        return value;
    }

    // Both initiators use the same proposal. This is a payload for the existing pending-decision
    // system, not an independent decision list or an email acceptance action.
    public static SponsorshipDecisionRequest RequestApproval(int decisionUID,SponsorshipProposal proposal,bool brandInitiated)
    {
        if(decisionUID<=0||proposal.CompanyUID<=0||proposal.BrandUID<=0||proposal.AnnualValue<=0m||
            !Durations(proposal.Type).Contains(proposal.DurationMonths))
            throw new ArgumentException("Invalid sponsorship decision.");
        return new(decisionUID,proposal,brandInitiated);
    }

    private static CompanySponsorship Build(int uid,SponsorshipProposal p,CommercialBrand brand,
        DateOnly date,NamedVenue? venue,IEnumerable<VenueOwnership> owners)
    {
        if(uid<=0||p.CompanyUID<=0||brand.UID!=p.BrandUID||!WorkerEndorsementRules.ValidBrand(brand)||
            p.AnnualValue<=0m||!Durations(p.Type).Contains(p.DurationMonths))
            throw new ArgumentException("Invalid sponsorship terms.");
        string? original=null;
        if(p.Type==SponsorshipType.VenueNamingRights)
        {
            if(venue is null||p.VenueUID!=venue.UID||string.IsNullOrWhiteSpace(p.SponsoredVenueName)||
                string.IsNullOrWhiteSpace(venue.Name)||
                VenueInvestmentRules.ActiveOwnership(venue.UID,date,owners)?.CompanyUID!=p.CompanyUID)
                throw new InvalidOperationException("Naming rights require a venue owned by the contracting company.");
            original=venue.Name;
        }
        else if(p.VenueUID.HasValue||p.SponsoredVenueName is not null)
            throw new ArgumentException("Corporate partnerships have no venue naming terms.");
        return new(uid,p.CompanyUID,p.BrandUID,brand.Significance,p.Type,p.AnnualValue,p.StartDate,
            p.StartDate.AddMonths(p.DurationMonths),p.VenueUID,original,p.SponsoredVenueName,
            p.StartDate>date?SponsorshipStatus.Scheduled:SponsorshipStatus.Active,
            PreviousAgreementUID:p.PreviousAgreementUID);
    }

    // Player decisions must be resolved in the shared Decisions Awaiting a Response workflow.
    // AI uses the same terms and rights validation, but no pending player decision.
    public static SponsorshipSigning Sign(int uid,SponsorshipProposal p,CommercialBrand brand,CompanySize size,
        DateOnly date,bool brandWilling,bool playerControlled,bool decisionApproved,string companyName,
        NamedVenue? venue,IEnumerable<VenueOwnership> owners,IEnumerable<CompanySponsorship> history)
    {
        var rows=history.ToArray();
        var previous=p.PreviousAgreementUID.HasValue?rows.SingleOrDefault(a=>a.UID==p.PreviousAgreementUID):null;
        if(rows.Any(a=>a.UID==uid)||playerControlled&&!decisionApproved||
            p.PreviousAgreementUID.HasValue&&previous is null||
            !CanNegotiate(size,brandWilling,previous,date,rows)||
            (previous is null?p.StartDate!=date:
                previous.CompanyUID!=p.CompanyUID||previous.BrandUID!=p.BrandUID||previous.Type!=p.Type||
                previous.VenueUID!=p.VenueUID||p.StartDate!=previous.ExpiryDate))
            throw new InvalidOperationException("Sponsorship cannot be finalized.");
        var agreement=Build(uid,p,brand,date,venue,owners);
        if(!RightsAvailable(agreement,rows))throw new InvalidOperationException("Sponsorship rights conflict.");
        return new(agreement,CreateAnnouncement(agreement,brand.Name,companyName));
    }

    // Starting agreements are imported as data, not signed again. No announcements, negotiation
    // requests or financial grant on initialization. Validate the authoritative editor data first.
    public static CompanySponsorship PreserveStartingAgreement(CompanySponsorship agreement,DateOnly date)=>
        ProcessDate(agreement,date);

    public static CompanySponsorship ProcessDate(CompanySponsorship a,DateOnly date)
    {
        if(!ReservesRights(a))return a;
        if(date>=a.ExpiryDate)return a with {Status=SponsorshipStatus.Expired};
        if(date>=a.StartDate&&a.Status==SponsorshipStatus.Scheduled)return a with {Status=SponsorshipStatus.Active};
        return a;
    }

    // Use original venue record as identity and derive the display name from rights applicable at
    // the requested date. Completed shows must snapshot that name; no new venue or UID.
    public static string VenueName(NamedVenue venue,DateOnly date,IEnumerable<CompanySponsorship> history)
    {
        var rights=history.Where(a=>a.Type==SponsorshipType.VenueNamingRights&&a.VenueUID==venue.UID&&
            date>=a.StartDate&&date<EffectiveEnd(a)).ToArray();
        if(rights.Length>1)throw new InvalidOperationException("Overlapping venue naming rights.");
        return rights.SingleOrDefault()?.SponsoredVenueName??venue.Name;
    }

    // Partial month policy supplies the fraction of each agreement's monthly entitlement earned
    // in this billing period. The caller must reconcile predecessor/successor boundary and paid
    // history. No change in payment from current commercial performance.
    public static SponsorshipPayment? ProcessMonth(CompanySponsorship a,DateOnly month,
        IEnumerable<SponsorshipPayment> existing,Func<CompanySponsorship,DateOnly,decimal> earnedFraction)
    {
        if(month.Day!=1)throw new ArgumentException("Supply first day of billing month.");
        var rows=existing.Where(p=>p.AgreementUID==a.UID).ToArray();
        if(rows.Any(p=>p.ProcessingMonth==month)||a.StartDate>=month.AddMonths(1)||
            EffectiveEnd(a)<=month)return null;
        decimal fraction=earnedFraction(a,month);
        if(fraction is <0m or >1m)throw new InvalidOperationException("Invalid monthly entitlement.");
        decimal paid=rows.Sum(p=>p.Amount);
        decimal remaining=TotalValue(a)-paid;
        if(remaining<0m)throw new InvalidOperationException("Payments exceed contract value.");
        decimal amount=Math.Min(remaining,MonthlyPayment(a.AnnualValue)*fraction);
        return new(a.UID,a.CompanyUID,month,amount);
    }
    public static decimal TotalSponsorshipIncome(decimal automaticIncome,IEnumerable<SponsorshipPayment> negotiated)
    {
        if(automaticIncome<0m)throw new ArgumentOutOfRangeException(nameof(automaticIncome));
        var rows=negotiated.ToArray();
        if(rows.Any(p=>p.Amount<0m)||rows.Select(p=>(p.AgreementUID,p.ProcessingMonth)).Distinct().Count()!=rows.Length)
            throw new InvalidOperationException("Duplicate or invalid sponsorship payment.");
        return automaticIncome+rows.Sum(p=>p.Amount);
    }

    // Exact partial-month remaining value is deferred. Whole-month example uses MonthlyPayment
    // times remaining months; the penalty is fixed at 25% of the approved remaining value.
    public static decimal VoluntaryPenalty(CompanySponsorship a,decimal remainingContractValue)
    {
        if(remainingContractValue<0m||remainingContractValue>TotalValue(a))
            throw new ArgumentOutOfRangeException(nameof(remainingContractValue));
        return remainingContractValue*.25m;
    }

    public static SponsorshipTermination Terminate(CompanySponsorship a,DateOnly date,
        SponsorshipTerminationReason reason,decimal funds,decimal approvedRemainingValue,
        bool approvedBrandScandal,bool bankruptcy,decimal approvedVenueSalePenalty)
    {
        if(!Active(a,date)&&!(a.Status==SponsorshipStatus.Scheduled&&date<a.StartDate&&
            reason is SponsorshipTerminationReason.VenueSale or SponsorshipTerminationReason.CompanyBankruptcy))
            throw new InvalidOperationException("Agreement is not terminable.");
        decimal penalty=reason switch
        {
            SponsorshipTerminationReason.VoluntaryCompanyTermination=>VoluntaryPenalty(a,approvedRemainingValue),
            SponsorshipTerminationReason.CommercialBrandTermination when approvedBrandScandal=>0m,
            SponsorshipTerminationReason.CompanyBankruptcy when bankruptcy=>0m,
            SponsorshipTerminationReason.VenueSale when a.Type==SponsorshipType.VenueNamingRights&&approvedVenueSalePenalty>=0m=>approvedVenueSalePenalty,
            _=>throw new InvalidOperationException("Termination condition not satisfied.")
        };
        return new(a with {Status=SponsorshipStatus.Terminated,TerminationDate=date,
            TerminationReason=reason,TerminationPenalty=penalty},funds-penalty);
    }

    // Called as part of the existing venue sale transaction. Also cancel signed future naming
    // rights so a sold venue cannot acquire a sponsored name later. Penalty policy remains supplied.
    public static VenueSaleSponsorshipResult OnVenueSale(VenueInvestmentResult sale,
        IEnumerable<CompanySponsorship> agreements,Func<CompanySponsorship,decimal> penaltyEvaluator)
    {
        if(sale.Transaction.TransactionType!=VenueInvestmentType.Sale||
            sale.Ownership.OwnershipEndDate!=sale.Transaction.TransactionDate)
            throw new ArgumentException("Expected a completed venue sale.");
        decimal funds=sale.FundsAfter;
        var date=sale.Transaction.TransactionDate;
        var rows=agreements.Select(a=>
        {
            if(a.VenueUID!=sale.Venue.UID||a.CompanyUID!=sale.Ownership.CompanyUID||
                a.Type!=SponsorshipType.VenueNamingRights||!ReservesRights(a)||date>=a.ExpiryDate)return a;
            var ended=Terminate(a,date,SponsorshipTerminationReason.VenueSale,funds,0m,false,false,penaltyEvaluator(a));
            funds=ended.FundsAfter;
            return ended.Agreement;
        }).ToArray();
        return new(Array.AsReadOnly(rows),funds);
    }

    public static IReadOnlyList<SponsorshipExpiryNotice> ExpiryNotices(int companyUID,DateOnly date,
        IEnumerable<CompanySponsorship> agreements,Func<int,string> brandName)
    {
        var rows=agreements.ToArray();
        return Array.AsReadOnly(rows.Where(a=>a.CompanyUID==companyUID&&InRenewalWindow(a,date)&&!HasReplacement(a,rows))
            .Select(a=>new SponsorshipExpiryNotice(a.UID,a.CompanyUID,
                $"The {brandName(a.BrandUID)} {TypeName(a.Type)} agreement expires on {a.ExpiryDate:dd MMMM yyyy}.")).ToArray());
    }

    private static string TypeName(SponsorshipType type)=>type==SponsorshipType.CorporatePartner?"corporate partnership":"venue naming rights";
    private static string DurationText(int months)=>months switch
    {
        6=>"six month",12=>"one year",24=>"two year",36=>"three year",48=>"four year",60=>"five year",
        120=>"ten year",240=>"twenty year",_=>throw new ArgumentOutOfRangeException(nameof(months))
    };
    public static SponsorshipAnnouncement CreateAnnouncement(CompanySponsorship a,string brandName,string companyName)
    {
        var duration=DurationText(ContractMonths(a));
        var start=a.PreviousAgreementUID.HasValue?$" The new agreement begins on {a.StartDate:dd MMMM yyyy}.":"";
        string headline=a.Type==SponsorshipType.CorporatePartner?$"{companyName} Signs {brandName} Partnership":
            $"{a.OriginalVenueName} Renamed";
        string publicBody=$"{companyName} has signed a {duration} {TypeName(a.Type)} agreement with {brandName}.";
        if(a.Type==SponsorshipType.VenueNamingRights)
            publicBody+=$" The company's arena will be known as the {a.SponsoredVenueName}"+(a.PreviousAgreementUID.HasValue?$" from {a.StartDate:dd MMMM yyyy}.":".");
        publicBody+=start;
        var culture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        string privateBody=publicBody+$" The agreement is worth {TotalValue(a).ToString("C",culture)} in total, with the company receiving {MonthlyPayment(a.AnnualValue).ToString("C",culture)} per month throughout its duration.";
        return new(headline,publicBody,privateBody);
    }
}
