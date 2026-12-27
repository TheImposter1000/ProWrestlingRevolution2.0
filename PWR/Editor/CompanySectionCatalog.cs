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
