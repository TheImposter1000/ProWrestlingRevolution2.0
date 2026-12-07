namespace PWR.Gameplay.TrainingFacilities;

// Facility, graduation, AI hiring, closure and gender codes match the legacy editor.
// Other enums here express domain concepts, not unverified Access lookup values.
public enum TrainingFacilityType : byte { WrestlingSchool = 1, Dojo = 2, PerformanceCenter = 3 }
public enum GraduateGender : byte { AllMale = 1, MostlyMale, Mixed, MostlyFemale, AllFemale }
public enum AiGraduateHiring : byte { Normal = 1, Likely, VeryLikely, Automatic }
public enum FacilityClosureType : byte { SoftClose = 1, HardClose }
public enum RequiredCompanySize { Local, Regional, National }
public enum GraduateRole { Wrestler, Manager, Referee, Announcer, ColourCommentator, Personality }
public enum GraduateLoyalty : byte { None = 0, Normal = 1, TrueBorn = 2, Professional = 3, Personal = 4 }
public enum TrainingAssignmentReason : byte
{
    DevelopOverallSkills = 1, DevelopTechnicalSkills = 2, DevelopFlyingSkills = 3,
    DevelopBrawlingSkills = 4, DevelopEntertainmentSkills = 5, DevelopPerformanceSkills = 6,
    DevelopPhysicalSkills = 7, DevelopRefereeingSkills = 8, DevelopBroadcastingSkills = 9,
    GetIntoShape = 10, RemoveRingRust = 11
}
public enum PhysiqueObjective { ChangeBodyType, LoseWeight }
public enum CoachPosition { HeadCoach, AssistantHeadCoach, Coach }

public readonly record struct EstablishmentTerms(RequiredCompanySize MinimumSize,
    decimal Cost, int Training, int Facilities);
public readonly record struct RatingUpgrade(int NewRating, decimal Cost);
public readonly record struct CoachingCapacity(int HeadCoach, int AssistantHeadCoach, int Coaches)
{
    public int Total => HeadCoach + AssistantHeadCoach + Coaches;
    public int For(CoachPosition position) => position switch
    {
        CoachPosition.HeadCoach => HeadCoach,
        CoachPosition.AssistantHeadCoach => AssistantHeadCoach,
        CoachPosition.Coach => Coaches,
        _ => throw new ArgumentOutOfRangeException(nameof(position))
    };
}

/// <summary>Specified training facility rules. Pure calculations; no database writes or invented simulation formulas.</summary>
public static class TrainingFacilityRules
{
    // Pending decision register: ../PENDING-DECISIONS.md
    // TODO(PWR-TF-02): Finalize monthly operating expense formula by type and both ratings.
    // TODO(PWR-TF-06): Finalize AI facility investment and closure policies.
    // TODO(PWR-TF-11): Define meaningful development report threshold and grouping.
    // TODO(PWR-INT-01): Verify existing MDB mappings before persistence.
    // TODO(PWR-INT-02): Connect transactional persistence, simulation and approved interfaces.
    public static readonly DateOnly PerformanceCenterAvailableFrom = new(2010, 1, 1);
    // TODO(PWR-TF-01): Review provisional establishment and rating change balancing values at final stage.
    public static EstablishmentTerms Establishment(TrainingFacilityType type) => type switch
    {
        TrainingFacilityType.WrestlingSchool => new(RequiredCompanySize.Local, 50_000m, 20, 20),
        TrainingFacilityType.Dojo => new(RequiredCompanySize.Regional, 250_000m, 40, 40),
        TrainingFacilityType.PerformanceCenter => new(RequiredCompanySize.National, 2_500_000m, 60, 60),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    // The caller resolves the existing company-size classification and parent authority.
    // Never cast a database company-size code directly to RequiredCompanySize.
    public static bool CanEstablish(TrainingFacilityType type, DateOnly gameDate,
        bool meetsMinimumSize, decimal availableFunds, bool authorizedDecisionMaker)
    {
        var terms = Establishment(type);
        return authorizedDecisionMaker && meetsMinimumSize && availableFunds >= terms.Cost &&
            (type != TrainingFacilityType.PerformanceCenter || gameDate >= PerformanceCenterAvailableFrom);
    }

    public static DateOnly FirstPermittedGraduation(DateOnly actualOpenedDate) => actualOpenedDate.AddMonths(12);

    private static void ValidateRating(int rating)
    {
        if (rating is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(rating));
    }

    public static RatingUpgrade Upgrade(int currentRating, bool trainingRating)
    {
        ValidateRating(currentRating);
        if (currentRating == 100) return new(100, 0m);
        var cost = currentRating switch
        {
            < 20 => trainingRating ? 5_000m : 10_000m,
            < 40 => trainingRating ? 10_000m : 25_000m,
            < 60 => trainingRating ? 25_000m : 50_000m,
            < 80 => trainingRating ? 50_000m : 100_000m,
            < 90 => trainingRating ? 100_000m : 250_000m,
            _ => trainingRating ? 250_000m : 500_000m
        };
        return new(Math.Min(100, currentRating + 5), cost);
    }

    // TODO(PWR-TF-07): Resolve over-capacity assignments/coaches following downgrades.
    public static bool CanDowngrade(int currentRating, int requestedRating)
    {
        ValidateRating(currentRating);
        ValidateRating(requestedRating);
        return requestedRating < currentRating;
    }

    public static int AnnualGraduateCapacity(int facilities)
    {
        ValidateRating(facilities);
        return facilities == 100 ? 12 : Math.Max(2, facilities / 10 + 1);
    }

    // Both predefined and generated graduates count against the same annual entitlement.
    public static int RemainingGraduateCapacity(int facilities, int graduatesAlreadyCountedThisYear)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(graduatesAlreadyCountedThisYear);
        return Math.Max(0, AnnualGraduateCapacity(facilities) - graduatesAlreadyCountedThisYear);
    }

