using System;
using System.Collections.Generic;
using System.Linq;

namespace PWR.Editor;

/// <summary>
/// Company-specific editor sections. Only the selected editable MDB is ever opened.
/// Single-record sections use the company's existing FedUID as their row identity.
/// Multiple-record sections filter by FedUID and use their own row identity.
/// </summary>
public sealed record CompanySectionDefinition(
    string Key, string Label, string Table, bool MultipleRecords,
    string Description);

public static class CompanySectionCatalog
{
    public static IReadOnlyList<CompanySectionDefinition> Sections { get; } =
    [
        new("power", "Power Structure", "tblCompanyPower", false,
            "Founders, owner, head booker, booking team, locker room leaders and key staff."),
        new("product", "Product", "tblCompanyProduct", false,
            "Company product preset, style sliders, match ratios, content rating and rules."),
        new("popularity", "Popularity", "tblCompanyPopularity", false,
            "Regional popularity ratings stored in the company popularity table."),
        new("schedule", "Schedule", "tblEvent", true,
            "Overview of the company's scheduled events and recurring television shows."),
        new("contracts", "Contracts", "tblContract", true,
            "Workers currently under contract to this company."),
        new("events", "Events", "tblEvent", true,
            "Company events and pay-per-view schedules."),
        new("tvshows", "TV Shows", "tblTVShow", true,
            "Company television shows and broadcast schedules."),
        new("titlebelts", "Title Belts", "tblTitleBelt", true,
            "Championships owned and defended in this company."),
        new("tagteams", "Tag Teams", "tblTagTeam", true,
            "Active and inactive tag teams belonging to this company."),
        new("stables", "Stables", "tblStable", true,
            "Factions and stables operating inside this company."),
        new("hiringrules", "Hiring Rules", "tblHiringRules", true,
            "Company recruitment rules and eligibility restrictions."),
        new("brands", "Brands", "tblCompanyBrand", true,
            "Brand split rosters, focus settings, logos and commentary teams."),
        new("divisions", "Divisions", "tblCompanyProduct", false,
            "Named roster divisions stored on the company product record."),
        new("production", "Production", "tblCompanyDeptProduction", false,
            "Merchandising, production values, live event experience, broadcast quality and music."),
        new("estimatedroster", "Estimated Roster", "tblContract", true,
            "Calculated roster breakdown based on the company's active contracts.")
    ];

    public static CompanySectionDefinition Find(string key) =>
        Sections.FirstOrDefault(section => string.Equals(section.Key, key, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Unknown company editor section: " + key, nameof(key));
}

/// <summary>
/// Shared lookups and backstage policy definitions for the Company Editor.
/// Values mirror CompanySizeRules, WorkerEditorLookups.BasedIn (72 individual regions),
/// and BackstagePolicyRules.
/// </summary>
public static class CompanyEditorLookups
{
    public static IReadOnlyList<WorkerOption> LimitSize { get; } =
    [
        new(0, "No Limit"),
        new(1, "Local"),
        new(2, "Territorial"),
        new(3, "Regional"),
        new(4, "National"),
        new(5, "Continental"),
        new(6, "International"),
        new(7, "Global")
    ];

    // Codes 9–80 are the 72 individual PWR regions (excluding macro markets 1–8 and 81–83).
    public static IReadOnlyList<WorkerOption> Location { get; } =
        WorkerEditorLookups.BasedIn
            .Where(option => option.Code is >= 9 and <= 80)
            .ToArray();

    public static IReadOnlyList<WorkerOption> DrugPolicy { get; } =
    [
        new(0, "None"),
        new(1, "Low"),
        new(2, "Medium"),
        new(3, "High")
    ];

    public static IReadOnlyList<WorkerOption> CompanyLoyalty { get; } =
    [
        new(0, "None"),
        new(1, "Low"),
        new(2, "Medium"),
        new(3, "High")
    ];

    // Stored in days (1 = 1 day, 30 = 1 Month, 365 = 1 Year).
    public static IReadOnlyList<WorkerOption> FigureheadLength { get; } =
    [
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

    public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> ByDatabaseField { get; } =
        new Dictionary<string, IReadOnlyList<WorkerOption>>(StringComparer.OrdinalIgnoreCase)
        {
            ["LimitSize"] = LimitSize,
            ["Based_In"] = Location,
            ["DrugPolicy"] = DrugPolicy,
            ["CompanyLoyalty"] = CompanyLoyalty,
            ["TheFaceLength"] = FigureheadLength,
            ["HeirLength"] = FigureheadLength
        };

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
}