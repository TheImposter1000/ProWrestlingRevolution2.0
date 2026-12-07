using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.Alliances;

// Domain geography/product concepts; actual existing checkbox columns are mapped at persistence.
public enum AllianceArea { UnitedStates,Canada,Mexico,BritishIsles,Europe,Japan,India,Oceania,SouthAmerica,Africa,ContinentalAsia }
public enum AllianceProduct { Traditional,Mainstream,Comedy,Cult,Risque,Modern,Realism,HyperRealism,Hardcore,LuchaLibre,Pure,Daredevil }
public enum AllianceGender { MenOnly,WomenOnly,IntegratedDivision }
public enum AlliancePhase { AM,PM }
public enum AllianceDeparture { Voluntary,OrdinaryRemoval,CompanyClosure,AllianceDissolution }
public enum PublicDevelopment { SizeIncrease,SizeDecrease,FinancialDifficulties,Bankruptcy,MajorScandal,CommercialSuccess }
public sealed record AllianceTypes(bool Public,bool Consortium,bool Bordered,bool Territorial,bool Protective,bool Trading);
public sealed record AllianceEligibility(IReadOnlySet<AllianceArea> Areas,IReadOnlySet<CompanySize> Sizes,
    IReadOnlySet<AllianceProduct> Products,IReadOnlySet<AllianceGender> Genders);
public sealed record AllianceDefinition(int UID,string Name,string Logo,string Backdrop,string Profile,
    DateOnly Founded,DateOnly? Closed,int MaxMembers,bool Active,AllianceTypes Types,AllianceEligibility Eligibility);
public sealed record AllianceCompany(int UID,AllianceArea HomeArea,int HomeRegion,CompanySize Size);
public sealed record AllianceMembership(int UID,string RecordName,int Alliance,int Company,bool PermanentMember,
    bool CurrentMember,DateOnly Joined,DateOnly? Departed);
public sealed record AllianceClosure(AllianceDefinition Alliance,IReadOnlyList<AllianceMembership> Memberships);
public readonly record struct ConsortiumAllocation(int CompanyUID,decimal OriginalResult,decimal AdjustedResult,decimal Transfer);
public readonly record struct PublicAllianceEffect(int CompanyUID,decimal PrestigeChange,decimal MomentumChange);
public sealed record AllianceLoan(int WorkerUID,int LendingCompanyUID,int BorrowingCompanyUID,
    DateOnly StartsOn,DateOnly ExpiresOn,int AppearancesLeft,decimal AppearanceFee,decimal AdministrationFee);
public sealed record AllianceTitleLoan(int AllianceUID,int TitleUID,int? HolderWorkerUID,int CompanyUID,int ScheduleUID);
public static class AllianceRules
{
    // TODO(PWR-AL-01): Verify original tblAlliance/tblAllianceMembership fields, Eligible* mappings and pre-alliance assignment.
    // TODO(PWR-AL-02): Finalize Product appeal eligibility and gender mapping.
    // TODO(PWR-AL-03): Finalize Public effects, significance and severity weighting.
    // TODO(PWR-AL-04): Finalize consortium accounting order (including child consolidation) and currency residual allocation.
    // TODO(PWR-AL-05): Finalize membership applications, invitations, AI decisions and permanent/predetermined exceptions.
    // TODO(PWR-AL-06): Integrate appearance eligibility/contract and fee timing, title loan and monthly holder checks.
    // TODO(PWR-AL-07): Connect AM/PM navigation, scheduling, venue reservations, history and transactional persistence.

    public static bool CanAccessManagement(AlliancePhase phase)=>phase==AlliancePhase.AM;
    public static bool ValidMembershipLimit(int limit)=>limit==0||limit is >=2 and <=10;
    public static bool Operational(AllianceDefinition alliance,DateOnly date)=>
        alliance.Active&&date>=alliance.Founded&&(!alliance.Closed.HasValue||date<alliance.Closed.Value);

