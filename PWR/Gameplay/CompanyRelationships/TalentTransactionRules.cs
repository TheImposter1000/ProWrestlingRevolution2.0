using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.CompanyRelationships;

public enum TalentTransactionType { Trade,Offer,Swap,Transfer }
public enum TalentTransactionStatus { Proposed,Accepted,Completed,Rejected,Cancelled }
public sealed record TalentTransaction(int UID,int Company1UID,int Company2UID,TalentTransactionType Type,
    DateOnly ProposalDate,DateOnly? AcceptanceDate,decimal FinancialAmount,int? PayingCompanyUID,TalentTransactionStatus Status);
public sealed record TalentTransactionWorker(int UID,int TransactionUID,int WorkerUID,int OriginalContractUID,
    int SendingCompanyUID,int ReceivingCompanyUID,int? AssignmentUID,bool WorkerConsented);
public sealed record TalentTransactionResult(TalentTransaction Transaction,IReadOnlyList<TalentTransactionWorker> Workers,
    decimal Company1Funds,decimal Company2Funds);
public sealed record TalentEvaluation(bool Accepted,string? WhyNot);
public sealed record PermanentSwapResult<T>(TalentTransactionResult Transaction,IReadOnlyList<RosterContract<T>> Contracts);
public sealed record PermanentTransferResult<T>(TalentTransactionResult Transaction,RosterContract<T> Contract,TemporaryTalentAssignment Loan);