    // TODO(PWR-TF-03): Finalize fluid graduation timing and probability.
    // Fluid scheduling still needs an approved probability; this is only a calendar eligibility check.
    public static bool IsGraduationEligible(DateOnly gameDate, DateOnly? blockedUntil,
        bool isOperational, bool allowGraduations, byte graduationMonth,
        int facilities, int graduatesAlreadyCountedThisYear)
    {
        if (graduationMonth > 12) throw new ArgumentOutOfRangeException(nameof(graduationMonth));
        var remaining = RemainingGraduateCapacity(facilities, graduatesAlreadyCountedThisYear);
        return isOperational && allowGraduations && remaining > 0 &&
            (!blockedUntil.HasValue || gameDate >= blockedUntil.Value) &&
            (graduationMonth == 0 || gameDate.Month == graduationMonth);
    }

    // TODO(PWR-TF-04): Finalize graduate generation distributions and review provisional role weights.
    // The supplied percentile must be uniformly sampled from 0 through 99 by the simulation.
    public static GraduateRole DetermineGraduateRole(TrainingFacilityType type, int percentile)
    {
        _ = Establishment(type);
        if (percentile is < 0 or > 99) throw new ArgumentOutOfRangeException(nameof(percentile));
        if (type != TrainingFacilityType.PerformanceCenter) return GraduateRole.Wrestler;
        return percentile switch
        {
            < 70 => GraduateRole.Wrestler,
            < 78 => GraduateRole.Manager,
            < 86 => GraduateRole.Referee,
            < 91 => GraduateRole.Announcer,
            < 96 => GraduateRole.ColourCommentator,
            _ => GraduateRole.Personality
        };
    }

    public static bool CanAffiliate(TrainingFacilityType type, bool independentlyOwned, bool isOperational)
    {
        _ = Establishment(type);
        return type == TrainingFacilityType.WrestlingSchool && independentlyOwned && isOperational;
    }

