namespace PWR.Gameplay.Broadcasting;

public static class BroadcastComplianceRules
{
    // TODO(PWR-BC-11): Finalize rating shortfall boundaries, content severity, tolerance,
    // satisfaction thresholds/recovery, fines, settlement and termination decisions.
    // TODO(PWR-BC-13): Finalize industry reputation recovery, restriction scope by severity/size and duration balance.
    // TODO(PWR-BC-14): Finalize Assistant expiration warning timing and notification/event lifecycle.

    public static BroadcastFailureSeverity? ClassifyRatingFailure(int showRating, int minimumRating,
        Func<int,BroadcastFailureSeverity> shortfallEvaluator)
    {
        if (showRating is <0 or >100 || minimumRating is <0 or >100)
            throw new ArgumentOutOfRangeException(nameof(showRating));
        if (showRating >= minimumRating) return null;
        var severity = shortfallEvaluator(minimumRating-showRating);
        if (severity is not (BroadcastFailureSeverity.Minor or BroadcastFailureSeverity.Moderate))
            throw new InvalidOperationException("Ordinary rating shortfall must be minor or moderate.");
        return severity;
    }

    public static BroadcastFailureSeverity ClassifyViolation(BroadcastFailureKind kind,
        BroadcastFailureSeverity? approvedContentSeverity = null) => kind switch
    {
        BroadcastFailureKind.ContentViolation when approvedContentSeverity is BroadcastFailureSeverity.Moderate
            or BroadcastFailureSeverity.Major => approvedContentSeverity.Value,
        BroadcastFailureKind.MissedProgramming or BroadcastFailureKind.CancelledBroadcast => BroadcastFailureSeverity.Major,
        BroadcastFailureKind.ExclusivityViolation => BroadcastFailureSeverity.Severe,
        _ => throw new ArgumentException("Rating/content classification requires its approved evaluator.")
    };

    public static BroadcastFailure CreateFailure(BroadcastingAgreement agreement, int? showId, DateOnly date,
        BroadcastFailureKind kind, BroadcastFailureSeverity severity)
    {
        if (!Enum.IsDefined(kind) || !Enum.IsDefined(severity))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (kind == BroadcastFailureKind.BelowMinimumRating &&
            severity is not (BroadcastFailureSeverity.Minor or BroadcastFailureSeverity.Moderate))
            throw new ArgumentException("Ordinary poor ratings are minor/moderate performance failures.");
        if (kind != BroadcastFailureKind.BelowMinimumRating && ClassifyViolation(kind,severity) != severity)
            throw new ArgumentException("Incorrect contractual failure severity.");
        return new(agreement.Id,agreement.BroadcasterId,agreement.CompanyId,showId,date,kind,severity);
    }

    // Ordinary poor ratings produce performance failures rather than an automatic fine.
    // Caller supplies an approved penalty decision, including any exceptional contractual basis.
    public static BroadcastFine? CreateFine(BroadcastFailure failure, bool approvedPenalty, decimal amount)
    {
        if (amount <0m) throw new ArgumentOutOfRangeException(nameof(amount));
        if (!approvedPenalty || amount == 0m) return null;
        return new(failure.AgreementId,failure.BroadcasterId,failure.CompanyId,failure.Date,amount);
    }

    // Policy sees relevant current history and may improve satisfaction after sustained recovery.
    // No permanent additive penalty count or invented thresholds.
    public static BroadcasterSatisfaction EvaluateSatisfaction(BroadcasterSatisfaction current,
        IReadOnlyList<BroadcastFailure> relevantFailures, Func<BroadcasterSatisfaction,IReadOnlyList<BroadcastFailure>,BroadcasterSatisfaction> evaluator)
    {
        var result = evaluator(current,relevantFailures);
        if (!Enum.IsDefined(result)) throw new InvalidOperationException("Invalid satisfaction stage.");
        return result;
    }

    public static BroadcastReputationImpact ReputationImpact(BroadcastTerminationReason reason) => reason switch
    {
        BroadcastTerminationReason.NormalExpiration or BroadcastTerminationReason.MutualCancellation or
        BroadcastTerminationReason.BroadcasterClosure => BroadcastReputationImpact.None,
        BroadcastTerminationReason.VoluntaryCancellation => BroadcastReputationImpact.PotentialMinor,
        BroadcastTerminationReason.ConsistentPoorPerformance => BroadcastReputationImpact.Negative,
        BroadcastTerminationReason.RepeatedContractualFailures => BroadcastReputationImpact.SignificantNegative,
        BroadcastTerminationReason.SevereContractualViolations => BroadcastReputationImpact.SevereNegative,
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };

