using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

/// <summary>
/// Confirmed persisted Database Editor classifications. Numeric IDs are storage
/// codes, not collection indices or arbitrary gameplay enum ordinals.
/// Legacy history-only categories remain distinct from live gameplay finish codes.
/// </summary>
public static class DatabaseClassificationCatalog
{
    private static IReadOnlyList<WorkerOption> Seq(int first, params string[] labels) =>
        System.Array.AsReadOnly(labels.Select((label, index) => new WorkerOption(first + index, label)).ToArray());

    public static IReadOnlyList<WorkerOption> ChemistryType { get; } = Seq(1,
        "Fighting Against", "Teaming With", "Managing", "Commentating With", "Booking With");

    public static IReadOnlyList<WorkerOption> ChemistryLevel { get; } = Seq(1,
        "Great", "Good", "Neutral", "Poor", "Awful");

    public static IReadOnlyList<WorkerOption> CommentaryExperience { get; } = Seq(1,
        "Very Low", "Low", "Adequate", "Excellent");

    public static IReadOnlyList<WorkerOption> FamilyRelationship { get; } = Seq(0,
        "None", "Parent / Child", "Siblings", "Half Siblings", "Step Siblings", "Grandparent / Grandchild", "Aunt / Uncle / Niece / Nephew", "Cousins", "Step Parent / Child", "Adoptive Parent / Child", "In Laws", "Other Relative");

    public static IReadOnlyList<WorkerOption> PersonalRelationship { get; } = Seq(0,
        "None", "Respect", "Friendship", "Strong Friendship", "Best Friends", "Loyalty", "Dislike", "Strong Dislike", "Hatred", "Bitter Rivals");

    public static IReadOnlyList<WorkerOption> ProfessionalRelationship { get; } = Seq(0,
        "None", "Professional Respect", "Strong Professional Respect", "Trusted Colleagues", "Professional Loyalty", "Friendly Competition", "Professional Rivalry", "Professional Distrust", "Professional Resentment", "Refuses To Work Together");

    public static IReadOnlyList<WorkerOption> RomanticRelationship { get; } = Seq(0,
        "None", "Married", "Engaged", "Dating", "Divorced", "Broken Up", "Permanent Split");

    public static IReadOnlyList<WorkerOption> CompanyOpinion { get; } = Seq(1,
        "Extremely Negative", "Very Negative", "Negative", "Quite Negative", "Mildly Negative", "Neutral", "Mildly Positive", "Quite Positive", "Positive", "Very Positive", "Extremely Positive");

    public static IReadOnlyList<WorkerOption> BroadcasterSize { get; } = Seq(1,
        "Tiny", "Very Small", "Small", "Medium", "Big", "Very Big", "Huge", "Enormous");

    public static IReadOnlyList<WorkerOption> BroadcasterType { get; } = Seq(1,
        "Terrestrial Pay Per View", "Terrestrial Commercial", "Terrestrial Public", "Terrestrial Subscription", "Cable Pay Per View", "Cable Commercial", "Cable Public", "Cable Subscription", "Internet Pay Per View", "Internet Commercial", "Internet Public", "Internet Subscription", "Satellite Pay Per View", "Satellite Commercial", "Satellite Public", "Satellite Subscription");

    public static IReadOnlyList<WorkerOption> BroadcastStyle { get; } = Seq(1,
        "No Focus", "Mainstream", "Pure Sports", "All Sports", "Kids", "Adults", "Sci Fi", "Horror", "Edgy Entertainment", "General Entertainment", "Combat Sports", "Wrestling Exclusive");

    public static IReadOnlyList<WorkerOption> WrestlingStance { get; } = Seq(1,
        "Highly Against", "Against", "Neutral", "Pro", "Highly Pro");

    public static IReadOnlyList<WorkerOption> BroadcastRisk { get; } = Seq(1,
        "Very Low", "Low", "Medium", "High", "Very High");

