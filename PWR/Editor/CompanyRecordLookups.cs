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


    // ---------------- COMPANY PRODUCT (tblCompanyProduct) ----------------
    public static IReadOnlyList<WorkerOption> ProductPresets { get; } = DatabaseClassificationCatalog.CompanyRecords.ProductPresets;

    public static IReadOnlyList<WorkerOption> CrowdExpressiveness { get; } = DatabaseClassificationCatalog.CompanyRecords.CrowdExpressiveness;

    public static IReadOnlyList<WorkerOption> CrowdTemperament { get; } = DatabaseClassificationCatalog.CompanyRecords.CrowdTemperament;

    public static IReadOnlyList<WorkerOption> GenderSetting { get; } = DatabaseClassificationCatalog.CompanyRecords.GenderSetting;

    public static IReadOnlyList<WorkerOption> JuniorDivisionName { get; } = DatabaseClassificationCatalog.CompanyRecords.JuniorDivisionName;

    public static IReadOnlyList<WorkerOption> ContentRating { get; } = DatabaseClassificationCatalog.CompanyRecords.ContentRating;

    public static IReadOnlyList<WorkerOption> TALevels { get; } = DatabaseClassificationCatalog.CompanyRecords.TALevels;

    public static IReadOnlyList<WorkerOption> FaceHeelRoles { get; } = DatabaseClassificationCatalog.CompanyRecords.FaceHeelRoles;

    public static IReadOnlyList<WorkerOption> FaceHeelRules { get; } = DatabaseClassificationCatalog.CompanyRecords.FaceHeelRules;

    public static IReadOnlyList<WorkerOption> AppealLevels { get; } = DatabaseClassificationCatalog.CompanyRecords.AppealLevels;

    // ---------------- SHARED (Events & TV Shows) ----------------
    public static IReadOnlyList<WorkerOption> Regions { get; } = DatabaseClassificationCatalog.CompanyRecords.Regions;

    public static IReadOnlyList<WorkerOption> AvoidHolidays { get; } = DatabaseClassificationCatalog.CompanyRecords.AvoidHolidays;

    // ---------------- EVENTS (tblEvent) ----------------
    public static IReadOnlyList<WorkerOption> EventType { get; } = DatabaseClassificationCatalog.CompanyRecords.EventType;

    public static IReadOnlyList<WorkerOption> EventStatus { get; } = DatabaseClassificationCatalog.CompanyRecords.EventStatus;

    public static IReadOnlyList<WorkerOption> EventSchedule => DatabaseClassificationCatalog.EventSchedule;

    public static IReadOnlyList<WorkerOption> BaseMonth { get; } = DatabaseClassificationCatalog.CompanyRecords.BaseMonth;

    public static IReadOnlyList<WorkerOption> EventIntent => DatabaseClassificationCatalog.EventIntent;

    public static IReadOnlyList<WorkerOption> NamePostfix { get; } = DatabaseClassificationCatalog.CompanyRecords.NamePostfix;

    public static IReadOnlyList<WorkerOption> PositioningShift { get; } = DatabaseClassificationCatalog.CompanyRecords.PositioningShift;

    public static IReadOnlyList<WorkerOption> AIInstructions { get; } = DatabaseClassificationCatalog.CompanyRecords.AIInstructions;

    public static IReadOnlyList<WorkerOption> EventLength { get; } = DatabaseClassificationCatalog.CompanyRecords.EventLength;

    // ---------------- TV SHOWS (tblTVShow) ----------------
    public static IReadOnlyList<WorkerOption> TVShowType { get; } = DatabaseClassificationCatalog.CompanyRecords.TVShowType;

    public static IReadOnlyList<WorkerOption> DayOfWeekOptions { get; } = DatabaseClassificationCatalog.CompanyRecords.DayOfWeekOptions;

    public static IReadOnlyList<WorkerOption> TapeSchedule { get; } = DatabaseClassificationCatalog.CompanyRecords.TapeSchedule;

    public static IReadOnlyList<WorkerOption> TVNumbering { get; } = DatabaseClassificationCatalog.CompanyRecords.TVNumbering;

    public static IReadOnlyList<WorkerOption> TVLength { get; } = DatabaseClassificationCatalog.CompanyRecords.TVLength;

    // ---------------- TAG TEAMS (tblTagTeam) ----------------
    public static IReadOnlyList<WorkerOption> TeamType { get; } = DatabaseClassificationCatalog.CompanyRecords.TeamType;

    // ---------------- STABLES (tblStable) ----------------
    public static IReadOnlyList<WorkerOption> StableStatus { get; } = DatabaseClassificationCatalog.CompanyRecords.StableStatus;

    public static IReadOnlyList<WorkerOption> StableType { get; } = DatabaseClassificationCatalog.CompanyRecords.StableType;

    public static IReadOnlyList<WorkerOption> StableDisposition { get; } = DatabaseClassificationCatalog.CompanyRecords.StableDisposition;

    public static IReadOnlyList<WorkerOption> GenderLimit { get; } = DatabaseClassificationCatalog.CompanyRecords.GenderLimit;

    public static IReadOnlyList<WorkerOption> StableMemberRole { get; } = DatabaseClassificationCatalog.CompanyRecords.StableMemberRole;


    // ---------------- TITLE BELTS (tblTitleBelt) ----------------
    public static IReadOnlyList<WorkerOption> TitleStatus { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleStatus;

    public static IReadOnlyList<WorkerOption> TitleType { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleType;

    public static IReadOnlyList<WorkerOption> TitleGenderLimit { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleGenderLimit;

    public static IReadOnlyList<WorkerOption> TitleDivisionLimit { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleDivisionLimit;

    public static IReadOnlyList<WorkerOption> TitleLevel { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleLevel;

    public static IReadOnlyList<WorkerOption> TitleFunction { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleFunction;

    public static IReadOnlyList<WorkerOption> TitleFrequency { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleFrequency;

    public static IReadOnlyList<WorkerOption> TitleCompetitionFormat { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleCompetitionFormat;

    public static IReadOnlyList<WorkerOption> TitleSinglesMatches { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleSinglesMatches;

    public static IReadOnlyList<WorkerOption> TitleTagMatches { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleTagMatches;

    public static IReadOnlyList<WorkerOption> TitleTriosMatches { get; } = DatabaseClassificationCatalog.CompanyRecords.TitleTriosMatches;

    public static IReadOnlyList<WorkerOption> GetTitleMatchLimitOptions(int titleType) => titleType switch
    {
        2 => TitleTagMatches,
        3 => TitleTriosMatches,
        _ => TitleSinglesMatches
    };


    // ---------------- BRANDS (tblCompanyBrand) ----------------
    public static IReadOnlyList<WorkerOption> BrandLevel { get; } = DatabaseClassificationCatalog.CompanyRecords.BrandLevel;

    public static IReadOnlyList<WorkerOption> BrandFocus { get; } = DatabaseClassificationCatalog.CompanyRecords.BrandFocus;


    // ---------------- HIRING RULES (tblHiringRules) ----------------
    public static IReadOnlyList<WorkerOption> HiringGenderApplicability { get; } = DatabaseClassificationCatalog.CompanyRecords.HiringGenderApplicability;

    public static IReadOnlyList<WorkerOption> HiringRuleType { get; } = DatabaseClassificationCatalog.CompanyRecords.HiringRuleType;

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