using PWR.Gameplay.Alliances;
using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.CompanyRelationships;

public enum TemporaryAssignmentType { AppearanceLoan,DurationLoan,AllianceLoan,Excursion,Developmental }
public enum TemporaryAssignmentStatus { Scheduled,Active,Completed,Transferred,ExceptionalEnd }
public enum TemporaryCompensationType { PerAppearance,OriginalBaseWages,ReceivingCompanyWages,SendingCompanyContract }
public enum DurationLoanOption : byte { OneMonth=1,ThreeMonths,SixMonths,NineMonths,OneYear }
public enum ExcursionOption : byte { SixMonths=1,OneYear,EighteenMonths,TwoYears,ThirtyMonths,ThreeYears }
public sealed record TalentContract<TTerms>(RosterContract<TTerms> Contract,DateOnly ExpirationDate,decimal MonthlyBaseWage,decimal PayPerAppearance);
public sealed record TemporaryTalentAssignment(int UID,int WorkerUID,int ContractUID,int SendingCompanyUID,int ReceivingCompanyUID,
    TemporaryAssignmentType AssignmentType,DateOnly StartDate,DateOnly? ExpirationDate,int AgreedAppearances,int CompletedAppearances,
    decimal CompensationAmount,TemporaryCompensationType CompensationType,int? OriginalBaseLocation,
    TemporaryAssignmentStatus Status,int? PreviousAssignmentUID=null,DateOnly? ActualEndDate=null)
{
    public int RemainingAppearances=>AgreedAppearances-CompletedAppearances;
}
public sealed record LoanAppearance(int AssignmentUID,int ScheduleUID,DateOnly Date);
public sealed record AppearanceCompletion(TemporaryTalentAssignment Assignment,LoanAppearance Appearance,decimal WorkerPayment);
public sealed record AssignmentWages(int PayerCompanyUID,decimal BaseWages);
public sealed record AssignmentDepartureNotice(int AssignmentUID,int CompanyUID,int WorkerUID,string Message);
public sealed record DevelopmentalTermination(int RelationshipUID,int SendingCompanyUID,int ReceivingCompanyUID,DateOnly NoticeDate,DateOnly EffectiveDate);
public sealed record AssignmentReturn<TTerms>(TemporaryTalentAssignment Assignment,RosterContract<TTerms> Contract,int? RestoreBaseLocation);