    public static IReadOnlyList<WorkerOption> ClosureType { get; } = Seq(1,
        "Soft Close", "Hard Close");

    public static IReadOnlyList<WorkerOption> CompanySize { get; } = Seq(1,
        "Local", "Territorial", "Regional", "National", "Continental", "International", "Global");

    public static IReadOnlyList<WorkerOption> BroadcastPurpose { get; } = Seq(1,
        "Default", "Normal Shows Only", "Lesser Shows Only", "Throwaway Shows Only", "Not Normal Shows", "Not Throwaway Shows");

    public static IReadOnlyList<WorkerOption> BroadcastTimeSlot { get; } = Seq(1,
        "On Demand", "Early Morning", "Morning", "Early Afternoon", "Afternoon", "Early Evening", "Prime Time", "Late Evening", "Late Night", "Graveyard");

    public static IReadOnlyList<WorkerOption> EventIntent { get; } = Seq(1,
        "Regular", "Special", "Major", "Flagship", "Throwaway");

    public static IReadOnlyList<WorkerOption> EventSchedule { get; } = Seq(1,
        "Annual", "Monthly", "Weekly", "One Time", "Biweekly", "Bimonthly", "Quarterly", "Semiannual");

    public static IReadOnlyList<WorkerOption> MatchFormat { get; } = Seq(1,
        "1 vs 1", "2 vs 2", "3 vs 3", "4 vs 4", "5 vs 5", "6 vs 6", "3 Way Singles", "4 Way Singles", "5 Way Singles", "6 Way Singles", "7 Way Singles", "8 Way Singles", "9 Way Singles", "10 Way Singles", "3 Way Tag Team", "4 Way Tag Team", "5 Way Tag Team", "6 Way Tag Team", "3 Way Trios", "4 Way Trios", "1 vs 2", "1 vs 3", "1 vs 4", "2 vs 3", "2 vs 4", "3 vs 4", "Battle Royal (10 Competitors)", "Battle Royal (11 Competitors)", "Battle Royal (12 Competitors)", "Battle Royal (13 Competitors)", "Battle Royal (14 Competitors)", "Battle Royal (15 Competitors)", "Battle Royal (16 Competitors)", "Battle Royal (17 Competitors)", "Battle Royal (18 Competitors)", "Battle Royal (19 Competitors)", "Battle Royal (20 Competitors)", "Battle Royal (21 Competitors)", "Battle Royal (22 Competitors)", "Battle Royal (23 Competitors)", "Battle Royal (24 Competitors)", "Battle Royal (25 Competitors)", "Battle Royal (26 Competitors)", "Battle Royal (27 Competitors)", "Battle Royal (28 Competitors)", "Battle Royal (29 Competitors)", "Battle Royal (30 Competitors)", "Battle Royal (31 Competitors)", "Battle Royal (32 Competitors)", "Battle Royal (33 Competitors)", "Battle Royal (34 Competitors)", "Battle Royal (35 Competitors)", "Battle Royal (36 Competitors)", "Battle Royal (37 Competitors)", "Battle Royal (38 Competitors)", "Battle Royal (39 Competitors)", "Battle Royal (40 Competitors)", "Battle Royal (41 Competitors)", "Battle Royal (42 Competitors)", "Battle Royal (43 Competitors)", "Battle Royal (44 Competitors)", "Battle Royal (45 Competitors)", "Battle Royal (46 Competitors)", "Battle Royal (47 Competitors)", "Battle Royal (48 Competitors)", "Battle Royal (49 Competitors)", "Battle Royal (50 Competitors)");

    public static IReadOnlyList<WorkerOption> MatchRules { get; } = Seq(1,
        "One Fall", "Two Of Three Falls", "Most Falls", "Elimination", "Total Elimination");

    public static IReadOnlyList<WorkerOption> MatchEntrances { get; } = Seq(1,
        "Regular", "Timed");

