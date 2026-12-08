using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.History;

namespace PWR.Gameplay.Management;

public enum OwnershipType : byte { Lifetime=1,Purchased=2,CEO=3,Partnership=4 }
public enum FounderRequirement : byte { Preferred=1,Mandatory=2 }
public enum AcquisitionOutcome { AcquireAssets,OperateAsChildCompany }
public enum TransferableAssetType { Championship,WrestlingLibrary,Venue,BrandingRights,Other }
public sealed record FounderAssignment(int WorkerUID,FounderRequirement Requirement);
public sealed record CompanyOwnershipState(int CompanyUID,OwnershipType Type,int? RepresentativeUID,
    IReadOnlyList<int> Owners,int? SuccessorUID,bool EmergencyContributionUsed);
public sealed record AcquisitionCompany(int UID,CompanySize Size,decimal Prestige,bool Active,int? ParentCompanyUID,
    DateOnly FoundingDate,IReadOnlyDictionary<int,decimal> Popularity);
public sealed record FinancialMonth(DateOnly Month,bool NegativeFinancialPosition);
public sealed record TransferableAsset(int UID,TransferableAssetType Type,int CurrentOwnerUID,bool Transferable);
public sealed record AcquisitionRecord(int UID,int BuyerUID,int TargetUID,DateOnly Date,AcquisitionOutcome Outcome,decimal Cost);
public sealed record CompanyAcquisitionResult(AcquisitionCompany Target,AcquisitionRecord Record,decimal FundsAfter,
    IReadOnlyList<TransferableAsset> AssetsToTransfer,IReadOnlyList<int> ChildrenToTransfer,
    bool ReleaseTargetContracts,bool PreserveTargetOperations,OwnershipType? NewOwnershipType);
public sealed record OwnerContributionResult(CompanyOwnershipState Ownership,decimal Contribution,decimal FundsAfter);
public sealed record ManagementCandidate(int WorkerUID,bool Eligible,bool Available,decimal BusinessSkill,decimal BusinessReputation,
    byte PersonalWealth,bool PreferredFounder);
public sealed record ManagementAppointmentResult(int? AppointedWorkerUID,IReadOnlyList<BusinessHistoryEntry> History);
public sealed record OwnershipCommunication(string Headline,string PublicBody,string? PrivateEmail);

public static class CompanyOwnershipRules
{
    // TODO(PWR-CO-01): Reconcile Company Power Structure, founders, successor, partnership and acquisition persistence.
    // TODO(PWR-CO-02): Finalize financial distress and takeover acceptance, using consecutive completed financial months.
    // TODO(PWR-CO-03): Finalize asset valuation/transfer adapters, subsidiary treatment and acquisition settlement.
    // TODO(PWR-CO-04): Connect reopening minimum popularity and original company history; resolve closed roster/agreements.
    // TODO(PWR-CO-05): Finalize succession, recruitment scoring, contract acceptance and founder mapping.
    // TODO(PWR-CO-06): Finalize Board evaluation and significant decision scope; no Board statistic.
    // TODO(PWR-CO-07): Approve proposed partner cap and financial contribution percentage range.
    // TODO(PWR-CO-08): Finalize emergency contribution eligibility/amount and lifetime checkpoint.
    // TODO(PWR-CO-09): Integrate approved decisions, management history, News/Email and atomic Finance transactions.
    public static bool IsLarger(CompanySize buyer,CompanySize target)=>
        Enum.IsDefined(buyer)&&Enum.IsDefined(target)&&(int)buyer>(int)target;
    public static bool CanOperateAcquiredChild(CompanySize buyer,CompanySize target)=>
        ChildCompanyRules.MeetsParentSize(buyer)&&IsLarger(buyer,target);

