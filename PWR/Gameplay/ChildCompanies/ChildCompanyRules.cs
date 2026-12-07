namespace PWR.Gameplay.ChildCompanies;

// Domain names only; do not use ordinal values as Access lookup codes.
public enum CompanySize { Local, Territorial, Regional, National, Continental, International, Global }
public enum ChildManagementArea { Roster, Championships, EventsAndTv, Broadcasting }
public enum TrainingParticipation { Trainee, DevelopmentalWorker, MainRosterWorker }
public enum WorkerReaction { Negative, Neutral, Positive }
public enum CallUpStatus { Pending, Cancelled, Completed }

public sealed record ChildCompanySettings(string Name, string Initials, string Logo,
    int HomeRegionId, int ProductId, CompanySize StartingSize, int CeoId, int HeadBookerId);

public sealed record ChildEstablishment(ChildCompanySettings Settings, int ParentCompanyId,
    DateOnly OpenedOn, decimal Cost, decimal ParentFundsAfter, decimal ChildBalance,
    IReadOnlyDictionary<int, decimal> StartingPopularity)
{
    public bool IsOperational => true;
    public bool IsAiControlled => true;
}

public readonly record struct MonthlyConsolidation(decimal ParentFundsAfter,
    decimal ChildBalanceAfter, decimal ChildNetResult, decimal AmountTransferred);

public static class ChildCompanyRules
{
    // Pending decision register: ../PENDING-DECISIONS.md
    // TODO(PWR-CC-02): Finalize AI investment, recruitment, assignment and Call Up policies.
    // TODO(PWR-INT-01): Verify existing MDB mappings before persistence.
    public static IReadOnlyList<ChildManagementArea> ManagementAreas { get; } =
        Array.AsReadOnly(Enum.GetValues<ChildManagementArea>());

    public static bool MeetsParentSize(CompanySize size) =>
        size is CompanySize.National or CompanySize.Continental or CompanySize.International or CompanySize.Global;

    public static decimal EstablishmentCost(CompanySize startingSize) => startingSize switch
    {
        CompanySize.Local => 250_000m,
        CompanySize.Territorial => 1_000_000m,
        CompanySize.Regional => 5_000_000m,
        _ => throw new ArgumentOutOfRangeException(nameof(startingSize))
    };

    public static bool CanEstablish(CompanySize parentSize, CompanySize startingSize,
        decimal parentFunds, bool parentOperational) =>
        parentOperational && MeetsParentSize(parentSize) &&
        (startingSize is CompanySize.Local or CompanySize.Territorial or CompanySize.Regional) &&
        parentFunds >= EstablishmentCost(startingSize);

    // TODO(PWR-CC-01): Connect minimum regional popularity to the Company Size rules.
    // The Company Size system supplies minimum regional popularity, never the parent's ratings.
    // The caller validates region, product and appointed workers against the existing world.
    public static ChildEstablishment Establish(ChildCompanySettings settings, int parentCompanyId,
        CompanySize parentSize, decimal parentFunds, bool parentOperational, DateOnly gameDate,
        Func<int, CompanySize, IReadOnlyDictionary<int, decimal>> minimumPopularity)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(minimumPopularity);
        if (string.IsNullOrWhiteSpace(settings.Name) || string.IsNullOrWhiteSpace(settings.Initials))
            throw new ArgumentException("Company name and initials are required.", nameof(settings));
        if (!CanEstablish(parentSize, settings.StartingSize, parentFunds, parentOperational))
            throw new InvalidOperationException("Child company establishment requirements are not met.");
        var popularity = minimumPopularity(settings.HomeRegionId, settings.StartingSize);
        var snapshot = new System.Collections.ObjectModel.ReadOnlyDictionary<int, decimal>(
            new Dictionary<int, decimal>(popularity));
        var cost = EstablishmentCost(settings.StartingSize);
        return new(settings, parentCompanyId, gameDate, cost, parentFunds - cost, 0m, snapshot);
    }

    // TODO(PWR-INT-02): Persist consolidated balances, monthly markers and separate company history atomically.
    // This is the net result transfer, not a second posting of the individual income/expense lines.
    // Persist month markers, both balances and original child records atomically in the finance layer.
    public static MonthlyConsolidation ConsolidateMonth(decimal parentFunds, decimal childNetResult,
        bool alreadyConsolidated)
    {
        return alreadyConsolidated
            ? new(parentFunds, 0m, childNetResult, 0m)
            : new(parentFunds + childNetResult, 0m, childNetResult, childNetResult);
    }

    public static bool CanEnterIndependentBankruptcy(bool parentOperational) => !parentOperational;
    public static bool CanManage(ChildManagementArea area, bool isDirectParent, bool childOperational) =>
        isDirectParent && childOperational && ManagementAreas.Contains(area);

    public static bool CanAccessParentTrainingFacility(int companyId, int? parentId,
        int facilityOwnerId, bool facilityOperational) =>
        facilityOperational && (companyId == facilityOwnerId || parentId == facilityOwnerId);

    public static bool CanRecruitParentFacilityGraduate(int recruitingCompanyId, int? parentId,
        int facilityOwnerId, bool graduateAvailable, bool companyOperational) =>
        companyOperational && graduateAvailable &&
        (recruitingCompanyId == facilityOwnerId || parentId == facilityOwnerId);

    public static bool MayParticipateInTraining(TrainingParticipation classification,
        bool hasFacilityAccess, bool optionalMainRosterAssignment) =>
        hasFacilityAccess && (classification switch
        {
            TrainingParticipation.Trainee => true,
            TrainingParticipation.DevelopmentalWorker => true,
            TrainingParticipation.MainRosterWorker => optionalMainRosterAssignment,
            _ => false
        });
}