    public static IReadOnlyList<WorkerOption> MatchPrestige { get; } = Seq(1,
        "Very Low", "Low", "Medium", "High", "Very High", "Legendary");

    public static IReadOnlyList<WorkerOption> MatchHeld { get; } = Seq(1,
        "Ring", "Special Set", "Car Park / Backstage", "On Location (Cinematic)");

    public static IReadOnlyList<WorkerOption> MatchRisk { get; } = Seq(1,
        "Very Low", "Low", "Average", "High", "Very High");

    // Original 024/026 specifications use these identifiers (not zero-based positions).
    public static IReadOnlyList<WorkerOption> IncidentSignificance { get; } = Seq(1,
        "Insignificant (0 pts / 0d)", "Minor (±2 pts / 14d)", "Moderate (±5 pts / 30d)",
        "Significant (±10 pts / 60d)", "Major (±20 pts / 90d)",
        "Exceptional (±35 pts / 180d)", "Phenomenal (±50 pts / 365d)");

    // Restore the original ContractEditorLookups identifiers.
    public static IReadOnlyList<WorkerOption> ContractAlignment { get; } = Seq(0,
        "Neutral", "Face", "Heel", "Tweener");

    // Original tblExcursion.Ends: 0 = specific date; 1..36 = remaining months.
    // Not the six negotiation duration-option identifiers.
    public static IReadOnlyList<WorkerOption> ExcursionEnds { get; } =
        System.Array.AsReadOnly(Enumerable.Range(0, 37).Select(n => new WorkerOption(
            n, n == 0 ? "Specific Date" : n == 1 ? "1 Month" : $"{n} Months")).ToArray());

    // Preserve existing weekly/fortnightly/monthly/unscheduled editor identifiers.
    public static IReadOnlyList<WorkerOption> PodcastFrequency { get; } = Seq(2,
        "Weekly", "Every Two Weeks", "Monthly", "Manual");

    // Existing 1 Active, 2 On Hold, 3 Concluded; the approved gameplay
    // statuses add Draft, Abandoned and Transitioned at their domain IDs.
    public static IReadOnlyList<WorkerOption> StorylineStatus { get; } = Seq(0,
        "Draft", "Active", "On Hold", "Completed", "Abandoned", "Transitioned");

    public static IReadOnlyList<WorkerOption> StorylineImportance { get; } = Seq(1,
        "Minor", "Standard", "Major");

    public static IReadOnlyList<WorkerOption> PodcastType { get; } = Seq(0,
        "Interviews", "Event Coverage");

    public static IReadOnlyList<WorkerOption> PodcastFormat { get; } = Seq(0,
        "Audio Only", "Audio and Video");

    public static IReadOnlyList<WorkerOption> CommercialSignificance { get; } = Seq(0,
        "Minor", "Moderate", "Significant", "Major", "Landmark");

    public static IReadOnlyList<WorkerOption> SponsorshipType { get; } = Seq(0,
        "Corporate Partner", "Venue Naming Rights");

    public static IReadOnlyList<WorkerOption> FacilityType { get; } = Seq(1,
        "Wrestling School", "Dojo", "Performance Center");

    public static IReadOnlyList<WorkerOption> GraduateGender { get; } = Seq(1,
        "All Male", "Mostly Male", "Mixed", "Mostly Female", "All Female");

    public static IReadOnlyList<WorkerOption> AiGraduateHiring { get; } = Seq(1,
        "Normal", "Likely", "Very Likely", "Automatic");