    // Finance supplies the approved negative-position classification; missing months break the sequence.
    public static bool ThreeConsecutiveNegativeMonths(DateOnly date,IEnumerable<FinancialMonth> history)
    {
        var rows=history.ToArray();
        if(rows.Any(m=>m.Month.Day!=1)||rows.Select(m=>m.Month).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Invalid monthly finance history.");
        var month=new DateOnly(date.Year,date.Month,1);
        return Enumerable.Range(1,3).All(i=>rows.Any(m=>m.Month==month.AddMonths(-i)&&m.NegativeFinancialPosition));
    }
    public static bool CanAttemptAcquisition(AcquisitionCompany buyer,AcquisitionCompany target,
        AcquisitionOutcome outcome,DateOnly date,IEnumerable<FinancialMonth> targetHistory)
    {
        return buyer.Active&&buyer.UID>0&&target.UID>0&&buyer.UID!=target.UID&&target.ParentCompanyUID is null&&
            IsLarger(buyer.Size,target.Size)&&Enum.IsDefined(outcome)&&
            (outcome!=AcquisitionOutcome.OperateAsChildCompany||CanOperateAcquiredChild(buyer.Size,target.Size))&&
            (!target.Active||ThreeConsecutiveNegativeMonths(date,targetHistory));
    }
    public static decimal BaseChildAcquisitionValue(CompanySize size)=>size switch
    {
        CompanySize.Local=>100_000m,CompanySize.Territorial=>500_000m,CompanySize.Regional=>2_500_000m,
        CompanySize.National=>10_000_000m,CompanySize.Continental=>50_000_000m,
        CompanySize.International=>250_000_000m,CompanySize.Global=>1_000_000_000m,
        _=>throw new ArgumentOutOfRangeException(nameof(size))
    };
    public static decimal PrestigeMultiplier(decimal prestige)=>prestige is <0m or >100m?
        throw new ArgumentOutOfRangeException(nameof(prestige)):prestige switch
        {<20m=>.50m,<40m=>.75m,<60m=>1m,<80m=>1.50m,<90m=>2m,_=>3m};
    public static decimal ChildAcquisitionCost(AcquisitionCompany target)=>BaseChildAcquisitionValue(target.Size)*PrestigeMultiplier(target.Prestige);
    public static IReadOnlyList<CompanySize> ReopeningSizes(CompanySize parent)=>Array.AsReadOnly(
        Enum.GetValues<CompanySize>().Where(s=>CanOperateAcquiredChild(parent,s)).ToArray());

    public static IReadOnlyList<TransferableAsset> RemainingAssets(int owner,IEnumerable<TransferableAsset> assets)
    {
        var rows=assets.Where(a=>a.CurrentOwnerUID==owner&&a.Transferable).ToArray();
        if(rows.Any(a=>a.UID<=0||!Enum.IsDefined(a.Type))||rows.Select(a=>(a.Type,a.UID)).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Invalid transferable assets.");
        return Array.AsReadOnly(rows);
    }
    public static decimal AssetAcquisitionCost(int owner,IEnumerable<TransferableAsset> assets,Func<TransferableAsset,decimal> valuation)=>
        RemainingAssets(owner,assets).Sum(a=>
        {
            if(a.Type==TransferableAssetType.BrandingRights)return 0m;
            decimal value=valuation(a);
            if(value<0m)throw new InvalidOperationException("Asset value cannot be negative.");
            return value;
        });

    // Atomic transaction instructions for existing company/asset/contract services. No duplicate company,
    // establishment fee or direct reassignment of assets already sold. Size is last operational size if closed.
    public static CompanyAcquisitionResult Acquire(int uid,AcquisitionCompany buyer,AcquisitionCompany target,
        AcquisitionOutcome outcome,DateOnly date,decimal funds,bool accepted,bool boardApproved,
        IEnumerable<FinancialMonth> targetHistory,IEnumerable<TransferableAsset> assets,
        Func<TransferableAsset,decimal> assetValuation,IEnumerable<AcquisitionCompany> companies,
        IEnumerable<AcquisitionRecord> history,CompanySize? reopenSize,
        Func<AcquisitionCompany,CompanySize,IReadOnlyDictionary<int,decimal>> minimumPopularity)
    {
        if(uid<=0||history.Any(h=>h.UID==uid)||!accepted||!boardApproved||
            !CanAttemptAcquisition(buyer,target,outcome,date,targetHistory))
            throw new InvalidOperationException("Acquisition is not eligible or approved.");
        bool child=outcome==AcquisitionOutcome.OperateAsChildCompany;
        var remaining=RemainingAssets(target.UID,assets);
        decimal cost=child?ChildAcquisitionCost(target):AssetAcquisitionCost(target.UID,remaining,assetValuation);
        if(funds<cost)throw new InvalidOperationException("Insufficient acquisition funds.");
        var updated=target;
        if(child)
        {
            if(!target.Active)
            {
                if(!reopenSize.HasValue||!ReopeningSizes(buyer.Size).Contains(reopenSize.Value))
                    throw new InvalidOperationException("Invalid reopening size.");
                var pop=minimumPopularity(target,reopenSize.Value);
                if(pop.Count!=72||pop.Keys.Any(k=>k<=0)||pop.Values.Any(v=>v<0m||v>100m))
                    throw new InvalidOperationException("Invalid starting popularity.");
                updated=updated with {Size=reopenSize.Value,Popularity=new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(new Dictionary<int,decimal>(pop))};
            }
            else if(reopenSize.HasValue)throw new InvalidOperationException("Active company keeps its existing size.");
            updated=updated with {Active=true,ParentCompanyUID=buyer.UID};
        }
        else updated=updated with {Active=false};
        var children=companies.Where(c=>c.ParentCompanyUID==target.UID).Select(c=>c.UID).Distinct().ToArray();
        return new(updated,new(uid,buyer.UID,target.UID,date,outcome,cost),funds-cost,
            child?Array.Empty<TransferableAsset>():remaining,Array.AsReadOnly(children),!child&&target.Active,
            child&&target.Active,child?OwnershipType.Purchased:null);
    }

    public static decimal WealthValue(byte code)=>code switch
    {
        0=>5_000m,1=>15_000m,2=>50_000m,3=>100_000m,4=>250_000m,5=>500_000m,
        6=>2_500_000m,7=>25_000_000m,8=>250_000_000m,9=>1_000_000_000m,
        _=>throw new ArgumentOutOfRangeException(nameof(code))
    };
    public static bool ProposedContributionPercentage(int percentage)=>percentage is >=5 and <=50&&percentage%5==0;
    public static decimal PartnerContribution(byte wealth,int percentage,Func<int,bool> approvedRange)
    {
        if(percentage<=0||percentage>100||!approvedRange(percentage))throw new ArgumentOutOfRangeException(nameof(percentage));
        return WealthValue(wealth)*percentage/100m;
    }
    public static OwnerContributionResult AdmitPartner(CompanyOwnershipState state,int workerUID,byte wealth,int percentage,
        decimal funds,bool eligible,bool accepted,bool decisionApproved,int approvedMaximumOwners,Func<int,bool> approvedRange)
    {
        if(state.CompanyUID<=0||!Enum.IsDefined(state.Type)||state.Type==OwnershipType.CEO||workerUID<=0||
            state.Owners.Count==0||state.Owners.Any(id=>id<=0)||state.Owners.Distinct().Count()!=state.Owners.Count||
            state.Owners.Contains(workerUID)||state.Owners.Count>=approvedMaximumOwners||!eligible||!accepted||!decisionApproved)
            throw new InvalidOperationException("Partnership is not available.");
        var amount=PartnerContribution(wealth,percentage,approvedRange);
        return new(state with {Type=OwnershipType.Partnership,Owners=Array.AsReadOnly(state.Owners.Append(workerUID).ToArray())},
            amount,funds+amount);
    }
    public static OwnerContributionResult EmergencyContribution(CompanyOwnershipState state,decimal funds,
        bool significantDistress,Func<CompanyOwnershipState,decimal> amountEvaluator)
    {
        if(state.CompanyUID<=0||!Enum.IsDefined(state.Type)||state.EmergencyContributionUsed||!significantDistress)
            throw new InvalidOperationException("Emergency contribution unavailable.");
        decimal amount=amountEvaluator(state);
        if(amount<=0m)throw new InvalidOperationException("Contribution must be positive.");
        return new(state with {EmergencyContributionUsed=true},amount,funds+amount);
    }
    public static bool CanDismissCEO(CompanyOwnershipState state,bool playerControlled)=>state.Type==OwnershipType.CEO&&!playerControlled;
    public static bool FinancialDecisionApproved(CompanyOwnershipState state,bool significant,Func<bool> boardApproval)=>
        state.Type!=OwnershipType.CEO||!significant||boardApproval();
    public static CompanyOwnershipState DesignateSuccessor(CompanyOwnershipState state,int? worker,bool eligible)
    {
        if(state.Type!=OwnershipType.Lifetime||worker.HasValue&&(!eligible||worker.Value<=0||state.Owners.Contains(worker.Value)))
            throw new InvalidOperationException("Invalid lifetime successor.");
        return state with {SuccessorUID=worker};
    }
    public static bool LifetimeDepartureAllowed(bool resigns,bool retires,bool died,bool leavesBusiness)=>
        resigns||retires||died||leavesBusiness;
    public static bool FounderOpeningAllowed(IEnumerable<FounderAssignment> founders,Func<int,bool> eligible)
    {
        var rows=founders.ToArray();
        if(rows.Length>3||rows.Any(f=>f.WorkerUID<=0||!Enum.IsDefined(f.Requirement))||
            rows.Select(f=>f.WorkerUID).Distinct().Count()!=rows.Length)throw new ArgumentException("Invalid founder settings.");
        var mandatory=rows.Where(f=>f.Requirement==FounderRequirement.Mandatory).ToArray();
        return mandatory.Length==0||mandatory.Any(f=>eligible(f.WorkerUID));
    }
    public static IReadOnlyList<ManagementCandidate> RecruitmentOrder(IEnumerable<ManagementCandidate> candidates,
        Func<ManagementCandidate,decimal> score)
    {
        var rows=candidates.Where(c=>c.Eligible&&c.Available&&c.WorkerUID>0).ToArray();
        if(rows.Select(c=>c.WorkerUID).Distinct().Count()!=rows.Length)throw new ArgumentException("Duplicate candidate.");
        return Array.AsReadOnly(rows.OrderByDescending(c=>c.PreferredFounder).ThenByDescending(score).ToArray());
    }
    // Acceptance is mandatory. No suspension or forced assignment when the position is vacant.
    public static int? Recruit(IEnumerable<ManagementCandidate> ranked,Func<ManagementCandidate,bool> accepted)=>
        ranked.Where(c=>c.Eligible&&c.Available&&c.WorkerUID>0).FirstOrDefault(accepted)?.WorkerUID;

    public static ManagementAppointmentResult UpdateManagementHistory(int companyUID,int? previousWorker,int? appointedWorker,
        DateOnly date,bool accepted,Func<int,IEnumerable<BusinessEmploymentType>> completePositionsAfter,
        IEnumerable<BusinessHistoryEntry> history,Func<int> allocateUID)
    {
        if(companyUID<=0||appointedWorker is <=0||previousWorker is <=0||appointedWorker.HasValue&&!accepted)
            throw new InvalidOperationException("Management appointment must be accepted.");
        IReadOnlyList<BusinessHistoryEntry> rows=BusinessHistoryRules.PreserveStartingHistory(history);
        foreach(var worker in new[]{previousWorker,appointedWorker}.Where(w=>w.HasValue).Select(w=>w!.Value).Distinct())
            rows=BusinessHistoryRules.ReconcilePositions(worker,companyUID,date,completePositionsAfter(worker),rows,allocateUID).History;
        return new(appointedWorker,rows);
    }
    public static OwnershipCommunication Communication(string headline,string publicBody,bool emailEnabled,string privateBody)=>
        new(headline,publicBody,emailEnabled?privateBody:null);
}
