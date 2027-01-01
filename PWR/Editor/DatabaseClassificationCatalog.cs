using System;
using System.Collections.Generic;
using System.Globalization;
using System.Collections.ObjectModel;
using PWR.ViewModels;
using System.Linq;

namespace PWR.Editor;

public sealed class WorkerOption
{
    // Nullable so that Mask = null means No Mask.
    public int? Code { get; }
    public string Label { get; }

    public WorkerOption(int? code, string label)
    {
        Code = code;
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }

    public override string ToString() => Label;
}

public readonly struct WorkerNumericRange
{
    public int Minimum { get; }
    public int Maximum { get; }

    public WorkerNumericRange(int minimum, int maximum)
    {
        Minimum = minimum;
        Maximum = maximum;
    }
}

public sealed record WorkerDropdownOption(int Code, string Label);
public enum WorkerHistoryRecordMode { Job, Business }

public sealed record WorkerDropdownDefinition(string Column, int DefaultCode, WorkerDropdownOption[] Options)
{
    public string DefaultLabel => Options.First(o => o.Code == DefaultCode).Label;
    public int? Code(string? label) => Options.FirstOrDefault(o => o.Label == label)?.Code;
    public string Label(int? code) => Options.FirstOrDefault(o => o.Code == code)?.Label ?? (code.HasValue ? $"Invalid stored value ({code})" : "Invalid stored value (Null)");
}