    public static IReadOnlyList<WorkerOption> GraduationMonth { get; } = Seq(0,
        "Fluid", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December");

    public static IReadOnlyList<WorkerOption> TryoutDuration { get; } = Seq(1,
        "1 day", "2 days", "3 days");

    public static IReadOnlyList<WorkerOption> VenueManagement { get; } = Seq(0,
        "Wrestling Friendly", "Accommodating", "Balanced", "Conservative", "Highly Selective");

    public static IReadOnlyList<WorkerOption> VenueType { get; } = Seq(1,
        "Venue", "Location");

    public static IReadOnlyList<WorkerOption> ShowPlacement { get; } = Seq(1,
        "Pre Show", "Main Show", "Post Show");

    public static IReadOnlyList<WorkerOption> ShowHistoryType { get; } = Seq(1,
        "Event", "Television Show", "Television Special");

    public static IReadOnlyList<WorkerOption> ShowHistoryResult { get; } = Seq(0,
        "Unknown", "Pinfall", "Submission", "Disqualification", "Count Out", "Knockout", "Referee Stoppage", "Time Limit Draw", "Double Count Out", "Double Disqualification", "No Contest", "Over the Top Rope", "Escape", "Retrieve Object", "Forfeit", "Other");

    public static IReadOnlyList<WorkerOption> StorylineType { get; } = Seq(1,
        "Personal Rivalry", "Championship Pursuit", "Championship Rivalry", "Tag Team Rivalry", "Faction Rivalry", "Faction Development", "Character Development", "Career Development", "Betrayal", "Partnership", "Authority Conflict", "Tournament", "Other");

    public static IReadOnlyList<WorkerOption> StorylineStage { get; } = Seq(1,
        "Introduction", "Development", "Escalation", "Climax", "Resolution");

    public static IReadOnlyList<WorkerOption> StorylineRole { get; } = Seq(1,
        "Central", "Major", "Supporting", "Minor");

    public static IReadOnlyList<WorkerOption> Merchandising { get; } = Seq(1,
        "Basic", "Amateur", "Small Scale", "Developing", "Established", "Professional", "Commercial", "Industrial", "Premium", "World Class");

    public static IReadOnlyList<WorkerOption> ProductionValues { get; } = Seq(1,
        "Basic", "Amateur", "Semi-Professional", "Professional", "High Quality", "Premium", "Elite", "World Class");

    public static IReadOnlyList<WorkerOption> LiveEventExperience { get; } = Seq(1,
        "Volunteer", "Basic", "Organized", "Professional", "Enhanced", "Premium", "World Class");

    public static IReadOnlyList<WorkerOption> BroadcastQuality { get; } = Seq(1,
        "Amateur", "Semi-Professional", "Professional", "In House", "High Quality", "Premium", "World Class");

    public static IReadOnlyList<WorkerOption> Music { get; } = Seq(1,
        "Basic", "Generic", "Independent", "In House", "Limited Licensing", "Commercial Licensing", "Premium Licensing");

    public static IReadOnlyList<WorkerOption> Rating { get; } =
        System.Array.AsReadOnly(Enumerable.Range(0, 101).Select(i => new WorkerOption(i, i.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray());

    public static bool Contains(IReadOnlyList<WorkerOption> options, int code) =>
        options.Any(option => option.Code == code);

    public static string? InvalidSelection(params (string Field, IReadOnlyList<WorkerOption> Options, int Code)[] selections)
    {
        foreach (var (field, options, code) in selections)
            if (!Contains(options, code))
                return $"Choose a valid {field} classification before saving. Stored code: {code}.";
        return null;
    }

    public static string Label(IReadOnlyList<WorkerOption> options, int code) =>
        options.FirstOrDefault(option => option.Code == code)?.Label ?? $"Unknown code ({code})";

    public static string FanSuccessLabel(int score) => score switch
    {
        < 0 or > 100 => $"Unknown score ({score})",
        < 20 => "Very Poor",
        < 40 => "Poor",
        < 60 => "Average",
        < 80 => "Good",
        < 90 => "Excellent",
        _ => "Exceptional"
    };

    public static IReadOnlyList<WorkerOption> FanSuccess { get; } =
        System.Array.AsReadOnly(Enumerable.Range(0, 101).Select(i => new WorkerOption(i, $"{i} ({FanSuccessLabel(i)})")).ToArray());
}