    public static bool OrdinaryEligibility(AllianceDefinition alliance,AllianceCompany company,
        bool productMatches,bool genderMatches)=>
        alliance.Eligibility.Areas.Contains(company.HomeArea)&&alliance.Eligibility.Sizes.Contains(company.Size)&&
        productMatches&&genderMatches;

    public static bool HasActiveMembership(int companyUID,IEnumerable<AllianceMembership> memberships,
        IReadOnlySet<int> activeAllianceUIDs)=>
        memberships.Any(m=>m.Company==companyUID&&m.CurrentMember&&activeAllianceUIDs.Contains(m.Alliance));

    public static bool CanJoin(AllianceDefinition alliance,AllianceCompany company,DateOnly date,
        IEnumerable<AllianceMembership> memberships,IReadOnlySet<int> activeAllianceUIDs,
        bool productMatches,bool genderMatches,bool predeterminedDebut)
    {
        var rows=memberships.ToArray();
        if(!Operational(alliance,date)||!ValidMembershipLimit(alliance.MaxMembers)||
            HasActiveMembership(company.UID,rows,activeAllianceUIDs)||
            rows.Any(m=>m.Alliance==alliance.UID&&m.Company==company.UID&&m.CurrentMember))return false;
        // Predetermined debut bypasses ordinary eligibility; capacity remains an explicit review item.
        if(predeterminedDebut)return true;
        return (alliance.MaxMembers==0||rows.Where(m=>m.Alliance==alliance.UID&&m.CurrentMember)
            .Select(m=>m.Company).Distinct().Count()<alliance.MaxMembers)&&
            OrdinaryEligibility(alliance,company,productMatches,genderMatches);
    }

    public static AllianceMembership Join(int uid,string recordName,AllianceDefinition alliance,AllianceCompany company,
        DateOnly date,IEnumerable<AllianceMembership> memberships,IReadOnlySet<int> activeAllianceUIDs,
        bool productMatches,bool genderMatches,bool predeterminedDebut,bool permanentMember)
    {
        var rows=memberships.ToArray();
        if(uid<=0||rows.Any(m=>m.UID==uid)||!CanJoin(alliance,company,date,rows,activeAllianceUIDs,
            productMatches,genderMatches,predeterminedDebut))
            throw new InvalidOperationException("Membership cannot be established.");
        return new(uid,recordName,alliance.UID,company.UID,permanentMember,true,date,null);
    }

    public static bool CanDepart(AllianceMembership membership,AllianceDeparture reason)=>
        membership.CurrentMember&&Enum.IsDefined(reason)&&(!membership.PermanentMember||
            reason is AllianceDeparture.CompanyClosure or AllianceDeparture.AllianceDissolution);

    public static AllianceMembership Depart(AllianceMembership membership,DateOnly date,AllianceDeparture reason)
    {
        if(!CanDepart(membership,reason)||date<membership.Joined)
            throw new InvalidOperationException("Membership cannot end by this action.");
        return membership with {CurrentMember=false,Departed=date};
    }

    public static AllianceClosure Dissolve(AllianceDefinition alliance,DateOnly date,IEnumerable<AllianceMembership> memberships)
    {
        if(!Operational(alliance,date))throw new InvalidOperationException("Alliance is not active.");
        return new(alliance with {Active=false,Closed=date},Array.AsReadOnly(memberships.Select(m=>
            m.Alliance==alliance.UID&&m.CurrentMember?Depart(m,date,AllianceDeparture.AllianceDissolution):m).ToArray()));
    }

    // Members' established home regions/areas are supplied from Geography; combine all enabled restrictions.
    public static bool CanHoldShow(AllianceTypes types,AllianceCompany company,AllianceArea hostArea,int hostRegion,
        IEnumerable<AllianceCompany> currentMembers)
    {
        if(types.Territorial&&hostRegion!=company.HomeRegion)return false;
        foreach(var other in currentMembers.Where(m=>m.UID!=company.UID))
        {
            if(types.Bordered&&hostArea==other.HomeArea&&hostArea!=company.HomeArea)return false;
            if(types.Protective&&hostRegion==other.HomeRegion&&hostRegion!=company.HomeRegion)return false;
        }
        return true;
    }