public static class TemporaryTalentRules
{
    // TODO(PWR-CR-07): Reconcile existing loans/excursions/developmental records with shared assignment schema.
    // TODO(PWR-CR-08): Approve duration options, compensation details, partial-month wages and availability conflicts.
    // TODO(PWR-CR-09): Finalize excursion consent, country mappings, temporary geographical restoration and compensation.
    // TODO(PWR-CR-10): Finalize developmental agreement notice, shared callup processing and closure handling.
    // TODO(PWR-CR-11): Integrate expiry, assistant, booking, gimmicks, wage routing and durable completion.
    public static int ProposedMonths(DurationLoanOption option)=>option switch
    {
        DurationLoanOption.OneMonth=>1,DurationLoanOption.ThreeMonths=>3,DurationLoanOption.SixMonths=>6,
        DurationLoanOption.NineMonths=>9,DurationLoanOption.OneYear=>12,_=>throw new ArgumentOutOfRangeException(nameof(option))
    };
    public static int ProposedMonths(ExcursionOption option)=>option switch
    {
        ExcursionOption.SixMonths=>6,ExcursionOption.OneYear=>12,ExcursionOption.EighteenMonths=>18,
        ExcursionOption.TwoYears=>24,ExcursionOption.ThirtyMonths=>30,ExcursionOption.ThreeYears=>36,
        _=>throw new ArgumentOutOfRangeException(nameof(option))
    };
    public static bool AppearanceBased(TemporaryTalentAssignment a)=>a.AssignmentType is TemporaryAssignmentType.AppearanceLoan or TemporaryAssignmentType.AllianceLoan;
    public static bool ExclusiveRoster(TemporaryTalentAssignment a)=>!AppearanceBased(a);
    public static bool Open(TemporaryTalentAssignment a)=>a.Status is TemporaryAssignmentStatus.Scheduled or TemporaryAssignmentStatus.Active;
    public static bool Active(TemporaryTalentAssignment a,DateOnly date)=>Open(a)&&date>=a.StartDate&&
        (!a.ExpirationDate.HasValue||date<a.ExpirationDate.Value)&&(!AppearanceBased(a)||a.RemainingAppearances>0);
    private static bool Overlaps(TemporaryTalentAssignment a,DateOnly start,DateOnly? end)=>
        Open(a)&&(!end.HasValue||a.StartDate<end.Value)&&(!a.ExpirationDate.HasValue||a.ExpirationDate.Value>start);
    private static void ValidateContract<T>(TalentContract<T> c,int receiver,DateOnly start)
    {
        if(c.Contract.ContractId<=0||c.Contract.WorkerId<=0||c.Contract.EmployerCompanyId<=0||receiver<=0||
            c.Contract.EmployerCompanyId==receiver||c.Contract.RosterCompanyId!=c.Contract.EmployerCompanyId||
            c.ExpirationDate<=start||c.MonthlyBaseWage<0m||c.PayPerAppearance<0m)
            throw new InvalidOperationException("Original contract does not permit this assignment.");
    }
    private static void ValidateNew<T>(int uid,TalentContract<T> contract,int receiver,DateOnly start,DateOnly? end,
        bool exclusive,IEnumerable<TemporaryTalentAssignment> history)
    {
        ValidateContract(contract,receiver,start);
        if(uid<=0||end.HasValue&&(end.Value<=start||end.Value>contract.ExpirationDate)||
            history.Any(a=>a.UID==uid||a.WorkerUID==contract.Contract.WorkerId&&Overlaps(a,start,end)&&(exclusive||ExclusiveRoster(a))))
            throw new InvalidOperationException("Assignment conflicts with the contract or another assignment.");
    }
    public static TemporaryTalentAssignment AppearanceLoan<T>(int uid,TalentContract<T> contract,int receiver,DateOnly start,
        DateOnly expires,int appearances,bool accepted,bool eligible,IEnumerable<TemporaryTalentAssignment> history)
    {
        ValidateNew(uid,contract,receiver,start,expires,false,history);
        if(!accepted||!eligible||appearances is <1 or >10||expires>start.AddMonths(12))
            throw new InvalidOperationException("Invalid negotiated appearance loan.");
        return new(uid,contract.Contract.WorkerId,contract.Contract.ContractId,contract.Contract.EmployerCompanyId,receiver,
            TemporaryAssignmentType.AppearanceLoan,start,expires,appearances,0,contract.PayPerAppearance,
            TemporaryCompensationType.PerAppearance,null,TemporaryAssignmentStatus.Active);
    }
    // Adapter for the existing Alliance convenience loan. Keep the original fee and two-month rule.
    public static TemporaryTalentAssignment FromAllianceLoan<T>(int uid,TalentContract<T> contract,AllianceLoan loan,
        IEnumerable<TemporaryTalentAssignment> history)
    {
        ValidateNew(uid,contract,loan.BorrowingCompanyUID,loan.StartsOn,loan.ExpiresOn,false,history);
        if(loan.WorkerUID!=contract.Contract.WorkerId||loan.LendingCompanyUID!=contract.Contract.EmployerCompanyId||
            loan.ExpiresOn!=loan.StartsOn.AddMonths(2)||loan.AppearancesLeft!=1||loan.AppearanceFee!=contract.PayPerAppearance||
            loan.AdministrationFee!=AllianceRules.LoanAdministrationFee(loan.AppearanceFee))
            throw new InvalidOperationException("Alliance loan does not match its original contract.");
        return new(uid,loan.WorkerUID,contract.Contract.ContractId,loan.LendingCompanyUID,loan.BorrowingCompanyUID,
            TemporaryAssignmentType.AllianceLoan,loan.StartsOn,loan.ExpiresOn,1,0,loan.AppearanceFee,
            TemporaryCompensationType.PerAppearance,null,TemporaryAssignmentStatus.Active);
    }
    public static TemporaryTalentAssignment DurationLoan<T>(int uid,TalentContract<T> contract,int receiver,DateOnly start,
        int months,bool approvedDuration,bool mutuallyAccepted,bool eligible,IEnumerable<TemporaryTalentAssignment> history)
    {
        if(months is <1 or >12||!approvedDuration||!mutuallyAccepted||!eligible)throw new InvalidOperationException("Duration loan is unavailable.");
        var end=start.AddMonths(months);
        ValidateNew(uid,contract,receiver,start,end,true,history);
        return new(uid,contract.Contract.WorkerId,contract.Contract.ContractId,contract.Contract.EmployerCompanyId,receiver,
            TemporaryAssignmentType.DurationLoan,start,end,0,0,contract.MonthlyBaseWage,TemporaryCompensationType.OriginalBaseWages,null,TemporaryAssignmentStatus.Active);
    }
    public static decimal DestinationPopularity(IReadOnlyDictionary<int,decimal> popularity,IReadOnlySet<int> destinationRegions)
    {
        if(popularity.Count!=72||popularity.Keys.Any(id=>id<=0)||popularity.Values.Any(p=>p<0m||p>100m)||
            destinationRegions.Count==0||!destinationRegions.IsSubsetOf(popularity.Keys))
            throw new ArgumentException("Use the actual 72-region popularity and destination country's regions.");
        return destinationRegions.Average(id=>popularity[id]);
    }
    public static bool ExcursionEligible(decimal experience,decimal destinationPopularity,bool differentCountries)=>
        differentCountries&&experience is >=0m and <=100m&&destinationPopularity is >=0m and <=100m&&
        (experience<50m||destinationPopularity<30m);
    public static TemporaryTalentAssignment Excursion<T>(int uid,TalentContract<T> contract,int receiver,DateOnly start,int months,
        bool approvedDuration,CompanyRelationship relationship,decimal experience,IReadOnlyDictionary<int,decimal> popularity,
        IReadOnlySet<int> destinationRegions,bool differentCountries,bool companiesAccepted,bool workerAccepted,
        bool eligible,decimal receivingCompanyWage,int originalBaseLocation,IEnumerable<TemporaryTalentAssignment> history)
    {
        if(months is <6 or >36||!approvedDuration||!companiesAccepted||!workerAccepted||!eligible||
            receivingCompanyWage<0m||originalBaseLocation<=0||
            CompanyRelationshipRules.Other(relationship,receiver)!=contract.Contract.EmployerCompanyId||
            !CompanyRelationshipRules.AcceptsExcursions(relationship,receiver)||
            !ExcursionEligible(experience,DestinationPopularity(popularity,destinationRegions),differentCountries))
            throw new InvalidOperationException("Excursion is unavailable.");
        var end=start.AddMonths(months);
        ValidateNew(uid,contract,receiver,start,end,true,history);
        return new(uid,contract.Contract.WorkerId,contract.Contract.ContractId,contract.Contract.EmployerCompanyId,receiver,
            TemporaryAssignmentType.Excursion,start,end,0,0,receivingCompanyWage,TemporaryCompensationType.ReceivingCompanyWages,
            originalBaseLocation,TemporaryAssignmentStatus.Active);
    }
    public static bool CanSendDevelopmental(CompanyRelationship relationship,int sender,int receiver,
        IEnumerable<DevelopmentalTermination> pending, bool isOwnedChild)=>
        CompanyRelationshipRules.Other(relationship,sender)==receiver&&
        (isOwnedChild||CompanyRelationshipRules.AcceptsDevelopmentals(relationship,receiver))&&
        !pending.Any(p=>p.RelationshipUID==relationship.UID&&p.SendingCompanyUID==sender&&p.ReceivingCompanyUID==receiver);
    public static TemporaryTalentAssignment Developmental<T>(int uid,TalentContract<T> contract,int receiver,
        DateOnly date,CompanyRelationship relationship,bool isOwnedChild,bool eligible,
        IEnumerable<DevelopmentalTermination> pending,IEnumerable<TemporaryTalentAssignment> history)
    {
        if(!eligible||!CanSendDevelopmental(relationship,contract.Contract.EmployerCompanyId,receiver,pending,isOwnedChild))
            throw new InvalidOperationException("Developmental assignment is unavailable.");
        ValidateNew(uid,contract,receiver,date,null,true,history);
        return new(uid,contract.Contract.WorkerId,contract.Contract.ContractId,contract.Contract.EmployerCompanyId,receiver,
            TemporaryAssignmentType.Developmental,date,null,0,0,contract.MonthlyBaseWage,TemporaryCompensationType.SendingCompanyContract,
            null,TemporaryAssignmentStatus.Active);
    }
    public static bool CanBook(TemporaryTalentAssignment a,int company,DateOnly date,bool otherwiseAvailable)
    {
        if(!otherwiseAvailable)return false;
        if(!Active(a,date))return company==a.SendingCompanyUID;
        return company==a.ReceivingCompanyUID||AppearanceBased(a)&&company==a.SendingCompanyUID;
    }
    public static RosterContract<T> AssignRoster<T>(TemporaryTalentAssignment a,RosterContract<T> contract,DateOnly date)
    {
        if(a.ContractUID!=contract.ContractId||a.WorkerUID!=contract.WorkerId||a.SendingCompanyUID!=contract.EmployerCompanyId||
            !Active(a,date))throw new InvalidOperationException("Assignment does not match the original contract.");
        return contract with {RosterCompanyId=ExclusiveRoster(a)?a.ReceivingCompanyUID:a.SendingCompanyUID};
    }
    public static AppearanceCompletion CompleteAppearance(TemporaryTalentAssignment a,int scheduleUID,DateOnly date,int performingCompany,
        bool showCompleted,bool actuallyAppeared,IEnumerable<LoanAppearance> appearances)
    {
        if(!AppearanceBased(a)||!Active(a,date)||scheduleUID<=0||performingCompany!=a.ReceivingCompanyUID||
            !showCompleted||!actuallyAppeared||appearances.Any(p=>p.AssignmentUID==a.UID&&p.ScheduleUID==scheduleUID))
            throw new InvalidOperationException("Appearance is invalid or already credited.");
        int completed=a.CompletedAppearances+1;
        var result=a with {CompletedAppearances=completed};
        if(completed==a.AgreedAppearances)result=result with {Status=TemporaryAssignmentStatus.Completed,ActualEndDate=date};
        return new(result,new(a.UID,scheduleUID,date),a.CompensationAmount);
    }
    public static AssignmentWages BaseWagePayer<T>(TemporaryTalentAssignment a,TalentContract<T> contract,DateOnly date)
    {
        if(a.ContractUID!=contract.Contract.ContractId||a.WorkerUID!=contract.Contract.WorkerId||
            a.SendingCompanyUID!=contract.Contract.EmployerCompanyId)throw new ArgumentException("Contract mismatch.");
        if(Active(a,date))
        {
            if(a.AssignmentType==TemporaryAssignmentType.DurationLoan)return new(a.ReceivingCompanyUID,contract.MonthlyBaseWage);
            if(a.AssignmentType==TemporaryAssignmentType.Excursion)return new(a.ReceivingCompanyUID,a.CompensationAmount);
        }
        return new(a.SendingCompanyUID,contract.MonthlyBaseWage);
    }
    public static bool FinalThirtyDays(TemporaryTalentAssignment a,DateOnly date)=>Active(a,date)&&a.ExpirationDate.HasValue&&
        a.ExpirationDate.Value.DayNumber-date.DayNumber<=30;
    public static AssignmentDepartureNotice? DepartureNotice(TemporaryTalentAssignment a,DateOnly date,string workerName)
    {
        if(a.AssignmentType is TemporaryAssignmentType.AllianceLoan or TemporaryAssignmentType.Developmental||!Active(a,date))return null;
        if(AppearanceBased(a)&&a.RemainingAppearances==1)
            return new(a.UID,a.ReceivingCompanyUID,a.WorkerUID,$"{workerName} has one loan appearance remaining.");
        return FinalThirtyDays(a,date)?new(a.UID,a.ReceivingCompanyUID,a.WorkerUID,$"{workerName}'s assignment expires on {a.ExpirationDate:dd MMMM yyyy}."):null;
    }
    public static TemporaryTalentAssignment Extend<T>(TemporaryTalentAssignment a,TalentContract<T> contract,DateOnly date,
        DateOnly newExpiration,bool bothCompaniesAccepted,bool workerAccepted,bool approvedDurationPolicy)
    {
        if(a.AssignmentType is not (TemporaryAssignmentType.DurationLoan or TemporaryAssignmentType.Excursion)||
            !FinalThirtyDays(a,date)||!bothCompaniesAccepted||!workerAccepted||!approvedDurationPolicy||
            a.ContractUID!=contract.Contract.ContractId||a.WorkerUID!=contract.Contract.WorkerId||
            a.SendingCompanyUID!=contract.Contract.EmployerCompanyId||newExpiration<=a.ExpirationDate||
            newExpiration>contract.ExpirationDate)
            throw new InvalidOperationException("Extension is not agreed or exceeds the contract.");
        return a with {ExpirationDate=newExpiration};
    }
    public static TemporaryTalentAssignment Expire(TemporaryTalentAssignment a,DateOnly date)=>
        Open(a)&&a.ExpirationDate.HasValue&&date>=a.ExpirationDate.Value?
        a with {Status=TemporaryAssignmentStatus.Completed,ActualEndDate=a.ExpirationDate}:a;
    public static TemporaryTalentAssignment ExceptionalEnd(TemporaryTalentAssignment a,DateOnly date,bool approvedContractOrClosure)
    {
        if(!Open(a)||!approvedContractOrClosure||date<a.StartDate)
            throw new InvalidOperationException("Early termination is not authorized.");
        return a with {Status=TemporaryAssignmentStatus.ExceptionalEnd,ActualEndDate=date};
    }
    public static AssignmentReturn<T> Return<T>(TemporaryTalentAssignment a,RosterContract<T> contract,DateOnly date)
    {
        var ended=Expire(a,date);
        if(ended.Status is not (TemporaryAssignmentStatus.Completed or TemporaryAssignmentStatus.ExceptionalEnd)||
            ended.ActualEndDate>date||contract.ContractId!=a.ContractUID||contract.WorkerId!=a.WorkerUID||
            contract.EmployerCompanyId!=a.SendingCompanyUID)
            throw new InvalidOperationException("Assignment has not ended or original contract changed.");
        return new(ended,contract with {RosterCompanyId=a.SendingCompanyUID},a.OriginalBaseLocation);
    }
    public static DevelopmentalTermination GiveDevelopmentalNotice(CompanyRelationship relation,int sender,int receiver,DateOnly date,
        IEnumerable<DevelopmentalTermination> pending)
    {
        if(!CanSendDevelopmental(relation,sender,receiver,pending,false))
            throw new InvalidOperationException("Agreement is not active or already awaiting termination.");
        return new(relation.UID,sender,receiver,date,date.AddDays(30));
    }
    // Reuse the existing Call Up lifecycle for independent developmental relationships.
    // Authorization is the validated assignment rather than a direct-child flag.
    public static PendingCallUp RequestDevelopmentalRecall<T>(TemporaryTalentAssignment a,RosterContract<T> contract,DateOnly date,
        bool eligible,bool alreadyPending)
    {
        if(a.AssignmentType!=TemporaryAssignmentType.Developmental||!Active(a,date)||
            a.ContractUID!=contract.ContractId||a.WorkerUID!=contract.WorkerId||
            contract.EmployerCompanyId!=a.SendingCompanyUID||contract.RosterCompanyId!=a.ReceivingCompanyUID)
            throw new InvalidOperationException("Developmental recall is unavailable.");
        return ChildRosterRules.InitiateCallUp(contract,a.SendingCompanyUID,a.ReceivingCompanyUID,date,true,eligible,alreadyPending);
    }
    public static TemporaryTalentAssignment CompleteDevelopmentalRecall(TemporaryTalentAssignment a,PendingCallUp callUp,DateOnly date)
    {
        if(a.AssignmentType!=TemporaryAssignmentType.Developmental||!Active(a,date)||!ChildRosterRules.IsDue(callUp,date)||
            callUp.ContractId!=a.ContractUID||callUp.WorkerId!=a.WorkerUID||
            callUp.ParentCompanyId!=a.SendingCompanyUID||callUp.ChildCompanyId!=a.ReceivingCompanyUID)
            throw new InvalidOperationException("Recall not due.");
        return a with {Status=TemporaryAssignmentStatus.Completed,ActualEndDate=callUp.EffectiveOn};
    }
    public static IReadOnlyList<TemporaryTalentAssignment> EndDevelopmentalAgreement(DevelopmentalTermination notice,DateOnly date,
        bool companyClosure,IEnumerable<TemporaryTalentAssignment> assignments)
    {
        if(date<notice.EffectiveDate&&!companyClosure)throw new InvalidOperationException("Notice period has not elapsed.");
        return Array.AsReadOnly(assignments.Select(a=>a.AssignmentType==TemporaryAssignmentType.Developmental&&
            a.SendingCompanyUID==notice.SendingCompanyUID&&a.ReceivingCompanyUID==notice.ReceivingCompanyUID&&Open(a)?
            a with {Status=companyClosure?TemporaryAssignmentStatus.ExceptionalEnd:TemporaryAssignmentStatus.Completed,
                ActualEndDate=companyClosure?date:notice.EffectiveDate}:a).ToArray());
    }
}
