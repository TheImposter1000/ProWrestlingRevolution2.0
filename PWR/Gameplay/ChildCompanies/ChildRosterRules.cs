namespace PWR.Gameplay.ChildCompanies;

// A single existing contract, with its complete original terms supplied by the contract system.
// RosterCompanyId is availability, not a second employment contract.
public sealed record RosterContract<TTerms>(int ContractId, int WorkerId, int EmployerCompanyId,
    int RosterCompanyId, TTerms Terms);

public sealed record PendingCallUp(int ContractId, int WorkerId, int ChildCompanyId, int ParentCompanyId,
    DateOnly InitiatedOn, DateOnly EffectiveOn, CallUpStatus Status = CallUpStatus.Pending);

public sealed record CallUpCompletion<TTerms>(RosterContract<TTerms> Contract,
    PendingCallUp CallUp, IReadOnlyList<int> ChampionshipsToVacate, DateOnly ReignEndDate);

public sealed record ChildClosure<TTerms>(IReadOnlyList<RosterContract<TTerms>> TransferredContracts,
    IReadOnlyList<PendingCallUp> ResolvedCallUps, DateOnly ClosedOn);

public static class ChildRosterRules
{
    // TODO(PWR-CC-03): Finalize assignment/Call Up reactions and morale effects.
    // Eligibility is evaluated by the existing contracts/roster systems before the assignment.
    public static RosterContract<TTerms> SendToChild<TTerms>(RosterContract<TTerms> contract,
        int parentId, int childId, bool isDirectChild, bool eligible, bool childOperational)
    {
        if (!isDirectChild || parentId == childId || !childOperational || !eligible ||
            contract.EmployerCompanyId != parentId || contract.RosterCompanyId != parentId)
            throw new InvalidOperationException("Worker cannot be assigned to this child company.");
        return contract with { RosterCompanyId = childId };
    }

    public static PendingCallUp InitiateCallUp<TTerms>(RosterContract<TTerms> contract,
        int parentId, int childId, DateOnly gameDate, bool isDirectChild,
        bool eligible, bool alreadyPending)
    {
        if (!isDirectChild || parentId == childId || !eligible || alreadyPending ||
            contract.RosterCompanyId != childId ||
            (contract.EmployerCompanyId != childId && contract.EmployerCompanyId != parentId))
            throw new InvalidOperationException("Worker is not eligible for a new Call Up.");
        return new(contract.ContractId, contract.WorkerId, childId, parentId,
            gameDate, gameDate.AddMonths(1));
    }

    public static bool CanCancel(PendingCallUp callUp, DateOnly date) =>
        callUp.Status == CallUpStatus.Pending && date < callUp.EffectiveOn;

    public static PendingCallUp Cancel(PendingCallUp callUp, DateOnly date) =>
        CanCancel(callUp, date) ? callUp with { Status = CallUpStatus.Cancelled } :
        throw new InvalidOperationException("This Call Up cannot be cancelled.");

    public static bool IsDue(PendingCallUp callUp, DateOnly date) =>
        callUp.Status == CallUpStatus.Pending && date >= callUp.EffectiveOn;

    // TODO(PWR-CC-04): Finalize notification lead time and booking AI departure planning.
    // Notification lead time is deliberately supplied by the notification system.
    public static bool ShouldNotify(PendingCallUp callUp, DateOnly date, int leadDays, bool alreadyNotified)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(leadDays);
        var daysRemaining = callUp.EffectiveOn.DayNumber - date.DayNumber;
        return !alreadyNotified && callUp.Status == CallUpStatus.Pending &&
            daysRemaining > 0 && daysRemaining <= leadDays;
    }

    public static bool RequiresDeparturePlanning(PendingCallUp callUp) =>
        callUp.Status == CallUpStatus.Pending;

    // TODO(PWR-CC-05): Review pending Call Up conflicts, expired contracts, closure and title history.
    // heldChildChampionshipIds must be the titles still held at the effective date.
    // The booking/title history service ends the existing reign and vacates each title.
    public static CallUpCompletion<TTerms> Complete<TTerms>(RosterContract<TTerms> contract,
        PendingCallUp callUp, DateOnly date, IEnumerable<int> heldChildChampionshipIds)
    {
        if (!IsDue(callUp, date) || contract.ContractId != callUp.ContractId ||
            contract.WorkerId != callUp.WorkerId || contract.RosterCompanyId != callUp.ChildCompanyId ||
            (contract.EmployerCompanyId != callUp.ChildCompanyId &&
             contract.EmployerCompanyId != callUp.ParentCompanyId))
            throw new InvalidOperationException("Call Up is not due or no longer matches the contract.");
        return new(contract with
        {
            EmployerCompanyId = callUp.ParentCompanyId,
            RosterCompanyId = callUp.ParentCompanyId
        }, callUp with { Status = CallUpStatus.Completed },
        Array.AsReadOnly(heldChildChampionshipIds.Distinct().ToArray()), callUp.EffectiveOn);
    }

    // TODO(PWR-INT-02): Apply closure and transfers atomically, preserving historical records.
    // The company service marks the child permanently closed, retains histories and leaves
    // parent-owned facilities untouched. Apply this plan atomically, never insert new contracts.
    public static ChildClosure<TTerms> Close<TTerms>(int parentId, int childId,
        bool isDirectChild, bool childOperational, DateOnly date,
        IEnumerable<RosterContract<TTerms>> contracts, IEnumerable<PendingCallUp> callUps)
    {
        if (!isDirectChild || !childOperational || parentId == childId)
            throw new InvalidOperationException("This child company cannot be closed.");
        var transfers = contracts.Where(c =>
            c.EmployerCompanyId == childId ||
            (c.EmployerCompanyId == parentId && c.RosterCompanyId == childId))
            .GroupBy(c => c.ContractId).Select(g =>
            {
                var original = g.Single(); // duplicate input is a data integrity error, not another contract
                return original with { EmployerCompanyId = parentId, RosterCompanyId = parentId };
            }).ToArray();
        var transferredIds = transfers.Select(c => c.ContractId).ToHashSet();
        var resolved = callUps.Where(c => c.ChildCompanyId == childId &&
            c.ParentCompanyId == parentId && c.Status == CallUpStatus.Pending)
            .Select(c => c with { Status = transferredIds.Contains(c.ContractId)
                ? CallUpStatus.Completed : CallUpStatus.Cancelled }).ToArray();
        return new(Array.AsReadOnly(transfers), Array.AsReadOnly(resolved), date);
    }
}