/// <summary>
/// Master source of fixed Database Editor classification definitions. Numeric IDs are storage
/// codes, not collection indices or arbitrary gameplay enum ordinals.
/// Legacy history-only categories remain distinct from live gameplay finish codes.
/// Keep field-specific code spaces separate; records and dynamic reference UIDs are not classifications.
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

    public static IReadOnlyList<WorkerOption> WithPreservedCode(IReadOnlyList<WorkerOption> options, int code) =>
        Contains(options, code) ? options :
            Array.AsReadOnly(options.Append(new WorkerOption(code, $"Unknown code ({code})")).ToArray());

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


    public static class WorkerProfile
    {
        public static IReadOnlyList<string> GetHometownsForRegion(int basedInCode) =>
            HometownsByRegion.TryGetValue(basedInCode, out var list) ? list : [];

        // Region-specific helper retained for legacy callers.
        public static IReadOnlyList<WorkerOption> GetHometownCodeOptions(int basedInCode) =>
            GetHometownsForRegion(basedInCode)
                .Select((city, index) => new WorkerOption(index + 1, city))
                .ToArray();

        // Full global hometown list with stable unique codes independent of Based In.
        // Code 0 = None; codes 1..N cover every unique city across all regions.
        private static readonly Lazy<IReadOnlyList<WorkerOption>> _allHometowns = new(BuildAllHometowns);
        public static IReadOnlyList<WorkerOption> AllHometowns => _allHometowns.Value;

        public static IReadOnlyList<WorkerOption> GetAllHometownCodeOptions() => AllHometowns;

        private static IReadOnlyList<WorkerOption> BuildAllHometowns()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var orderedCities = new List<(int Code, string Label)>();
            var nextCode = 1;

            // Assign stable codes in deterministic region order (sub-regions 9..80 first,
            // then macro regions 1..8 and 81..83 for any remaining unique cities).
            var orderedRegions = HometownsByRegion.Keys
                .OrderBy(k => k is >= 9 and <= 80 ? 0 : 1)
                .ThenBy(k => k);

            foreach (var region in orderedRegions)
            {
                foreach (var city in HometownsByRegion[region])
                {
                    if (string.IsNullOrWhiteSpace(city) || !seen.Add(city))
                        continue;
                    orderedCities.Add((nextCode++, city));
                }
            }

            var result = new List<WorkerOption>(orderedCities.Count + 1)
            {
                new WorkerOption(0, "None")
            };
            result.AddRange(orderedCities
                .OrderBy(c => c.Label, StringComparer.OrdinalIgnoreCase)
                .Select(c => new WorkerOption(c.Code, c.Label)));

            return Array.AsReadOnly(result.ToArray());
        }

        public static IReadOnlyList<WorkerOption> GetOptions(string databaseFieldName)
        {
            if (!ByDatabaseField.TryGetValue(databaseFieldName, out var options))
            {
                throw new ArgumentException(
                    $"No worker dropdown mapping is defined for {databaseFieldName}.",
                    nameof(databaseFieldName));
            }

            return options;
        }

        // Useful when converting a stored numeric database value back to a label.
        public static string GetLabel(string databaseFieldName, int? storedCode)
        {
            var option = GetOptions(databaseFieldName)
                .FirstOrDefault(o => o.Code == storedCode);

            if (option == null)
            {
                throw new ArgumentOutOfRangeException(nameof(storedCode),
                    $"Unknown code {storedCode} for {databaseFieldName}.");
            }

            return option.Label;
        }

        public static string FormatHeight(int totalInches)
        {
            if (totalInches < 36 || totalInches > 96)
            {
                throw new ArgumentOutOfRangeException(nameof(totalInches));
            }

            return $"{totalInches / 12}'{totalInches % 12}\"";
        }

        // Call ONLY on new-save initialization. Persist the generated result in the
        // saved-game MaskRespect column; do not regenerate when loading a saved game.
        // The default-database mask field remains the nullable Byte category.
        public static int? GenerateInitialMaskRespect(int? maskCategory, Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));

            switch (maskCategory)
            {
                case null: return null;
                case 0: return 0;
                case 1: return random.Next(1, 25);
                case 2: return random.Next(25, 65);
                case 3: return random.Next(65, 90);
                case 4: return random.Next(90, 101);
                default: throw new ArgumentOutOfRangeException(nameof(maskCategory));
            }
        }

        public static IReadOnlyList<WorkerOption> Gender { get; } = Create(
            (1, "Male"),
            (2, "Transgender Male"),
            (3, "Non-binary AMAB"),
            (4, "Other Male"),
            (5, "Female"),
            (6, "Transgender Female"),
            (7, "Non-binary AFAB"),
            (8, "Other Female")
        );

        public static IReadOnlyList<WorkerOption> Pronouns { get; } = Create(
            (1, "He-Him"),
            (2, "She-Her"),
            (3, "They-Them"),
            (4, "He-Them"),
            (5, "She-Them")
        );

        public static IReadOnlyList<WorkerOption> Sexuality { get; } = Create(
            (1, "Heterosexual"),
            (2, "Homosexual"),
            (3, "Bisexual"),
            (4, "Asexual"),
            (5, "Pansexual")
        );

        public static IReadOnlyList<WorkerOption> CompetesAgainst { get; } = Create(
            (1, "Any"),
            (2, "Men's Division Only"),
            (3, "Women's Division Only"),
            (4, "Primarily Men's Division"),
            (5, "Primarily Women's Division")
        );

        public static IReadOnlyList<WorkerOption> Relationship { get; } = Create(
            (1, "No Relationship"),
            (2, "Dating"),
            (3, "Engaged"),
            (4, "Married")
        );

        public static IReadOnlyList<WorkerOption> BodyType { get; } = Create(
            (0, "Average"),
            (1, "Skinny"),
            (2, "Toned"),
            (3, "Muscular"),
            (4, "Ripped"),
            (5, "Flabby"),
            (6, "Bulky"),
            (7, "Obese"),
            (101, "Lean"),
            (102, "Athletic"),
            (103, "Stocky"),
            (104, "Curvy"),
            (105, "Plus Size"),
            (106, "Defined"),
            (107, "Heavyset")
        );

        public static IReadOnlyList<WorkerOption> Race { get; } = Create(
            (1, "White"),
            (2, "Black"),
            (3, "Asian"),
            (4, "Hispanic"),
            (5, "Native American"),
            (6, "Middle Eastern"),
            (7, "South Asian"),
            (8, "Pacific"),
            (9, "Other")
        );

        public static IReadOnlyList<WorkerOption> Nationality { get; } = Create(
            (1, "Afghan"),
            (2, "Albanian"),
            (3, "Algerian"),
            (4, "American"),
            (5, "American Samoan"),
            (6, "Andorran"),
            (7, "Angolan"),
            (8, "Anguillian"),
            (9, "Antiguan"),
            (10, "Argentinian"),
            (11, "Armenian"),
            (12, "Aruban"),
            (13, "Australian"),
            (14, "Austrian"),
            (15, "Azerbaijani"),
            (16, "Bahamian"),
            (17, "Bahraini"),
            (18, "Bangladeshi"),
            (19, "Barbadian"),
            (20, "Basotho"),
            (21, "Belarusian"),
            (22, "Belgian"),
            (23, "Belizean"),
            (24, "Beninese"),
            (25, "Bhutanese"),
            (26, "Bolivian"),
            (27, "Bosnian"),
            (28, "Brazilian"),
            (29, "Bruneian"),
            (30, "Bulgarian"),
            (31, "Burkinabe"),
            (32, "Burmese"),
            (33, "Burundian"),
            (34, "Cambodian"),
            (35, "Cameroonian"),
            (36, "Canadian"),
            (37, "Cape Verdean"),
            (38, "Caymanian"),
            (39, "Central African"),
            (40, "Chadian"),
            (41, "Chilean"),
            (42, "Chinese"),
            (43, "Colombian"),
            (44, "Congolese"),
            (45, "Cook Islander"),
            (46, "Costa Rican"),
            (47, "Croatian"),
            (48, "Cuban"),
            (49, "Cypriot"),
            (50, "Czech"),
            (51, "Dagestani"),
            (52, "Danish"),
            (53, "Djiboutian"),
            (54, "Dominican"),
            (55, "Dutch"),
            (56, "Ecuadorian"),
            (57, "Egyptian"),
            (58, "Emirati"),
            (59, "English"),
            (60, "Eritrean"),
            (61, "Estonian"),
            (62, "Ethiopian"),
            (63, "Fijian"),
            (64, "Filipino"),
            (65, "Finnish"),
            (66, "French"),
            (67, "Gabonese"),
            (68, "Gambian"),
            (69, "Georgian"),
            (70, "German"),
            (71, "Ghanaian"),
            (72, "Greek"),
            (73, "Grenadian"),
            (74, "Guadeloupean"),
            (75, "Guamanian"),
            (76, "Guatemalan"),
            (77, "Guinean"),
            (78, "Guyanese"),
            (79, "Haitian"),
            (80, "Hawaiian"),
            (81, "Honduran"),
            (82, "Hong Konger"),
            (83, "Hungarian"),
            (84, "Icelandic"),
            (85, "Indian"),
            (86, "Indonesian"),
            (87, "Iranian"),
            (88, "Iraqi"),
            (89, "Irish"),
            (90, "Israeli"),
            (91, "Italian"),
            (92, "Ivorian"),
            (93, "Jamaican"),
            (94, "Japanese"),
            (95, "Jordanian"),
            (96, "Kazakh"),
            (97, "Kenyan"),
            (98, "Kittitian"),
            (99, "Kosovan"),
            (100, "Kuwaiti"),
            (101, "Kyrgyz"),
            (102, "Laotian"),
            (103, "Latvian"),
            (104, "Lebanese"),
            (105, "Liberian"),
            (106, "Libyan"),
            (107, "Liechtensteiner"),
            (108, "Lithuanian"),
            (109, "Luxembourger"),
            (110, "Macedonian"),
            (111, "Malagasy"),
            (112, "Malawian"),
            (113, "Malaysian"),
            (114, "Maldivian"),
            (115, "Malinese"),
            (116, "Maltese"),
            (117, "Martinican"),
            (118, "Mauritian"),
            (119, "Mexican"),
            (120, "Moldovan"),
            (121, "Monegasque"),
            (122, "Mongolian"),
            (123, "Montenegrin"),
            (124, "Montserratian"),
            (125, "Moroccan"),
            (126, "Motswanan"),
            (127, "Mozambican"),
            (128, "Namibian"),
            (129, "Nepalese"),
            (130, "Nevisian"),
            (131, "New Zealander"),
            (132, "Nicaraguan"),
            (133, "Nigerian"),
            (134, "North Korean"),
            (135, "Northern Irish"),
            (136, "Norwegian"),
            (137, "Omani"),
            (138, "Pakistani"),
            (139, "Palestinian"),
            (140, "Panamanian"),
            (141, "Papua New Guinean"),
            (142, "Paraguayan"),
            (143, "Peruvian"),
            (144, "Polish"),
            (145, "Portuguese"),
            (146, "Puerto Rican"),
            (147, "Qatari"),
            (148, "Romanian"),
            (149, "Russian"),
            (150, "Rwandan"),
            (151, "Saint Lucian"),
            (152, "Saint Martiner"),
            (153, "Salvadoran"),
            (154, "Sammarinese"),
            (155, "Samoan"),
            (156, "Saudi"),
            (157, "Scottish"),
            (158, "Senegalese"),
            (159, "Serbian"),
            (160, "Sierra Leonean"),
            (161, "Singaporean"),
            (162, "Slovakian"),
            (163, "Slovenian"),
            (164, "Somali"),
            (165, "South African"),
            (166, "South Korean"),
            (167, "Spanish"),
            (168, "Sri Lankan"),
            (169, "Sudanese"),
            (170, "Surinamese"),
            (171, "Swazi"),
            (172, "Swedish"),
            (173, "Swiss"),
            (174, "Syrian"),
            (175, "Taiwanese"),
            (176, "Tajik"),
            (177, "Tanzanian"),
            (178, "Thai"),
            (179, "Timorese"),
            (180, "Tobagonian"),
            (181, "Togolese"),
            (182, "Tongan"),
            (183, "Trinidadian"),
            (184, "Tunisian"),
            (185, "Turkish"),
            (186, "Turkmen"),
            (187, "Tuvaluan"),
            (188, "Ugandan"),
            (189, "Ukrainian"),
            (190, "Uruguayan"),
            (191, "Uzbek"),
            (192, "Vanuatuan"),
            (193, "Venezuelan"),
            (194, "Vietnamese"),
            (195, "Vincentian"),
            (196, "Virgin Islander"),
            (197, "Welsh"),
            (198, "Yemeni"),
            (199, "Zambian"),
            (200, "Zimbabwean")
        );

        public static IReadOnlyList<WorkerOption> BasedIn { get; } = Create(
            (1, "USA"),
            (2, "Canada"),
            (3, "Mexico"),
            (4, "British Isles"),
            (5, "Europe"),
            (6, "Japan"),
            (7, "India"),
            (8, "Oceania"),
            (9, "Great Lakes"),
            (10, "Mid Atlantic"),
            (11, "Mid South"),
            (12, "Mid West"),
            (13, "New England"),
            (14, "North West"),
            (15, "South East"),
            (16, "South West"),
            (17, "Tri State"),
            (18, "Puerto Rico"),
            (19, "Hawaii"),
            (20, "Alberta"),
            (21, "British Columbia"),
            (22, "Manitoba"),
            (23, "Ontario"),
            (24, "Quebec"),
            (25, "Saskatchewan"),
            (26, "The Maritimes"),
            (27, "Centro"),
            (28, "Noreste"),
            (29, "Noroccidente"),
            (30, "Occidente"),
            (31, "Sur"),
            (32, "Sureste"),
            (33, "Midlands"),
            (34, "Northern England"),
            (35, "Southern England"),
            (36, "Ireland"),
            (37, "Scotland"),
            (38, "Wales"),
            (39, "Central Europe"),
            (40, "Eastern Europe"),
            (41, "Eastern-Central Europe"),
            (42, "Iberia"),
            (43, "Northern Europe"),
            (44, "Southern Europe"),
            (45, "Southern Mediterranean"),
            (46, "Western Europe"),
            (47, "Chubu"),
            (48, "Chugoku"),
            (49, "Hokkaido"),
            (50, "Kansai"),
            (51, "Kanto"),
            (52, "Kyushu"),
            (53, "Shikoku"),
            (54, "Tohoku"),
            (55, "Eastern India"),
            (56, "Northern India"),
            (57, "Southern India"),
            (58, "Western India"),
            (59, "New South Wales"),
            (60, "New Zealand"),
            (61, "Queensland"),
            (62, "South Australia"),
            (63, "Tasmania"),
            (64, "Victoria"),
            (65, "Western Australia"),
            // Complete the 72 individual PWR regions. Existing codes 1-65 remain unchanged.
            (66, "Northern South America"),
            (67, "Andean Region"),
            (68, "Brazil"),
            (69, "Southern Cone"),
            (70, "Other South America"),
            (71, "North Africa"),
            (72, "West Africa"),
            (73, "Central Africa"),
            (74, "East Africa"),
            (75, "Southern Africa"),
            (76, "China"),
            (77, "Korea"),
            (78, "Southeast Asia"),
            (79, "Central Asia"),
            (80, "Western Asia"),
            // The other eight macro choices already have codes 1-8.
            (81, "South America"),
            (82, "Africa"),
            (83, "Continental Asia")
        );

        public static IReadOnlyDictionary<int, IReadOnlyList<string>> HometownsByRegion { get; } = new Dictionary<int, IReadOnlyList<string>>
        {
            // Broad / Macro Regions (1–8)
            [1] = ["New York, NY", "Los Angeles, CA", "Chicago, IL", "Dallas, TX", "Miami, FL", "Atlanta, GA"],
            [2] = ["Toronto, ON", "Montreal, QC", "Vancouver, BC", "Calgary, AB", "Winnipeg, MB"],
            [3] = ["Mexico City", "Guadalajara", "Monterrey", "Tijuana", "Puebla"],
            [4] = ["London, England", "Manchester, England", "Glasgow, Scotland", "Dublin, Ireland", "Cardiff, Wales"],
            [5] = ["Paris, France", "Berlin, Germany", "Madrid, Spain", "Rome, Italy", "Amsterdam, Netherlands"],
            [6] = ["Tokyo", "Osaka", "Nagoya", "Sapporo", "Fukuoka"],
            [7] = ["Mumbai", "New Delhi", "Bengaluru", "Kolkata", "Chennai"],
            [8] = ["Sydney, Australia", "Melbourne, Australia", "Brisbane, Australia", "Auckland, New Zealand", "Perth, Australia"],

            // USA Regions (9–19)
            [9] = ["Chicago, IL", "Detroit, MI", "Cleveland, OH", "Milwaukee, WI", "Minneapolis, MN", "Indianapolis, IN"],
            [10] = ["Baltimore, MD", "Washington, D.C.", "Richmond, VA", "Charlotte, NC", "Raleigh, NC", "Norfolk, VA"],
            [11] = ["New Orleans, LA", "Baton Rouge, LA", "Memphis, TN", "Little Rock, AR", "Shreveport, LA", "Tulsa, OK"],
            [12] = ["Kansas City, MO", "St. Louis, MO", "Omaha, NE", "Des Moines, IA", "Wichita, KS", "Louisville, KY"],
            [13] = ["Boston, MA", "Providence, RI", "Hartford, CT", "Portland, ME", "Burlington, VT", "Manchester, NH"],
            [14] = ["Seattle, WA", "Portland, OR", "Spokane, WA", "Boise, ID", "Tacoma, WA", "Anchorage, AK"],
            [15] = ["Atlanta, GA", "Miami, FL", "Tampa, FL", "Orlando, FL", "Nashville, TN", "Birmingham, AL"],
            [16] = ["Dallas, TX", "Houston, TX", "San Antonio, TX", "Phoenix, AZ", "Albuquerque, NM", "Las Vegas, NV", "Los Angeles, CA", "San Diego, CA", "San Francisco, CA", "Sacramento, CA"],
            [17] = ["New York, NY", "Philadelphia, PA", "Newark, NJ", "Pittsburgh, PA", "Buffalo, NY", "Atlantic City, NJ"],
            [18] = ["San Juan", "Ponce", "Bayamón", "Mayagüez", "Carolina"],
            [19] = ["Honolulu", "Hilo", "Kailua", "Kahului", "Pearl City"],

            // Canada Regions (20–26)
            [20] = ["Calgary", "Edmonton", "Red Deer", "Lethbridge", "Medicine Hat"],
            [21] = ["Vancouver", "Victoria", "Surrey", "Kelowna", "Burnaby"],
            [22] = ["Winnipeg", "Brandon", "Steinbach", "Thompson", "Portage la Prairie"],
            [23] = ["Toronto", "Ottawa", "Hamilton", "London", "Mississauga", "Windsor"],
            [24] = ["Montreal", "Quebec City", "Laval", "Gatineau", "Sherbrooke"],
            [25] = ["Saskatoon", "Regina", "Prince Albert", "Moose Jaw", "Swift Current"],
            [26] = ["Halifax, NS", "Moncton, NB", "Saint John, NB", "Charlottetown, PE", "Sydney, NS"],

            // Mexico Regions (27–32)
            [27] = ["Mexico City", "Puebla", "Toluca", "Querétaro", "Cuernavaca"],
            [28] = ["Monterrey", "Saltillo", "Reynosa", "Tampico", "Torreón"],
            [29] = ["Tijuana", "Mexicali", "Hermosillo", "Culiacán", "Mazatlán"],
            [30] = ["Guadalajara", "León", "Morelia", "Aguascalientes", "Zamora"],
            [31] = ["Oaxaca", "Acapulco", "Chilpancingo", "Tapachula", "Tuxtla Gutiérrez"],
            [32] = ["Mérida", "Cancún", "Veracruz", "Villahermosa", "Campeche"],

            // British Isles Regions (33–38)
            [33] = ["Birmingham", "Nottingham", "Coventry", "Leicester", "Wolverhampton", "Derby"],
            [34] = ["Manchester", "Liverpool", "Leeds", "Newcastle upon Tyne", "Sheffield", "Blackpool"],
            [35] = ["London", "Bristol", "Brighton", "Southampton", "Portsmouth", "Oxford"],
            [36] = ["Dublin", "Belfast", "Cork", "Limerick", "Galway", "Waterford"],
            [37] = ["Glasgow", "Edinburgh", "Aberdeen", "Dundee", "Inverness", "Paisley"],
            [38] = ["Cardiff", "Swansea", "Newport", "Wrexham", "Bangor", "Bridgend"],

            // Europe Regions (39–46)
            [39] = ["Berlin, Germany", "Munich, Germany", "Vienna, Austria", "Zurich, Switzerland", "Frankfurt, Germany"],
            [40] = ["Kyiv, Ukraine", "Bucharest, Romania", "Sofia, Bulgaria", "Minsk, Belarus", "Chișinău, Moldova"],
            [41] = ["Warsaw, Poland", "Prague, Czechia", "Budapest, Hungary", "Bratislava, Slovakia", "Kraków, Poland"],
            [42] = ["Madrid, Spain", "Barcelona, Spain", "Lisbon, Portugal", "Porto, Portugal", "Seville, Spain"],
            [43] = ["Stockholm, Sweden", "Oslo, Norway", "Copenhagen, Denmark", "Helsinki, Finland", "Reykjavík, Iceland"],
            [44] = ["Rome, Italy", "Milan, Italy", "Naples, Italy", "Athens, Greece", "Zagreb, Croatia"],
            [45] = ["Palermo, Italy", "Marseille, France", "Valencia, Spain", "Valletta, Malta", "Nicosia, Cyprus"],
            [46] = ["Paris, France", "Lyon, France", "Amsterdam, Netherlands", "Brussels, Belgium", "Rotterdam, Netherlands"],

            // Japan Regions (47–54)
            [47] = ["Nagoya", "Niigata", "Shizuoka", "Kanazawa", "Hamamatsu"],
            [48] = ["Hiroshima", "Okayama", "Shimonoseki", "Tottori", "Matsue"],
            [49] = ["Sapporo", "Asahikawa", "Hakodate", "Kushiro", "Obihiro"],
            [50] = ["Osaka", "Kyoto", "Kobe", "Nara", "Sakai"],
            [51] = ["Tokyo", "Yokohama", "Chiba", "Saitama", "Kawasaki"],
            [52] = ["Fukuoka", "Kumamoto", "Kagoshima", "Nagasaki", "Kitakyushu"],
            [53] = ["Matsuyama", "Takamatsu", "Kochi", "Tokushima", "Imabari"],
            [54] = ["Sendai", "Morioka", "Aomori", "Akita", "Koriyama"],

            // India Regions (55–58)
            [55] = ["Kolkata", "Patna", "Bhubaneswar", "Ranchi", "Guwahati"],
            [56] = ["New Delhi", "Chandigarh", "Lucknow", "Jaipur", "Amritsar"],
            [57] = ["Bengaluru", "Chennai", "Hyderabad", "Kochi", "Coimbatore"],
            [58] = ["Mumbai", "Pune", "Ahmedabad", "Surat", "Nagpur"],

            // Oceania Regions (59–65)
            [59] = ["Sydney", "Newcastle", "Wollongong", "Parramatta", "Canberra"],
            [60] = ["Auckland", "Wellington", "Christchurch", "Hamilton", "Dunedin"],
            [61] = ["Brisbane", "Gold Coast", "Townsville", "Cairns", "Sunshine Coast"],
            [62] = ["Adelaide", "Mount Gambier", "Whyalla", "Gawler", "Murray Bridge"],
            [63] = ["Hobart", "Launceston", "Devonport", "Burnie", "Ulverstone"],
            [64] = ["Melbourne", "Geelong", "Ballarat", "Bendigo", "Shepparton"],
            [65] = ["Perth", "Fremantle", "Bunbury", "Mandurah", "Kalgoorlie"],

            // South America regions (66-70)
            [66] = ["Bogotá, Colombia", "Medellín, Colombia", "Barranquilla, Colombia", "Cartagena, Colombia", "Caracas, Venezuela", "Maracaibo, Venezuela"],
            [67] = ["Lima, Peru", "Arequipa, Peru", "Cusco, Peru", "Quito, Ecuador", "Guayaquil, Ecuador", "La Paz, Bolivia", "Cochabamba, Bolivia"],
            [68] = ["São Paulo, Brazil", "Rio de Janeiro, Brazil", "Brasília, Brazil", "Belo Horizonte, Brazil", "Salvador, Brazil", "Recife, Brazil", "Fortaleza, Brazil", "Porto Alegre, Brazil"],
            [69] = ["Buenos Aires, Argentina", "Córdoba, Argentina", "Rosario, Argentina", "Santiago, Chile", "Valparaíso, Chile", "Montevideo, Uruguay", "Asunción, Paraguay"],
            [70] = ["Georgetown, Guyana", "Linden, Guyana", "New Amsterdam, Guyana", "Paramaribo, Suriname", "Lelydorp, Suriname", "Cayenne, French Guiana", "Kourou, French Guiana"],

            // Africa regions (71-75)
            [71] = ["Cairo, Egypt", "Alexandria, Egypt", "Algiers, Algeria", "Oran, Algeria", "Tunis, Tunisia", "Casablanca, Morocco", "Rabat, Morocco", "Tripoli, Libya"],
            [72] = ["Lagos, Nigeria", "Abuja, Nigeria", "Accra, Ghana", "Kumasi, Ghana", "Dakar, Senegal", "Abidjan, Côte d'Ivoire", "Bamako, Mali"],
            [73] = ["Kinshasa, DR Congo", "Lubumbashi, DR Congo", "Brazzaville, Republic of Congo", "Douala, Cameroon", "Yaoundé, Cameroon", "Libreville, Gabon", "Bangui, Central African Republic"],
            [74] = ["Nairobi, Kenya", "Mombasa, Kenya", "Kampala, Uganda", "Dar es Salaam, Tanzania", "Dodoma, Tanzania", "Addis Ababa, Ethiopia", "Kigali, Rwanda"],
            [75] = ["Johannesburg, South Africa", "Cape Town, South Africa", "Durban, South Africa", "Pretoria, South Africa", "Harare, Zimbabwe", "Bulawayo, Zimbabwe", "Lusaka, Zambia", "Maputo, Mozambique"],

            // Continental Asia regions (76-80)
            [76] = ["Beijing, China", "Shanghai, China", "Guangzhou, China", "Shenzhen, China", "Chengdu, China", "Wuhan, China", "Xi'an, China", "Chongqing, China"],
            [77] = ["Seoul, South Korea", "Busan, South Korea", "Incheon, South Korea", "Daegu, South Korea", "Daejeon, South Korea", "Pyongyang, North Korea"],
            [78] = ["Bangkok, Thailand", "Manila, Philippines", "Jakarta, Indonesia", "Ho Chi Minh City, Vietnam", "Hanoi, Vietnam", "Singapore", "Kuala Lumpur, Malaysia", "Phnom Penh, Cambodia"],
            [79] = ["Almaty, Kazakhstan", "Astana, Kazakhstan", "Tashkent, Uzbekistan", "Bishkek, Kyrgyzstan", "Dushanbe, Tajikistan", "Ashgabat, Turkmenistan"],
            [80] = ["Istanbul, Turkey", "Ankara, Turkey", "Tehran, Iran", "Baghdad, Iraq", "Riyadh, Saudi Arabia", "Dubai, UAE", "Beirut, Lebanon", "Amman, Jordan"],

            // Added macro markets (81-83)
            [81] = ["São Paulo, Brazil", "Rio de Janeiro, Brazil", "Buenos Aires, Argentina", "Lima, Peru", "Bogotá, Colombia", "Santiago, Chile"],
            [82] = ["Lagos, Nigeria", "Johannesburg, South Africa", "Cairo, Egypt", "Nairobi, Kenya", "Accra, Ghana", "Cape Town, South Africa"],
            [83] = ["Beijing, China", "Seoul, South Korea", "Bangkok, Thailand", "Jakarta, Indonesia", "Singapore", "Manila, Philippines", "Tehran, Iran", "Dubai, UAE"]
        };

        public static IReadOnlyList<WorkerOption> Style { get; } = Create(
            (1, "Regular"),
            (2, "Entertainer"),
            (3, "Comedy"),
            (4, "Powerhouse"),
            (5, "Impactful"),
            (6, "Striker"),
            (7, "Brawler"),
            (8, "Hardcore"),
            (9, "Psychopath"),
            (10, "Luchador"),
            (11, "High Flyer"),
            (12, "Technician"),
            (13, "Technician Flyer"),
            (14, "Technician Striker"),
            (15, "Daredevil"),
            (16, "MMA Crossover")
        );

        public static IReadOnlyList<WorkerOption> LoyaltyType { get; } = Create(
            (0, "None"),
            (1, "Normal"),
            (2, "True Born"),
            (3, "Professional"),
            (4, "Personal")
        );

        public static IReadOnlyList<WorkerOption> GimmickBasis { get; } = Create(
            (1, "Badass"),
            (2, "Comedy"),
            (3, "Dominant"),
            (4, "Gimmicky"),
            (5, "Legitimate"),
            (6, "Mysterious"),
            (7, "Offbeat"),
            (8, "Realistic"),
            (9, "Standard"),
            (10, "Swagger"),
            (11, "Weasely"),
            (12, "Cartoonish"),
            (13, "Occult"),
            (14, "Unstable"),
            (15, "Underdog")
        );

        public static IReadOnlyList<WorkerOption> GameStatus { get; } = Create(
            (1, "Active"),
            (2, "Left the Business"),
            (3, "Deceased")
        );

        public static IReadOnlyList<WorkerOption> InRingStatus { get; } = Create(
            (1, "Active"),
            (2, "Retired"),
            (3, "Not a Wrestler")
        );

        public static IReadOnlyList<WorkerOption> LanguageProficiency { get; } = Create(
            (0, "None"),
            (1, "Basic"),
            (2, "Casual"),
            (3, "Fair"),
            (4, "Fluent"),
            (5, "Native")
        );

        public static IReadOnlyList<WorkerOption> Hair { get; } = Create((0, "No"), (1, "Yes"));

        public static IReadOnlyList<WorkerOption> Mask { get; } = Array.AsReadOnly(new[]
        {
            new WorkerOption(null, "No Mask"),
            new WorkerOption(0, "New"),
            new WorkerOption(1, "Weak"),
            new WorkerOption(2, "Medium"),
            new WorkerOption(3, "Great"),
            new WorkerOption(4, "Legendary")
        });

        public static IReadOnlyList<WorkerOption> WorkerHeight { get; } = HeightRange(36, 96);

        public static IReadOnlyList<WorkerOption> MaturityAges { get; } = AgeRange(16, 35);

        public static IReadOnlyList<WorkerOption> DeclineAges { get; } = AgeRange(30, 65);

        public static IReadOnlyList<WorkerOption> RelevancyAges { get; } = AgeRange(35, 75);

        public static IReadOnlyList<WorkerOption> RetirementAges { get; } = AgeRange(30, 80);

        public static IReadOnlyList<WorkerOption> CareerGoals { get; } = MakeCareerGoals();

        public static IReadOnlyList<WorkerOption> Famous { get; } = Create(
            (1, "No Celebrity"),
            (2, "D-List"),
            (3, "C-List"),
            (4, "B-List"),
            (5, "A-List")
        );

        public static IReadOnlyDictionary<string, WorkerNumericRange> NumericRanges { get; } = new Dictionary<string, WorkerNumericRange>(StringComparer.OrdinalIgnoreCase)
        {
            ["LoyalStrength"] = new WorkerNumericRange(0, 100),
            ["HeadCondition"] = new WorkerNumericRange(0, 100),
            ["BodyCondition"] = new WorkerNumericRange(0, 100),
            ["ArmsCondition"] = new WorkerNumericRange(0, 100),
            ["LegsCondition"] = new WorkerNumericRange(0, 100),
            ["WorkerHeight"] = new WorkerNumericRange(36, 96)
        };

        public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ByDatabaseField { get; } = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Gender"] = Gender,
            ["Pronouns"] = Pronouns,
            ["Sexuality"] = Sexuality,
            ["CompetesAgainst"] = CompetesAgainst,
            ["Relationship"] = Relationship,
            ["BodyType"] = BodyType,
            ["WorkerHeight"] = WorkerHeight,
            ["Race"] = Race,
            ["Nationality"] = Nationality,
            ["BasedIn"] = BasedIn,
            ["Hometown"] = AllHometowns,
            ["Style"] = Style,
            ["Famous"] = Famous,
            ["LoyaltyType"] = LoyaltyType,
            ["FaceGimmicks_Basis"] = GimmickBasis,
            ["HeelGimmicks_Basis"] = GimmickBasis,
            ["Mask"] = Mask,
            ["Hair"] = Hair,
            ["Age_Matures"] = MaturityAges,
            ["Age_Declines"] = DeclineAges,
            ["Age_Relevant"] = RelevancyAges,
            ["Age_Retirement"] = RetirementAges,
            ["CareerGoals"] = CareerGoals,
            ["GameStatus"] = GameStatus,
            ["InRingStatus"] = InRingStatus,
            ["Speak_English"] = LanguageProficiency,
            ["Speak_Japanese"] = LanguageProficiency,
            ["Speak_French"] = LanguageProficiency,
            ["Speak_Spanish"] = LanguageProficiency,
            ["Speak_Mediterranean"] = LanguageProficiency,
            ["Speak_Germanic"] = LanguageProficiency,
            ["Speak_Slavic"] = LanguageProficiency,
            ["Speaks_Hindi"] = LanguageProficiency
        };

        private static IReadOnlyList<WorkerOption> Create(params (int Code, string Label)[] values)
        {
            return Array.AsReadOnly(values
                .Select(v => new WorkerOption(v.Code, v.Label)).ToArray());
        }

        private static IReadOnlyList<WorkerOption> HeightRange(int firstInches, int lastInches)
        {
            var result = Enumerable.Range(firstInches, lastInches - firstInches + 1)
                .Select(inches => new WorkerOption(
                    inches, $"{inches / 12}'{inches % 12}\"")).ToArray();
            return Array.AsReadOnly(result);
        }

        private static IReadOnlyList<WorkerOption> AgeRange(int firstAge, int lastAge)
        {
            var result = new List<WorkerOption> { new WorkerOption(0, "Random") };
            result.AddRange(Enumerable.Range(firstAge, lastAge - firstAge + 1)
                .Select(age => new WorkerOption(age, age.ToString())));
            return result.AsReadOnly();
        }

        private static IReadOnlyList<WorkerOption> MakeCareerGoals()
        {
            var names = new[]
            {
                "Fame", "Wealth", "Championship Success", "In-Ring Excellence",
                "Entertainment", "Creative Freedom", "Stability", "Exploration",
                "Independence", "Work-Life Balance", "Legacy", "Mentorship",
                "Leadership"
            };

            var result = new List<WorkerOption> { new WorkerOption(0, "None / Unspecified") };
            for (int goalIndex = 0; goalIndex < names.Length; goalIndex++)
            {
                for (int level = 1; level <= 3; level++)
                {
                    int code = 1 + goalIndex * 3 + level - 1;
                    result.Add(new WorkerOption(code, $"{names[goalIndex]} (Level {level})"));
                }
            }
            return result.AsReadOnly();
        }

    }

    public static class CompanyRecords
    {
        public static IReadOnlyList<WorkerOption> GetTitleMatchLimitOptions(int titleType) => titleType switch
        {
            2 => TitleTagMatches,
            3 => TitleTriosMatches,
            _ => TitleSinglesMatches
        };


        public static IReadOnlyList<WorkerOption> ProductionOptionsFor(string column) => column switch
        {
            "Merchandising" => DatabaseClassificationCatalog.Merchandising,
            "ProductionValues" => DatabaseClassificationCatalog.ProductionValues,
            "LiveEventExperience" => DatabaseClassificationCatalog.LiveEventExperience,
            "BroadcastQuality" => DatabaseClassificationCatalog.BroadcastQuality,
            "Music" => DatabaseClassificationCatalog.Music,
            _ => throw new ArgumentOutOfRangeException(nameof(column))
        };

        public static string LabelFor(IReadOnlyList<WorkerOption> list, int code) =>
            list.FirstOrDefault(o => o.Code == code)?.Label ?? code.ToString();

        public static IReadOnlyList<WorkerOption> ProductPresets { get; } = Seq(0,
            "No Preset",
            "Territorial Wrestling",
            "Golden Age Spectacle",
            "New Generation",
            "Attitude Entertainment",
            "Ruthless Aggression",
            "Family Entertainment",
            "Modern Mainstream",
            "Monday Night Spectacle",
            "Extreme Underground",
            "Pure Wrestling",
            "Modern Alternative",
            "High Impact Wrestling",
            "British Technical Wrestling",
            "Classic Strong Style",
            "King's Road",
            "Modern Puroresu",
            "Classic Joshi",
            "Modern Joshi",
            "Traditional Lucha Libre",
            "Lucha Spectacle",
            "Cinematic Wrestling",
            "Comedy and Variety",
            "Shoot Style Wrestling",
            "Deathmatch Wrestling",
            "Women's Independent Wrestling");

        public static IReadOnlyList<WorkerOption> CrowdExpressiveness { get; } = Seq(1,
            "Quiet", "Reserved", "Responsive", "Lively", "Vocal", "Raucous", "Explosive");

        public static IReadOnlyList<WorkerOption> CrowdTemperament { get; } = Seq(1,
            "Respectful", "Supportive", "Playful", "Passionate", "Critical", "Sarcastic", "Rowdy", "Hostile", "Volatile");

        public static IReadOnlyList<WorkerOption> GenderSetting { get; } = Seq(1,
            "Men Only",
            "Men With Tiny Women's Division",
            "Men With Small Women's Division",
            "Men With Medium Women's Division",
            "Men With Large Women's Division",
            "Women Only",
            "Women With Tiny Men's Division",
            "Women With Small Men's Division",
            "Women With Medium Men's Division",
            "Women With Large Men's Division",
            "Equal Men's and Women's Divisions",
            "Integrated Division");

        public static IReadOnlyList<WorkerOption> JuniorDivisionName { get; } = Seq(1,
            "Junior Heavyweight", "Cruiserweight", "X Division");

        public static IReadOnlyList<WorkerOption> ContentRating { get; } = Seq(1,
            "TV-Y", "TV-Y7", "TV-G", "TV-PG", "TV-14", "TV-MA");

        public static IReadOnlyList<WorkerOption> TALevels { get; } = Seq(0,
            "None", "Low", "Medium", "High");

        public static IReadOnlyList<WorkerOption> FaceHeelRoles { get; } = Seq(0,
            "Face & Heel", "No Divide");

        public static IReadOnlyList<WorkerOption> FaceHeelRules { get; } = Seq(0,
            "Loosely Enforced", "Strictly Enforced");

        public static IReadOnlyList<WorkerOption> AppealLevels { get; } = Seq(0,
            "None", "Very Low", "Low", "Medium", "Heavy", "Key Feature");

        public static IReadOnlyList<WorkerOption> Regions { get; } = new[] { new WorkerOption(0, "Anywhere") }
                .Concat(WorkerProfile.BasedIn.Where(r => r.Code is (>= 1 and <= 8) or (>= 81 and <= 83)))
                .Concat(WorkerProfile.BasedIn.Where(r => r.Code is >= 9 and <= 80))
                .ToArray();

        public static IReadOnlyList<WorkerOption> AvoidHolidays { get; } = Seq(0,
            "None",
            "American Holidays",
            "Canadian Holidays",
            "Mexican Holidays",
            "British Holidays",
            "European Holidays",
            "Japanese Holidays",
            "Australian Holidays",
            "All Holidays");

        public static IReadOnlyList<WorkerOption> EventType { get; } = Seq(1,
            "Standalone Event", "Television Special", "Joint Promotion");

        public static IReadOnlyList<WorkerOption> EventStatus { get; } = Seq(1,
            "Active", "Dormant");

        public static IReadOnlyList<WorkerOption> EventSchedule => DatabaseClassificationCatalog.EventSchedule;

        public static IReadOnlyList<WorkerOption> BaseMonth { get; } = Seq(1,
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December");

        public static IReadOnlyList<WorkerOption> EventIntent => DatabaseClassificationCatalog.EventIntent;

        public static IReadOnlyList<WorkerOption> NamePostfix { get; } = Seq(0,
            "None", "Whole Year (e.g. 2024)", "Short Year (e.g. '24)", "Numbered", "Numerals");

        public static IReadOnlyList<WorkerOption> PositioningShift { get; } = new[] { new WorkerOption(0, "No Shift") }
                .Concat(Enumerable.Range(1, 31).Select(d => new WorkerOption(d, d == 1 ? "+1 Day" : $"+{d} Days")))
                .Concat(Enumerable.Range(1, 31).Select(d => new WorkerOption(-d, d == 1 ? "-1 Day" : $"-{d} Days")))
                .ToArray();

        public static IReadOnlyList<WorkerOption> AIInstructions { get; } = Seq(0,
            "None",
            "Defend All Valid Titles",
            "Men's Division Only",
            "Women's Division Only",
            "All 1 vs. 1",
            "All 2 vs. 2",
            "All 3 vs. 3",
            "All 4 vs. 4",
            "All 5 vs. 5",
            "All Three Way Singles",
            "All Four Way Singles",
            "Main Event Is Battle Royal",
            "Main Event Is 1 vs. 1",
            "Main Event Is 2 vs. 2",
            "Main Event Is 3 vs. 3",
            "Main Event Is 4 vs. 4",
            "Main Event Is 5 vs. 5",
            "Main Event Is Three Way Singles",
            "Main Event Is Four Way Singles",
            "Junior Division Only",
            "Heavyweight Division Only",
            "Main Event Is Championship Match",
            "Main Event Is Tournament Final",
            "All Championship Matches");

        public static IReadOnlyList<WorkerOption> EventLength { get; } = [
            new(60, "1 Hr"),
            new(90, "1 Hr 30 Mins"),
            new(120, "2 Hrs"),
            new(150, "2 Hrs 30 Mins"),
            new(180, "3 Hrs"),
            new(210, "3 Hrs 30 Mins"),
            new(240, "4 Hrs"),
            new(270, "4 Hrs 30 Mins"),
            new(300, "5 Hrs"),
            new(330, "5 Hrs 30 Mins"),
            new(360, "6 Hrs"),
            new(390, "6 Hrs 30 Mins"),
            new(420, "7 Hrs"),
            new(450, "7 Hrs 30 Mins"),
            new(480, "8 Hrs")
        ];

        public static IReadOnlyList<WorkerOption> TVShowType { get; } = Seq(1,
            "A Show", "B Show");

        public static IReadOnlyList<WorkerOption> DayOfWeekOptions { get; } = Seq(1,
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday");

        public static IReadOnlyList<WorkerOption> TapeSchedule { get; } = Seq(1,
            "Single Episode", "Two Episodes", "Three Episodes", "Four Episodes");

        public static IReadOnlyList<WorkerOption> TVNumbering { get; } = Seq(0,
            "None", "Episode Number", "Season and Episode");

        public static IReadOnlyList<WorkerOption> TVLength { get; } = [
            new(60, "1 Hr"),
            new(90, "1 Hr 30 Mins"),
            new(120, "2 Hrs"),
            new(150, "2 Hrs 30 Mins"),
            new(180, "3 Hrs"),
            new(210, "3 Hrs 30 Mins"),
            new(240, "4 Hrs")
        ];

        public static IReadOnlyList<WorkerOption> TeamType { get; } = Seq(1,
            "Permanent Unit",
            "Unit",
            "Individuals",
            "Inactive Permanent Unit",
            "Inactive Unit",
            "Inactive Individuals");

        public static IReadOnlyList<WorkerOption> StableStatus { get; } = Seq(1,
            "Active", "Inactive");

        public static IReadOnlyList<WorkerOption> StableType { get; } = Seq(1,
            "Faction", "Brotherhood", "Cult", "Gang", "Alliance", "Entourage", "Syndicate", "Academy");

        public static IReadOnlyList<WorkerOption> StableDisposition { get; } = Seq(0,
            "Any", "Faces Only", "Heels Only");

        public static IReadOnlyList<WorkerOption> GenderLimit { get; } = Seq(0,
            "Mixed", "Men Only", "Women Only");

        public static IReadOnlyList<WorkerOption> StableMemberRole { get; } = Seq(0,
            "No Role",
            "Leader",
            "Deputy",
            "Heir",
            "Member",
            "Muscle",
            "Lackey",
            "Fodder",
            "Support",
            "Manager",
            "Mouthpiece",
            "Mentor",
            "Protégé",
            "Strategist",
            "Associate",
            "Financier");

        public static IReadOnlyList<WorkerOption> TitleStatus { get; } = Seq(1,
            "Active", "Retired");

        public static IReadOnlyList<WorkerOption> TitleType { get; } = Seq(1,
            "Singles", "Tag Team", "Trios");

        public static IReadOnlyList<WorkerOption> TitleGenderLimit { get; } = Seq(0,
            "No Limit", "Male Holders Only", "Female Holders Only");

        public static IReadOnlyList<WorkerOption> TitleDivisionLimit { get; } = Seq(0,
            "No Limit", "Men's Division Only", "Women's Division Only");

        public static IReadOnlyList<WorkerOption> TitleLevel { get; } = Seq(1,
            "Primary", "Secondary", "Tertiary", "Floating");

        public static IReadOnlyList<WorkerOption> TitleFunction { get; } = Seq(1,
            "Normal",
            "Pure Wrestling",
            "High Flying",
            "Hardcore",
            "Youngsters",
            "Veterans",
            "Television",
            "Open Challenge",
            "Strong Style",
            "Shoot Style",
            "Developmental",
            "Comedy");

        public static IReadOnlyList<WorkerOption> TitleFrequency { get; } = Seq(1,
            "Never", "Not Often", "Normal", "Often", "Where Possible");

        public static IReadOnlyList<WorkerOption> TitleCompetitionFormat { get; } = Seq(1,
            "Tournament",
            "1 vs. 1",
            "2 vs. 2",
            "3 vs. 3",
            "Three Way Singles",
            "Four Way Singles",
            "Five Way Singles",
            "Six Way Singles",
            "Three Way Tag Team",
            "Four Way Tag Team",
            "3 vs. 3 vs. 3",
            "Battle Royal (10 Competitors)",
            "Battle Royal (15 Competitors)",
            "Battle Royal (20 Competitors)",
            "Battle Royal (25 Competitors)",
            "Battle Royal (30 Competitors)",
            "Battle Royal (Any Size)");

        public static IReadOnlyList<WorkerOption> TitleSinglesMatches { get; } = Seq(0,
            "Any",
            "Always 1 vs. 1",
            "Always Three Way Singles",
            "Always Four Way Singles",
            "Always Five Way Singles",
            "Always Six Way Singles");

        public static IReadOnlyList<WorkerOption> TitleTagMatches { get; } = Seq(0,
            "Any", "Always 2 vs. 2");

        public static IReadOnlyList<WorkerOption> TitleTriosMatches { get; } = Seq(0,
            "Any", "Always 3 vs. 3");

        public static IReadOnlyList<WorkerOption> BrandLevel { get; } = Seq(1,
            "Major Brand", "Minor Brand");

        public static IReadOnlyList<WorkerOption> BrandFocus { get; } = Seq(0,
            "Regular",
            "Men's Division",
            "Women's Division",
            "Junior / Cruiserweight",
            "Tag Team",
            "Developmental",
            "Hardcore",
            "Lucha Libre",
            "Touring");

        public static IReadOnlyList<WorkerOption> HiringGenderApplicability { get; } = Seq(0,
            "Both", "Men Only", "Women Only");

        public static IReadOnlyList<WorkerOption> HiringRuleType { get; } = Seq(1,
            "Minimum Age",
            "Maximum Age",
            "Minimum Weight",
            "Maximum Weight",
            "Minimum Brawling",
            "Minimum Puroresu",
            "Minimum Hardcore",
            "Minimum Technical",
            "Minimum Aerial",
            "Minimum Flashiness",
            "Minimum Charisma",
            "Minimum Microphone",
            "Minimum Acting",
            "Minimum Star Quality",
            "Minimum Sex Appeal",
            "Minimum Menace",
            "Minimum Toughness",
            "Minimum Stamina",
            "Minimum Athleticism",
            "Minimum Psychology",
            "Minimum Safety",
            "Minimum Consistency",
            "Minimum Selling",
            "Minimum Basics",
            "No Drug / Alcohol Issues",
            "No Scandalous History",
            "Must Be Masked",
            "Cannot Be Masked");

        private static IReadOnlyList<WorkerOption> Seq(int first, params string[] labels) =>
            labels.Select((label, index) => new WorkerOption(first + index, label)).ToArray();
    }

    public static class WorkerDevelopment
    {
        public static WorkerDropdownDefinition History(WorkerHistoryRecordMode mode) => mode == WorkerHistoryRecordMode.Job ? JobHistory : BusinessHistory;

        private static readonly WorkerDropdownOption[] PotentialScale = new WorkerDropdownOption[] { new(0, "Random"), new(1, "Very Low"), new(2, "Low"), new(3, "Below Average"), new(4, "Average"), new(5, "Above Average"), new(6, "High"), new(7, "Very High"), new(8, "Exceptional") };
        private static readonly WorkerDropdownOption[] ScoutingScale = new WorkerDropdownOption[] { new(0, "None"), new(1, "Very Minor"), new(2, "Minor"), new(3, "Medium"), new(4, "Major"), new(5, "Full") };

        public static readonly IReadOnlyDictionary<string, WorkerDropdownDefinition> Skills = new Dictionary<string, WorkerDropdownDefinition>
        {
            ["Potential.Primary Skills"] = new("PotentialPrimary", 0, PotentialScale.ToArray()),
            ["Potential.Mental Skills"] = new("PotentialMental", 0, PotentialScale.ToArray()),
            ["Potential.Performance Skills"] = new("PotentialPerformance", 0, PotentialScale.ToArray()),
            ["Potential.Fundamental Skills"] = new("PotentialFundamental", 0, PotentialScale.ToArray()),
            ["Potential.Physical Abilities"] = new("PotentialPhysical", 0, PotentialScale.ToArray()),
            ["Potential.Play By Play"] = new("PotentialAnnouncing", 0, PotentialScale.ToArray()),
            ["Potential.Colour"] = new("PotentialColour", 0, PotentialScale.ToArray()),
            ["Potential.Refereeing"] = new("PotentialRefereeing", 0, PotentialScale.ToArray()),
            ["Scouting.In Ring"] = new("ScoutingInRing", 0, ScoutingScale.ToArray()),
            ["Scouting.Physical"] = new("ScoutingPhysical", 0, ScoutingScale.ToArray()),
            ["Scouting.Entertainment"] = new("ScoutingEntertainment", 0, ScoutingScale.ToArray()),
            ["Scouting.Broadcasting"] = new("ScoutingBroadcasting", 0, ScoutingScale.ToArray()),
            ["Scouting.Refereeing"] = new("ScoutingRefereeing", 0, ScoutingScale.ToArray()),
        };

        public static readonly IReadOnlyDictionary<string, WorkerDropdownDefinition> Business = new Dictionary<string, WorkerDropdownDefinition>
        {
            ["OwnerMinimumAge"] = new("OwnerMinAge", 0, new WorkerDropdownOption[] { new(0, "No Limit"), new(25, "25"), new(30, "30"), new(35, "35"), new(40, "40"), new(45, "45"), new(50, "50"), new(55, "55"), new(60, "60"), new(65, "65") }),
            ["OwnerPersonalWealth"] = new("PersonalWealth", 4, new WorkerDropdownOption[] { new(0, "Extremely Poor"), new(1, "Very Poor"), new(2, "Poor"), new(3, "Below Average"), new(4, "Normal"), new(5, "Comfortable"), new(6, "Wealthy"), new(7, "Very Wealthy"), new(8, "Extremely Wealthy"), new(9, "Billionaire") }),
            ["OwnerMinCompanySize"] = new("MinCompanySize", 1, CompanySize.Select(o => new WorkerDropdownOption(o.Code!.Value, o.Label)).ToArray()),
            ["OwnerMaxCompanySize"] = new("MaxCompanySize", 7, CompanySize.Select(o => new WorkerDropdownOption(o.Code!.Value, o.Label)).ToArray()),
            ["OwnerRosterSize"] = new("RosterSize", 3, new WorkerDropdownOption[] { new(1, "Very Small"), new(2, "Small"), new(3, "Medium"), new(4, "Large"), new(5, "Very Large") }),
            ["OwnerOtherCompanies"] = new("OtherCompanies", 4, new WorkerDropdownOption[] { new(1, "Very Hostile"), new(2, "Hostile"), new(3, "Competitive"), new(4, "Normal"), new(5, "Friendly"), new(6, "Cooperative"), new(7, "Very Cooperative") }),
            ["OwnerPatience"] = new("Patience", 3, new WorkerDropdownOption[] { new(1, "Very Low"), new(2, "Low"), new(3, "Medium"), new(4, "High"), new(5, "Very High") }),
            ["OwnerRosterTurnover"] = new("RosterTurnover", 3, new WorkerDropdownOption[] { new(1, "Very Low"), new(2, "Low"), new(3, "Medium"), new(4, "High"), new(5, "Very High") }),
            ["OwnerFinance"] = new("Finance", 4, new WorkerDropdownOption[] { new(1, "Extremely Frugal"), new(2, "Very Frugal"), new(3, "Frugal"), new(4, "Average"), new(5, "Generous"), new(6, "Very Generous"), new(7, "Extravagant") }),
            ["OwnerStylePreference"] = new("StylePreference", 0, new WorkerDropdownOption[] { new(0, "Any"), new(1, "Territorial Wrestling"), new(2, "Golden Age Spectacle"), new(3, "New Generation"), new(4, "Attitude Entertainment"), new(5, "Ruthless Aggression"), new(6, "Family Entertainment"), new(7, "Modern Mainstream"), new(8, "Monday Night Spectacle"), new(9, "Extreme Underground"), new(10, "Pure Wrestling"), new(11, "Modern Alternative"), new(12, "High Impact Wrestling"), new(13, "British Technical Wrestling"), new(14, "Classic Strong Style"), new(15, "King's Road"), new(16, "Modern Puroresu"), new(17, "Classic Joshi"), new(18, "Modern Joshi"), new(19, "Traditional Lucha Libre"), new(20, "Lucha Spectacle"), new(21, "Cinematic Wrestling"), new(22, "Comedy and Variety"), new(23, "Shoot Style Wrestling"), new(24, "Deathmatch Wrestling"), new(25, "Women's Independent Wrestling") }),
            ["OwnerSpecialism"] = new("OwnerSpecialism", 0, new WorkerDropdownOption[] { new(0, "None"), new(1, "Men's Wrestling"), new(2, "Women's Wrestling"), new(3, "Financial Management"), new(4, "Talent Acquisition"), new(5, "Talent Development"), new(6, "Marketing and Promotion"), new(7, "Business Negotiations"), new(8, "Broadcasting and Media"), new(9, "Merchandise"), new(10, "Production"), new(11, "International Expansion"), new(12, "Business Relationships") }),
            ["HeadBookerMinimumAge"] = new("BookerMinAge", 0, new WorkerDropdownOption[] { new(0, "No Limit"), new(25, "25"), new(30, "30"), new(35, "35"), new(40, "40"), new(45, "45"), new(50, "50"), new(55, "55"), new(60, "60"), new(65, "65") }),
            ["HeadBookerHiringPreference"] = new("HiringPreference", 0, new WorkerDropdownOption[] { new(0, "No Bias"), new(1, "Big Athletes"), new(2, "Bigger Workers"), new(3, "Charismatic Talkers"), new(4, "Flashy Flyers"), new(5, "High Fundamental Skills"), new(6, "High Mental Skills"), new(7, "High Performance Skills"), new(8, "High Physical Abilities"), new(9, "High Primary Skills"), new(10, "Impressive Athletes"), new(11, "Impressive Physiques"), new(12, "Legit Tough Guys"), new(13, "Ring Generals"), new(14, "Rugged Veterans"), new(15, "Smaller Workers"), new(16, "Star Quality"), new(17, "Young Raw Talent"), new(18, "Established Stars"), new(19, "High Potential"), new(20, "Local Talent"), new(21, "International Talent"), new(22, "Former Employees"), new(23, "Unknown Talent") }),
            ["HeadBookerFiringPreference"] = new("FiringPreference", 0, new WorkerDropdownOption[] { new(0, "No Bias"), new(1, "Older Workers"), new(2, "Inexperienced Workers"), new(3, "Low Potential"), new(4, "Low Primary Skills"), new(5, "Low Mental Skills"), new(6, "Low Performance Skills"), new(7, "Low Fundamental Skills"), new(8, "Low Physical Abilities"), new(9, "Low Star Quality"), new(10, "Poor Physical Appearance"), new(11, "Low Popularity"), new(12, "Expensive Workers"), new(13, "Injury Prone Workers"), new(14, "Problematic Workers"), new(15, "Underperforming Workers"), new(16, "Workers Unsuitable for the Product") }),
            ["HeadBookerTitleReigns"] = new("TitleReigns", 0, new WorkerDropdownOption[] { new(0, "Regular"), new(1, "Arch Conservative"), new(2, "Conservative"), new(3, "Modernist"), new(4, "Ultra Modernist"), new(5, "Crash TV") }),
            ["HeadBookerSpecialism"] = new("BookerSpecialism", 0, new WorkerDropdownOption[] { new(0, "None"), new(1, "Men's Wrestling"), new(2, "Women's Wrestling"), new(3, "Talent Development"), new(4, "Star Creation"), new(5, "Storytelling"), new(6, "Character Development"), new(7, "Match Booking"), new(8, "Championship Booking"), new(9, "Tag Team Wrestling"), new(10, "Long Term Booking"), new(11, "Television Booking"), new(12, "Event Booking"), new(13, "Gimmick Development"), new(14, "Audience Engagement") }),
        };

        public static readonly WorkerDropdownDefinition[] Quick = {
            new("Quick0",4,new WorkerDropdownOption[]{new(0,"Trainee"),new(1,"Rookie"),new(2,"Young"),new(3,"Mid Career"),new(4,"Experienced"),new(5,"Veteran"),new(6,"Retired")}),
            new("Quick1",0,new WorkerDropdownOption[]{new(0,"All Round Wrestler"),new(1,"Entertainer"),new(2,"Comedy Wrestler"),new(3,"Powerhouse"),new(4,"Impactful Wrestler"),new(5,"Striker"),new(6,"Brawler"),new(7,"Hardcore Wrestler"),new(8,"Psychopath"),new(9,"Luchador"),new(10,"High Flyer"),new(11,"Technician"),new(12,"Technician Flyer"),new(13,"Technician Striker"),new(14,"Daredevil"),new(15,"MMA Crossover"),new(16,"Play by Play Announcer"),new(17,"Colour Commentator"),new(18,"Manager"),new(19,"Personality"),new(20,"Referee"),new(21,"Road Agent")}),
            new("Quick2",5,new WorkerDropdownOption[]{new(0,"Whose skills are terrible"),new(1,"Whose skills are poor"),new(2,"Whose skills are below average"),new(3,"Whose skills are average"),new(4,"Whose skills are decent"),new(5,"Whose skills are strong"),new(6,"Whose skills are excellent"),new(7,"Whose skills are exceptional"),new(8,"Whose skills are world class")}),
            new("Quick3",3,new WorkerDropdownOption[]{new(0,"Of terrible athleticism"),new(1,"Of poor athleticism"),new(2,"Of below average athleticism"),new(3,"Of average athleticism"),new(4,"Of above average athleticism"),new(5,"Of good athleticism"),new(6,"Of excellent athleticism"),new(7,"Of exceptional athleticism"),new(8,"Of world class athleticism")}),
            new("Quick4",4,new WorkerDropdownOption[]{new(0,"Who is terrible at entertaining"),new(1,"Who is poor at entertaining"),new(2,"Who is below average at entertaining"),new(3,"Who is moderately entertaining"),new(4,"Who is quite entertaining"),new(5,"Who is very entertaining"),new(6,"Who is exceptionally entertaining"),new(7,"Who is a natural entertainer"),new(8,"Who is a world class entertainer")}),
            new("Quick5",2,new WorkerDropdownOption[]{new(0,"Who has a poor look"),new(1,"Who has a nondescript look"),new(2,"Who looks OK"),new(3,"Who is good looking"),new(4,"Who is very good looking"),new(5,"Who is extremely good looking"),new(6,"Who is very menacing"),new(7,"Who is extremely menacing"),new(8,"Who looks like a star"),new(9,"Who looks like a superstar"),new(10,"Who oozes star quality")}),
        };

        public static readonly WorkerDropdownDefinition JobHistory = new("EmploymentType", 1, new WorkerDropdownOption[] { new(1, "Normal"), new(2, "Loan"), new(3, "Trade"), new(4, "Tour"), new(5, "Developmental") });

        public static readonly WorkerDropdownDefinition BusinessHistory = new("EmploymentType", 1, new WorkerDropdownOption[] { new(1, "Owner"), new(2, "Head Booker"), new(3, "Owner and Head Booker"), new(4, "Executive"), new(5, "Creative Team Member"), new(6, "Talent Relations") });
    }

    public static class CompanyGeneral
    {
        public static IReadOnlyList<(string Column, string Label)> BackstageRules { get; } =
        [
            ("BackstageDrugs", "No Drugs"),
            ("BackstageAlcohol", "No Alcohol"),
            ("BackstageSmoking", "No Smoking"),
            ("BackstagArrive", "Three Hour Pre Show Arrival"),
            ("BackstageLeave", "Nobody Leaves Until Final Match"),
            ("BackstageCatering", "Catering Provided"),
            ("BackstageMassage", "Masseuse Provided"),
            ("BackstageChiro", "Chiropractor Provided"),
            ("BackstageTransport1", "Transportation Organized"),
            ("BackstageTransport2", "Transportation Paid For"),
            ("BackstageHotel1", "Hotels Organized"),
            ("BackstageHotel2", "Hotels Paid For"),
            ("BackstageDressCode", "Dress Code Enforced"),
            ("BackstageOutsiders", "No Outsiders Allowed"),
            ("BackstageDirtyDoctors", "Dirty Doctor Provided"),
            ("MedicalStaffProvided", "Medical Staff Provided"),
            ("BackstageSecurityProvided", "Backstage Security Provided")
        ];

        public static IReadOnlyList<WorkerOption> LimitSize { get; } = [
            new(0, "No Limit"),
            new(1, "Local"),
            new(2, "Territorial"),
            new(3, "Regional"),
            new(4, "National"),
            new(5, "Continental"),
            new(6, "International"),
            new(7, "Global")
        ];

        public static IReadOnlyList<WorkerOption> Location { get; } = WorkerProfile.BasedIn
                .Where(option => option.Code is >= 9 and <= 80)
                .ToArray();

        public static IReadOnlyList<WorkerOption> DrugPolicy { get; } = [
            new(0, "None"),
            new(1, "Low"),
            new(2, "Medium"),
            new(3, "High")
        ];

        public static IReadOnlyList<WorkerOption> CompanyLoyalty { get; } = [
            new(0, "None"),
            new(1, "Low"),
            new(2, "Medium"),
            new(3, "High")
        ];

        public static IReadOnlyList<WorkerOption> FigureheadLength { get; } = [
            new(0, "None"),
            new(30, "1 Month"),
            new(90, "3 Months"),
            new(180, "6 Months"),
            new(270, "9 Months"),
            new(365, "1 Year"),
            new(366, "Over a Year"),
            new(731, "Over Two Years"),
            new(1096, "Over Three Years"),
            new(1461, "Over Four Years"),
            new(1826, "Over Five Years")
        ];

        public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ByDatabaseField { get; } = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["LimitSize"] = LimitSize,
            ["Based_In"] = Location,
            ["DrugPolicy"] = DrugPolicy,
            ["CompanyLoyalty"] = CompanyLoyalty,
            ["TheFaceLength"] = FigureheadLength,
            ["HeirLength"] = FigureheadLength
        };
    }

    public static class Contract
    {
        public static IReadOnlyList<WorkerOption> ContractTypeOptions { get; } = Sequential(1, "Written", "Handshake");

        public static IReadOnlyList<WorkerOption> PayOptions { get; } = Sequential(1, "Per Appearance", "Monthly");

        public static IReadOnlyList<WorkerOption> ExpiresInOptions { get; } = [
            new WorkerOption(0, "Random"),
            new WorkerOption(1, "1 Month"),
            new WorkerOption(3, "3 Months"),
            new WorkerOption(6, "6 Months"),
            new WorkerOption(9, "9 Months"),
            new WorkerOption(12, "1 Year"),
            new WorkerOption(18, "18 Months"),
            new WorkerOption(24, "2 Years"),
            new WorkerOption(36, "3 Years"),
            new WorkerOption(48, "4 Years"),
            new WorkerOption(60, "5 Years"),
            new WorkerOption(72, "6 Years"),
            new WorkerOption(84, "7 Years"),
            new WorkerOption(96, "8 Years"),
            new WorkerOption(108, "9 Years"),
            new WorkerOption(120, "10 Years"),
            new WorkerOption(-1, "Ongoing")
        ];

        public static IReadOnlyList<WorkerOption> AppearancesLeftOptions { get; } = [
            new WorkerOption(0, "Unlimited Appearances"),
            new WorkerOption(1, "1 Appearance"),
            new WorkerOption(2, "2 Appearances"),
            new WorkerOption(3, "3 Appearances"),
            new WorkerOption(4, "4 Appearances"),
            new WorkerOption(5, "5 Appearances"),
            new WorkerOption(6, "6 Appearances"),
            new WorkerOption(7, "7 Appearances"),
            new WorkerOption(8, "8 Appearances"),
            new WorkerOption(9, "9 Appearances"),
            new WorkerOption(10, "10 Appearances")
        ];

        public static IReadOnlyList<WorkerOption> PushOptions { get; } = Sequential(0, "Automatic", "Enhancement Talent", "Opener",
                "Lower Midcard", "Midcard", "Upper Midcard", "Main Eventer",
                "Special Attraction");

        public static IReadOnlyList<WorkerOption> LastTurnOptions { get; } = Sequential(0, "Random", "Recent", "Over 3 Months", "1 Year Ago",
                "2 Years Ago", "3 Years Ago", "4 Years Ago", "5 Years Ago");

        public static IReadOnlyList<WorkerOption> CompetesInOptions { get; } = Sequential(0, "Unassigned", "Men's Division", "Women's Division",
                "Unrestricted");

        public static IReadOnlyList<WorkerOption> MomentumOptions { get; } = Sequential(0, "Random", "Ice Cold", "Very Cold", "Cold",
                "Cooling Down", "Lukewarm", "Neutral", "Warming Up",
                "Hot", "Red Hot", "White Hot");

        public static IReadOnlyList<WorkerOption> GimmickBasisOptions { get; } = new[] { new WorkerOption(0, "None") }
                .Concat(WorkerProfile.GimmickBasis)
                .ToArray();

        public static IReadOnlyList<WorkerOption> GimmickRatingOptions { get; } = Sequential(0, "Random", "Awful", "Poor", "Average", "Very Good",
                "Great", "Legendary");

        public static IReadOnlyList<WorkerOption> GimmickStatusOptions { get; } = Sequential(0, "Random", "Brand New", "Established", "Stale",
                "Very Stale");

        public static IReadOnlyList<WorkerOption> MerchandiseCutOptions { get; } = new[] { new WorkerOption(0, "Automatic") }
                .Concat(Enumerable.Range(1, 20)
                    .Select(step => new WorkerOption(step * 5, (step * 5).ToString(CultureInfo.InvariantCulture) + "%")))
                .ToArray();

        public static IReadOnlyList<WorkerOption> RosterUsageOptions { get; } = Sequential(0, "Unrestricted", "Wrestler Only", "Manager Only",
                "Personality Only", "Play by Play Announcer Only",
                "Colour Commentator Only", "Referee Only", "Producer Only",
                "Non Wrestling Roles Only");

        public static IReadOnlyList<WorkerOption> IntendedRoleOptions { get; } = Sequential(0, "Normal", "Icon", "Special Attraction", "Gatekeeper",
                "Passing the Torch", "Future Main Eventer", "Backbone",
                "Blue Chipper", "Nostalgia Act", "Developing", "Franchise Player",
                "Championship Contender", "Established Main Eventer", "Rising Star",
                "Enhancement Talent", "Veteran Mentor", "Division Cornerstone",
                "Part Time Attraction", "Major Events Only",
                "Occasional Appearance", "Supporting Act", "Utility Talent");

        public static IReadOnlyList<WorkerOption> ShowsControlOptions { get; } = Sequential(0, "All Shows", "All Except House Shows",
                "Events and A TV Shows Only", "Events Only", "Television Only",
                "Major Events Only");

        public static IReadOnlyList<WorkerOption> BonusTypeOptions { get; } = Sequential(0, "None", "Per Show", "Per Event",
                "Per Television Show", "Per Major Event");

        public static IReadOnlyList<WorkerOption> DefaultDivisionOptions { get; } = [
            new WorkerOption(0, "None")
        ];

        public static IReadOnlyList<WorkerOption> DefaultBrandOptions { get; } = [
            new WorkerOption(0, "None")
        ];

        public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> CodedOptions { get; } = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["ContractType"] = ContractTypeOptions,
            ["Pay"] = PayOptions,
            ["ExpiresIn"] = ExpiresInOptions,
            ["AppearancesLeft"] = AppearancesLeftOptions,
            ["Push"] = PushOptions,
            ["Alignment"] = ContractAlignment,
            ["LastTurn"] = LastTurnOptions,
            ["CompetesIn"] = CompetesInOptions,
            ["Mask"] = WorkerProfile.Mask,
            ["Momentum"] = MomentumOptions,
            ["GimmickBasis"] = GimmickBasisOptions,
            ["GimmickRating"] = GimmickRatingOptions,
            ["GimmickStatus"] = GimmickStatusOptions,
            ["MerchandiseCut"] = MerchandiseCutOptions,
            ["RosterUsage"] = RosterUsageOptions,
            ["IntendedRole"] = IntendedRoleOptions,
            ["ShowsControl"] = ShowsControlOptions,
            ["BonusType"] = BonusTypeOptions,
            ["Brand"] = DefaultBrandOptions,
            ["Division"] = DefaultDivisionOptions
        };

        private static IReadOnlyList<WorkerOption> Sequential(int first, params string[] labels) =>
            labels.Select((label, index) => new WorkerOption(first + index, label)).ToArray();
    }

    public static class Broadcaster
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultCoverageSizeOptions =
            new[] { new WorkerOption(0, "None") }.Concat(BroadcasterSize).ToArray();

        public static readonly IReadOnlyList<WorkerOption> DefaultGameAreaOptions = [
            new(0, "Any / Worldwide"),
            new(1, "United States"),
            new(2, "Canada"),
            new(3, "Mexico"),
            new(4, "British Isles"),
            new(5, "Europe"),
            new(6, "Japan"),
            new(7, "India"),
            new(8, "Oceania"),
            new(9, "South America"),
            new(10, "Africa"),
            new(11, "Continental Asia")
        ];

        public static readonly IReadOnlyList<CoverageRegionDef> AllCoverageRegions = [
            // United States (11)
            new("United States", "CoverageGreatLakes", "Great Lakes"),
            new("United States", "CoverageMidAtlantic", "Mid Atlantic"),
            new("United States", "CoverageMidSouth", "Mid South"),
            new("United States", "CoverageMidWest", "Mid West"),
            new("United States", "CoverageNewEngland", "New England"),
            new("United States", "CoverageNorthWest", "North West"),
            new("United States", "CoverageSouthEast", "South East"),
            new("United States", "CoverageSouthWest", "South West"),
            new("United States", "CoverageTriState", "Tri State"),
            new("United States", "CoveragePuertoRico", "Puerto Rico"),
            new("United States", "CoverageHawaii", "Hawaii"),

            // Canada (7)
            new("Canada", "CoverageAlberta", "Alberta"),
            new("Canada", "CoverageBritishColumbia", "British Columbia"),
            new("Canada", "CoverageManitoba", "Manitoba"),
            new("Canada", "CoverageOntario", "Ontario"),
            new("Canada", "CoverageQuebec", "Quebec"),
            new("Canada", "CoverageSaskatchewan", "Saskatchewan"),
            new("Canada", "CoverageTheMaritimes", "The Maritimes"),

            // Mexico (6)
            new("Mexico", "CoverageCentro", "Centro"),
            new("Mexico", "CoverageNoreste", "Noreste"),
            new("Mexico", "CoverageNoroccidente", "Noroccidente"),
            new("Mexico", "CoverageOccidente", "Occidente"),
            new("Mexico", "CoverageSur", "Sur"),
            new("Mexico", "CoverageSureste", "Sureste"),

            // British Isles (6)
            new("British Isles", "CoverageMidlands", "Midlands"),
            new("British Isles", "CoverageNorthernEngland", "Northern England"),
            new("British Isles", "CoverageSouthernEngland", "Southern England"),
            new("British Isles", "CoverageScotland", "Scotland"),
            new("British Isles", "CoverageIreland", "Ireland"),
            new("British Isles", "CoverageWales", "Wales"),

            // Europe (8)
            new("Europe", "CoverageCentralEurope", "Central Europe"),
            new("Europe", "CoverageEasternEurope", "Eastern Europe"),
            new("Europe", "CoverageEasternCentralEurope", "Eastern Central Europe"),
            new("Europe", "CoverageIberia", "Iberia"),
            new("Europe", "CoverageNorthernEurope", "Northern Europe"),
            new("Europe", "CoverageSouthernEurope", "Southern Europe"),
            new("Europe", "CoverageSouthernMediterranean", "Southern Mediterranean"),
            new("Europe", "CoverageWesternEurope", "Western Europe"),

            // Japan (8)
            new("Japan", "CoverageChubu", "Chubu"),
            new("Japan", "CoverageChugoku", "Chugoku"),
            new("Japan", "CoverageHokkaido", "Hokkaido"),
            new("Japan", "CoverageKansai", "Kansai"),
            new("Japan", "CoverageKanto", "Kanto"),
            new("Japan", "CoverageKyushu", "Kyushu"),
            new("Japan", "CoverageShikoku", "Shikoku"),
            new("Japan", "CoverageTohoku", "Tohoku"),

            // India (4)
            new("India", "CoverageNorthernIndia", "Northern India"),
            new("India", "CoverageEasternIndia", "Eastern India"),
            new("India", "CoverageSouthernIndia", "Southern India"),
            new("India", "CoverageWesternIndia", "Western India"),

            // Oceania (7)
            new("Oceania", "CoverageNewSouthWales", "New South Wales"),
            new("Oceania", "CoverageQueensland", "Queensland"),
            new("Oceania", "CoverageSouthAustralia", "South Australia"),
            new("Oceania", "CoverageVictoria", "Victoria"),
            new("Oceania", "CoverageWesternAustralia", "Western Australia"),
            new("Oceania", "CoverageTasmania", "Tasmania"),
            new("Oceania", "CoverageNewZealand", "New Zealand"),

            // South America (5)
            new("South America", "CoverageNorthernSouthAmerica", "Northern South America"),
            new("South America", "CoverageAndeanRegion", "Andean Region"),
            new("South America", "CoverageBrazil", "Brazil"),
            new("South America", "CoverageSouthernCone", "Southern Cone"),
            new("South America", "CoverageOtherSouthAmerica", "Other South America"),

            // Africa (5)
            new("Africa", "CoverageNorthAfrica", "North Africa"),
            new("Africa", "CoverageWestAfrica", "West Africa"),
            new("Africa", "CoverageCentralAfrica", "Central Africa"),
            new("Africa", "CoverageEastAfrica", "East Africa"),
            new("Africa", "CoverageSouthernAfrica", "Southern Africa"),

            // Continental Asia (5)
            new("Continental Asia", "CoverageChina", "China"),
            new("Continental Asia", "CoverageKorea", "Korea"),
            new("Continental Asia", "CoverageSoutheastAsia", "Southeast Asia"),
            new("Continental Asia", "CoverageCentralAsia", "Central Asia"),
            new("Continental Asia", "CoverageWesternAsia", "Western Asia")
        ];
    }

    public static class CompanyPower
    {
        public static IReadOnlyList<WorkerOption> OwnerTypeOptions { get; } = [
            new(0, "None"),
            new(1, "Lifetime"),
            new(2, "Purchased"),
            new(3, "CEO"),
            new(4, "Partnership")
        ];

        public static IReadOnlyList<WorkerOption> FoundersAreOptions { get; } = [
            new(0, "None"),
            new(1, "Preferred"),
            new(2, "Mandatory")
        ];
    }

    public static class CompanyProduct
    {
        internal static readonly IReadOnlyList<WorkerOption> RatioOptions = Enumerable.Range(0, 21).Select(i => new WorkerOption(i * 5, $"{i * 5}%")).ToArray();
    }

    public static class EndOfYearAwards
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultTeamSideOptions = [
            new(0, "None"),
            new(1, "Team 1"),
            new(2, "Team 2"),
            new(3, "Team 3"),
            new(4, "Team 4"),
            new(5, "Team 5"),
            new(6, "Team 6")
        ];
    }

    public static class FreePicture
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultGenderOptions = [
            new(0, "Male"),
            new(1, "Female"),
            new(2, "Non-Binary / Any")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultMaskColourOptions = [
            new(0, "None / Unspecified"),
            new(1, "Black"),
            new(2, "White"),
            new(3, "Red"),
            new(4, "Blue"),
            new(5, "Green"),
            new(6, "Yellow / Gold"),
            new(7, "Silver / Grey"),
            new(8, "Purple"),
            new(9, "Orange"),
            new(10, "Pink"),
            new(11, "Multi-Colour")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultHeightOptions = [
            new(0, "Very Short"),
            new(1, "Short"),
            new(2, "Below Average"),
            new(3, "Average"),
            new(4, "Above Average"),
            new(5, "Tall"),
            new(6, "Very Tall"),
            new(7, "Giant")
        ];
    }

    public static class GimmickIdea
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultGenderOptions = [
            new(0, "Any Gender"),
            new(1, "Male Only"),
            new(2, "Female Only")
        ];
    }

    public static class HallOfFame
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultInducteeTypes = [
            new(1, "Singles Worker"),
            new(2, "Tag Team")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultStatusOptions = [
            new(0, "Eligible / Candidate"),
            new(1, "Inducted"),
            new(2, "Nominee"),
            new(3, "Posthumous Inductee")
        ];
    }

    public static class HallOfImmortals
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultInducteeTypes = [
            new(1, "Singles Worker"),
            new(2, "Tag Team")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultStatusOptions = [
            new(0, "Eligible / Candidate"),
            new(1, "Inducted"),
            new(2, "Nominee"),
            new(3, "Posthumous Inductee")
        ];
    }

    public static class Injury
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultCategoryOptions = [
            new(0, "Head / Neck"),
            new(1, "Upper Body / Torso"),
            new(2, "Arm / Shoulder / Hand"),
            new(3, "Leg / Knee / Ankle"),
            new(4, "Back / Spine"),
            new(5, "Internal / Illness"),
            new(6, "General / Full Body")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultTypeOptions = [
            new(0, "Muscle / Strain"),
            new(1, "Joint / Ligament"),
            new(2, "Bone / Fracture"),
            new(3, "Concussion / Nerve"),
            new(4, "Laceration / Bruise"),
            new(5, "Illness / Condition")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultLevelOptions = [
            new(0, "Workable (No Time Off)"),
            new(1, "Workable (Reduced)"),
            new(2, "Out of Action"),
            new(3, "Forced Retirement")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultCanOccurOptions = [
            new(0, "In-Ring & Outside"),
            new(1, "In-Ring Only"),
            new(2, "Outside Ring Only"),
            new(3, "Freak / Non-Wrestling"),
            new(4, "High-Risk / Hardcore")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultSeverityOptions = [
            new(0, "Minor"),
            new(1, "Medium"),
            new(2, "Major"),
            new(3, "Career Threatening"),
            new(4, "Career Ending")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultEffectOnMatchOptions = [
            new(0, "None"),
            new(1, "Slight Penalty"),
            new(2, "Moderate Penalty"),
            new(3, "Severe Penalty"),
            new(4, "Immediate Stoppage")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultFrequencyOptions = [
            new(0, "Very Rare"),
            new(1, "Rare"),
            new(2, "Uncommon"),
            new(3, "Common"),
            new(4, "Very Common")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultRecoveryTimeOptions = [
            new(0, "Days (1–7d)"),
            new(1, "Weeks (2–6w)"),
            new(2, "Months (2–5m)"),
            new(3, "Long Term (6–12m)"),
            new(4, "Extended (1–2y)"),
            new(5, "Permanent")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultSurgeryOptions = [
            new(0, "Not Required"),
            new(1, "Optional"),
            new(2, "Recommended"),
            new(3, "Required")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultAffectsOptions = [
            new(0, "All Workers"),
            new(1, "Male Only"),
            new(2, "Female Only"),
            new(3, "Heavyweights"),
            new(4, "High Flyers")
        ];
    }

    public static class MaskHairHistory
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultLossTypeOptions = [
            new(0, "Mask"),
            new(1, "Hair")
        ];
    }

    public static class MoveSet
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultFinisherTypeOptions = [
            new(0, "Regular / Arsenal Move"),
            new(1, "Signature Move"),
            new(2, "Secondary Finisher"),
            new(3, "Primary Finisher")
        ];
    }

    public static class Narrative
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultImportanceOptions = [
            new(0, "Minor / Flavour News"),
            new(1, "Standard Industry News"),
            new(2, "Major Industry Event"),
            new(3, "World-Shaking Event")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultRequirementTypeOptions = [
            new(0, "Company Is Active"),
            new(1, "Company Is Closed"),
            new(2, "Worker Is Active"),
            new(3, "Worker Works For Company"),
            new(4, "Region Economy >="),
            new(5, "Region Economy <="),
            new(6, "Region Wrestling Industry >="),
            new(7, "Company Size >="),
            new(8, "Worker Popularity >="),
            new(9, "Custom Condition")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultEffectTypeOptions = [
            new(0, "Company Prestige Increase"),
            new(1, "Company Prestige Decrease"),
            new(2, "Company Finances Boost"),
            new(3, "Company Finances Loss"),
            new(4, "Company Momentum Boost"),
            new(5, "Area Wrestling Industry"),
            new(6, "Area Economy Shift"),
            new(7, "Worker Popularity Boost"),
            new(8, "Worker Morale Shift"),
            new(9, "News Story Only")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultEffectStrengthOptions = [
            new(0, "Tiny"),
            new(1, "Small"),
            new(2, "Medium"),
            new(3, "Large"),
            new(4, "Massive")
        ];
    }

    public static class OnThisDay
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultCategoryOptions = [
            new(0, "General / Industry History"),
            new(1, "Company Milestone"),
            new(2, "Championship History"),
            new(3, "Classic Match / Event"),
            new(4, "Worker Milestone"),
            new(5, "Debut / Retirement"),
            new(6, "Passing / Memorial"),
            new(7, "Media / Broadcast"),
            new(8, "Scandal / Controversy")
        ];
    }

    public static class Scandal
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultScandalTypeOptions = [
            new(0, "Substance / Drug Incident"),
            new(1, "Backstage Fight / Altercation"),
            new(2, "Public Controversy / Social Media"),
            new(3, "Legal Trouble / Arrest"),
            new(4, "Relationship / Personal Scandal"),
            new(5, "Financial / Contract Dispute"),
            new(6, "Other Scandal")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultSeverityOptions = [
            new(0, "Minor"),
            new(1, "Moderate"),
            new(2, "Serious"),
            new(3, "Major"),
            new(4, "Career-Threatening")
        ];
    }

    public static class ShowHistory
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultWinningSideOptions = [
            new(0, "Draw / No Winner"),
            new(1, "Team 1"),
            new(2, "Team 2"),
            new(3, "Team 3"),
            new(4, "Team 4")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultSideOptions = [
            new(1, "Team 1"),
            new(2, "Team 2"),
            new(3, "Team 3"),
            new(4, "Team 4")
        ];
    }

    public static class StartingAbsence
    {
        public static readonly IReadOnlyList<WorkerOption> AbsenceReasonOptions = [
            new(1, "On Hiatus"),
            new(2, "Filming Movie"),
            new(3, "Filming TV Show"),
            new(4, "On Tour (Music)"),
            new(5, "MMA Fight Camp / Bout"),
            new(6, "Boxing Fight Camp / Bout"),
            new(7, "Political Campaign"),
            new(8, "Military Service"),
            new(9, "Personal Reasons"),
            new(10, "Rehab"),
            new(11, "In Prison"),
            new(12, "Maternity / Paternity Leave"),
            new(13, "Suspended"),
            new(14, "Other (Custom)")
        ];

        public static readonly IReadOnlyList<WorkerOption> AbsenceExpiresOptions = [
            new(0, "Never (Indefinite)"),
            new(1, "On Expiry Date"),
            new(2, "Randomly After Expiry Date")
        ];
    }

    public static class StartingInjury
    {
        public static readonly IReadOnlyList<WorkerOption> InjuryExpiresOptions = [
            new(0, "Never (Indefinite)"),
            new(1, "On Expiry Date"),
            new(2, "Randomly After Expiry Date")
        ];
    }

    public static class StartingMorale
    {
        public static readonly IReadOnlyList<WorkerOption> MoraleTypeOptions = [
            new(1, "Booking"),
            new(2, "Storyline"),
            new(3, "Push & Omissions"),
            new(4, "Gimmick, Turns & Signatures"),
            new(5, "Employment & Compensation"),
            new(6, "Personal"),
            new(7, "Romantic"),
            new(8, "Professional & Mentoring"),
            new(9, "Relationship (Hire)"),
            new(10, "Relationship (Release)"),
            new(11, "Discipline"),
            new(12, "Leave"),
            new(13, "Injury"),
            new(14, "Development"),
            new(15, "Appointment"),
            new(16, "Management Feedback"),
            new(17, "Release Request"),
            new(18, "Video Games"),
            new(19, "Performance (Match / Angle)"),
            new(20, "Championship"),
            new(21, "Sustained Momentum"),
            new(22, "Perception / Push Change"),
            new(23, "Discretionary Bonus"),
            new(24, "Promise (Fulfilled / Broken)"),
            new(25, "Locker Room Isolation"),
            new(26, "Company Size / Countdown")
        ];

        public static readonly IReadOnlyList<WorkerOption> MoraleClassOptions = [
            new(0, "Furious (5)"),
            new(1, "Miserable (15)"),
            new(2, "Very Unhappy (25)"),
            new(3, "Unhappy (35)"),
            new(4, "Discontent (45)"),
            new(5, "Neutral (55)"),
            new(6, "Content (65)"),
            new(7, "Happy (75)"),
            new(8, "Very Happy (85)"),
            new(9, "Ecstatic (95)")
        ];

        public static readonly IReadOnlyList<WorkerOption> SeriousActionOptions = [
            new(0, "None"),
            new(1, "Informal Complaint"),
            new(2, "Formal Complaint"),
            new(3, "Demand Resolution"),
            new(4, "Release Request"),
            new(5, "Notice"),
            new(6, "Sit Out")
        ];

        internal static readonly Dictionary<int, IReadOnlyList<StartingMoraleEditorViewModel.CircumstanceOption>> CircumstancesByType = new()
        {
            [1] = // Booking
            [
                new(0, "(General Booking)", 0, 1),
                new(1, "Minor Objection (-2)", -2, 2),
                new(2, "Reluctant Acceptance (-5)", -5, 3),
                new(3, "Strong Objection (-10)", -10, 4),
                new(4, "Serious Objection (-20)", -20, 5),
                new(5, "Forced Burial / Humiliation (-35)", -35, 6),
                new(6, "Requested Opportunity (+5)", 5, 3),
                new(7, "Requested Character Development (+5)", 5, 3),
                new(8, "Accepted Suggestion (+10)", 10, 4),
                new(9, "Desired Career Opportunity (+20)", 20, 5)
            ],
            [2] = // Storyline
            [
                new(0, "(General Storyline)", 0, 1),
                new(1, "Requested Involvement (+5)", 5, 3),
                new(2, "Requested Partner (+5)", 5, 3),
                new(3, "Requested Direction (+10)", 10, 4),
                new(4, "Accepted Suggestion (+10)", 10, 4),
                new(5, "Desired Opportunity (+20)", 20, 5),
                new(6, "Unhappy Role (-5)", -5, 3),
                new(7, "Rejected Suggestion (-5)", -5, 3),
                new(8, "Unwanted Removal (-10)", -10, 4),
                new(9, "Unwanted Direction (-10)", -10, 4),
                new(10, "Desired Story Abandoned (-20)", -20, 5)
            ],
            [3] = // Push & Omissions
            [
                new(0, "(General Push / Omission)", 0, 1),
                new(1, "Push Dissatisfied (-2)", -2, 2),
                new(2, "Deserves Opportunity (-5)", -5, 3),
                new(3, "Overlooked (-10)", -10, 4),
                new(4, "Held Back (-20)", -20, 5),
                new(5, "Ordinary Live Omission (0)", 0, 1),
                new(6, "Television Omission (-2)", -2, 2),
                new(7, "Major Event Omission (-5)", -5, 3),
                new(8, "Prestigious Event Omission (-10)", -10, 4),
                new(9, "Season Finale Omission (-20)", -20, 5)
            ],
            [4] = // Gimmick, Turns & Signatures
            [
                new(0, "(General Gimmick / Turn)", 0, 1),
                new(1, "Gimmick Stale (-2)", -2, 2),
                new(2, "Gimmick Very Stale (-5)", -5, 3),
                new(3, "Strong Freshness Grievance (-10)", -10, 4),
                new(4, "Routine Agreed Change (0)", 0, 1),
                new(5, "Requested Adjustment (+2)", 2, 2),
                new(6, "Requested Replacement (+5)", 5, 3),
                new(7, "Accepted Idea (+10)", 10, 4),
                new(8, "Unwanted Minor Adjustment (-2)", -2, 2),
                new(9, "Unwanted Major Adjustment (-5)", -5, 3),
                new(10, "Unwanted Replacement (-10)", -10, 4),
                new(11, "Strongly Opposed Replacement (-20)", -20, 5),
                new(12, "Requested Turn (+5)", 5, 3),
                new(13, "Unwanted Turn (-5)", -5, 3),
                new(14, "Strong Turn Objection (-10)", -10, 4),
                new(15, "Forced Turn (-20)", -20, 5),
                new(16, "Requested Signature Revival (+10)", 10, 4),
                new(17, "Agreed Signature Retirement (0)", 0, 1),
                new(18, "Unwanted Signature Retirement (-20)", -20, 5),
                new(19, "Serious Signature Retirement Objection (-35)", -35, 6)
            ],
            [5] = // Employment & Compensation
            [
                new(0, "(General Employment)", 0, 1),
                new(1, "Routine Agreement (0)", 0, 1),
                new(2, "Requested Improvement (+5)", 5, 3),
                new(3, "Substantial Raise (+10)", 10, 4),
                new(4, "Desired Arrangement (+20)", 20, 5),
                new(5, "Dissatisfied Compensation (-5)", -5, 3),
                new(6, "Underpaid / Workload (-10)", -10, 4),
                new(7, "Strong Dissatisfaction (-20)", -20, 5),
                new(8, "Travel Violation (-5)", -5, 3),
                new(9, "Unpaid Bonus (-10)", -10, 4),
                new(10, "Missed Wages (-20)", -20, 5),
                new(11, "Serious Breach (-35)", -35, 6),
                new(12, "Deliberate Breach (-50)", -50, 7)
            ],
            [6] = // Personal
            [
                new(0, "(General Personal)", 0, 1),
                new(1, "Positive Interaction (+2)", 2, 2),
                new(2, "Friendship (+5)", 5, 3),
                new(3, "Reconciliation (+10)", 10, 4),
                new(4, "Minor Disagreement (-2)", -2, 2),
                new(5, "Serious Argument (-5)", -5, 3),
                new(6, "Friendship Breakdown (-10)", -10, 4),
                new(7, "Betrayal (-20)", -20, 5),
                new(8, "Severe Conflict (-35)", -35, 6)
            ],
            [7] = // Romantic
            [
                new(0, "(General Romantic)", 0, 1),
                new(1, "Romantic Relationship (+5)", 5, 3),
                new(2, "Engagement (+20)", 20, 5),
                new(3, "Marriage (+35)", 35, 6),
                new(4, "Amicable Separation (-2)", -2, 2),
                new(5, "Unwanted Breakup (-20)", -20, 5),
                new(6, "Infidelity (-35)", -35, 6),
                new(7, "Unwanted Divorce (-35)", -35, 6)
            ],
            [8] = // Professional & Mentoring
            [
                new(0, "(General Professional)", 0, 1),
                new(1, "Respect (+2)", 2, 2),
                new(2, "Trusted Partnership (+5)", 5, 3),
                new(3, "Assistance (+5)", 5, 3),
                new(4, "Disagreement (-2)", -2, 2),
                new(5, "Distrust (-5)", -5, 3),
                new(6, "Betrayal (-20)", -20, 5),
                new(7, "Mentoring (+5)", 5, 3),
                new(8, "Hired Mentor (+10)", 10, 4),
                new(9, "Protégé Accomplishment (+10)", 10, 4),
                new(10, "Released Mentor (-10)", -10, 4),
                new(11, "Mentoring Breakdown (-10)", -10, 4)
            ],
            [9] = // Relationship (Hire)
            [
                new(0, "(General Hire Reaction)", 0, 1),
                new(1, "Respect (+2)", 2, 2),
                new(2, "Friendship (+5)", 5, 3),
                new(3, "Strong Friendship (+10)", 10, 4),
                new(4, "Best Friends (+20)", 20, 5),
                new(5, "Loyalty (+10)", 10, 4),
                new(6, "Dislike (-2)", -2, 2),
                new(7, "Strong Dislike (-5)", -5, 3),
                new(8, "Hatred (-10)", -10, 4),
                new(9, "Bitter Rivals (-20)", -20, 5),
                new(10, "Distant Relative (+2)", 2, 2),
                new(11, "Close Relative (+5)", 5, 3),
                new(12, "Immediate Family (+10)", 10, 4),
                new(13, "Dating (+10)", 10, 4),
                new(14, "Engaged / Married (+20)", 20, 5)
            ],
            [10] = // Relationship (Release)
            [
                new(0, "(General Release Reaction)", 0, 1),
                new(1, "Friendship (-2)", -2, 2),
                new(2, "Strong Friendship (-5)", -5, 3),
                new(3, "Best Friends (-10)", -10, 4),
                new(4, "Loyalty (-10)", -10, 4),
                new(5, "Dislike (+2)", 2, 2),
                new(6, "Strong Dislike (+5)", 5, 3),
                new(7, "Hatred (+10)", 10, 4),
                new(8, "Bitter Rivals (+20)", 20, 5),
                new(9, "Close Family (-10)", -10, 4),
                new(10, "Romantic Partner (-20)", -20, 5)
            ],
            [11] = // Discipline
            [
                new(0, "(General Discipline)", 0, 1),
                new(1, "Understanding (+5)", 5, 3),
                new(2, "Leniency (+2)", 2, 2),
                new(3, "Accepted Responsibility (0)", 0, 1),
                new(4, "Reluctant (-2)", -2, 2),
                new(5, "Excessive (-5)", -5, 3),
                new(6, "Unfair (-10)", -10, 4),
                new(7, "Targeted (-20)", -20, 5),
                new(8, "Severe Mistreatment (-35)", -35, 6),
                new(9, "Satisfied Response (+2)", 2, 2),
                new(10, "Defended (+5)", 5, 3),
                new(11, "Appropriate Serious Response (+10)", 10, 4),
                new(12, "Inadequate Response (-5)", -5, 3),
                new(13, "Ignored Misconduct (-10)", -10, 4),
                new(14, "Permitted Mistreatment (-20)", -20, 5),
                new(15, "Minor Favouritism (-2)", -2, 2),
                new(16, "Inconsistent Punishment (-5)", -5, 3),
                new(17, "Preferential Treatment (-10)", -10, 4),
                new(18, "Systematic Mistreatment (-20)", -20, 5)
            ],
            [12] = // Leave
            [
                new(0, "(General Leave)", 0, 1),
                new(1, "Accepted Postponement (0)", 0, 1),
                new(2, "Minor Disappointment (-2)", -2, 2),
                new(3, "Rejected Reasonable Request (-5)", -5, 3),
                new(4, "Repeated Workload Rejection (-10)", -10, 4),
                new(5, "Serious Personal Refusal (-20)", -20, 5),
                new(6, "Disregarded Welfare (-35)", -35, 6),
                new(7, "Forced Unpaid Leave (-10)", -10, 4),
                new(8, "Paid Leave Granted (+2 to +35)", 10, 4)
            ],
            [13] = // Injury
            [
                new(0, "(General Injury)", 0, 1),
                new(1, "Accident Without Resentment (0)", 0, 1),
                new(2, "Serious Frustration (-5)", -5, 3),
                new(3, "Negligence (-10)", -10, 4),
                new(4, "Unsafe Decision (-20)", -20, 5),
                new(5, "Disregarded Injury (-35)", -35, 6),
                new(6, "Successful Surgery (+5)", 5, 3),
                new(7, "Unsuccessful Surgery (-5)", -5, 3),
                new(8, "Extended Recovery (-10)", -10, 4)
            ],
            [14] = // Development
            [
                new(0, "(General Development)", 0, 1),
                new(1, "Appreciates Opportunity (+2)", 2, 2),
                new(2, "Requested Assignment (+5)", 5, 3),
                new(3, "Reluctant Assignment (-2)", -2, 2),
                new(4, "Demotion (-10)", -10, 4),
                new(5, "Established Objection (-20)", -20, 5),
                new(6, "Deliberately Undermined (-35)", -35, 6),
                new(7, "Ready for Main Roster (-5)", -5, 3),
                new(8, "Overlooked (-10)", -10, 4),
                new(9, "Prevented Advancement (-20)", -20, 5),
                new(10, "Welcomed Call-Up (+5)", 5, 3),
                new(11, "Requested Call-Up (+10)", 10, 4),
                new(12, "Highly Anticipated Call-Up (+20)", 20, 5),
                new(13, "Prefer Developmental (-5)", -5, 3),
                new(14, "Unwanted Cancellation (-5)", -5, 3),
                new(15, "Repeated Cancellation (-20)", -20, 5),
                new(16, "Requested Training (+5)", 5, 3),
                new(17, "Insulting Training (-5)", -5, 3),
                new(18, "Strong Training Objection (-10)", -10, 4),
                new(19, "Preferred Position Lost (-10)", -10, 4)
            ],
            [15] = // Appointment
            [
                new(0, "(General Appointment)", 0, 1),
                new(1, "Appreciates Responsibility (+2)", 2, 2),
                new(2, "Requested Appointment (+5)", 5, 3),
                new(3, "Strongly Desired (+10)", 10, 4),
                new(4, "Significant Advancement (+20)", 20, 5),
                new(5, "Career Ambition (+35)", 35, 6),
                new(6, "Desired Rejection (-5)", -5, 3),
                new(7, "Overlooked (-10)", -10, 4),
                new(8, "Deliberate Exclusion (-20)", -20, 5),
                new(9, "Pressured Resignation (-10)", -10, 4),
                new(10, "Welcomed Figurehead (+20)", 20, 5),
                new(11, "Desired Figurehead (+35)", 35, 6),
                new(12, "Unwanted Figurehead Removal (-20)", -20, 5),
                new(13, "Established Figurehead Replacement (-35)", -35, 6),
                new(14, "Professional Jealousy (-5)", -5, 3),
                new(15, "Preferential Treatment (-10)", -10, 4),
                new(16, "Political Exclusion (-20)", -20, 5)
            ],
            [16] = // Management Feedback
            [
                new(0, "(General Feedback)", 0, 1),
                new(1, "Good Performance Praise (+2)", 2, 2),
                new(2, "Exceptional Performance Praise (+5)", 5, 3),
                new(3, "Outstanding Contribution Praise (+10)", 10, 4),
                new(4, "Disappointed Criticism (-2)", -2, 2),
                new(5, "Unfair Criticism (-5)", -5, 3),
                new(6, "Undermined (-10)", -10, 4),
                new(7, "Humiliated (-20)", -20, 5),
                new(8, "Appreciates Support (+2)", 2, 2),
                new(9, "Meaningful Reassurance (+5)", 5, 3),
                new(10, "Unsupported Reassurance (-5)", -5, 3),
                new(11, "Sincere Apology (+2)", 2, 2),
                new(12, "Insincere Apology (-2)", -2, 2),
                new(13, "Inspired / Motivated (+5)", 5, 3),
                new(14, "Exceptional Inspiration (+10)", 10, 4)
            ],
            [17] = // Release Request
            [
                new(0, "(General Release Request)", 0, 1),
                new(1, "Accepted Explanation (0)", 0, 1),
                new(2, "Reluctant Refusal (-5)", -5, 3),
                new(3, "Strong Objection (-10)", -10, 4),
                new(4, "Serious Grievance Refusal (-20)", -20, 5)
            ],
            [18] = // Video Games
            [
                new(0, "(General Video Game)", 0, 1),
                new(1, "Featured in Video Game (+2)", 2, 2),
                new(2, "Video Game Cover Star (+10)", 10, 4),
                new(3, "Prestigious Sole Cover Star (+20)", 20, 5)
            ],
            [19] = // Performance (Match / Angle)
            [
                new(0, "(General Performance)", 0, 1),
                new(1, "Very Poor Performance (<20, -10)", -10, 4),
                new(2, "Poor Performance (<40, -5)", -5, 3),
                new(3, "Great Performance (90–94, +2)", 2, 2),
                new(4, "Outstanding Performance (95+, +5)", 5, 3)
            ],
            [20] = // Championship
            [
                new(0, "(General Championship)", 0, 1),
                new(1, "Title Victory — Low Prestige (+2)", 2, 2),
                new(2, "Title Victory — Mid Prestige (+5)", 5, 3),
                new(3, "Title Victory — High Prestige (+10)", 10, 4),
                new(4, "Title Victory — Major Prestige (+20)", 20, 5),
                new(5, "Title Victory — Elite Prestige (+35)", 35, 6),
                new(6, "Title Loss — Low Prestige (-2)", -2, 2),
                new(7, "Title Loss — Mid Prestige (-5)", -5, 3),
                new(8, "Title Loss — High Prestige (-10)", -10, 4),
                new(9, "Title Loss — Elite Prestige (-20)", -20, 5)
            ],
            [21] = // Sustained Momentum
            [
                new(0, "(Neutral Momentum)", 0, 1),
                new(1, "Ice Cold (-10)", -10, 4),
                new(2, "Very Cold (-5)", -5, 3),
                new(3, "Cold (-2)", -2, 2),
                new(4, "Hot (+2)", 2, 2),
                new(5, "Red Hot (+5)", 5, 3),
                new(6, "White Hot (+10)", 10, 4)
            ],
            [22] = // Perception / Push Change
            [
                new(0, "(General Perception / Push)", 0, 1),
                new(1, "Minor Rise (+5)", 5, 3),
                new(2, "Major Rise (+10)", 10, 4),
                new(3, "Main Event / Massive Rise (+20)", 20, 5),
                new(4, "Minor Drop (-5)", -5, 3),
                new(5, "Major Drop (-10)", -10, 4),
                new(6, "Lost Main Event / Massive Drop (-20)", -20, 5)
            ],
            [23] = // Discretionary Bonus
            [
                new(0, "(General Bonus)", 0, 1),
                new(1, "Small Bonus (+2)", 2, 2),
                new(2, "Moderate Bonus (+5)", 5, 3),
                new(3, "Generous Bonus (+10)", 10, 4),
                new(4, "Large Bonus (+20)", 20, 5),
                new(5, "Huge Bonus (+35)", 35, 6),
                new(6, "Massive Bonus (+50)", 50, 7)
            ],
            [24] = // Promise (Fulfilled / Broken)
            [
                new(0, "(General Promise)", 0, 1),
                new(1, "Fulfilled Minor Promise (+2)", 2, 2),
                new(2, "Fulfilled Moderate Promise (+5)", 5, 3),
                new(3, "Fulfilled Significant Promise (+10)", 10, 4),
                new(4, "Fulfilled Major Promise (+20)", 20, 5),
                new(5, "Broken Minor Promise (-5)", -5, 3),
                new(6, "Broken Moderate Promise (-10)", -10, 4),
                new(7, "Broken Significant Promise (-20)", -20, 5),
                new(8, "Broken Major Promise (-35)", -35, 6),
                new(9, "Broken Exceptional Promise (-50)", -50, 7)
            ],
            [25] = // Locker Room Isolation
            [
                new(0, "(General Isolation)", 0, 1),
                new(1, "Isolated (2–3 Negative Colleagues, -5)", -5, 3),
                new(2, "Severely Isolated (4+ Negative Colleagues, -10)", -10, 4)
            ],
            [26] = // Company Size / Countdown
            [
                new(0, "(General Company Event)", 0, 1),
                new(1, "Company Size Increased (+10)", 10, 4),
                new(2, "Company Size Decreased (-10)", -10, 4),
                new(3, "Countdown Programme Boost (+4)", 4, 3),
                new(4, "Countdown Programme Drop (-5)", -5, 3)
            ]
        };
    }

    public static class TributeShow
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultShowSizeOptions = [
            new(0, "Small (Local Tribute)"),
            new(1, "Medium (Regional Tribute)"),
            new(2, "Big (Major Tribute Event)"),
            new(3, "Huge (Landmark Tribute)"),
            new(4, "Historic (All-Time Tribute)")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultTributeDivisionOptions = [
            new(0, "Integrated (Men & Women)"),
            new(1, "Men's Division Only"),
            new(2, "Women's Division Only")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultHeldOptions = [
            new(0, "Annually"),
            new(1, "Biennially (Every 2 Years)"),
            new(2, "One-Off Special"),
            new(3, "Inactive / Dormant")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultSchedulePositionOptions = BuildSchedulePositions();

        public static readonly IReadOnlyList<WorkerOption> DefaultEventShiftOptions = [
            new(0, "Standard"),
            new(1, "Shift Earlier If Conflict"),
            new(2, "Shift Later If Conflict"),
            new(3, "Strict Date (No Shift)")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultMonthOptions = [
            new(0, "None (Flexible)"),
            new(1, "January"),
            new(2, "February"),
            new(3, "March"),
            new(4, "April"),
            new(5, "May"),
            new(6, "June"),
            new(7, "July"),
            new(8, "August"),
            new(9, "September"),
            new(10, "October"),
            new(11, "November"),
            new(12, "December")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultGameAreaOptions = [
            new(0, "United States"),
            new(1, "Canada"),
            new(2, "Mexico"),
            new(3, "British Isles"),
            new(4, "Europe"),
            new(5, "Japan"),
            new(6, "India"),
            new(7, "Oceania"),
            new(8, "South America"),
            new(9, "Africa"),
            new(10, "Continental Asia")
        ];

        private static IReadOnlyList<WorkerOption> BuildSchedulePositions()
        {
            var list = new List<WorkerOption> { new(0, "Flexible / Any Day") };
            string[] days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
            var code = 1;
            for (var w = 1; w <= 4; w++)
                foreach (var d in days)
                    list.Add(new WorkerOption(code++, $"Week {w}, {d}"));
            return list;
        }
    }

    public static class Venue
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultRegionOptions = BuildRegionOptions();

        public static readonly IReadOnlyList<WorkerOption> DefaultImportanceOptions = [
            new(0, "Standard Venue"),
            new(1, "Notable Venue"),
            new(2, "Regional Landmark"),
            new(3, "Historic Venue"),
            new(4, "Iconic / Legendary Venue")
        ];

        private static IReadOnlyList<WorkerOption> BuildRegionOptions()
        {
            var list = new List<WorkerOption> { new(0, "Unspecified") };
            var regions = Broadcaster.AllCoverageRegions;
            for (var i = 0; i < regions.Count; i++)
            {
                var reg = regions[i];
                list.Add(new WorkerOption(i + 1, $"{reg.AreaName} — {reg.DisplayName}"));
            }
            return list;
        }
    }

    public static class WrestlingMove
    {
        public static readonly IReadOnlyList<WorkerOption> DefaultMoveTypeOptions = [
            new(0, "Impact"),
            new(1, "Submission"),
            new(2, "Pinfall / Roll-Up"),
            new(3, "Top Rope / Aerial"),
            new(4, "Corner / Running"),
            new(5, "Strike / Kick"),
            new(6, "Power / Slam"),
            new(7, "Suplex / Throw"),
            new(8, "Tag Team / Double Team")
        ];

        public static readonly IReadOnlyList<WorkerOption> DefaultCanBeDoneOnOptions = [
            new(0, "Any Opponent"),
            new(1, "Standing Opponent"),
            new(2, "Grounded Opponent"),
            new(3, "Cornered Opponent"),
            new(4, "Rope / Apron Opponent"),
            new(5, "Mid-Air / Diving Opponent")
        ];
    }

    public static class WorkerName
    {
        public static IReadOnlyList<WorkerNameTypeOption> NameTypeOptions { get; } =
        [
            new(1, "Regular Name"),
            new(2, "Single Name"),
            new(3, "Masked / Lucha Name"),
            new(4, "Ring Name / Alias")
        ];
    }

    public static class AlterEgo
    {
        public static IReadOnlyList<WorkerOption> CompanyRestriction { get; } = Seq(1, "In", "All But In");
    }

    public static class DatabaseDetails
    {
        // Defaults apply only to new, empty database details records.
        public const int DefaultStartMonth = 1;
        public const int DefaultRestrictedAreas = 1;
        public const int DefaultStartingDataVariance = 0;
        public const int DefaultMarketCondition = 0;
        public const int DefaultIndependentShowFrequency = 3;

        // Original DatabaseDetailsLookups.Level: identical codes for independent Economy and Industry values.
        public static IReadOnlyList<WorkerOption> MarketCondition { get; } = Seq(0,
            "Random", "High and Rising", "High and Falling", "Average and Rising",
            "Average and Falling", "Low and Rising", "Low and Falling");

        public static IReadOnlyList<WorkerOption> Economy => MarketCondition;
        public static IReadOnlyList<WorkerOption> WrestlingIndustry => MarketCondition;
        public static IReadOnlyList<WorkerOption> AreaStatus { get; } = Seq(0, "Inactive", "Active");
        public static IReadOnlyList<WorkerOption> IndependentShowFrequency { get; } = Seq(0,
            "None", "Very Infrequent", "Infrequent", "Average", "Frequent", "Very Frequent");
        public static IReadOnlyList<WorkerOption> RestrictedAreas { get; } = Seq(0, "None", "Partial", "Full");
        public static IReadOnlyList<WorkerOption> StartingDataVariance { get; } = Seq(0,
            "None", "Very Low", "Low", "Medium", "High", "Very High");
        public static IReadOnlyList<WorkerOption> YesNo { get; } = Seq(0, "No", "Yes");
        public static IReadOnlyList<WorkerOption> StartMonth => CompanyRecords.BaseMonth;
    }

    /// <summary>All fixed numeric dropdowns, keyed by area and field, using the same lists as the editor.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> All => MasterIndex.Value;

    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>>> MasterIndex = new(BuildIndex);

    private static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> BuildIndex()
    {
        var result = new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["AlterEgo.CompanyRestriction"] = AlterEgo.CompanyRestriction,
            ["Broadcaster.DefaultCoverageSizeOptions"] = Broadcaster.DefaultCoverageSizeOptions,
            ["Broadcaster.DefaultGameAreaOptions"] = Broadcaster.DefaultGameAreaOptions,
            ["CompanyGeneral.CompanyLoyalty"] = CompanyGeneral.CompanyLoyalty,
            ["CompanyGeneral.DrugPolicy"] = CompanyGeneral.DrugPolicy,
            ["CompanyGeneral.FigureheadLength"] = CompanyGeneral.FigureheadLength,
            ["CompanyGeneral.LimitSize"] = CompanyGeneral.LimitSize,
            ["CompanyGeneral.Location"] = CompanyGeneral.Location,
            ["CompanyPower.FoundersAreOptions"] = CompanyPower.FoundersAreOptions,
            ["CompanyPower.OwnerTypeOptions"] = CompanyPower.OwnerTypeOptions,
            ["CompanyProduct.RatioOptions"] = CompanyProduct.RatioOptions,
            ["CompanyRecords.AIInstructions"] = CompanyRecords.AIInstructions,
            ["CompanyRecords.AppealLevels"] = CompanyRecords.AppealLevels,
            ["CompanyRecords.AvoidHolidays"] = CompanyRecords.AvoidHolidays,
            ["CompanyRecords.BaseMonth"] = CompanyRecords.BaseMonth,
            ["CompanyRecords.BrandFocus"] = CompanyRecords.BrandFocus,
            ["CompanyRecords.BrandLevel"] = CompanyRecords.BrandLevel,
            ["CompanyRecords.ContentRating"] = CompanyRecords.ContentRating,
            ["CompanyRecords.CrowdExpressiveness"] = CompanyRecords.CrowdExpressiveness,
            ["CompanyRecords.CrowdTemperament"] = CompanyRecords.CrowdTemperament,
            ["CompanyRecords.DayOfWeekOptions"] = CompanyRecords.DayOfWeekOptions,
            ["CompanyRecords.EventIntent"] = CompanyRecords.EventIntent,
            ["CompanyRecords.EventLength"] = CompanyRecords.EventLength,
            ["CompanyRecords.EventSchedule"] = CompanyRecords.EventSchedule,
            ["CompanyRecords.EventStatus"] = CompanyRecords.EventStatus,
            ["CompanyRecords.EventType"] = CompanyRecords.EventType,
            ["CompanyRecords.FaceHeelRoles"] = CompanyRecords.FaceHeelRoles,
            ["CompanyRecords.FaceHeelRules"] = CompanyRecords.FaceHeelRules,
            ["CompanyRecords.GenderLimit"] = CompanyRecords.GenderLimit,
            ["CompanyRecords.GenderSetting"] = CompanyRecords.GenderSetting,
            ["CompanyRecords.HiringGenderApplicability"] = CompanyRecords.HiringGenderApplicability,
            ["CompanyRecords.HiringRuleType"] = CompanyRecords.HiringRuleType,
            ["CompanyRecords.JuniorDivisionName"] = CompanyRecords.JuniorDivisionName,
            ["CompanyRecords.NamePostfix"] = CompanyRecords.NamePostfix,
            ["CompanyRecords.PositioningShift"] = CompanyRecords.PositioningShift,
            ["CompanyRecords.ProductPresets"] = CompanyRecords.ProductPresets,
            ["CompanyRecords.Regions"] = CompanyRecords.Regions,
            ["CompanyRecords.StableDisposition"] = CompanyRecords.StableDisposition,
            ["CompanyRecords.StableMemberRole"] = CompanyRecords.StableMemberRole,
            ["CompanyRecords.StableStatus"] = CompanyRecords.StableStatus,
            ["CompanyRecords.StableType"] = CompanyRecords.StableType,
            ["CompanyRecords.TALevels"] = CompanyRecords.TALevels,
            ["CompanyRecords.TapeSchedule"] = CompanyRecords.TapeSchedule,
            ["CompanyRecords.TeamType"] = CompanyRecords.TeamType,
            ["CompanyRecords.TitleCompetitionFormat"] = CompanyRecords.TitleCompetitionFormat,
            ["CompanyRecords.TitleDivisionLimit"] = CompanyRecords.TitleDivisionLimit,
            ["CompanyRecords.TitleFrequency"] = CompanyRecords.TitleFrequency,
            ["CompanyRecords.TitleFunction"] = CompanyRecords.TitleFunction,
            ["CompanyRecords.TitleGenderLimit"] = CompanyRecords.TitleGenderLimit,
            ["CompanyRecords.TitleLevel"] = CompanyRecords.TitleLevel,
            ["CompanyRecords.TitleSinglesMatches"] = CompanyRecords.TitleSinglesMatches,
            ["CompanyRecords.TitleStatus"] = CompanyRecords.TitleStatus,
            ["CompanyRecords.TitleTagMatches"] = CompanyRecords.TitleTagMatches,
            ["CompanyRecords.TitleTriosMatches"] = CompanyRecords.TitleTriosMatches,
            ["CompanyRecords.TitleType"] = CompanyRecords.TitleType,
            ["CompanyRecords.TVLength"] = CompanyRecords.TVLength,
            ["CompanyRecords.TVNumbering"] = CompanyRecords.TVNumbering,
            ["CompanyRecords.TVShowType"] = CompanyRecords.TVShowType,
            ["Contract.AlignmentOptions"] = ContractAlignment,
            ["Contract.AppearancesLeftOptions"] = Contract.AppearancesLeftOptions,
            ["Contract.BonusTypeOptions"] = Contract.BonusTypeOptions,
            ["Contract.CompetesInOptions"] = Contract.CompetesInOptions,
            ["Contract.ContractTypeOptions"] = Contract.ContractTypeOptions,
            ["Contract.DefaultBrandOptions"] = Contract.DefaultBrandOptions,
            ["Contract.DefaultDivisionOptions"] = Contract.DefaultDivisionOptions,
            ["Contract.ExpiresInOptions"] = Contract.ExpiresInOptions,
            ["Contract.GimmickBasisOptions"] = Contract.GimmickBasisOptions,
            ["Contract.GimmickRatingOptions"] = Contract.GimmickRatingOptions,
            ["Contract.GimmickStatusOptions"] = Contract.GimmickStatusOptions,
            ["Contract.IntendedRoleOptions"] = Contract.IntendedRoleOptions,
            ["Contract.LastTurnOptions"] = Contract.LastTurnOptions,
            ["Contract.MerchandiseCutOptions"] = Contract.MerchandiseCutOptions,
            ["Contract.MomentumOptions"] = Contract.MomentumOptions,
            ["Contract.PayOptions"] = Contract.PayOptions,
            ["Contract.PushOptions"] = Contract.PushOptions,
            ["Contract.RosterUsageOptions"] = Contract.RosterUsageOptions,
            ["Contract.ShowsControlOptions"] = Contract.ShowsControlOptions,
            ["DatabaseDetails.AreaStatus"] = DatabaseDetails.AreaStatus,
            ["DatabaseDetails.Economy"] = DatabaseDetails.Economy,
            ["DatabaseDetails.IndependentShowFrequency"] = DatabaseDetails.IndependentShowFrequency,
            ["DatabaseDetails.RestrictedAreas"] = DatabaseDetails.RestrictedAreas,
            ["DatabaseDetails.StartingDataVariance"] = DatabaseDetails.StartingDataVariance,
            ["DatabaseDetails.StartMonth"] = DatabaseDetails.StartMonth,
            ["DatabaseDetails.WrestlingIndustry"] = DatabaseDetails.WrestlingIndustry,
            ["DatabaseDetails.YesNo"] = DatabaseDetails.YesNo,
            ["EndOfYearAwards.DefaultTeamSideOptions"] = EndOfYearAwards.DefaultTeamSideOptions,
            ["FreePicture.DefaultGenderOptions"] = FreePicture.DefaultGenderOptions,
            ["FreePicture.DefaultHeightOptions"] = FreePicture.DefaultHeightOptions,
            ["FreePicture.DefaultMaskColourOptions"] = FreePicture.DefaultMaskColourOptions,
            ["GimmickIdea.DefaultGenderOptions"] = GimmickIdea.DefaultGenderOptions,
            ["HallOfFame.DefaultInducteeTypes"] = HallOfFame.DefaultInducteeTypes,
            ["HallOfFame.DefaultStatusOptions"] = HallOfFame.DefaultStatusOptions,
            ["HallOfImmortals.DefaultInducteeTypes"] = HallOfImmortals.DefaultInducteeTypes,
            ["HallOfImmortals.DefaultStatusOptions"] = HallOfImmortals.DefaultStatusOptions,
            ["Injury.DefaultAffectsOptions"] = Injury.DefaultAffectsOptions,
            ["Injury.DefaultCanOccurOptions"] = Injury.DefaultCanOccurOptions,
            ["Injury.DefaultCategoryOptions"] = Injury.DefaultCategoryOptions,
            ["Injury.DefaultEffectOnMatchOptions"] = Injury.DefaultEffectOnMatchOptions,
            ["Injury.DefaultFrequencyOptions"] = Injury.DefaultFrequencyOptions,
            ["Injury.DefaultLevelOptions"] = Injury.DefaultLevelOptions,
            ["Injury.DefaultRecoveryTimeOptions"] = Injury.DefaultRecoveryTimeOptions,
            ["Injury.DefaultSeverityOptions"] = Injury.DefaultSeverityOptions,
            ["Injury.DefaultSurgeryOptions"] = Injury.DefaultSurgeryOptions,
            ["Injury.DefaultTypeOptions"] = Injury.DefaultTypeOptions,
            ["MaskHairHistory.DefaultLossTypeOptions"] = MaskHairHistory.DefaultLossTypeOptions,
            ["MoveSet.DefaultFinisherTypeOptions"] = MoveSet.DefaultFinisherTypeOptions,
            ["Narrative.DefaultEffectStrengthOptions"] = Narrative.DefaultEffectStrengthOptions,
            ["Narrative.DefaultEffectTypeOptions"] = Narrative.DefaultEffectTypeOptions,
            ["Narrative.DefaultImportanceOptions"] = Narrative.DefaultImportanceOptions,
            ["Narrative.DefaultRequirementTypeOptions"] = Narrative.DefaultRequirementTypeOptions,
            ["OnThisDay.DefaultCategoryOptions"] = OnThisDay.DefaultCategoryOptions,
            ["Scandal.DefaultScandalTypeOptions"] = Scandal.DefaultScandalTypeOptions,
            ["Scandal.DefaultSeverityOptions"] = Scandal.DefaultSeverityOptions,
            ["Shared.AiGraduateHiring"] = AiGraduateHiring,
            ["Shared.BroadcasterSize"] = BroadcasterSize,
            ["Shared.BroadcasterType"] = BroadcasterType,
            ["Shared.BroadcastPurpose"] = BroadcastPurpose,
            ["Shared.BroadcastQuality"] = BroadcastQuality,
            ["Shared.BroadcastRisk"] = BroadcastRisk,
            ["Shared.BroadcastStyle"] = BroadcastStyle,
            ["Shared.BroadcastTimeSlot"] = BroadcastTimeSlot,
            ["Shared.ChemistryLevel"] = ChemistryLevel,
            ["Shared.ChemistryType"] = ChemistryType,
            ["Shared.ClosureType"] = ClosureType,
            ["Shared.CommentaryExperience"] = CommentaryExperience,
            ["Shared.CommercialSignificance"] = CommercialSignificance,
            ["Shared.CompanyOpinion"] = CompanyOpinion,
            ["Shared.CompanySize"] = CompanySize,
            ["Shared.ContractAlignment"] = ContractAlignment,
            ["Shared.EventIntent"] = EventIntent,
            ["Shared.EventSchedule"] = EventSchedule,
            ["Shared.ExcursionEnds"] = ExcursionEnds,
            ["Shared.FacilityType"] = FacilityType,
            ["Shared.FamilyRelationship"] = FamilyRelationship,
            ["Shared.FanSuccess"] = FanSuccess,
            ["Shared.GraduateGender"] = GraduateGender,
            ["Shared.GraduationMonth"] = GraduationMonth,
            ["Shared.IncidentSignificance"] = IncidentSignificance,
            ["Shared.LiveEventExperience"] = LiveEventExperience,
            ["Shared.MatchEntrances"] = MatchEntrances,
            ["Shared.MatchFormat"] = MatchFormat,
            ["Shared.MatchHeld"] = MatchHeld,
            ["Shared.MatchPrestige"] = MatchPrestige,
            ["Shared.MatchRisk"] = MatchRisk,
            ["Shared.MatchRules"] = MatchRules,
            ["Shared.Merchandising"] = Merchandising,
            ["Shared.Music"] = Music,
            ["Shared.PersonalRelationship"] = PersonalRelationship,
            ["Shared.PodcastFormat"] = PodcastFormat,
            ["Shared.PodcastFrequency"] = PodcastFrequency,
            ["Shared.PodcastType"] = PodcastType,
            ["Shared.ProductionValues"] = ProductionValues,
            ["Shared.ProfessionalRelationship"] = ProfessionalRelationship,
            ["Shared.Rating"] = Rating,
            ["Shared.RomanticRelationship"] = RomanticRelationship,
            ["Shared.ShowHistoryResult"] = ShowHistoryResult,
            ["Shared.ShowHistoryType"] = ShowHistoryType,
            ["Shared.ShowPlacement"] = ShowPlacement,
            ["Shared.SponsorshipType"] = SponsorshipType,
            ["Shared.StorylineImportance"] = StorylineImportance,
            ["Shared.StorylineRole"] = StorylineRole,
            ["Shared.StorylineStage"] = StorylineStage,
            ["Shared.StorylineStatus"] = StorylineStatus,
            ["Shared.StorylineType"] = StorylineType,
            ["Shared.TryoutDuration"] = TryoutDuration,
            ["Shared.VenueManagement"] = VenueManagement,
            ["Shared.VenueType"] = VenueType,
            ["Shared.WrestlingStance"] = WrestlingStance,
            ["ShowHistory.DefaultSideOptions"] = ShowHistory.DefaultSideOptions,
            ["ShowHistory.DefaultWinningSideOptions"] = ShowHistory.DefaultWinningSideOptions,
            ["StartingAbsence.AbsenceExpiresOptions"] = StartingAbsence.AbsenceExpiresOptions,
            ["StartingAbsence.AbsenceReasonOptions"] = StartingAbsence.AbsenceReasonOptions,
            ["StartingInjury.InjuryExpiresOptions"] = StartingInjury.InjuryExpiresOptions,
            ["StartingMorale.MoraleClassOptions"] = StartingMorale.MoraleClassOptions,
            ["StartingMorale.MoraleTypeOptions"] = StartingMorale.MoraleTypeOptions,
            ["StartingMorale.SeriousActionOptions"] = StartingMorale.SeriousActionOptions,
            ["TributeShow.DefaultEventShiftOptions"] = TributeShow.DefaultEventShiftOptions,
            ["TributeShow.DefaultGameAreaOptions"] = TributeShow.DefaultGameAreaOptions,
            ["TributeShow.DefaultHeldOptions"] = TributeShow.DefaultHeldOptions,
            ["TributeShow.DefaultMonthOptions"] = TributeShow.DefaultMonthOptions,
            ["TributeShow.DefaultSchedulePositionOptions"] = TributeShow.DefaultSchedulePositionOptions,
            ["TributeShow.DefaultShowSizeOptions"] = TributeShow.DefaultShowSizeOptions,
            ["TributeShow.DefaultTributeDivisionOptions"] = TributeShow.DefaultTributeDivisionOptions,
            ["Venue.DefaultImportanceOptions"] = Venue.DefaultImportanceOptions,
            ["Venue.DefaultRegionOptions"] = Venue.DefaultRegionOptions,
            ["WorkerProfile.BasedIn"] = WorkerProfile.BasedIn,
            ["WorkerProfile.Hometown"] = WorkerProfile.AllHometowns,
            ["WorkerProfile.BodyType"] = WorkerProfile.BodyType,
            ["WorkerProfile.CareerGoals"] = WorkerProfile.CareerGoals,
            ["WorkerProfile.CompetesAgainst"] = WorkerProfile.CompetesAgainst,
            ["WorkerProfile.DeclineAges"] = WorkerProfile.DeclineAges,
            ["WorkerProfile.Famous"] = WorkerProfile.Famous,
            ["WorkerProfile.GameStatus"] = WorkerProfile.GameStatus,
            ["WorkerProfile.Gender"] = WorkerProfile.Gender,
            ["WorkerProfile.GimmickBasis"] = WorkerProfile.GimmickBasis,
            ["WorkerProfile.Hair"] = WorkerProfile.Hair,
            ["WorkerProfile.InRingStatus"] = WorkerProfile.InRingStatus,
            ["WorkerProfile.LanguageProficiency"] = WorkerProfile.LanguageProficiency,
            ["WorkerProfile.LoyaltyType"] = WorkerProfile.LoyaltyType,
            ["WorkerProfile.Mask"] = WorkerProfile.Mask,
            ["WorkerProfile.MaturityAges"] = WorkerProfile.MaturityAges,
            ["WorkerProfile.Nationality"] = WorkerProfile.Nationality,
            ["WorkerProfile.Pronouns"] = WorkerProfile.Pronouns,
            ["WorkerProfile.Race"] = WorkerProfile.Race,
            ["WorkerProfile.Relationship"] = WorkerProfile.Relationship,
            ["WorkerProfile.RelevancyAges"] = WorkerProfile.RelevancyAges,
            ["WorkerProfile.RetirementAges"] = WorkerProfile.RetirementAges,
            ["WorkerProfile.Sexuality"] = WorkerProfile.Sexuality,
            ["WorkerProfile.Style"] = WorkerProfile.Style,
            ["WorkerProfile.WorkerHeight"] = WorkerProfile.WorkerHeight,
            ["WrestlingMove.DefaultCanBeDoneOnOptions"] = WrestlingMove.DefaultCanBeDoneOnOptions,
            ["WrestlingMove.DefaultMoveTypeOptions"] = WrestlingMove.DefaultMoveTypeOptions,
            ["WorkerName.NameType"] = WorkerName.NameTypeOptions.Select(o => new WorkerOption(o.Code, o.Label)).ToArray(),
        };
        foreach (var (key, item) in WorkerDevelopment.Skills)
            result["WorkerDevelopment." + key] = item.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        foreach (var (key, item) in WorkerDevelopment.Business)
            result["WorkerDevelopment." + key] = item.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        foreach (var item in WorkerDevelopment.Quick)
            result["WorkerDevelopment." + item.Column] = item.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        result["WorkerDevelopment.JobHistory"] = WorkerDevelopment.JobHistory.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        result["WorkerDevelopment.BusinessHistory"] = WorkerDevelopment.BusinessHistory.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        foreach (var (type, items) in StartingMorale.CircumstancesByType)
            result["StartingMorale.Circumstances." + type] = items.Select(o => new WorkerOption(o.Code, o.Label)).ToArray();
        foreach (var (region, cities) in WorkerProfile.HometownsByRegion)
            result["WorkerProfile.Hometown." + region] = cities.Select((name, i) => new WorkerOption(i + 1, name)).ToArray();
        return new ReadOnlyDictionary<string, IReadOnlyList<WorkerOption>>(result);
    }
}