    public static decimal AffiliationContribution(decimal monthlyOperatingExpense)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(monthlyOperatingExpense);
        return monthlyOperatingExpense * 0.25m;
    }

    // TODO(PWR-TF-05): Finalize AI graduate hiring, recruitment handling and randomized loyalty strength.
    public static bool QualifiesForTrueBornLoyalty(bool firstEmploymentThroughCompanyOwnedFacility) =>
        firstEmploymentThroughCompanyOwnedFacility;

    public static bool CanTransferOwnership(bool isCompanyOwned, bool isParentToChildOrChildToParent,
        bool authorizedParentDecisionMaker) =>
        isCompanyOwned && isParentToChildOrChildToParent && authorizedParentDecisionMaker;

    // TODO(PWR-TF-12): Resolve existing Soft Close/Hard Close semantics and scheduled closures.
    public static bool RequiresClosure(bool companyOwned, bool owningCompanyCeasedOperations,
        bool hasIndividualFounder, bool founderDiedOrPermanentlyLeftBusiness) =>
        companyOwned ? owningCompanyCeasedOperations : hasIndividualFounder && founderDiedOrPermanentlyLeftBusiness;

    public static CoachingCapacity CoachCapacity(int training)
    {
        ValidateRating(training);
        return training switch
        {
            < 20 => new(1, 0, 0),
            < 40 => new(1, 0, 1),
            < 60 => new(1, 0, 2),
            < 80 => new(1, 1, 2),
            _ => new(1, 1, 3)
        };
    }

    public static bool CanAppointCoach(int training, CoachPosition position, int occupiedPositionsOfType,
        int totalOccupied, bool isOperational, bool isRetiredWrestler, bool contractedToOwner,
        bool hasConflictingTravelRole)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(occupiedPositionsOfType);
        ArgumentOutOfRangeException.ThrowIfNegative(totalOccupied);
        var capacity = CoachCapacity(training);
        var slots = capacity.For(position);
        return isOperational && isRetiredWrestler && contractedToOwner && !hasConflictingTravelRole &&
            occupiedPositionsOfType < slots && totalOccupied < capacity.Total;
    }

    public static bool CoachingMustEnd(bool stillContractedToOwner, bool returnedToActiveWrestling) =>
        !stillContractedToOwner || returnedToActiveWrestling;

    public static int ContractedWorkerCapacity(TrainingFacilityType type, int facilities)
    {
        _ = Establishment(type);
        ValidateRating(facilities);
        if (type != TrainingFacilityType.PerformanceCenter) return 0;
        return Math.Min(25, (facilities / 20 + 1) * 5);
    }

    // TODO(PWR-TF-08): Finalize assignment eligibility, coach effects, training and ring rust rates, physical limits.
    // TODO(PWR-TF-09): Finalize assignment reactions, physique agreement and morale effects.
    // Role-specific permissions and reaction results come from their own gameplay systems.
    public static bool CanAssignWorker(TrainingFacilityType type, int facilities, int activeAssignments,
        bool isOperational, bool contractedWorker, bool accessibleCenter, bool hasActiveAssignment,
        bool reasonAllowedForRoles, bool isPhysiqueRequest, bool workerAgreed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(activeAssignments);
        var capacity = ContractedWorkerCapacity(type, facilities);
        return isOperational && contractedWorker && accessibleCenter && !hasActiveAssignment &&
            reasonAllowedForRoles && (!isPhysiqueRequest || workerAgreed) && activeAssignments < capacity;
    }

    public static bool CanAttendTraining(bool medicallyAvailable, bool schedulePermits, bool locationPermits,
        bool otherwiseAvailable) => medicallyAvailable && schedulePermits && locationPermits && otherwiseAvailable;

    public static bool CanRequestWeightLoss(int currentWeight, int targetWeight, int minimumAchievableWeight,
        int maximumAchievableWeight) =>
        minimumAchievableWeight <= maximumAchievableWeight && targetWeight < currentWeight &&
        targetWeight >= minimumAchievableWeight && targetWeight <= maximumAchievableWeight;

    // TODO(PWR-TF-10): Finalize style-dependent active body type bonuses with Match Rating.
    // No body type numeric codes are introduced; the existing worker lookup must be mapped first.
    public static int ConditioningTier(string bodyType) => bodyType switch
    {
        "Flabby" or "Obese" => 1,
        "Skinny" or "Plus Size" or "Heavyset" => 2,
        "Average" or "Stocky" or "Curvy" or "Bulky" => 3,
        "Lean" or "Toned" or "Athletic" => 4,
        "Defined" or "Muscular" or "Ripped" => 5,
        _ => throw new ArgumentException("Unrecognized existing body type.", nameof(bodyType))
    };

    public static bool IsRingRustObjectiveComplete(int ringRust) => ringRust == 0;
    public static bool IsWeightLossObjectiveComplete(int currentWeight, int targetWeight) => currentWeight <= targetWeight;
    public static bool IsBodyTypeObjectiveComplete(byte currentBodyType, byte targetBodyType) => currentBodyType == targetBodyType;
}
