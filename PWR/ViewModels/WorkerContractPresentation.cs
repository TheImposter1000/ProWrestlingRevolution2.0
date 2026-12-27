using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

/// <summary>
/// User-facing contract list backed by the current tblContract row. The contract
/// controls are defined by the actual PWRDefault tblContract column names.
/// </summary>
public sealed record WorkerContractListItem(
    WorkerSectionRow Record, string Company, string ContractType,
    string StartDate, string EndDate, string Status);

public sealed record WorkerContractPanel(
    string Title, IReadOnlyList<WorkerGeneralField> Fields);

public static class WorkerContractPresentation
{


    // Approved PWR contract lookup tables sourced from ContractEditorLookups.cs.
    public static IReadOnlyList<WorkerOption> ContractTypeOptions { get; } = DatabaseClassificationCatalog.Contract.ContractTypeOptions;

    public static IReadOnlyList<WorkerOption> PayOptions { get; } = DatabaseClassificationCatalog.Contract.PayOptions;

    public static IReadOnlyList<WorkerOption> ExpiresInOptions { get; } = DatabaseClassificationCatalog.Contract.ExpiresInOptions;

    public static IReadOnlyList<WorkerOption> AppearancesLeftOptions { get; } = DatabaseClassificationCatalog.Contract.AppearancesLeftOptions;

    public static IReadOnlyList<WorkerOption> PushOptions { get; } = DatabaseClassificationCatalog.Contract.PushOptions;

    public static IReadOnlyList<WorkerOption> AlignmentOptions { get; } =
        DatabaseClassificationCatalog.ContractAlignment;

    public static IReadOnlyList<WorkerOption> LastTurnOptions { get; } = DatabaseClassificationCatalog.Contract.LastTurnOptions;

    public static IReadOnlyList<WorkerOption> CompetesInOptions { get; } = DatabaseClassificationCatalog.Contract.CompetesInOptions;

    // Approved PWR 2.0 10-band Momentum scale (025. Worker Momentum) plus Random.
    public static IReadOnlyList<WorkerOption> MomentumOptions { get; } = DatabaseClassificationCatalog.Contract.MomentumOptions;

    public static IReadOnlyList<WorkerOption> GimmickBasisOptions { get; } = DatabaseClassificationCatalog.Contract.GimmickBasisOptions;

    public static IReadOnlyList<WorkerOption> GimmickRatingOptions { get; } = DatabaseClassificationCatalog.Contract.GimmickRatingOptions;

    public static IReadOnlyList<WorkerOption> GimmickStatusOptions { get; } = DatabaseClassificationCatalog.Contract.GimmickStatusOptions;

    public static IReadOnlyList<WorkerOption> MerchandiseCutOptions { get; } = DatabaseClassificationCatalog.Contract.MerchandiseCutOptions;

    public static IReadOnlyList<WorkerOption> RosterUsageOptions { get; } = DatabaseClassificationCatalog.Contract.RosterUsageOptions;

    public static IReadOnlyList<WorkerOption> IntendedRoleOptions { get; } = DatabaseClassificationCatalog.Contract.IntendedRoleOptions;

    public static IReadOnlyList<WorkerOption> ShowsControlOptions { get; } = DatabaseClassificationCatalog.Contract.ShowsControlOptions;

    public static IReadOnlyList<WorkerOption> BonusTypeOptions { get; } = DatabaseClassificationCatalog.Contract.BonusTypeOptions;

    public static IReadOnlyList<WorkerOption> DefaultDivisionOptions { get; } = DatabaseClassificationCatalog.Contract.DefaultDivisionOptions;

    public static IReadOnlyList<WorkerOption> DefaultBrandOptions { get; } = DatabaseClassificationCatalog.Contract.DefaultBrandOptions;

    public static IReadOnlyDictionary<string, IReadOnlyList<WorkerOption>> CodedOptions { get; } = DatabaseClassificationCatalog.Contract.CodedOptions;