    public static BroadcastTermination Terminate(BroadcastingAgreement agreement, DateOnly date,
        BroadcastTerminationReason reason, decimal settlement = 0m)
    {
        if (date < agreement.StartsOn || agreement.TerminatedOn.HasValue || settlement <0m)
            throw new InvalidOperationException("Invalid agreement termination.");
        return new(agreement with { TerminatedOn = date },reason,ReputationImpact(reason),settlement);
    }

    public static BroadcastTermination? RequestCancellation(BroadcastingAgreement agreement, DateOnly date,
        CancellationResponse response, decimal requestedSettlement, bool settlementAccepted)
    {
        if (!Enum.IsDefined(response) || requestedSettlement <0m)
            throw new ArgumentOutOfRangeException(nameof(response));
        if (response == CancellationResponse.Refuse ||
            (response == CancellationResponse.FinancialSettlement && !settlementAccepted)) return null;
        return Terminate(agreement,date,BroadcastTerminationReason.MutualCancellation,
            response == CancellationResponse.FinancialSettlement ? requestedSettlement : 0m);
    }

    public static IReadOnlyList<BroadcastTermination> CloseBroadcaster(int broadcasterId, DateOnly date,
        IEnumerable<BroadcastingAgreement> agreements) =>
        Array.AsReadOnly(agreements.Where(a => a.BroadcasterId == broadcasterId &&
            BroadcastAgreementRules.Active(a,date))
            .Select(a => Terminate(a,date,BroadcastTerminationReason.BroadcasterClosure)).ToArray());

    // Provisional approved design durations. Scope floor comes from the eventual severity/size policy.
    public static int RestrictionMonths(RestrictionCircumstance circumstance) => circumstance switch
    {
        RestrictionCircumstance.MinorContractualIssues => 3,
        RestrictionCircumstance.RepeatedPerformanceFailures => 6,
        RestrictionCircumstance.SeriousContractualFailures => 12,
        RestrictionCircumstance.SevereContractualViolations => 24,
        _ => throw new ArgumentOutOfRangeException(nameof(circumstance))
    };

    public static NegotiationRestriction CreateRestriction(int companyId, BroadcasterSize involvedSize,
        RestrictionCircumstance circumstance, DateOnly date,
        Func<BroadcasterSize,RestrictionCircumstance,BroadcasterSize> approvedScope)
    {
        var minimum = approvedScope(involvedSize,circumstance);
        if (!Enum.IsDefined(involvedSize) || !Enum.IsDefined(minimum))
            throw new ArgumentOutOfRangeException(nameof(involvedSize));
        return new(companyId,minimum,date,date.AddMonths(RestrictionMonths(circumstance)),circumstance);
    }

    public static bool IsRestricted(int companyId, BroadcasterSize targetSize, DateOnly date,
        IEnumerable<NegotiationRestriction> restrictions) =>
        restrictions.Any(r => r.CompanyId == companyId && targetSize >= r.MinimumRestrictedSize &&
            date >= r.StartsOn && date < r.ExpiresOn);

    // Derived active notifications; a resolved condition disappears. Existing unrelated agreements remain unaffected.
    public static IReadOnlyList<BroadcastNotification> Notifications(BroadcastingAgreement agreement, DateOnly date,
        DateOnly? scheduleExpiry, int approvedExpirationLeadDays, bool warningOutstanding, bool requirementsUnmet)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(approvedExpirationLeadDays);
        var result = new List<BroadcastNotification>();
        if (!BroadcastAgreementRules.Active(agreement,date)) return result.AsReadOnly();
        void Add(BroadcastNotificationKind kind) => result.Add(new(agreement.BroadcasterId,agreement.Id,kind));
        if (BroadcastAgreementRules.InRenewalWindow(agreement,date,scheduleExpiry)) Add(BroadcastNotificationKind.RenewalAvailable);
        int days = BroadcastAgreementRules.EffectiveExpiry(agreement,scheduleExpiry).DayNumber-date.DayNumber;
        if (days >0 && days <= approvedExpirationLeadDays) Add(BroadcastNotificationKind.AgreementExpiring);
        if (warningOutstanding) Add(BroadcastNotificationKind.BroadcasterWarning);
        if (requirementsUnmet) Add(BroadcastNotificationKind.AgreementRequirements);
        return result.AsReadOnly();
    }
}