    // Equal distribution, not another posting of the original profit. Deterministic cent residual
    // goes to the earliest sorted company IDs; review accounting convention before integration.
    public static IReadOnlyList<ConsortiumAllocation> DistributeMonthly(AllianceTypes types,
        IReadOnlyDictionary<int,decimal> monthlyResults)
    {
        var rows=monthlyResults.OrderBy(p=>p.Key).ToArray();
        if(rows.Length==0)return Array.Empty<ConsortiumAllocation>();
        if(rows.Any(r=>decimal.Round(r.Value,2)!=r.Value))throw new ArgumentException("Supply currency amounts rounded to cents.");
        if(!types.Consortium)return Array.AsReadOnly(rows.Select(r=>new ConsortiumAllocation(r.Key,r.Value,r.Value,0m)).ToArray());
        var total=rows.Sum(r=>r.Value);
        var equal=decimal.Floor(total*100m/rows.Length)/100m;
        var remainder=total-equal*rows.Length;
        return Array.AsReadOnly(rows.Select((r,i)=>
        {
            decimal share=equal+(i<remainder*100m?.01m:0m);
            return new ConsortiumAllocation(r.Key,r.Value,share,share-r.Value);
        }).ToArray());
    }

    public static IReadOnlyList<PublicAllianceEffect> PublicEffects(AllianceTypes types,int affectedCompanyUID,
        PublicDevelopment development,IEnumerable<int> memberUIDs,Func<int,PublicDevelopment,(decimal Prestige,decimal Momentum)> evaluator)
    {
        if(!types.Public)return Array.Empty<PublicAllianceEffect>();
        return Array.AsReadOnly(memberUIDs.Distinct().Where(id=>id!=affectedCompanyUID).Select(id=>
        {
            var effect=evaluator(id,development);
            return new PublicAllianceEffect(id,effect.Prestige,effect.Momentum);
        }).ToArray());
    }

    public static decimal LoanAdministrationFee(decimal standardAppearanceFee)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(standardAppearanceFee);
        return Math.Max(20m,decimal.Ceiling(standardAppearanceFee*.25m/10m)*10m);
    }

    public static bool CanRequestLoan(AllianceTypes types,bool bothCurrentMembers,bool distinctCompanies,
        bool workerEligible,bool contractAllows,bool available)=>
        types.Trading&&bothCurrentMembers&&distinctCompanies&&workerEligible&&contractAllows&&available;

    public static AllianceLoan CreateLoan(AllianceTypes types,int workerUID,int lender,int borrower,DateOnly date,
        decimal standardAppearanceFee,bool bothCurrentMembers,bool workerEligible,bool contractAllows,bool available)
    {
        if(!CanRequestLoan(types,bothCurrentMembers,lender!=borrower,workerEligible,contractAllows,available))
            throw new InvalidOperationException("Alliance loan is not eligible.");
        return new(workerUID,lender,borrower,date,date.AddMonths(2),1,standardAppearanceFee,LoanAdministrationFee(standardAppearanceFee));
    }

    public static bool LoanAvailable(AllianceLoan loan,DateOnly date,bool workerAvailable,bool contractAllows)=>
        loan.AppearancesLeft==1&&date>=loan.StartsOn&&date<loan.ExpiresOn&&workerAvailable&&contractAllows;

    public static AllianceLoan ConsumeLoan(AllianceLoan loan,DateOnly date,bool workerAvailable,bool contractAllows)=>
        LoanAvailable(loan,date,workerAvailable,contractAllows)?loan with {AppearancesLeft=0}:
        throw new InvalidOperationException("Loan cannot be used.");

    public static bool CanRequestChampionship(AlliancePhase phase,bool currentMember,bool allianceOwnsTitle,
        bool holderAvailableAndEligible)=>phase==AlliancePhase.PM&&currentMember&&allianceOwnsTitle&&holderAvailableAndEligible;

    public static bool ShouldVacateAllianceTitle(bool hasHolder,bool contractualRestrictionsPreventFutureDefences)=>
        hasHolder&&contractualRestrictionsPreventFutureDefences;
}