    // Deliberate field placement, not automatic guesses from fragments of a
    // database column name. UID and Employee are keys owned by the database
    // service and are not editable form fields.
    public static IReadOnlyList<(string Title, string[] Columns)> Layout { get; } = [
        ("CONTRACT DETAILS", ["Employer", "ContractType", "ContractBegins",
            "ExpiresIn", "Exclusive", "Touring"]),
        ("ROSTER ASSIGNMENTS", ["Push", "Alignment", "LastTurn", "CompetesIn",
            "Brand", "Division", "Manager", "Momentum", "RosterUsage",
            "IntendedRole", "ShowsControl"]),
        ("FINANCIAL TERMS", ["Pay", "Wage", "Downside", "AppearancesLeft",
            "BonusType", "BonusAmount", "MerchandiseCut"]),
        ("GIMMICK & PRESENTATION", ["Gimmick", "GimmickBasis",
            "GimmickRating", "GimmickStatus", "Mask", "Moveset"]),
        ("WORKER ROLES", ["Wrestler", "PartTime", "RoleManager", "Personality",
            "PlayByPlay", "ColourCommentator", "Referee", "Producer"]),
        ("CONTRACTUAL CLAUSES", ["IronClad", "OnLoan", "Developmental",
            "CreativeControl", "HiringVeto", "WageMatching", "TravelCover"]),
        ("WORKER IDENTITY", ["Name", "ShortName", "Picture"]),
        ("BIOGRAPHY", ["Biography"])
    ];

    public static IReadOnlyDictionary<string, string> Labels { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Employer"] = "Company",
            ["ContractType"] = "Contract Type",
            ["ContractBegins"] = "Contract Begins",
            ["ExpiresIn"] = "Expires In",
            ["Exclusive"] = "Exclusive",
            ["Touring"] = "Touring",
            ["Push"] = "Push",
            ["Alignment"] = "Alignment",
            ["LastTurn"] = "Last Turn",
            ["CompetesIn"] = "Competes In",
            ["Brand"] = "Brand",
            ["Division"] = "Division",
            ["Manager"] = "Manager",
            ["Momentum"] = "Momentum",
            ["RosterUsage"] = "Roster Usage",
            ["IntendedRole"] = "Intended Role",
            ["ShowsControl"] = "Shows Control",
            ["Pay"] = "Pay Type",
            ["Wage"] = "Wage",
            ["Downside"] = "Downside Guarantee",
            ["AppearancesLeft"] = "Appearances Left",
            ["BonusType"] = "Bonus Type",
            ["BonusAmount"] = "Bonus Amount",
            ["MerchandiseCut"] = "Merchandise Cut",
            ["Gimmick"] = "Gimmick",
            ["GimmickBasis"] = "Gimmick Basis",
            ["GimmickRating"] = "Gimmick Rating",
            ["GimmickStatus"] = "Gimmick Status",
            ["Mask"] = "Mask",
            ["Moveset"] = "Moveset",
            ["Wrestler"] = "Wrestler",
            ["PartTime"] = "Part Time",
            ["RoleManager"] = "Manager",
            ["Personality"] = "Personality",
            ["PlayByPlay"] = "Play by Play",
            ["ColourCommentator"] = "Color",
            ["Referee"] = "Referee",
            ["Producer"] = "Producer",
            ["IronClad"] = "Iron Clad",
            ["OnLoan"] = "On Loan",
            ["Developmental"] = "Developmental",
            ["CreativeControl"] = "Creative Control",
            ["HiringVeto"] = "Hiring Veto",
            ["WageMatching"] = "Wage Matching",
            ["TravelCover"] = "Travel Covered",
            ["Name"] = "Contract Name",
            ["ShortName"] = "Short Name",
            ["Picture"] = "Picture",
            ["Biography"] = "Biography"
        };

    private static readonly HashSet<string> ExpectedColumns =
        Layout.SelectMany(section => section.Columns)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> UnmappedColumns(IEnumerable<WorkerGeneralField> fields) =>
        fields.Select(field => field.Column)
            .Where(column => !ExpectedColumns.Contains(column))
            .ToArray();

    public static IReadOnlyList<WorkerContractPanel> Panels(
        IEnumerable<WorkerGeneralField> fields)
    {
        var dictionary = fields.ToDictionary(field => field.Column,
            StringComparer.OrdinalIgnoreCase);
        return Layout.Select(section => new WorkerContractPanel(section.Title,
            section.Columns.Where(dictionary.ContainsKey)
                .Select(column => dictionary[column]).ToArray())).ToArray();
    }