public static class TalentTransactionRules
{
    // TODO(PWR-CR-12): Reconcile transaction header/participant history, rolling limits and proposal scope.
    // TODO(PWR-CR-13): Finalize negotiated payments, acceptance, regional worker valuation and AI consent.
    // TODO(PWR-CR-14): Finalize partial-month/non-guaranteed transfer fee calculation and contract/Job History integration.
    // TODO(PWR-CR-15): Atomic accepted transaction, original contract, assignment, opinion and financial persistence.
    public const int MaximumWorkerReceivers=1;
    public const int MaximumWorkerReceiverTransactions=3;
    public const int MaximumCompanyPairTransactions=10;
    private static bool Temporary(TalentTransaction t)=>t.Type is TalentTransactionType.Trade or TalentTransactionType.Offer;
    private static bool Accepted(TalentTransaction t)=>t.Status is TalentTransactionStatus.Accepted or TalentTransactionStatus.Completed;
    private static bool SamePair(TalentTransaction a,TalentTransaction b)=>
        a.Company1UID==b.Company1UID&&a.Company2UID==b.Company2UID||a.Company1UID==b.Company2UID&&a.Company2UID==b.Company1UID;
    private static bool Member(TalentTransaction t,int c)=>c==t.Company1UID||c==t.Company2UID;
    private static TalentTransactionWorker[] ValidateParticipants(TalentTransaction proposal,IEnumerable<TalentTransactionWorker> participants)
    {
        var workers=participants.ToArray();
        if(proposal.UID<=0||proposal.Company1UID<=0||proposal.Company2UID<=0||proposal.Company1UID==proposal.Company2UID||
            !Enum.IsDefined(proposal.Type)||workers.Length==0||workers.Any(w=>w.UID<=0||w.TransactionUID!=proposal.UID||
                w.WorkerUID<=0||w.OriginalContractUID<=0||!Member(proposal,w.SendingCompanyUID)||
                !Member(proposal,w.ReceivingCompanyUID)||w.SendingCompanyUID==w.ReceivingCompanyUID)||
            workers.Select(w=>w.UID).Distinct().Count()!=workers.Length||
            workers.Select(w=>w.WorkerUID).Distinct().Count()!=workers.Length||
            workers.Select(w=>w.OriginalContractUID).Distinct().Count()!=workers.Length)
            throw new ArgumentException("Invalid talent transaction participants.");
        int directions=workers.Select(w=>w.SendingCompanyUID).Distinct().Count();
        if(proposal.Type is TalentTransactionType.Trade or TalentTransactionType.Swap?directions!=2:
            directions!=1||proposal.Type==TalentTransactionType.Transfer&&workers.Length!=1)
            throw new InvalidOperationException("Transaction type does not match the proposed exchange.");
        return workers;
    }
    public static TalentEvaluation CheckRollingLimits(TalentTransaction proposal,IEnumerable<TalentTransactionWorker> proposedWorkers,
        DateOnly date,IEnumerable<TalentTransaction> history,IEnumerable<TalentTransactionWorker> participantHistory)
    {
        var proposed=ValidateParticipants(proposal,proposedWorkers);
        if(!Temporary(proposal))return new(true,null);
        var cutoff=date.AddMonths(-6);
        var transactions=history.Where(t=>t.UID!=proposal.UID&&Temporary(t)&&Accepted(t)&&t.AcceptanceDate.HasValue&&
            t.AcceptanceDate.Value>cutoff&&t.AcceptanceDate.Value<=date).ToArray();
        if(transactions.Select(t=>t.UID).Distinct().Count()!=transactions.Length)throw new ArgumentException("Duplicate transaction history.");
        if(transactions.Count(t=>SamePair(t,proposal))>=MaximumCompanyPairTransactions)
            return new(false,"The companies have reached their ten negotiated temporary transactions within six months.");
        var ids=transactions.Select(t=>t.UID).ToHashSet();
        var previous=participantHistory.Where(w=>ids.Contains(w.TransactionUID)).ToArray();
        foreach(var worker in proposed)
        {
            var earlier=previous.Where(w=>w.WorkerUID==worker.WorkerUID).ToArray();
            if(earlier.Select(w=>w.ReceivingCompanyUID).Append(worker.ReceivingCompanyUID).Distinct().Count()>MaximumWorkerReceivers)
                return new(false,"This worker has already been loaned to a different receiving company within six months.");
            if(earlier.Where(w=>w.ReceivingCompanyUID==worker.ReceivingCompanyUID).Select(w=>w.TransactionUID).Distinct().Count()>=MaximumWorkerReceiverTransactions)
                return new(false,"This worker has reached three transactions with that receiving company within six months.");
        }
        return new(true,null);
    }
    public static TalentEvaluation Evaluate(TalentTransaction proposal,IEnumerable<TalentTransactionWorker> participants,
        Func<TalentTransaction,IReadOnlyList<TalentTransactionWorker>,TalentEvaluation> receivingCompanyEvaluator)
    {
        var result=receivingCompanyEvaluator(proposal,Array.AsReadOnly(ValidateParticipants(proposal,participants)));
        if(!result.Accepted&&string.IsNullOrWhiteSpace(result.WhyNot))
            throw new InvalidOperationException("A rejected proposal requires the receiving company's explanation.");
        return result;
    }
    private static TalentTransactionResult Finalize(TalentTransaction proposal,TalentTransactionWorker[] workers,DateOnly date,
        bool bothAccepted,decimal funds1,decimal funds2,IEnumerable<TalentTransaction> history,
        IEnumerable<TalentTransactionWorker> participantHistory)
    {
        if(!bothAccepted||proposal.Status!=TalentTransactionStatus.Proposed||proposal.AcceptanceDate.HasValue||date<proposal.ProposalDate||
            history.Any(t=>t.UID==proposal.UID&&t.Status!=TalentTransactionStatus.Proposed)||
            participantHistory.Any(p=>p.TransactionUID!=proposal.UID&&workers.Any(w=>w.UID==p.UID))||
            proposal.FinancialAmount<0m||proposal.FinancialAmount>0m&&
                (!proposal.PayingCompanyUID.HasValue||!Member(proposal,proposal.PayingCompanyUID.Value)))
            throw new InvalidOperationException("Transaction is not approved or already finalized.");
        decimal amount=proposal.FinancialAmount;
        if(amount>0m)
        {
            if(proposal.PayingCompanyUID==proposal.Company1UID)
            {
                if(funds1<amount)throw new InvalidOperationException("Insufficient funds.");
                funds1-=amount;funds2+=amount;
            }
            else
            {
                if(funds2<amount)throw new InvalidOperationException("Insufficient funds.");
                funds2-=amount;funds1+=amount;
            }
        }
        return new(proposal with {AcceptanceDate=date,Status=TalentTransactionStatus.Completed},Array.AsReadOnly(workers),funds1,funds2);
    }
    // Assignment objects must be constructed by the shared assignment rules before atomic acceptance.
    // No Alliance Loans count toward these transaction limits.
    public static TalentTransactionResult AcceptTemporary(TalentTransaction proposal,IEnumerable<TalentTransactionWorker> participants,
        DateOnly date,CompanyRelationship? relationship,bool sharedTradingAlliance,bool cooperationAllowed,bool bothAccepted,
        decimal funds1,decimal funds2,IEnumerable<TemporaryTalentAssignment> assignments,
        IEnumerable<TalentTransaction> history,IEnumerable<TalentTransactionWorker> participantHistory)
    {
        var workers=ValidateParticipants(proposal,participants);
        var rows=history.ToArray();var past=participantHistory.ToArray();
        if(!Temporary(proposal)||!CompanyRelationshipRules.TradingAccess(relationship,sharedTradingAlliance)||!cooperationAllowed||
            relationship is not null&&(!Member(proposal,relationship.Company1)||!Member(proposal,relationship.Company2)))
            throw new InvalidOperationException("Negotiated trading access is unavailable.");
        var limits=CheckRollingLimits(proposal,workers,date,rows,past);
        if(!limits.Accepted)throw new InvalidOperationException(limits.WhyNot);
        var loans=assignments.ToDictionary(a=>a.UID);
        if(workers.Any(w=>!w.AssignmentUID.HasValue||!loans.TryGetValue(w.AssignmentUID.Value,out var a)||
            a.AssignmentType is not (TemporaryAssignmentType.AppearanceLoan or TemporaryAssignmentType.DurationLoan)||
            !TemporaryTalentRules.Open(a)||a.StartDate<date||a.WorkerUID!=w.WorkerUID||a.ContractUID!=w.OriginalContractUID||
            a.SendingCompanyUID!=w.SendingCompanyUID||a.ReceivingCompanyUID!=w.ReceivingCompanyUID||
            past.Any(p=>p.AssignmentUID==a.UID&&p.TransactionUID!=proposal.UID)))
            throw new InvalidOperationException("Every participant requires a unique valid negotiated loan.");
        return Finalize(proposal,workers,date,bothAccepted,funds1,funds2,rows,past);
    }
    public static PermanentSwapResult<T> AcceptSwap<T>(TalentTransaction proposal,IEnumerable<TalentTransactionWorker> participants,
        DateOnly date,CompanyRelationship? relationship,bool sharedTradingAlliance,bool cooperationAllowed,bool bothAccepted,
        decimal funds1,decimal funds2,IEnumerable<TalentContract<T>> contracts,IEnumerable<TemporaryTalentAssignment> assignments,
        IEnumerable<TalentTransaction> history,IEnumerable<TalentTransactionWorker> participantHistory,Func<TalentContract<T>,int,bool> contractAllows)
    {
        var workers=ValidateParticipants(proposal,participants);var source=contracts.ToDictionary(c=>c.Contract.ContractId);
        if(proposal.Type!=TalentTransactionType.Swap||!CompanyRelationshipRules.TradingAccess(relationship,sharedTradingAlliance)||!cooperationAllowed||
            relationship is not null&&(!Member(proposal,relationship.Company1)||!Member(proposal,relationship.Company2))||
            workers.Any(w=>!w.WorkerConsented||w.AssignmentUID.HasValue))
            throw new InvalidOperationException("Swap requires both companies and every worker's consent.");
        var transferred=workers.Select(w=>
        {
            if(!source.TryGetValue(w.OriginalContractUID,out var c)||c.Contract.WorkerId!=w.WorkerUID||
                c.Contract.EmployerCompanyId!=w.SendingCompanyUID||c.Contract.RosterCompanyId!=w.SendingCompanyUID||
                c.ExpirationDate<=date||!contractAllows(c,w.ReceivingCompanyUID)||
                assignments.Any(a=>a.ContractUID==w.OriginalContractUID&&TemporaryTalentRules.Open(a)))
                throw new InvalidOperationException("Original contract cannot be transferred.");
            return c.Contract with {EmployerCompanyId=w.ReceivingCompanyUID,RosterCompanyId=w.ReceivingCompanyUID};
        }).ToArray();
        return new(Finalize(proposal,workers,date,bothAccepted,funds1,funds2,history,participantHistory),Array.AsReadOnly(transferred));
    }
    public static decimal TransferFee(decimal monthlyWage,decimal remainingMonths)
    {
        if(monthlyWage<0m||remainingMonths<0m)throw new ArgumentOutOfRangeException(nameof(monthlyWage));
        return monthlyWage*remainingMonths;
    }
    // Exact whole calendar months are calculated here. Partial months and no-guarantee contracts
    // require an explicitly supplied Contracts policy; no commercial value multiplier.
    public static decimal ContractTransferFee<T>(TalentContract<T> contract,DateOnly date,
        Func<TalentContract<T>,DateOnly,decimal> unresolvedContractFee)
    {
        if(date>=contract.ExpirationDate||contract.MonthlyBaseWage<0m)throw new InvalidOperationException("Contract has expired or is invalid.");
        int months=(contract.ExpirationDate.Year-date.Year)*12+contract.ExpirationDate.Month-date.Month;
        decimal fee=contract.MonthlyBaseWage>0m&&date.AddMonths(months)==contract.ExpirationDate?
            TransferFee(contract.MonthlyBaseWage,months):unresolvedContractFee(contract,date);
        if(fee<0m)throw new InvalidOperationException("Invalid transfer fee.");
        return fee;
    }
    public static PermanentTransferResult<T> AcceptTransfer<T>(TalentTransaction proposal,TalentTransactionWorker worker,
        TemporaryTalentAssignment loan,TalentContract<T> contract,DateOnly date,bool bothAccepted,bool contractAllows,
        decimal funds1,decimal funds2,IEnumerable<TalentTransaction> history,IEnumerable<TalentTransactionWorker> participantHistory,
        Func<TalentContract<T>,DateOnly,decimal> unresolvedContractFee)
    {
        var workers=ValidateParticipants(proposal,new[]{worker});
        if(proposal.Type!=TalentTransactionType.Transfer||!worker.WorkerConsented||!contractAllows||
            loan.AssignmentType!=TemporaryAssignmentType.DurationLoan||!TemporaryTalentRules.Active(loan,date)||
            worker.AssignmentUID!=loan.UID||worker.WorkerUID!=loan.WorkerUID||worker.OriginalContractUID!=loan.ContractUID||
            worker.SendingCompanyUID!=loan.SendingCompanyUID||worker.ReceivingCompanyUID!=loan.ReceivingCompanyUID||
            contract.Contract.ContractId!=loan.ContractUID||contract.Contract.WorkerId!=loan.WorkerUID||
            contract.Contract.EmployerCompanyId!=loan.SendingCompanyUID||contract.Contract.RosterCompanyId!=loan.ReceivingCompanyUID)
            throw new InvalidOperationException("Only an agreed transfer of the current duration-loan contract is permitted.");
        decimal fee=ContractTransferFee(contract,date,unresolvedContractFee);
        if(proposal.FinancialAmount!=fee||proposal.PayingCompanyUID!=loan.ReceivingCompanyUID)
            throw new InvalidOperationException("Transfer fee must equal remaining contractual base wages.");
        var completed=Finalize(proposal,workers,date,bothAccepted,funds1,funds2,history,participantHistory);
        return new(completed,contract.Contract with {EmployerCompanyId=loan.ReceivingCompanyUID,RosterCompanyId=loan.ReceivingCompanyUID},
            loan with {Status=TemporaryAssignmentStatus.Transferred,ActualEndDate=date});
    }
}
