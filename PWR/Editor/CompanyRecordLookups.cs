using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

/// <summary>
/// Official PWR coded dropdown lookup tables sourced verbatim from
/// TheImposter1000/ProWrestlingRevolution (CompanyProductLookups, EventEditorLookups,
/// TvShowEditorLookups, TagTeamEditorLookups, StableEditorLookups).
/// </summary>
public static class CompanyRecordLookups
{
    private static IReadOnlyList<WorkerOption> Seq(int first, params string[] labels) =>
        labels.Select((label, index) => new WorkerOption(first + index, label)).ToArray();

    // ---------------- COMPANY PRODUCT (tblCompanyProduct) ----------------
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

    // ---------------- SHARED (Events & TV Shows) ----------------
    public static IReadOnlyList<WorkerOption> Regions { get; } =
        new[] { new WorkerOption(0, "Anywhere") }
            .Concat(WorkerEditorLookups.BasedIn.Where(r => r.Code is (>= 1 and <= 8) or (>= 81 and <= 83)))
            .Concat(WorkerEditorLookups.BasedIn.Where(r => r.Code is >= 9 and <= 80))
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

    // ---------------- EVENTS (tblEvent) ----------------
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

    public static IReadOnlyList<WorkerOption> PositioningShift { get; } =
        new[] { new WorkerOption(0, "No Shift") }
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

    public static IReadOnlyList<WorkerOption> EventLength { get; } =
    [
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

    // ---------------- TV SHOWS (tblTVShow) ----------------
    public static IReadOnlyList<WorkerOption> TVShowType { get; } = Seq(1,
        "A Show", "B Show");

    public static IReadOnlyList<WorkerOption> DayOfWeekOptions { get; } = Seq(1,
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday");

    public static IReadOnlyList<WorkerOption> TapeSchedule { get; } = Seq(1,
        "Single Episode", "Two Episodes", "Three Episodes", "Four Episodes");

    public static IReadOnlyList<WorkerOption> TVNumbering { get; } = Seq(0,
        "None", "Episode Number", "Season and Episode");

    public static IReadOnlyList<WorkerOption> TVLength { get; } =
    [
        new(60, "1 Hr"),
        new(90, "1 Hr 30 Mins"),
        new(120, "2 Hrs"),
        new(150, "2 Hrs 30 Mins"),
        new(180, "3 Hrs"),
        new(210, "3 Hrs 30 Mins"),
        new(240, "4 Hrs")
    ];

    // ---------------- TAG TEAMS (tblTagTeam) ----------------
    public static IReadOnlyList<WorkerOption> TeamType { get; } = Seq(1,
        "Permanent Unit",
        "Unit",
        "Individuals",
        "Inactive Permanent Unit",
        "Inactive Unit",
        "Inactive Individuals");

    // ---------------- STABLES (tblStable) ----------------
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


    // ---------------- TITLE BELTS (tblTitleBelt) ----------------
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

    public static IReadOnlyList<WorkerOption> GetTitleMatchLimitOptions(int titleType) => titleType switch
    {
        2 => TitleTagMatches,
        3 => TitleTriosMatches,
        _ => TitleSinglesMatches
    };


    // ---------------- BRANDS (tblCompanyBrand) ----------------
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


    // ---------------- HIRING RULES (tblHiringRules) ----------------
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

    // ---------------- PRODUCTION (tblCompanyDeptProduction) ----------------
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
}