    public static IReadOnlyList<WorkerContractListItem> Selection(
        IEnumerable<WorkerSectionRow> records,
        IReadOnlyList<WorkerOption>? employers = null,
        bool companyMode = false,
        IReadOnlyList<WorkerOption>? employees = null) => records.Select(row =>
            new WorkerContractListItem(
                row,
                companyMode ? EmployeeName(row, employees) : EmployerName(row, employers),
                ContractType(row),
                Date(row, "ContractBegins"),
                Expiration(row),
                Status(row))
        ).ToArray();

    private static string EmployerName(WorkerSectionRow row,
        IReadOnlyList<WorkerOption>? employers)
    {
        var raw = Raw(row, "Employer");
        if (raw is not null && int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
        {
            var name = employers?.FirstOrDefault(option => option.Code == id)?.Label;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return "Company #" + id.ToString(CultureInfo.InvariantCulture);
        }
        return Value(row, "EmployerInitials", "CompanyName", "EmployerName");
    }

    private static string EmployeeName(WorkerSectionRow row,
        IReadOnlyList<WorkerOption>? employees)
    {
        var raw = Raw(row, "Employee") ?? Raw(row, "WorkerUID")
            ?? Raw(row, "WorkerID") ?? Raw(row, "WorkerId");
        if (raw is not null && int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
        {
            var name = employees?.FirstOrDefault(option => option.Code == id)?.Label;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return "Worker #" + id.ToString(CultureInfo.InvariantCulture);
        }
        return Value(row, "Name", "ShortName");
    }

    private static string ContractType(WorkerSectionRow row)
    {
        var raw = Raw(row, "ContractType");
        if (raw is null) return "Not set";
        if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
        {
            var label = ContractTypeOptions.FirstOrDefault(option => option.Code == code)?.Label;
            if (!string.IsNullOrWhiteSpace(label)) return label;
        }
        return "Type " + Convert.ToString(raw, CultureInfo.InvariantCulture);
    }

    private static string Date(WorkerSectionRow row, string field)
    {
        var raw = Raw(row, field);
        if (raw is DateTime date) return date.ToString("d", CultureInfo.CurrentCulture);
        return raw is null ? "Not set" :
            Convert.ToString(raw, CultureInfo.CurrentCulture) ?? "Not set";
    }

    private static string Expiration(WorkerSectionRow row)
    {
        var raw = Raw(row, "ExpiresIn");
        if (raw is null) return "Not set";
        if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration))
        {
            var label = ExpiresInOptions.FirstOrDefault(option => option.Code == duration)?.Label;
            if (!string.IsNullOrWhiteSpace(label)) return label;
        }
        return Convert.ToString(raw, CultureInfo.InvariantCulture) ?? "Not set";
    }

    private static string Status(WorkerSectionRow row)
    {
        // tblContract has arrangement flags, but no standalone Active/Expired
        // status that can be evaluated without the simulated game date.
        static bool Enabled(WorkerSectionRow row, string name)
        {
            var value = Raw(row, name);
            if (value is bool flag) return flag;
            return value is not null && Convert.ToString(value, CultureInfo.InvariantCulture) == "1";
        }
        if (Enabled(row, "OnLoan")) return "On Loan";
        if (Enabled(row, "Developmental")) return "Developmental";
        if (Enabled(row, "Touring")) return "Touring";
        return Enabled(row, "Exclusive") ? "Exclusive" : "Nonexclusive";
    }

    private static object? Raw(WorkerSectionRow row, string field) =>
        row.Values.TryGetValue(field, out var raw) && raw is not DBNull ? raw : null;

    private static string Value(WorkerSectionRow row, params string[] names)
    {
        foreach (var name in names)
        {
            var raw = Raw(row, name);
            if (raw is not null && !string.IsNullOrWhiteSpace(Convert.ToString(raw)))
                return Convert.ToString(raw, CultureInfo.CurrentCulture)!;
        }
        return "Not set";
    }
}