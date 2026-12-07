using System.Globalization;

namespace PWR.Gameplay.TrainingFacilities;

// Shared by Child Companies and Training Facilities. Do not generate a second event or award per recipient.
public enum SeminarMentorStatus { ActiveMainRosterWrestler, RetiredWrestler }
public enum SeminarFrequency { Rare, Occasional }
public enum SeminarOutcome { Terrible, Poor, Average, Good, VeryGood, Excellent }

public sealed record SeminarParticipantGain(int WorkerId, string WorkerName, decimal ExperienceGain);
public sealed record SeminarNews(string Headline, string Article);
public sealed record SeminarEmail(string Subject, string Message, IReadOnlyList<int> RecipientCompanyIds);
public sealed record SeminarResult(SeminarNews News, SeminarEmail Email,
    IReadOnlyList<SeminarParticipantGain> ExperienceGains);

public static class SeminarRules
{
    public static SeminarFrequency Frequency(SeminarMentorStatus status) => status switch
    {
        SeminarMentorStatus.ActiveMainRosterWrestler => SeminarFrequency.Rare,
        SeminarMentorStatus.RetiredWrestler => SeminarFrequency.Occasional,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    // TODO(PWR-SEM-01): Finalize mentor eligibility, seminar frequency and occurrence probabilities.
    // Experience, personality and attributes are assessed by the caller's approved probability policy.
    // No unapproved numeric probabilities or minimum Experience thresholds are assigned here.
    public static bool ShouldOccur(bool companyOwnedFacility, bool operational,
        bool eligibleExperiencedMentor, bool available, double approvedProbability, double randomSample)
    {
        if (!double.IsFinite(approvedProbability) || approvedProbability is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(approvedProbability));
        if (!double.IsFinite(randomSample) || randomSample is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(randomSample));
        return companyOwnedFacility && operational && eligibleExperiencedMentor && available &&
            randomSample < approvedProbability;
    }

    // TODO(PWR-SEM-02): Finalize probabilities and thresholds for the six outcomes.
    public static string Feedback(SeminarOutcome outcome) => outcome switch
    {
        SeminarOutcome.Terrible => "extremely poorly",
        SeminarOutcome.Poor => "poorly",
        SeminarOutcome.Average => "reasonably well",
        SeminarOutcome.Good => "well",
        SeminarOutcome.VeryGood => "very well",
        SeminarOutcome.Excellent => "extremely well",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    // TODO(PWR-SEM-03): Finalize Experience multiplier (0.1 vs 0.01), individual gains and cap.
    // Multiplier has no default: 0.1 and 0.01 are unresolved alternatives.
    public static decimal MaximumExperienceGain(decimal mentorExperience, decimal approvedMultiplier)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mentorExperience);
        ArgumentOutOfRangeException.ThrowIfNegative(approvedMultiplier);
        return mentorExperience * approvedMultiplier;
    }

    // Each participant's evaluator receives the outcome and cap; the caller provides
    // individual personality, attributes and willingness to learn in the evaluator.
    // A negative or neutral seminar may yield zero. Do not alter any other statistic.
    public static SeminarParticipantGain EvaluateParticipant(int workerId, string workerName,
        SeminarOutcome outcome, decimal maximumGain, Func<SeminarOutcome, decimal, decimal> evaluator)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumGain);
        ArgumentNullException.ThrowIfNull(evaluator);
        var gain = evaluator(outcome, maximumGain);
        if (gain < 0 || gain > maximumGain)
            throw new InvalidOperationException("Seminar gain is outside its approved bounds.");
        return new(workerId, workerName, gain);
    }

    // TODO(PWR-INT-02): Persist unique seminar event/gains before sending reports.
    // Results are calculated once. News is public; individual gains appear only in private email.
    // The processing service must persist event identity and gains once before dispatching this report.
    public static SeminarResult CreateReport(string mentorName, string facilityName, string facilityTypeName,
        SeminarOutcome outcome, int owningCompanyId, int? relevantChildCompanyId,
        IEnumerable<SeminarParticipantGain> participantResults)
    {
        var feedback = Feedback(outcome);
        var participants = participantResults.ToArray();
        if (participants.Any(p => p.ExperienceGain < 0) ||
            participants.Select(p => p.WorkerId).Distinct().Count() != participants.Length)
            throw new InvalidOperationException("Seminar participants must be unique with nonnegative gains.");
        var gains = participants.Where(p => p.ExperienceGain > 0).ToArray();
        var recipients = relevantChildCompanyId.HasValue && relevantChildCompanyId.Value != owningCompanyId
            ? new[] { owningCompanyId, relevantChildCompanyId.Value } : new[] { owningCompanyId };
        var details = gains.Length == 0
            ? "No workers received an Experience increase."
            : "Here are the following workers who benefited from the seminar:\n\n" +
              string.Join("\n", gains.Select(p => $"{p.WorkerName}: +{p.ExperienceGain.ToString("0.00", CultureInfo.InvariantCulture)} Experience"));
        return new(
            new($"{mentorName} visits {facilityName}",
                $"{mentorName} trained with the stars of tomorrow down at the {facilityName}. The feedback from trainers was that the training went {feedback}."),
            new($"{mentorName} visited {facilityTypeName}",
                $"{mentorName} recently held a seminar at the {facilityName}. It went {feedback}. {details}",
                Array.AsReadOnly(recipients)),
            Array.AsReadOnly(gains));
    }
}
